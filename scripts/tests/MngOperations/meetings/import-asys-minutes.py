# Import ASYS Word minutes into one project.
# ANKARA BT people match Keeper users. Everyone else becomes an external person card.
# The original docx is stored in the project's Toplantı notları folder.
# Idempotent: the same meeting name and start is not created again.
# Password comes from MONITRA_PASSWORD and is not stored in this file.

import base64
import importlib.util
import json
import os
import sys
import urllib.error
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

SCRIPT_DIR = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location("parse_bva_minutes", SCRIPT_DIR / "parse-bva-minutes.py")
parser = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(parser)

SKIP_FILES = {"ASYS_99_PET_08_12.10.2026.docx"}
DOCX_MIME = "application/vnd.openxmlformats-officedocument.wordprocessingml.document"


def tr_key(value: str) -> str:
    return parser.tr_key(value or "")


def compact(value: str) -> str:
    return tr_key(value).replace(" ", "")


def is_internal(organization: str) -> bool:
    key = compact(organization)
    return key == "ankarabt" or key.startswith("ankarabt")


class Api:
    def __init__(self, base: str, domain: str, username: str, password: str):
        self.base = base.rstrip("/")
        self.domain = domain
        self.username = username
        self.password = password
        self.token = ""
        self.login()

    def login(self) -> None:
        body = self.call(
            "POST",
            "/keeper/api/auth/token",
            {"username": self.username, "password": self.password, "domain": self.domain},
            auth=False,
        )
        self.token = body["accessToken"]

    def call(self, method: str, path: str, payload=None, auth: bool = True, retry: bool = True):
        data = None if payload is None else json.dumps(payload, ensure_ascii=False).encode("utf-8")
        headers = {"Accept": "application/json"}
        if auth:
            headers["Authorization"] = "Bearer " + self.token
        if data is not None:
            headers["Content-Type"] = "application/json; charset=utf-8"
        request = urllib.request.Request(self.base + path, data=data, headers=headers, method=method)
        try:
            with urllib.request.urlopen(request, timeout=120) as response:
                raw = response.read().decode("utf-8")
                return json.loads(raw) if raw else {"_status": response.status}
        except urllib.error.HTTPError as error:
            raw = error.read().decode("utf-8", errors="replace")
            if error.code == 401 and auth and retry:
                self.login()
                return self.call(method, path, payload, auth=True, retry=False)
            raise RuntimeError(f"{method} {path} HTTP {error.code} {raw[:500]}") from error


def stamp(value: str) -> str:
    text = value[2:] if value.startswith("t:") else value
    parsed = datetime.fromisoformat(text)
    if parsed.tzinfo is None:
        parsed = parsed.replace(tzinfo=timezone.utc)
    return parsed.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def wire(value: str) -> str:
    return value[2:] if value.startswith("t:") else value


def items_of(payload):
    if isinstance(payload, list):
        return payload
    if isinstance(payload, dict):
        for key in ("items", "users", "data"):
            if isinstance(payload.get(key), list):
                return payload[key]
    return []


