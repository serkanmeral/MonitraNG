"""CRM package installer. Schema, forms, and menu. No customer rows."""

import json
import os
import sys
import urllib.error
import urllib.request
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
DATASETS = ROOT / "datasets"
MANIFEST = json.loads((HERE / "manifest.json").read_text(encoding="utf-8"))
VERSION = MANIFEST["version"]


def client(base_url: str):
    def request(method: str, path: str, access: str | None = None, body=None, ok=(200, 201, 204)):
        data = json.dumps(body).encode("utf-8") if body is not None else None
        req = urllib.request.Request(base_url + path, data=data, method=method)
        req.add_header("Content-Type", "application/json")
        if access:
            req.add_header("Authorization", f"Bearer {access}")
        try:
            with urllib.request.urlopen(req, timeout=60) as resp:
                raw = resp.read().decode("utf-8")
                return json.loads(raw) if raw else None
        except urllib.error.HTTPError as ex:
            detail = ex.read().decode("utf-8", errors="replace")
            if ex.code not in ok:
                raise SystemExit(f"{method} {path} -> {ex.code} {detail[:500]}") from ex
            return json.loads(detail) if detail else None

    return request


def row_id(row: dict) -> str:
    for key in ("__dataId", "dataId", "id"):
        if row.get(key):
            return row[key]
    raise SystemExit("kayit kimligi yok")


def find_all(request, access: str, dataset: str):
    skip = 0
    rows = []
    while True:
        page = request("GET", f"/data/api/v1/data/{dataset}?skip={skip}&limit=200", access) or []
        if isinstance(page, dict):
            page = page.get("data") or page.get("items") or []
        if not page:
            break
        rows.extend(page)
        if len(page) < 200:
            break
        skip += 200
    return rows


def dataset_body(defn: dict, category_id: str) -> dict:
    return {
        "description": defn.get("description"),
        "category": category_id,
        "forceSchema": defn.get("forceSchema", True),
        "logging": defn.get("logging", "none"),
        "publishMode": defn.get("publishMode") or defn.get("publish_mode", "none"),
        "fields": defn.get("fields") or [],
        "validations": defn.get("validations") or [],
        "queries": defn.get("queries") or [],
        "queryActions": defn.get("queryActions") or [],
        "indexList": defn.get("indexList") or defn.get("indexes") or [],
    }


def ensure_category(request, access: str, name: str) -> str:
    rows = request("GET", "/data/api/v1/dataset-categories", access) or []
    if isinstance(rows, dict):
        rows = rows.get("data") or rows.get("items") or []
    for row in rows:
        if row.get("name") == name or row.get("categoryName") == name:
            print(f"kategori var: {name}")
            return row_id(row)
    created = request(
        "POST",
        "/data/api/v1/dataset-categories",
        access,
        {"name": name, "description": f"CRM {VERSION}"},
    )
    print(f"kategori: {name} ({VERSION})")
    return row_id(created if isinstance(created, dict) else {})


def ensure_dataset(request, access: str, defn: dict, category_id: str):
    name = defn["name"]
    current = request("GET", f"/data/api/v1/datasets/{name}", access, ok=(200, 404))
    body = dataset_body(defn, category_id)
    if isinstance(current, dict) and current.get("name") == name:
        request("PUT", f"/data/api/v1/datasets/{name}", access, body)
        print(f"veri seti guncellendi: {name}")
        return
    body["name"] = name
    request("POST", "/data/api/v1/datasets", access, body)
    print(f"veri seti: {name}")


def rows_of(payload) -> list:
    if isinstance(payload, list):
        return payload
    if isinstance(payload, dict):
        for key in ("data", "items", "results"):
            if isinstance(payload.get(key), list):
                return payload[key]
    return []


def ensure_form(request, access: str, defn: dict):
    code = defn["formCode"]
    encoded = urllib.parse.quote(f"formCode:eq:{code}")
    found = rows_of(request("GET", f"/data/api/v1/data/@automated_forms?limit=5&filter={encoded}", access))
    body = dict(defn)
    if found:
        request("PUT", f"/data/api/v1/data/@automated_forms/{row_id(found[0])}", access, body)
        print(f"form guncellendi: {code}")
        return
    request("POST", "/data/api/v1/data/@automated_forms", access, body)
    print(f"form: {code}")


