"""Create the suppliers form used by the Envanter definitions tab.

The dataset already exists. The password is read from the izin setup script
and is not printed.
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
FORM_PATH = (
    Path(__file__).resolve().parents[4]
    / "odak"
    / "dynamicforms"
    / "datasets"
    / "tedarikciler_automated_form.json"
)

ACTIVE_ICON = {
    "type": "boolIcon",
    "trueIcon": "mdi-check-circle",
    "falseIcon": "mdi-close-circle-outline",
    "trueColor": "success",
    "falseColor": "error",
    "trueLabel": "Aktif",
    "falseLabel": "Kapalı",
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


def form_body() -> dict:
    form = json.loads(FORM_PATH.read_text(encoding="utf-8"))
    form["formName"] = "Tedarikçiler"
    form["description"] = "Tedarikçi kayıtları."
    form["sideMenuConfig"] = {"enabled": False}
    for column in (form.get("listConfig") or {}).get("columns") or []:
        if column.get("fieldName") == "isActive":
            column["format"] = ACTIVE_ICON
    return {
        "formName": form["formName"],
        "formCode": form["formCode"],
        "description": form["description"],
        "datasetName": form["datasetName"],
        "isActive": form.get("isActive", True),
        "sideMenuConfig": form["sideMenuConfig"],
        "listConfig": form["listConfig"],
        "formConfig": form["formConfig"],
    }


def main() -> None:
    token_payload = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    body = form_body()
    filt = urllib.parse.quote("formCode:eq:tedarikciler-form")
    rows = items(request("GET", f"/data/api/v1/data/@automated_forms?limit=5&filter={filt}", access))
    row_id = data_id(rows[0]) if rows else None
    if row_id:
        request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, body)
        print("form guncellendi: tedarikciler-form")
    else:
        request("POST", "/data/api/v1/data/@automated_forms", access, body)
        print("form olusturuldu: tedarikciler-form")


if __name__ == "__main__":
    main()
