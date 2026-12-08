"""Add the default-warehouse flag and refresh the warehouse form on abt.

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
FORM_PATH = Path(__file__).resolve().parents[4] / "odak" / "zimmet" / "automated-forms" / "zimmet_depolar_automated_form.json"

VARSAYILAN = {
    "fieldType": "bool",
    "name": "varsayilan",
    "title": "Varsayılan depo",
    "description": "Yeni gelen ve henüz dağıtılmamış ürünler bu depoda durur. Yalnız bir depo varsayılan olabilir.",
    "mandatory": False,
    "unique": False,
    "isArray": False,
    "defaultValue": False,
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


def main() -> None:
    token_payload = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    current = request("GET", "/data/api/v1/datasets/zimmet_depolar", access)
    schema = current[0] if isinstance(current, list) else current
    if not isinstance(schema, dict):
        raise RuntimeError("Depo semasi okunamadi")
    fields = list(schema.get("fields") or [])
    if not any(field.get("name") == "varsayilan" for field in fields):
        aktif = next((index for index, field in enumerate(fields) if field.get("name") == "aktif"), len(fields))
        fields.insert(aktif, VARSAYILAN)
        body = {
            "description": schema.get("description"),
            "forceSchema": schema.get("forceSchema", True),
            "logging": schema.get("logging") or schema.get("Logging") or "self",
            "publishMode": schema.get("publishMode") or schema.get("publish_mode") or "none",
            "fields": fields,
            "validations": schema.get("validations") or [],
            "queries": schema.get("queries") or [],
            "queryActions": schema.get("queryActions") or [],
            "indexList": schema.get("indexList") or [],
        }
        if schema.get("category"):
            body["category"] = schema.get("category")
        request("PUT", "/data/api/v1/datasets/zimmet_depolar", access, body)
        print("alan eklendi: varsayilan")
    else:
        print("alan var: varsayilan")

    form = json.loads(FORM_PATH.read_text(encoding="utf-8"))
    existing = find_by(access, "@automated_forms", "formCode", "zimmet-depolar-form")
    row_id = data_id(existing or {})
    if not row_id:
        raise RuntimeError("Depo formu yok")
    request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
    print("form guncellendi: zimmet-depolar-form")

    rows = items(request("GET", "/data/api/v1/data/zimmet_depolar?limit=50", access))
    if any(row.get("varsayilan") is True for row in rows):
        print("varsayilan depo duruyor")
        return
    chosen = next((row for row in rows if row.get("kod") == "DEP-ANA"), rows[0] if rows else None)
    if not chosen:
        print("depo kaydi yok")
        return
    chosen_id = data_id(chosen)
    if not chosen_id:
        raise RuntimeError("Varsayilan yapilacak deponun kimligi yok")
    request("PUT", f"/data/api/v1/data/zimmet_depolar/{chosen_id}", access, {"varsayilan": True})
    print(f"varsayilan depo: {chosen.get('kod') or chosen.get('ad')}")


if __name__ == "__main__":
    main()
