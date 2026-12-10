"""Publish the single inventory settings row.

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
SCHEMA_PATH = Path(__file__).resolve().parents[4] / "odak" / "zimmet" / "datasets" / "zimmet_ayarlar_dataset.json"
DATASET = "zimmet_ayarlar"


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


def dataset_body(schema: dict) -> dict:
    return {
        "description": schema.get("description"),
        "forceSchema": schema.get("forceSchema", True),
        "logging": schema.get("logging", "none"),
        "publishMode": schema.get("publish_mode", "none"),
        "fields": schema.get("fields") or [],
        "validations": schema.get("validations") or [],
        "queries": schema.get("queries") or [],
        "queryActions": schema.get("queryActions") or [],
        "indexList": schema.get("indexList") or [],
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

    schema = json.loads(SCHEMA_PATH.read_text(encoding="utf-8"))
    body = dataset_body(schema)
    encoded = urllib.parse.quote(DATASET)
    try:
        request("GET", f"/data/api/v1/datasets/{encoded}", access)
        request("PUT", f"/data/api/v1/datasets/{encoded}", access, body)
        print("dataset guncellendi")
    except RuntimeError as ex:
        if "-> 404" not in str(ex):
            raise
        body["name"] = DATASET
        request("POST", "/data/api/v1/datasets", access, body)
        print("dataset olustu")

    filt = urllib.parse.quote("tekil:eq:ayar")
    rows = items(request("GET", f"/data/api/v1/data/{DATASET}?limit=5&filter={filt}", access))
    if rows:
        print("ayar satiri var")
        return
    request("POST", f"/data/api/v1/data/{DATASET}", access, {"tekil": "ayar", "yonetimGruplari": []})
    print("ayar satiri acildi")


if __name__ == "__main__":
    main()
