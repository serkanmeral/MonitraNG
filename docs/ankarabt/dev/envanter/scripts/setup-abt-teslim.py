"""Create the delivery slip and the waiting-for-acceptance asset state.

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


def sync_dataset(access: str, file_name: str) -> None:
    schema = json.loads((DATASETS / file_name).read_text(encoding="utf-8"))
    name = schema["name"]
    if not dataset_exists(access, name):
        ensure_dataset(access, file_name)
        return
    current = markalar.request("GET", f"/data/api/v1/datasets/{name}", access)
    live = current[0] if isinstance(current, list) else current
    if not isinstance(live, dict):
        raise RuntimeError(f"Sema okunamadi: {name}")
    fields = list(live.get("fields") or [])
    by_name = {field.get("name"): field for field in fields if isinstance(field, dict)}
    changed = False
    for field in schema.get("fields") or []:
        existing = by_name.get(field.get("name"))
        if existing is None:
            fields.append(field)
            changed = True
            print(f"alan eklendi: {name}.{field.get('name')}")
            continue
        if existing.get("title") != field.get("title") or existing.get("validation") != field.get("validation"):
            existing["title"] = field.get("title")
            if field.get("validation") is not None:
                existing["validation"] = field.get("validation")
            changed = True
            print(f"alan guncellendi: {name}.{field.get('name')}")
    if not changed:
        print(f"sema var: {name}")
        return
    live["fields"] = fields
    put_schema(access, name, live)
    print(f"sema guncellendi: {name}")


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


def put_schema(access: str, name: str, schema: dict) -> None:
    body = {
        "description": schema.get("description"),
        "forceSchema": schema.get("forceSchema", True),
        "logging": schema.get("logging") or schema.get("Logging") or "self",
        "publishMode": schema.get("publishMode") or schema.get("publish_mode") or "none",
        "fields": schema.get("fields") or [],
        "validations": schema.get("validations") or [],
        "queries": schema.get("queries") or [],
        "queryActions": schema.get("queryActions") or [],
        "indexList": schema.get("indexList") or [],
    }
    if schema.get("category"):
        body["category"] = schema.get("category")
    markalar.request("PUT", f"/data/api/v1/datasets/{name}", access, body)


def ensure_option(access: str, dataset: str, field_name: str, value: str, label: str) -> None:
    current = markalar.request("GET", f"/data/api/v1/datasets/{dataset}", access)
    schema = current[0] if isinstance(current, list) else current
    if not isinstance(schema, dict):
        raise RuntimeError(f"Sema okunamadi: {dataset}")
    fields = list(schema.get("fields") or [])
    field = next((item for item in fields if item.get("name") == field_name), None)
    if not isinstance(field, dict):
        raise RuntimeError(f"Alan yok: {dataset}.{field_name}")
    options = field.setdefault("options", {})
    lookup = options.setdefault("lookup", {})
    items = lookup.setdefault("staticItems", lookup.get("StaticItems") or [])
    lookup["staticItems"] = items
    if any(str(item.get("value") or item.get("Value")) == value for item in items):
        print(f"secenek var: {dataset}.{value}")
        return
    items.append({"value": value, "label": label})
    put_schema(access, dataset, schema)
    print(f"secenek eklendi: {dataset}.{value}")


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


def fill_condition(access: str) -> None:
    rows = markalar.items(
        markalar.request("GET", "/data/api/v1/data/zimmet_teslim_satirlari?limit=200&expand=false", access)
    )
    for row in rows:
        if not isinstance(row, dict) or row.get("fizikiDurum"):
            continue
        row_id = markalar.data_id(row)
        if not row_id:
            continue
        markalar.request(
            "PUT",
            f"/data/api/v1/data/zimmet_teslim_satirlari/{row_id}",
            access,
            {"fizikiDurum": "saglam"},
        )
        print(f"fiziki durum: {row_id}")


def main() -> None:
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    ensure_option(access, "zimmet_demirbaslar", "durum", "kabul_bekliyor", "Kabul bekliyor")
    ensure_option(access, "zimmet_demirbas_hareketleri", "olay", "teslim_edildi", "Teslim edildi")
    sync_dataset(access, "zimmet_teslim_fisleri_dataset.json")
    sync_dataset(access, "zimmet_teslim_satirlari_dataset.json")
    fill_condition(access)
    upsert_form(access, "zimmet_teslim_fisleri_automated_form.json")


if __name__ == "__main__":
    main()