FULL = {"view": True, "create": True, "update": True, "delete": True, "export": True}


def group_names(request, access: str) -> set[str]:
    rows = request("GET", "/keeper/api/group", access) or []
    if isinstance(rows, dict):
        rows = rows.get("groups") or rows.get("data") or rows.get("items") or []
    return {row.get("name") for row in rows if isinstance(row, dict) and row.get("name")}


def permission_map(names: list[str], known: set[str]) -> dict:
    return {name: dict(FULL) for name in names if name in known}


def ensure_header(request, access: str, code: str, title: str, order: int, groups: set[str]) -> str:
    rows = find_all(request, access, "@side_menu")
    for row in rows:
        if row.get("pageCode") == code:
            print(f"crm basligi var: {row.get('header') or row.get('title')}")
            return row_id(row)
    created = request(
        "POST",
        "/data/api/v1/data/@side_menu",
        access,
        {
            "order": order,
            "itemType": "header",
            "level": 0,
            "pageType": "user",
            "disabled": False,
            "header": title,
            "pageCode": code,
            "permissions": {"groups": permission_map(["admins", "managers"], groups)},
        },
    )
    print(f"crm basligi: {title}")
    return row_id(created if isinstance(created, dict) else {})


def ensure_menu(request, access: str, menu: dict, parent_id: str, groups: set[str]):
    rows = find_all(request, access, "@side_menu")
    current = next((row for row in rows if row.get("pageCode") == menu["pageCode"]), None)
    body = {
        "order": menu["order"],
        "itemType": "item",
        "level": 1,
        "parentId": parent_id,
        "pageType": "user",
        "pageCode": menu["pageCode"],
        "title": menu["title"],
        "icon": menu["icon"],
        "iconType": "tabler",
        "to": menu["to"],
        "type": "internal",
        "disabled": False,
        "permissions": {"groups": permission_map(menu["groups"], groups)},
    }
    if current:
        item_id = row_id(current)
        request("PUT", f"/data/api/v1/data/@side_menu/{item_id}", access, body)
        print(f"menu guncellendi: {menu['title']}")
        return
    request("POST", "/data/api/v1/data/@side_menu", access, body)
    print(f"menu: {menu['title']}")


def menus(order_start: int) -> list[dict]:
    return [
        {
            "pageCode": "crm.accounts",
            "to": "/apps/automated-forms/view/crm-accounts-form",
            "title": "Müşteriler",
            "order": order_start,
            "icon": "BuildingIcon",
            "groups": ["admins", "managers", "Yonetim"],
        },
        {
            "pageCode": "crm.contacts",
            "to": "/apps/automated-forms/view/crm-contacts-form",
            "title": "Kişiler",
            "order": order_start + 1,
            "icon": "UsersIcon",
            "groups": ["admins", "managers", "Yonetim"],
        },
        {
            "pageCode": "crm.opportunities",
            "to": "/apps/automated-forms/view/crm-opportunities-form",
            "title": "Fırsatlar",
            "order": order_start + 2,
            "icon": "BriefcaseIcon",
            "groups": ["admins", "managers", "Yonetim"],
        },
        {
            "pageCode": "crm.activities",
            "to": "/apps/crm/gorusmeler",
            "title": "Görüşmeler",
            "order": order_start + 4,
            "icon": "CalendarIcon",
            "groups": ["admins", "managers", "Yonetim"],
        },
        {
            "pageCode": "crm.settings",
            "to": "/apps/crm/ayarlar",
            "title": "Ayarlar",
            "order": order_start + 5,
            "icon": "SettingsIcon",
            "groups": ["admins", "managers", "Yonetim"],
        },
    ]


def retire_menu(request, access: str, page_code: str) -> None:
    rows = find_all(request, access, "@side_menu")
    current = next((row for row in rows if row.get("pageCode") == page_code), None)
    if not current:
        return
    request("DELETE", f"/data/api/v1/data/@side_menu/{row_id(current)}", access)
    print(f"menu kaldirildi: {page_code}")


REMINDER_JOB_ID = "crm-activity-reminder"
REMINDER_CRON = "0 0/15 * * * ?"


