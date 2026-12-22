"""Install GRC-1 internal control on the abt domain.

Requires GRC-0. Writes datasets, forms, menu, seed findings, and the reminder job.
Re-running updates schemas and skips existing seed rows.
Default target is the local Docker Desktop gateway.
"""

from __future__ import annotations

import importlib.util
import json
import os
import sys
import urllib.parse
from datetime import datetime, timedelta, timezone
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent / "datasets"
CORE = HERE / "setup-abt-grc.py"

spec = importlib.util.spec_from_file_location("grc_core", CORE)
if spec is None or spec.loader is None:
    raise RuntimeError("GRC-0 kurulum betigi yok")
core = importlib.util.module_from_spec(spec)
spec.loader.exec_module(core)

BASE_URL = os.environ.get("GRC_BASE_URL", core.BASE_URL).rstrip("/")
core.BASE_URL = BASE_URL

SEE = {
    "admins": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "Yonetim": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "GRC İç Kontrol": {"view": True, "create": True, "update": True, "delete": False, "export": True},
}
MINE = dict(SEE)
MINE["Abt Calisan"] = {"view": True, "create": False, "update": True, "delete": False, "export": False}
APPROVE = {
    "admins": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "Yonetim": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "GRC İç Kontrol": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "Abt Calisan": {"view": True, "create": False, "update": True, "delete": False, "export": False},
}
JOB_ID = "grc-ic-hatirlatma"
GATEWAY = os.environ.get("GRC_REMINDER_URL", "http://mnggateway:5000/operations/api/v1/grc/ic-reminders/scan")


def upsert_menu(access: str, body: dict) -> str:
    existing = core.find_by(access, "@side_menu", "pageCode", body["pageCode"])
    row_id = core.data_id(existing)
    if row_id:
        core.request("PUT", f"/data/api/v1/data/@side_menu/{row_id}", access, body)
        print(f"menu guncellendi: {body.get('title') or body.get('header')}")
        return row_id
    _, created = core.request("POST", "/data/api/v1/data/@side_menu", access, body)
    row_id = core.data_id(created if isinstance(created, dict) else {})
    if not row_id:
        row_id = core.data_id(core.find_by(access, "@side_menu", "pageCode", body["pageCode"]))
    if not row_id:
        raise RuntimeError(f"menu olusmadi: {body['pageCode']}")
    print(f"menu olustu: {body.get('title') or body.get('header')}")
    return row_id


def menu_group(page_code: str, title: str, icon: str, order: int, parent_id: str, level: int, permissions: dict) -> dict:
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


def menu_leaf(page_code: str, title: str, to: str, icon: str, order: int, parent_id: str, level: int, permissions: dict) -> dict:
    body = menu_group(page_code, title, icon, order, parent_id, level, permissions)
    body["to"] = to
    return body


def install_menu(access: str) -> None:
    menu_path = HERE / "grc_menu.py"
    menu_spec = importlib.util.spec_from_file_location("grc_menu", menu_path)
    if menu_spec is None or menu_spec.loader is None:
        raise RuntimeError("GRC menu betigi yok")
    menu = importlib.util.module_from_spec(menu_spec)
    menu_spec.loader.exec_module(menu)
    menu.install_grc_menu(core, access)


def expand_core_read(access: str) -> None:
    extra = ["GRC İç Kontrol"]
    for name in ("grc_kontrol_turleri", "grc_kontrol_sikliklari", "grc_surecler", "grc_kontroller"):
        _, schema = core.request("GET", f"/data/api/v1/datasets/{name}", access)
        if not isinstance(schema, dict):
            raise RuntimeError(f"GRC-0 dataset yok: {name}")
        permissions = dict(schema.get("permissions") or {})
        read = dict(permissions.get("read") or {})
        groups = list(read.get("groups") or [])
        changed = False
        for group in extra:
            if group not in groups:
                groups.append(group)
                changed = True
        if not changed:
            print(f"okuma yetkisi duruyor: {name}")
            continue
        read["groups"] = groups
        permissions["read"] = read
        body = {
            "description": schema.get("description"),
            "forceSchema": schema.get("forceSchema", True),
            "logging": schema.get("logging") or "self",
            "publishMode": schema.get("publishMode") or "none",
            "fields": schema.get("fields") or [],
            "validations": schema.get("validations") or [],
            "queries": schema.get("queries") or [],
            "queryActions": schema.get("queryActions") or [],
            "indexList": schema.get("indexList") or [],
            "permissions": permissions,
            "category": schema.get("category"),
        }
        core.request("PUT", f"/data/api/v1/datasets/{name}", access, body)
        print(f"okuma yetkisi genisledi: {name}")


