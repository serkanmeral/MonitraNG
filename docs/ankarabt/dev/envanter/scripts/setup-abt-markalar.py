"""Add product types on brands and show the active flag as an icon.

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
DATASET_PATH = Path(__file__).resolve().parents[4] / "odak" / "zimmet" / "datasets" / "zimmet_markalar_dataset.json"
FORM_PATH = Path(__file__).resolve().parents[4] / "odak" / "zimmet" / "automated-forms" / "zimmet_markalar_automated_form.json"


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


def main() -> None:
    token_payload = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    local_schema = json.loads(DATASET_PATH.read_text(encoding="utf-8"))
    new_field = next(field for field in local_schema["fields"] if field["name"] == "urunTuruIds")
    current = request("GET", "/data/api/v1/datasets/zimmet_markalar", access)
    schema = current[0] if isinstance(current, list) else current
    if not isinstance(schema, dict):
        raise RuntimeError("Marka semasi okunamadi")
    fields = list(schema.get("fields") or [])
    if any(field.get("name") == "urunTuruIds" for field in fields):
        print("alan var: urunTuruIds")
    else:
        aktif = next((index for index, field in enumerate(fields) if field.get("name") == "aktif"), len(fields))
        fields.insert(aktif, new_field)
        request(
            "PUT",
            "/data/api/v1/datasets/zimmet_markalar",
            access,
            {
                "description": schema.get("description"),
                "forceSchema": schema.get("forceSchema", True),
                "logging": schema.get("logging") or "self",
                "publishMode": schema.get("publishMode") or schema.get("publish_mode") or "none",
                "fields": fields,
                "validations": schema.get("validations") or [],
                "queries": schema.get("queries") or [],
                "queryActions": schema.get("queryActions") or [],
                "indexList": schema.get("indexList") or [],
                **({"category": schema.get("category")} if schema.get("category") else {}),
            },
        )
        print("alan eklendi: urunTuruIds")

    form = json.loads(FORM_PATH.read_text(encoding="utf-8"))
    filt = urllib.parse.quote("formCode:eq:zimmet-markalar-form")
    rows = items(request("GET", f"/data/api/v1/data/@automated_forms?limit=5&filter={filt}", access))
    row_id = data_id(rows[0]) if rows else None
    if not row_id:
        raise RuntimeError("Marka formu yok")
    request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
    print("form guncellendi: markalar")


if __name__ == "__main__":
    main()
