"""AnkaraBT CRM: package, then the institution seed. Password is not printed."""

import base64
import json
import sys
import urllib.parse
from datetime import datetime, timedelta, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "package"))
from install import client, find_all, group_names, install_package, VERSION  # noqa: E402

BASE_URL = "http://192.168.1.249:5040"
DOMAIN = "abt"
USERNAME = "abt_admin"
HEADER_CODE = "ankarabt-crm-header"
HEADER_TITLE = "AnkaraBT-CRM"
DATASETS = ROOT / "datasets"
IZIN_SETUP = ROOT.parent / "izin" / "scripts" / "setup-abt-izin.py"


def password() -> str:
    text = IZIN_SETUP.read_text(encoding="utf-8")
    for line in text.splitlines():
        if line.startswith("PASSWORD = "):
            return line.split("=", 1)[1].strip().strip('"').strip("'")
    raise SystemExit("izin scriptinde sifre satiri yok")


def main() -> None:
    request = client(BASE_URL)
    issued = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": USERNAME, "password": password(), "domain": DOMAIN},
    )
    access = issued.get("accessToken") or issued.get("access_token") or issued.get("token")
    if not access:
        raise SystemExit("token alinamadi")
    groups = group_names(request, access)
    for name in ("admins", "managers", "Yonetim"):
        if name not in groups:
            raise SystemExit(f"grup yok: {name}")
    install_package(
        BASE_URL,
        access,
        header_code=HEADER_CODE,
        header_title=HEADER_TITLE,
        groups=groups,
    )
    people = user_ids(request, access)
    sources = seed_catalog(request, access, "crm_sources", load_seed().get("sources") or [])
    programs = seed_catalog(request, access, "crm_programs", load_seed().get("programs") or [])
    seed_accounts(request, access, sources, programs, people)
    migrate_account_sectors(request, access)
    accounts = account_ids(request, access)
    stages = seed_stages(request, access)
    seed_folders(request, access)
    migrate_opportunity_stages(request, access, stages)
    contacts = seed_contacts(request, access, accounts)
    opportunities = seed_opportunities(request, access, accounts, people, stages)
    seed_activities(request, access, accounts, contacts, opportunities, people)
    print(f"AnkaraBT CRM {VERSION} hazir")


def person_id(token: str) -> str:
    payload = token.split(".")[1]
    payload += "=" * (-len(payload) % 4)
    claims = json.loads(base64.urlsafe_b64decode(payload))
    person = claims.get("mng_person_id") or claims.get("sub") or ""
    if not person:
        raise SystemExit("oturumda kisi kimligi yok")
    return person


def load_seed() -> dict:
    raw = json.loads((DATASETS / "crm_seed.json").read_text(encoding="utf-8"))
    if isinstance(raw, list):
        return {"accounts": raw, "contacts": [], "opportunities": [], "activities": []}
    return raw


def rows_of(found) -> list:
    if isinstance(found, dict):
        return found.get("data") or found.get("items") or []
    return found or []


def row_id(row: dict) -> str:
    if not isinstance(row, dict):
        return ""
    direct = row.get("__dataId") or row.get("dataId") or row.get("id") or ""
    if direct:
        return direct
    nested = row.get("data") or row.get("item") or row.get("result")
    if isinstance(nested, dict):
        return row_id(nested)
    return ""


def find_rows(request, access: str, dataset: str, parts: list[tuple[str, str]]) -> list:
    filt = ",".join(f"{key}:eq:{value}" for key, value in parts)
    query = urllib.parse.urlencode({"filter": filt, "limit": 5, "expand": "false"})
    return rows_of(request("GET", f"/data/api/v1/data/{dataset}?{query}", access))


def account_ids(request, access: str) -> dict[str, str]:
    found = rows_of(request("GET", "/data/api/v1/data/crm_accounts?limit=50&expand=false", access))
    return {row.get("shortName"): row_id(row) for row in found if row.get("shortName") and row_id(row)}


def user_ids(request, access: str) -> dict[str, str]:
    raw = request("GET", "/keeper/api/user?page=1&pageSize=200&isActive=true", access) or {}
    users = raw.get("users") or raw.get("Users") or []
    found = {}
    for user in users:
        name = user.get("username") or user.get("Username")
        person = user.get("userId") or user.get("UserId") or user.get("id") or user.get("Id")
        if name and person:
            found[name] = person
    return found


