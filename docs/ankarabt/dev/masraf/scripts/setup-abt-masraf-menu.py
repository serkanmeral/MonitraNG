"""Install expense forms and the side menu under AnkaraBT.

Masraf
  Masraflarım, Bekleyen onaylar, Ödenecekler, Rapor
  Tanımlamalar
    Türler, Merkezler, KDV

Forms live in @automated_forms. Their own side-menu switch stays off.
Re-running updates the same formCode and pageCode.
The password is read from the izin setup script and is not printed.
"""

from __future__ import annotations

import json
import re
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

BASE_URL = "http://192.168.1.249:5040"
IZIN_SETUP = Path(__file__).resolve().parents[2] / "izin" / "scripts" / "setup-abt-izin.py"
FORMS = Path(__file__).resolve().parents[1] / "datasets" / "masraf_automated_forms.json"

STAFF = {
    "admins": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "managers": {"view": True, "create": True, "update": True, "delete": False, "export": True},
    "users": {"view": True, "create": True, "update": True, "delete": False, "export": False},
    "guests": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Abt Calisan": {"view": True, "create": True, "update": True, "delete": False, "export": False},
    "Yonetim": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "idari isler": {"view": True, "create": True, "update": True, "delete": False, "export": True},
}
APPROVE = {
    "admins": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "managers": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "users": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "guests": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Abt Calisan": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Yonetim": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "idari isler": {"view": True, "create": False, "update": True, "delete": False, "export": True},
}
REPORT = {
    "admins": {"view": True, "create": False, "update": False, "delete": False, "export": True},
    "managers": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "users": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "guests": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Abt Calisan": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Yonetim": {"view": True, "create": False, "update": False, "delete": False, "export": True},
    "idari isler": {"view": True, "create": False, "update": False, "delete": False, "export": True},
}
PAY = {
    "admins": {"view": True, "create": False, "update": False, "delete": False, "export": True},
    "managers": {"view": True, "create": False, "update": False, "delete": False, "export": True},
    "users": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "guests": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Abt Calisan": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Yonetim": {"view": True, "create": False, "update": False, "delete": False, "export": True},
    "idari isler": {"view": True, "create": False, "update": False, "delete": False, "export": True},
}
DEFINE = {
    "admins": {"view": True, "create": True, "update": True, "delete": False, "export": True},
    "managers": {"view": True, "create": True, "update": True, "delete": False, "export": True},
    "users": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "guests": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Abt Calisan": {"view": False, "create": False, "update": False, "delete": False, "export": False},
    "Yonetim": {"view": True, "create": True, "update": True, "delete": False, "export": True},
    "idari isler": {"view": True, "create": True, "update": True, "delete": False, "export": True},
}
SEE = {
    **STAFF,
    "users": {"view": True, "create": False, "update": False, "delete": False, "export": False},
    "Abt Calisan": {"view": True, "create": False, "update": False, "delete": False, "export": False},
}


def password() -> str:
    text = IZIN_SETUP.read_text(encoding="utf-8")
    match = re.search(r'^PASSWORD\s*=\s*"([^"]+)"', text, re.M)
    if not match:
        raise RuntimeError("Izin kurulum dosyasinda sifre satiri yok")
    return match.group(1)


def request(method: str, path: str, token: str | None = None, body: object | None = None):
    data = None
    headers = {"Accept": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    if body is not None:
        data = json.dumps(body, ensure_ascii=False).encode("utf-8")
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(BASE_URL + path, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=120) as resp:
            raw = resp.read().decode("utf-8")
            return json.loads(raw) if raw else None
    except urllib.error.HTTPError as ex:
        detail = ex.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"{method} {path} -> {ex.code} {detail}") from ex


def items(payload):
    if isinstance(payload, list):
        return payload
    if isinstance(payload, dict):
        for key in ("data", "items"):
            value = payload.get(key)
            if isinstance(value, list):
                return value
        return [payload]
    return []


def data_id(row: dict) -> str | None:
    return row.get("__dataId") or row.get("dataId")


def find_by(access: str, dataset: str, field: str, value: str) -> dict | None:
    filt = urllib.parse.quote(f"{field}:eq:{value}")
    rows = items(request("GET", f"/data/api/v1/data/{dataset}?limit=5&filter={filt}", access))
    return rows[0] if rows else None


