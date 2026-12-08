"""Create the intake slip datasets and form, and publish the catalog brand filter.

The password is read from the izin setup script and is not printed.
"""

from __future__ import annotations

import importlib.util
import json
import urllib.parse
from pathlib import Path

HELPER = Path(__file__).resolve().parent / "setup-abt-markalar.py"
ROOT = Path(__file__).resolve().parents[4]
DATASETS = ROOT / "odak" / "zimmet" / "datasets"
FORMS = ROOT / "odak" / "zimmet" / "automated-forms"

spec = importlib.util.spec_from_file_location("abt_markalar", HELPER)
if spec is None or spec.loader is None:
    raise RuntimeError("Marka kurulum yardimcisi yuklenemedi")
markalar = importlib.util.module_from_spec(spec)
spec.loader.exec_module(markalar)


def dataset_exists(access: str, name: str) -> bool:
    try:
        markalar.request("GET", f"/data/api/v1/datasets/{name}", access)
        return True
    except RuntimeError as error:
        if "404" in str(error):
            return False
        raise


def ensure_dataset(access: str, file_name: str) -> None:
    schema = json.loads((DATASETS / file_name).read_text(encoding="utf-8"))
    name = schema["name"]
    if dataset_exists(access, name):
        print(f"sema var: {name}")
        return
    markalar.request(
        "POST",
        "/data/api/v1/datasets",
        access,
        {
            "name": name,
            "description": schema.get("description"),
            "forceSchema": schema.get("forceSchema", True),
            "logging": schema.get("logging") or "self",
            "publishMode": schema.get("publishMode") or schema.get("publish_mode") or "none",
            "fields": schema.get("fields") or [],
            "validations": schema.get("validations") or [],
            "queries": schema.get("queries") or [],
            "queryActions": schema.get("queryActions") or [],
            "indexList": schema.get("indexList") or [],
        },
    )
    print(f"sema olusturuldu: {name}")


def upsert_form(access: str, file_name: str) -> None:
    form = json.loads((FORMS / file_name).read_text(encoding="utf-8"))
    code = form["formCode"]
    filt = urllib.parse.quote(f"formCode:eq:{code}")
    rows = markalar.items(
        markalar.request("GET", f"/data/api/v1/data/@automated_forms?limit=5&filter={filt}", access)
    )
    row_id = markalar.data_id(rows[0]) if rows else None
    body = {
        "formName": form["formName"],
        "formCode": code,
        "description": form.get("description"),
        "datasetName": form["datasetName"],
        "isActive": form.get("isActive", True),
        "sideMenuConfig": form.get("sideMenuConfig") or {"enabled": False},
        "listConfig": form["listConfig"],
        "formConfig": form["formConfig"],
    }
    if row_id:
        markalar.request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, body)
        print(f"form guncellendi: {code}")
    else:
        markalar.request("POST", "/data/api/v1/data/@automated_forms", access, body)
        print(f"form olusturuldu: {code}")


def main() -> None:
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    ensure_dataset(access, "zimmet_giris_fisleri_dataset.json")
    ensure_dataset(access, "zimmet_giris_satirlari_dataset.json")
    upsert_form(access, "zimmet_giris_fisleri_automated_form.json")
    upsert_form(access, "zimmet_urunler_automated_form.json")


if __name__ == "__main__":
    main()