def main() -> None:
    if len(sys.argv) < 6:
        raise SystemExit("usage: import-asys-minutes.py gateway domain username projectCode sourceDir")
    gateway, domain, username, project_code, source_dir = sys.argv[1:6]
    password = os.environ.get("MONITRA_PASSWORD", "")
    if not password:
        raise SystemExit("MONITRA_PASSWORD is empty")
    source = Path(source_dir)
    if not source.is_dir():
        raise SystemExit(f"folder missing: {source}")

    meetings = []
    skipped_files = []
    for path in sorted(source.glob("*.docx")):
        if path.name.startswith("~$") or path.name in SKIP_FILES:
            skipped_files.append(path.name)
            continue
        meetings.append(parser.parse_docx(path))

    api = Api(gateway, domain, username, password)
    projects = api.call("GET", "/operations/api/v1/projects")
    project = next((row for row in items_of(projects) if row.get("code") == project_code), None)
    if project is None:
        raise SystemExit(f"project missing: {project_code}")
    project_id = project["id"]
    hub_id = (project.get("diFolderId") or "").strip()
    if not hub_id:
        raise SystemExit("project library folder is missing")

    schema = api.call("GET", "/data/api/v1/datasets/pm_meetings")
    agenda_max = 4000
    for field in schema.get("fields") or []:
        if field.get("name") == "agenda" and field.get("maxLength"):
            agenda_max = int(field["maxLength"])

    users_by_name = {}
    page = 1
    while page <= 20:
        pack = api.call("GET", f"/keeper/api/user?page={page}&pageSize=200&isActive=true")
        for user in items_of(pack):
            full = f"{user.get('firstName') or ''} {user.get('lastName') or ''}".strip()
            key = tr_key(full)
            if key:
                users_by_name.setdefault(key, []).append(user)
        total = int(pack.get("totalPages") or 1) if isinstance(pack, dict) else 1
        if page >= total:
            break
        page += 1

    people = api.call("GET", f"/operations/api/v1/projects/{project_id}/meeting-people")
    cards = {}
    for person in items_of(people):
        key = tr_key(person.get("name") or "") + "|" + tr_key(person.get("organization") or "")
        cards[key] = person

    existing = {}
    skip = 0
    while skip < 2000:
        pack = api.call(
            "GET",
            f"/operations/api/v1/projects/{project_id}/meetings?kind=all&includeSeries=false&skip={skip}&take=200",
        )
        batch = items_of(pack)
        for row in batch:
            start = row.get("startAt") or row.get("heldAt")
            if start:
                existing[tr_key(row.get("name") or "") + "|" + stamp(str(start))] = row
        if len(batch) < 200:
            break
        skip += 200

    children = api.call("GET", f"/documents/api/v1/resources/children?parentId={hub_id}&limit=200")
    folder = next(
        (row for row in items_of(children) if row.get("type") == "folder" and row.get("name") == "Toplantı notları"),
        None,
    )
    if folder is None:
        folder = api.call(
            "POST",
            "/documents/api/v1/resources/folder",
            {"parentId": hub_id, "name": "Toplantı notları"},
        )
    folder_id = folder["id"]
    folder_files = api.call("GET", f"/documents/api/v1/resources/children?parentId={folder_id}&limit=200")
    files_by_name = {
        row.get("name"): row for row in items_of(folder_files) if row.get("type") == "file"
    }

    created_meetings = 0
    skipped_meetings = 0
    created_actions = 0
    created_attendance = 0
    created_cards = 0
    external = {}
    internal_matched = set()
    internal_unmatched = set()
    failures = []

    def ensure_card(name: str, organization: str, title: str, note: str):
        nonlocal created_cards
        key = tr_key(name) + "|" + tr_key(organization)
        if key in cards:
            return cards[key]
        body = {
            "name": name[:256],
            "organization": organization[:256] or None,
            "note": (note + (f" · {title}" if title else ""))[:1000],
        }
        created = api.call("POST", f"/operations/api/v1/projects/{project_id}/meeting-people", body)
        cards[key] = created
        created_cards += 1
        return created

    for meeting in meetings:
        if not meeting["name"] or not meeting["start"]:
            failures.append(f"{meeting['file']}: ad veya tarih yok")
            continue
        slot = tr_key(meeting["name"]) + "|" + stamp(meeting["start"])
        current = existing.get(slot)
        if current:
            skipped_meetings += 1
            meeting_id = current.get("id")
        else:
            file_row = files_by_name.get(meeting["file"])
            if file_row is None:
                raw = (source / meeting["file"]).read_bytes()
                file_row = api.call(
                    "POST",
                    "/documents/api/v1/resources/file",
                    {
                        "parentId": folder_id,
                        "name": meeting["file"],
                        "mimeType": DOCX_MIME,
                        "extension": "docx",
                        "size": len(raw),
                        "content": base64.b64encode(raw).decode("ascii"),
                        "originalFileName": meeting["file"],
                    },
                )
                files_by_name[meeting["file"]] = file_row
            agenda = (meeting.get("topics") or "")[:agenda_max]
            saved = api.call(
                "POST",
                f"/operations/api/v1/projects/{project_id}/meetings",
                {
                    "name": meeting["name"],
                    "startAt": wire(meeting["start"]),
                    "endAt": wire(meeting["end"]) if meeting.get("end") else None,
                    "heldAt": wire(meeting["start"]),
                    "status": "held",
                    "location": meeting.get("location") or None,
                    "agenda": agenda or None,
                    "minutesResourceId": file_row.get("id"),
                    "note": f"Kaynak dosya: {meeting['file']}",
                },
            )
            meeting_id = saved["id"]
            existing[slot] = saved
            created_meetings += 1

        for person in meeting["participants"]:
            name = person["name"]
            organization = person["organization"]
            try:
                if is_internal(organization):
                    matches = users_by_name.get(tr_key(name), [])
                    if len(matches) == 1:
                        user = matches[0]
                        user_id = user.get("userId") or user.get("id")
                        display = f"{user.get('firstName') or ''} {user.get('lastName') or ''}".strip()
                        api.call(
                            "POST",
                            f"/operations/api/v1/meetings/{meeting_id}/attendance",
                            {
                                "kind": "user",
                                "userId": user_id,
                                "displayName": display,
                                "presence": "attended",
                                "expected": True,
                                "attended": True,
                            },
                        )
                        internal_matched.add(name)
                    else:
                        card = ensure_card(name, organization, person.get("title") or "", "Kurum içi")
                        api.call(
                            "POST",
                            f"/operations/api/v1/meetings/{meeting_id}/attendance",
                            {
                                "kind": "external",
                                "personId": card["id"],
                                "displayName": card.get("name") or name,
                                "presence": "attended",
                                "expected": True,
                                "attended": True,
                            },
                        )
                        internal_unmatched.add(f"{name} ({organization})")
                else:
                    card = ensure_card(name, organization, person.get("title") or "", "Kurum dışı")
                    api.call(
                        "POST",
                        f"/operations/api/v1/meetings/{meeting_id}/attendance",
                        {
                            "kind": "external",
                            "personId": card["id"],
                            "displayName": card.get("name") or name,
                            "presence": "attended",
                            "expected": True,
                            "attended": True,
                        },
                    )
                    external[tr_key(name) + "|" + tr_key(organization)] = f"{name} — {organization}"
                created_attendance += 1
            except RuntimeError as error:
                if "HTTP 409" in str(error):
                    continue
                failures.append(f"{meeting['file']}: katılım {name}: {error}")

        if current:
            continue
        seen = set()
        for action in meeting["actions"]:
            title = (action.get("title") or "").strip()
            if not title:
                continue
            title_key = tr_key(title)
            if title_key in seen and action.get("code"):
                title = f"{action['code']} — {title}"
            seen.add(tr_key(title))
            targets = []
            for firm in action.get("firms") or []:
                firm_name = str(firm).strip()
                if firm_name:
                    targets.append({"kind": "organization", "organization": firm_name, "name": firm_name})
            due = action.get("due")
            due_value = None
            if due:
                due_text = due[2:] if str(due).startswith("d:") else str(due)
                due_value = due_text[:10] + "T00:00:00.000Z"
            try:
                api.call(
                    "POST",
                    f"/operations/api/v1/meetings/{meeting_id}/actions",
                    {
                        "title": title[:4000],
                        "code": (action.get("code") or None),
                        "targets": targets,
                        "dueDate": due_value,
                        "status": "open",
                    },
                )
                created_actions += 1
            except RuntimeError as error:
                failures.append(f"{meeting['file']}: {action.get('code')}: {error}")

    print(f"proje={project_code} id={project_id}")
    print(f"toplantı yazıldı={created_meetings} atlandı={skipped_meetings} görev={created_actions} katılım={created_attendance} kişi kartı={created_cards}")
    print("atlanan dosya: " + (", ".join(skipped_files) or "-"))
    print("kurum içi kullanıcı: " + (", ".join(sorted(internal_matched)) or "-"))
    print("kurum içi kart (kullanıcı yok): " + (", ".join(sorted(internal_unmatched)) or "-"))
    print(f"kurum dışı ({len(external)}):")
    for line in sorted(external.values()):
        print("  " + line)
    if failures:
        print(f"hatalar ({len(failures)}):")
        for line in failures:
            print("  " + line)
        raise SystemExit(1)


if __name__ == "__main__":
    main()