def upsert_form(access: str, form: dict) -> None:
    code = form["formCode"]
    existing = find_by(access, "@automated_forms", "formCode", code)
    row_id = data_id(existing or {})
    if row_id:
        request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
        print(f"form guncellendi: {code}")
        return
    request("POST", "/data/api/v1/data/@automated_forms", access, form)
    print(f"form olustu: {code}")


def delete_menu(access: str, page_code: str) -> None:
    existing = find_by(access, "@side_menu", "pageCode", page_code)
    row_id = data_id(existing or {})
    if not row_id:
        print(f"menu yok: {page_code}")
        return
    request("DELETE", f"/data/api/v1/data/@side_menu/{row_id}", access)
    print(f"menu silindi: {existing.get('title') or page_code}")


def upsert_menu(access: str, body: dict) -> str:
    existing = find_by(access, "@side_menu", "pageCode", body["pageCode"])
    row_id = data_id(existing or {})
    if row_id:
        request("PUT", f"/data/api/v1/data/@side_menu/{row_id}", access, body)
        print(f"menu guncellendi: {body['title']}")
        return row_id
    created = request("POST", "/data/api/v1/data/@side_menu", access, body)
    row_id = data_id(created if isinstance(created, dict) else {})
    if not row_id:
        row_id = data_id(find_by(access, "@side_menu", "pageCode", body["pageCode"]) or {})
    if not row_id:
        raise RuntimeError(f"menu olusmadi: {body['pageCode']}")
    print(f"menu olustu: {body['title']}")
    return row_id


def group(page_code: str, title: str, icon: str, order: int, parent_id: str, level: int, permissions: dict) -> dict:
    return {
        "order": order,
        "itemType": "item",
        "level": level,
        "parentId": parent_id,
        "pageType": "user",
        "pageCode": page_code,
        "title": title,
        "icon": icon,
        "iconType": "tabler",
        "to": "",
        "type": "internal",
        "disabled": False,
        "permissions": {"groups": permissions},
    }


def leaf(page_code: str, title: str, to: str, icon: str, order: int, parent_id: str, level: int, permissions: dict) -> dict:
    body = group(page_code, title, icon, order, parent_id, level, permissions)
    body["to"] = to
    return body


def main() -> None:
    token_payload = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    forms = json.loads(FORMS.read_text(encoding="utf-8"))
    for form in forms:
        upsert_form(access, form)

    parent = find_by(access, "@side_menu", "pageCode", "ankarabt")
    parent_id = data_id(parent or {})
    if not parent_id:
        raise RuntimeError("AnkaraBT menu basligi yok")

    delete_menu(access, "masraf.kalemler")
    masraf_id = upsert_menu(access, group("masraf", "Masraf", "ReceiptIcon", 311, parent_id, 1, SEE))
    pages = [
        ("masraf.talepler", "Masraflarım", "/apps/automated-forms/view/masraf-form", "ReceiptIcon", 1, STAFF),
        ("masraf.onay", "Bekleyen onaylar", "/apps/automated-forms/view/masraf-onay-form", "ChecklistIcon", 3, APPROVE),
        ("masraf.odeme", "Ödenecekler", "/apps/automated-forms/view/masraf-odeme-form", "CashIcon", 4, PAY),
        ("masraf.rapor", "Rapor", "/apps/masraf/rapor", "ReportIcon", 5, REPORT),
    ]
    for page_code, title, to, icon, order, permissions in pages:
        upsert_menu(access, leaf(page_code, title, to, icon, order, masraf_id, 2, permissions))

    defs_id = upsert_menu(access, group("masraf.tanimlar", "Tanımlamalar", "SettingsIcon", 6, masraf_id, 2, DEFINE))
    dictionaries = [
        ("masraf.tanimlar.turler", "Türler", "/apps/automated-forms/view/masraf-turleri-form", "CategoryIcon", 1),
        ("masraf.tanimlar.merkezler", "Merkezler", "/apps/automated-forms/view/masraf-merkezleri-form", "BuildingIcon", 2),
        ("masraf.tanimlar.kdv", "KDV", "/apps/automated-forms/view/masraf-kdv-form", "PercentageIcon", 3),
    ]
    for page_code, title, to, icon, order in dictionaries:
        upsert_menu(access, leaf(page_code, title, to, icon, order, defs_id, 3, DEFINE))
    print("masraf menusu hazir")


if __name__ == "__main__":
    main()