def seed_dicts(access: str, seed: dict) -> dict[str, dict[str, str]]:
    ids: dict[str, dict[str, str]] = {}
    for dataset, key in (
        ("grc_ic_risk_seviyeleri", "kod"),
        ("grc_ic_konular", "kod"),
        ("grc_ic_bulgu_durumlari", "kod"),
        ("grc_ic_aksiyon_durumlari", "kod"),
        ("grc_ic_bildirim_ayarlari", "tekil"),
    ):
        ids[dataset] = {}
        for row in seed[dataset]:
            existing = core.find_by(access, dataset, key, row[key])
            if existing:
                found = core.data_id(existing)
                print(f"tohum duruyor: {dataset}.{row[key]}")
            else:
                _, created = core.request("POST", f"/data/api/v1/data/{dataset}", access, row)
                found = core.data_id(created if isinstance(created, dict) else {}) or core.data_id(core.find_by(access, dataset, key, row[key]))
                print(f"tohum yazildi: {dataset}.{row[key]}")
            if not found:
                raise RuntimeError(f"kimlik yok: {dataset}.{row[key]}")
            ids[dataset][row[key]] = found
    return ids


def iso_day(offset: int) -> str:
    day = datetime.now(timezone.utc).date() + timedelta(days=offset)
    return day.isoformat()


def seed_findings(access: str, seed: dict, owner: str, dict_ids: dict[str, dict[str, str]]) -> None:
    for row in seed["bulgular"]:
        existing = core.find_by(access, "grc_ic_bulgular", "ozet", row["ozet"])
        if existing:
            print(f"tohum duruyor: grc_ic_bulgular.{row['ozet']}")
            finding_id = core.data_id(existing)
        else:
            process = core.find_by(access, "grc_surecler", "ad", row["surecAd"])
            control = core.find_by(access, "grc_kontroller", "ad", row["kontrolAd"])
            body = {
                "ozet": row["ozet"],
                "aciklama": row.get("aciklama"),
                "sahipId": owner,
                "birim": row.get("birim"),
                "konuId": dict_ids["grc_ic_konular"][row["konuKod"]],
                "riskSeviyeId": dict_ids["grc_ic_risk_seviyeleri"][row["riskKod"]],
                "surecId": core.data_id(process),
                "kontrolId": core.data_id(control),
                "durumId": dict_ids["grc_ic_bulgu_durumlari"]["acik"],
                "gecikmeli": False,
            }
            _, created = core.request("POST", "/data/api/v1/data/grc_ic_bulgular", access, body)
            finding_id = core.data_id(created if isinstance(created, dict) else {}) or core.data_id(core.find_by(access, "grc_ic_bulgular", "ozet", row["ozet"]))
            print(f"tohum yazildi: grc_ic_bulgular.{row['ozet']}")
        if not finding_id:
            raise RuntimeError(f"bulgu yazilamadi: {row['ozet']}")
        open_count = 0
        closed_count = 0
        delayed = False
        for action in row.get("aksiyonlar") or []:
            current = core.find_by(access, "grc_ic_aksiyonlar", "aciklama", action["aciklama"])
            due = iso_day(int(action.get("hedefGun") or 0))
            status = action.get("durumKod") or "acik"
            late = status != "kapali" and due < iso_day(0)
            if current:
                print(f"tohum duruyor: grc_ic_aksiyonlar.{action['aciklama']}")
            else:
                core.request(
                    "POST",
                    "/data/api/v1/data/grc_ic_aksiyonlar",
                    access,
                    {
                        "bulguId": finding_id,
                        "aciklama": action["aciklama"],
                        "sorumluId": owner,
                        "birim": action.get("birim"),
                        "hedefTarih": due,
                        "durumId": dict_ids["grc_ic_aksiyon_durumlari"][status],
                        "gecikmeli": late,
                        "kanitIds": [],
                    },
                )
                print(f"tohum yazildi: grc_ic_aksiyonlar.{action['aciklama']}")
            if status == "kapali":
                closed_count += 1
            else:
                open_count += 1
            delayed = delayed or late
        if closed_count and open_count:
            durum = "kismen"
        elif closed_count and not open_count:
            durum = "kapali"
        else:
            durum = "acik"
        core.request(
            "PUT",
            f"/data/api/v1/data/grc_ic_bulgular/{finding_id}",
            access,
            {"durumId": dict_ids["grc_ic_bulgu_durumlari"][durum], "gecikmeli": delayed},
        )