def person_of(people: dict[str, str], username: str) -> str:
    person = people.get(username)
    if not person:
        raise SystemExit(f"kullanici yok: {username}")
    return person


def seed_catalog(request, access: str, dataset: str, items: list) -> dict[str, str]:
    ids: dict[str, str] = {}
    for item in items:
        found = find_rows(request, access, dataset, [("name", item["name"])])
        body = {"name": item["name"]}
        if item.get("kind"):
            body["kind"] = item["kind"]
        if found:
            ids[item["name"]] = row_id(found[0])
            request("PUT", f"/data/api/v1/data/{dataset}/{ids[item['name']]}", access, body)
            print(f"katalog var: {item['name']}")
            continue
        created = request("POST", f"/data/api/v1/data/{dataset}", access, body)
        created_id = row_id(created if isinstance(created, dict) else {})
        if not created_id:
            again = find_rows(request, access, dataset, [("name", item["name"])])
            created_id = row_id(again[0]) if again else ""
        if not created_id:
            raise SystemExit(f"katalog kimligi yok: {item['name']}")
        ids[item["name"]] = created_id
        print(f"katalog: {item['name']}")
    return ids


def seed_accounts(request, access: str, sources: dict[str, str], programs: dict[str, str], people: dict[str, str]) -> None:
    accounts = load_seed()["accounts"]
    workspaces = find_all(request, access, "op_workspaces")
    by_name = {row.get("name"): row.get("__dataId") or row.get("id") for row in workspaces}
    for account in accounts:
        ids = []
        for name in account.get("workspaceNames") or []:
            if name not in by_name:
                raise SystemExit(f"calisma alani yok: {name}")
            ids.append(by_name[name])
        found = request(
            "GET",
            "/data/api/v1/data/crm_accounts?" + urllib.parse.urlencode({"filter": f"shortName:eq:{account['shortName']}"}),
            access,
        ) or []
        if isinstance(found, dict):
            found = found.get("data") or found.get("items") or []
        body = {
            "name": account["name"],
            "shortName": account["shortName"],
            "status": account.get("status", "active"),
            "note": account.get("note", ""),
        }
        if ids:
            body["workspaceIds"] = ids
        if account.get("kind"):
            body["kind"] = account["kind"]
        if account.get("qualification"):
            body["qualification"] = account["qualification"]
        if account.get("source"):
            source_id = sources.get(account["source"])
            if not source_id:
                raise SystemExit(f"kaynak yok: {account['source']}")
            body["sourceId"] = source_id
        if account.get("program"):
            program_id = programs.get(account["program"])
            if not program_id:
                raise SystemExit(f"program yok: {account['program']}")
            body["programId"] = program_id
        if account.get("owner"):
            body["owner"] = person_of(people, account["owner"])
        if account.get("sector"):
            body["sector"] = account["sector"]
        if found:
            account_id = found[0].get("__dataId") or found[0]["id"]
            request("PUT", f"/data/api/v1/data/crm_accounts/{account_id}", access, body)
            print(f"musteri baglandi: {account['shortName']}")
            continue
        request("POST", "/data/api/v1/data/crm_accounts", access, body)
        print(f"musteri: {account['shortName']}")


def seed_contacts(request, access: str, accounts: dict[str, str]) -> dict[tuple[str, str], str]:
    ids: dict[tuple[str, str], str] = {}
    for contact in load_seed().get("contacts") or []:
        account_id = accounts.get(contact["account"])
        if not account_id:
            raise SystemExit(f"musteri yok: {contact['account']}")
        found = find_rows(request, access, "crm_contacts", [("accountId", account_id), ("name", contact["name"])])
        if found:
            ids[(contact["account"], contact["name"])] = row_id(found[0])
            print(f"kisi var: {contact['account']} / {contact['name']}")
            continue
        created = request(
            "POST",
            "/data/api/v1/data/crm_contacts",
            access,
            {
                "accountId": account_id,
                "name": contact["name"],
                "role": contact.get("role") or "",
                "phone": contact.get("phone") or "",
                "email": contact.get("email") or "",
            },
        )
        created_id = row_id(created if isinstance(created, dict) else {})
        if not created_id:
            again = find_rows(request, access, "crm_contacts", [("accountId", account_id), ("name", contact["name"])])
            created_id = row_id(again[0]) if again else ""
        if not created_id:
            raise SystemExit(f"kisi kimligi yok: {contact['account']} / {contact['name']}")
        ids[(contact["account"], contact["name"])] = created_id
        print(f"kisi: {contact['account']} / {contact['name']}")
    return ids