def reminder_job_body() -> dict:
    endpoint = os.environ.get(
        "CRM_REMINDER_URL",
        "http://mnggateway:5000/operations/api/v1/crm/activity-reminders/scan",
    ).strip()
    return {
        "jobId": REMINDER_JOB_ID,
        "name": "CRM gorusme hatirlatmasi",
        "description": "Sonraki tarihi gelen gorusmeyi musteri veya firsat sahibine bildirir.",
        "cronExpression": REMINDER_CRON,
        "endpointUrl": endpoint,
        "httpMethod": "POST",
        "headers": {"Authorization": "Bearer {{serviceToken}}"},
        "payload": "{}",
        "isActive": True,
        "timeoutSeconds": 120,
    }


def find_reminder_job(request, access: str) -> dict | None:
    encoded = urllib.parse.quote(f"jobId:eq:{REMINDER_JOB_ID}")
    found = rows_of(request("GET", f"/data/api/v1/data/@scheduled_jobs?limit=5&filter={encoded}", access))
    return found[0] if found else None


def ensure_reminder_job(request, access: str) -> None:
    body = reminder_job_body()
    current = find_reminder_job(request, access)
    if current:
        record = None
        for key in ("__dataId", "dataId", "id"):
            value = current.get(key)
            if isinstance(value, str) and value.strip():
                record = value.strip()
                break
        same = (
            current.get("endpointUrl") == body["endpointUrl"]
            and current.get("cronExpression") == body["cronExpression"]
            and current.get("isActive") is True
        )
        if same or not record:
            print(f"hatirlatma isi var: {REMINDER_JOB_ID}")
            return
        request("PUT", f"/data/api/v1/data/@scheduled_jobs/{record}", access, body)
        print(f"hatirlatma isi guncellendi: {REMINDER_JOB_ID}")
        return
    request("POST", "/scheduler/api/v1/user/jobs", access, body)
    print(f"hatirlatma isi: {REMINDER_JOB_ID}")


def install_package(
    base_url: str,
    access: str,
    *,
    header_code: str,
    header_title: str,
    groups: set[str],
    header_order: int = 28,
    menu_order_start: int = 320,
) -> None:
    request = client(base_url)
    print(f"CRM paket {VERSION}")
    category_id = ensure_category(request, access, "CRM")
    datasets = json.loads((DATASETS / "crm_datasets.json").read_text(encoding="utf-8"))
    if isinstance(datasets, dict):
        datasets = datasets["datasets"]
    for defn in datasets:
        ensure_dataset(request, access, defn, category_id)
    forms = json.loads((DATASETS / "crm_automated_forms.json").read_text(encoding="utf-8"))
    if isinstance(forms, dict):
        forms = forms["forms"]
    for defn in forms:
        ensure_form(request, access, defn)
    parent = ensure_header(request, access, header_code, header_title, header_order, groups)
    for menu in menus(menu_order_start):
        ensure_menu(request, access, menu, parent, groups)
    retire_menu(request, access, "crm.tags")
    retire_menu(request, access, "crm.opportunities.all")
    retire_menu(request, access, "crm.quick")
    ensure_reminder_job(request, access)


def main() -> None:
    base_url = os.environ.get("CRM_BASE_URL", "").rstrip("/")
    domain = os.environ.get("CRM_DOMAIN", "")
    username = os.environ.get("CRM_USERNAME", "")
    password = os.environ.get("CRM_PASSWORD", "")
    if not all([base_url, domain, username, password]):
        raise SystemExit("CRM_BASE_URL, CRM_DOMAIN, CRM_USERNAME ve CRM_PASSWORD gerekli")
    request = client(base_url)
    issued = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": username, "password": password, "domain": domain},
    )
    access = issued.get("accessToken") or issued.get("access_token") or issued.get("token")
    if not access:
        raise SystemExit("token alinamadi")
    groups = group_names(request, access)
    for name in ("admins", "managers"):
        if name not in groups:
            raise SystemExit(f"grup yok: {name}")
    install_package(
        base_url,
        access,
        header_code=os.environ.get("CRM_HEADER_CODE", "crm-header"),
        header_title=os.environ.get("CRM_HEADER_TITLE", "CRM"),
        groups=groups,
    )
    print(f"paket {VERSION} kuruldu, musteri verisi yazilmadi")


if __name__ == "__main__":
    try:
        sys.stdout.reconfigure(encoding="utf-8")
    except Exception:
        pass
    main()