def install_job(access: str) -> None:
    body = {
        "jobId": JOB_ID,
        "name": "GRC ic kontrol hatirlatmasi",
        "description": "Yaklasan ve geciken ic kontrol aksiyonlarini tarar.",
        "cronExpression": "0 0 5 * * ?",
        "endpointUrl": GATEWAY,
        "httpMethod": "POST",
        "headers": {"Authorization": "Bearer {{serviceToken}}"},
        "payload": "{}",
        "isActive": True,
        "timeoutSeconds": 180,
    }
    existing = core.find_by(access, "@scheduled_jobs", "jobId", JOB_ID)
    row_id = core.data_id(existing)
    if row_id:
        core.request("PUT", f"/data/api/v1/data/@scheduled_jobs/{row_id}", access, body)
        print(f"hatirlatma isi guncellendi: {JOB_ID}")
        return
    core.request("POST", "/data/api/v1/data/@scheduled_jobs", access, body)
    print(f"hatirlatma isi: {JOB_ID}")


def main() -> int:
    print(f"hedef: {BASE_URL}")
    access = core.token()
    owner = core.owner_id(access)
    category_id = core.ensure_category(access)
    schemas = json.loads((ROOT / "grc_ic_datasets.json").read_text(encoding="utf-8"))
    for schema in schemas:
        name = schema["name"]
        body = core.dataset_body(schema, category_id)
        encoded = urllib.parse.quote(name)
        try:
            core.request("GET", f"/data/api/v1/datasets/{encoded}", access)
            exists = True
        except RuntimeError as ex:
            if "-> 404" not in str(ex):
                raise
            exists = False
        if exists:
            core.request("PUT", f"/data/api/v1/datasets/{encoded}", access, body)
            print(f"dataset {name} guncellendi")
        else:
            body["name"] = name
            core.request("POST", "/data/api/v1/datasets", access, body)
            print(f"dataset {name} olustu")
    expand_core_read(access)
    forms = json.loads((ROOT / "grc_ic_automated_forms.json").read_text(encoding="utf-8"))
    for form in forms:
        existing = core.find_by(access, "@automated_forms", "formCode", form["formCode"])
        row_id = core.data_id(existing)
        if row_id:
            core.request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
            print(f"form guncellendi: {form['formCode']}")
        else:
            core.request("POST", "/data/api/v1/data/@automated_forms", access, form)
            print(f"form olustu: {form['formCode']}")
    seed = json.loads((ROOT / "grc_ic_seed.json").read_text(encoding="utf-8"))
    dict_ids = seed_dicts(access, seed)
    seed_findings(access, seed, owner, dict_ids)
    install_menu(access)
    install_job(access)
    print("GRC-1 kurulumu bitti.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:  # noqa: BLE001
        print(ex, file=sys.stderr)
        raise SystemExit(1)