STAGE_SPECS = [
    ("first_meeting", "İlk görüşme", "info", 1, "open"),
    ("need", "İhtiyaç", "primary", 2, "open"),
    ("proposal", "Teklif", "warning", 3, "open"),
    ("negotiation", "Pazarlık", "secondary", 4, "open"),
    ("won", "Kazanıldı", "success", 5, "won"),
    ("lost", "Kaybedildi", "error", 6, "lost"),
]


FOLDER_SPECS = [
    ("Teklifler", 1),
    ("Sözleşmeler", 2),
    ("Görüşme notları", 3),
]


def seed_folders(request, access: str) -> None:
    for name, order in FOLDER_SPECS:
        found = find_rows(request, access, "crm_folders", [("name", name)])
        body = {"name": name, "order": order}
        if found:
            request("PUT", f"/data/api/v1/data/crm_folders/{row_id(found[0])}", access, body)
            print(f"klasor var: {name}")
            continue
        request("POST", "/data/api/v1/data/crm_folders", access, body)
        print(f"klasor: {name}")


def looks_like_id(value: str) -> bool:
    return len(value) >= 32 and "-" in value


def migrate_account_sectors(request, access: str) -> None:
    rows = rows_of(request("GET", "/data/api/v1/data/crm_accounts?limit=100&expand=false", access))
    for row in rows:
        sector = row.get("sector")
        if not isinstance(sector, str):
            continue
        value = sector.strip()
        if not value or looks_like_id(value):
            continue
        found = find_rows(request, access, "crm_sectors", [("name", value)])
        if found:
            sector_id = row_id(found[0])
        else:
            created = request("POST", "/data/api/v1/data/crm_sectors", access, {"name": value, "color": "primary"})
            sector_id = row_id(created if isinstance(created, dict) else {})
            if not sector_id:
                again = find_rows(request, access, "crm_sectors", [("name", value)])
                sector_id = row_id(again[0]) if again else ""
        if not sector_id:
            raise SystemExit(f"sektor kimligi yok: {value}")
        request("PUT", f"/data/api/v1/data/crm_accounts/{row_id(row)}", access, {"sector": sector_id})
        print(f"sektor baglandi: {row.get('shortName') or value}")


def seed_stages(request, access: str) -> dict[str, str]:
    ids: dict[str, str] = {}
    for key, name, color, order, outcome in STAGE_SPECS:
        found = find_rows(request, access, "crm_stages", [("key", key)])
        body = {"name": name, "key": key, "color": color, "order": order, "outcome": outcome}
        if found:
            stage_id = row_id(found[0])
            request("PUT", f"/data/api/v1/data/crm_stages/{stage_id}", access, body)
            ids[key] = stage_id
            print(f"asama var: {name}")
            continue
        created = request("POST", "/data/api/v1/data/crm_stages", access, body)
        stage_id = row_id(created if isinstance(created, dict) else {})
        if not stage_id:
            again = find_rows(request, access, "crm_stages", [("key", key)])
            stage_id = row_id(again[0]) if again else ""
        if not stage_id:
            raise SystemExit(f"asama kimligi yok: {name}")
        ids[key] = stage_id
        print(f"asama: {name}")
    return ids


def stage_value(value) -> str:
    if isinstance(value, dict):
        return str(value.get("__dataId") or value.get("id") or "")
    return str(value or "")


def migrate_opportunity_stages(request, access: str, stages: dict[str, str]) -> None:
    rows = rows_of(request("GET", "/data/api/v1/data/crm_opportunities?limit=200&expand=false", access))
    known = set(stages.values())
    for row in rows:
        current = stage_value(row.get("stage"))
        target = stages.get(current)
        if not target or current in known:
            continue
        request("PUT", f"/data/api/v1/data/crm_opportunities/{row_id(row)}", access, {"stage": target})
        print(f"asama baglandi: {row.get('subject')}")


