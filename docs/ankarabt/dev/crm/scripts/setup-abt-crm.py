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
    owner = person_id(access)
    seed_accounts(request, access)
    accounts = account_ids(request, access)
    contacts = seed_contacts(request, access, accounts)
    opportunities = seed_opportunities(request, access, accounts, owner)
    seed_activities(request, access, accounts, contacts, opportunities)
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


def seed_accounts(request, access: str) -> None:
    accounts = load_seed()["accounts"]
    workspaces = find_all(request, access, "op_workspaces")
    by_name = {row.get("name"): row.get("__dataId") or row.get("id") for row in workspaces}
    for account in accounts:
        ids = []
        for name in account["workspaceNames"]:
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
            "workspaceIds": ids,
            "note": account.get("note", ""),
        }
        if account.get("sector"):
            body["sector"] = account["sector"]
        if found:
            account_id = found[0].get("__dataId") or found[0]["id"]
            # Keep status and notes. Refresh the workspace link only.
            if ids:
                request("PUT", f"/data/api/v1/data/crm_accounts/{account_id}", access, {"workspaceIds": ids})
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


def seed_opportunities(request, access: str, accounts: dict[str, str], owner: str) -> dict[tuple[str, str], str]:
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
            "stage": item["stage"],
            "owner": owner,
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


def seed_activities(request, access: str, accounts: dict[str, str], contacts: dict, opportunities: dict) -> None:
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
        occurred = now - timedelta(days=int(item.get("daysAgo") or 0))
        body = {
            "accountId": account_id,
            "kind": item["kind"],
            "occurredAt": occurred.isoformat().replace("+00:00", "Z"),
            "body": item["body"],
            "place": item.get("place") or None,
            "attendeeIds": attendees,
            "contactId": contact_id or None,
            "opportunityId": opportunity_id or None,
        }
        if item.get("nextDays") is not None:
            body["nextAt"] = (now + timedelta(days=int(item["nextDays"]))).isoformat().replace("+00:00", "Z")
        request("POST", "/data/api/v1/data/crm_activities", access, body)
        print(f"gorusme: {item['account']} / {item['kind']}")


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    main()