def seed_opportunities(request, access: str, accounts: dict[str, str], people: dict[str, str], stages: dict[str, str]) -> dict[tuple[str, str], str]:
    ids: dict[tuple[str, str], str] = {}
    for item in load_seed().get("opportunities") or []:
        account_id = accounts.get(item["account"])
        if not account_id:
            raise SystemExit(f"musteri yok: {item['account']}")
        found = find_rows(request, access, "crm_opportunities", [("accountId", account_id), ("subject", item["subject"])])
        if found:
            ids[(item["account"], item["subject"])] = row_id(found[0])
            print(f"firsat var: {item['account']} / {item['subject']}")
            continue
        body = {
            "accountId": account_id,
            "subject": item["subject"],
            "stage": stages[item["stage"]],
            "owner": person_of(people, item["owner"]) if item.get("owner") else "",
        }
        created = request("POST", "/data/api/v1/data/crm_opportunities", access, body)
        created_id = row_id(created if isinstance(created, dict) else {})
        if not created_id:
            again = find_rows(request, access, "crm_opportunities", [("accountId", account_id), ("subject", item["subject"])])
            created_id = row_id(again[0]) if again else ""
        if not created_id:
            raise SystemExit(f"firsat kimligi yok: {item['account']} / {item['subject']}")
        ids[(item["account"], item["subject"])] = created_id
        print(f"firsat: {item['account']} / {item['subject']}")
    return ids


def at_local(day_offset: int, hour: int, minute: int) -> str:
    zone = timezone(timedelta(hours=3))
    local = datetime.now(zone).replace(hour=hour, minute=minute, second=0, microsecond=0)
    local += timedelta(days=day_offset)
    return local.astimezone(timezone.utc).replace(microsecond=0).isoformat().replace("+00:00", "Z")


def seed_activities(request, access: str, accounts: dict[str, str], contacts: dict, opportunities: dict, people: dict[str, str]) -> None:
    now = datetime.now(timezone.utc).replace(microsecond=0)
    for item in load_seed().get("activities") or []:
        account_id = accounts.get(item["account"])
        if not account_id:
            raise SystemExit(f"musteri yok: {item['account']}")
        found = find_rows(request, access, "crm_activities", [("accountId", account_id), ("body", item["body"])])
        if found:
            print(f"gorusme var: {item['account']} / {item['kind']}")
            continue
        attendees = []
        for name in item.get("attendees") or []:
            contact_id = contacts.get((item["account"], name))
            if not contact_id:
                raise SystemExit(f"kisi yok: {item['account']} / {name}")
            attendees.append(contact_id)
        contact_id = ""
        if item.get("contact"):
            contact_id = contacts.get((item["account"], item["contact"])) or ""
            if not contact_id:
                raise SystemExit(f"kisi yok: {item['account']} / {item['contact']}")
        opportunity_id = ""
        if item.get("opportunity"):
            opportunity_id = opportunities.get((item["account"], item["opportunity"])) or ""
            if not opportunity_id:
                raise SystemExit(f"firsat yok: {item['account']} / {item['opportunity']}")
        if item.get("hour") is not None:
            occurred = at_local(int(item.get("dayOffset") or 0), int(item["hour"]), int(item.get("minute") or 0))
        else:
            occurred = (now - timedelta(days=int(item.get("daysAgo") or 0))).isoformat().replace("+00:00", "Z")
        staff = [person_of(people, name) for name in item.get("staff") or []]
        body = {
            "accountId": account_id,
            "kind": item["kind"],
            "status": item.get("status") or "done",
            "occurredAt": occurred,
            "body": item["body"],
            "place": item.get("place") or None,
            "attendeeIds": attendees,
            "staffIds": staff,
            "contactId": contact_id or None,
            "opportunityId": opportunity_id or None,
            "postponeCount": int(item.get("postponeCount") or 0),
        }
        if item.get("outcome"):
            body["outcome"] = item["outcome"]
        if item.get("score") is not None:
            body["score"] = item["score"]
        if item.get("nextDays") is not None:
            body["nextAt"] = (now + timedelta(days=int(item["nextDays"]))).isoformat().replace("+00:00", "Z")
        request("POST", "/data/api/v1/data/crm_activities", access, body)
        print(f"gorusme: {item['account']} / {item['kind']}")
    for row in rows_of(request("GET", "/data/api/v1/data/crm_activities?limit=200&expand=false", access)):
        if row.get("status"):
            continue
        request("PUT", f"/data/api/v1/data/crm_activities/{row_id(row)}", access, {"status": "done"})
        print("gorusme hali: yapildi")


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    main()
