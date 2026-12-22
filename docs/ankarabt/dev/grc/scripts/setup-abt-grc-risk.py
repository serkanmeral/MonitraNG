"""Install GRC-3 risk register on the abt domain.

Requires GRC-0. Writes datasets, forms, menu, seed risks, reminder job.
Adds riskIds to grc_kontroller. Re-running updates schemas and skips existing seed rows.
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
    "GRC Risk": {"view": True, "create": True, "update": True, "delete": False, "export": True},
}
MINE = dict(SEE)
MINE["Abt Calisan"] = {"view": True, "create": False, "update": True, "delete": False, "export": False}
APPROVE = dict(SEE)
APPROVE["Abt Calisan"] = {"view": True, "create": False, "update": True, "delete": False, "export": False}
JOB_REMINDER = "grc-risk-hatirlatma"
REMINDER_URL = os.environ.get("GRC_RISK_REMINDER_URL", "http://mnggateway:5000/operations/api/v1/grc/risk-reminders/scan")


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


def expand_grc_menu(access: str) -> str:
    existing = core.find_by(access, "@side_menu", "pageCode", "grc")
    row_id = core.data_id(existing)
    if not row_id:
        raise RuntimeError("GRC menu basligi yok; once GRC-1 kurun")
    permissions = dict((existing.get("permissions") or {}).get("groups") or {})
    permissions.update(SEE)
    permissions["Abt Calisan"] = {"view": True, "create": False, "update": False, "delete": False, "export": False}
    body = {
        "order": existing.get("order") or 320,
        "itemType": existing.get("itemType") or "item",
        "level": existing.get("level") or 1,
        "parentId": core.data_id(existing.get("parentId")) if isinstance(existing.get("parentId"), dict) else existing.get("parentId"),
        "pageType": existing.get("pageType") or "user",
        "pageCode": "grc",
        "title": existing.get("title") or "GRC",
        "icon": existing.get("icon") or "ShieldCheckIcon",
        "iconType": existing.get("iconType") or "tabler",
        "to": existing.get("to") or "",
        "type": existing.get("type") or "internal",
        "disabled": False,
        "permissions": {"groups": permissions},
    }
    core.request("PUT", f"/data/api/v1/data/@side_menu/{row_id}", access, body)
    print("menu guncellendi: GRC")
    return row_id


def install_menu(access: str) -> None:
    menu_path = HERE / "grc_menu.py"
    menu_spec = importlib.util.spec_from_file_location("grc_menu", menu_path)
    if menu_spec is None or menu_spec.loader is None:
        raise RuntimeError("GRC menu betigi yok")
    menu = importlib.util.module_from_spec(menu_spec)
    menu_spec.loader.exec_module(menu)
    menu.install_grc_menu(core, access)


def dataset_put_body(schema: dict) -> dict:
    return {
        "description": schema.get("description"),
        "forceSchema": schema.get("forceSchema", True),
        "logging": schema.get("logging") or "self",
        "publishMode": schema.get("publishMode") or schema.get("publish_mode") or "none",
        "fields": schema.get("fields") or [],
        "validations": schema.get("validations") or [],
        "queries": schema.get("queries") or [],
        "queryActions": schema.get("queryActions") or [],
        "indexList": schema.get("indexList") or [],
        "permissions": schema.get("permissions"),
        "category": schema.get("category"),
    }


def expand_core_read(access: str) -> None:
    extra = ["GRC Risk"]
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
        if name == "grc_kontroller":
            update = dict(permissions.get("update") or {})
            update_groups = list(update.get("groups") or [])
            if "GRC Risk" not in update_groups:
                update_groups.append("GRC Risk")
                update["groups"] = update_groups
                permissions["update"] = update
                changed = True
            fields = list(schema.get("fields") or [])
            if not any(isinstance(field, dict) and field.get("name") == "riskIds" for field in fields):
                fields.append({
                    "fieldType": "relation",
                    "name": "riskIds",
                    "title": "Riskler",
                    "mandatory": False,
                    "unique": False,
                    "isArray": True,
                    "relationDataset": "grc_riskler",
                })
                schema["fields"] = fields
                changed = True
        if not changed:
            print(f"cekirdek duruyor: {name}")
            continue
        read["groups"] = groups
        permissions["read"] = read
        schema["permissions"] = permissions
        core.request("PUT", f"/data/api/v1/datasets/{name}", access, dataset_put_body(schema))
        print(f"cekirdek guncellendi: {name}")


def seed_dicts(access: str, seed: dict) -> dict[str, dict[str, str]]:
    ids: dict[str, dict[str, str]] = {}
    for dataset, key in (
        ("grc_risk_tipleri", "kod"),
        ("grc_risk_faaliyetleri", "kod"),
        ("grc_risk_etki_siniflari", "kod"),
        ("grc_risk_olasiliklar", "kod"),
        ("grc_risk_cevaplar", "kod"),
        ("grc_risk_kabul_seviyeleri", "kod"),
        ("grc_risk_matris", "kod"),
        ("grc_risk_aksiyon_durumlari", "kod"),
        ("grc_risk_bildirim_ayarlari", "tekil"),
    ):
        ids[dataset] = {}
        for row in seed[dataset]:
            existing = core.find_by(access, dataset, key, str(row[key]))
            if not existing and key == "kod":
                existing = core.find_by(access, dataset, "ad", str(row.get("ad") or ""))
            if existing:
                found = core.data_id(existing)
                if found and key == "kod" and str(existing.get("kod") or "") != str(row[key]):
                    core.request("PUT", f"/data/api/v1/data/{dataset}/{found}", access, {"kod": row[key]})
                print(f"tohum duruyor: {dataset}.{row[key]}")
            else:
                _, created = core.request("POST", f"/data/api/v1/data/{dataset}", access, row)
                found = (
                    core.data_id(created if isinstance(created, dict) else {})
                    or core.data_id(core.find_by(access, dataset, key, str(row[key])))
                    or core.data_id(core.find_by(access, dataset, "ad", str(row.get("ad") or "")))
                )
                print(f"tohum yazildi: {dataset}.{row[key]}")
            if not found:
                raise RuntimeError(f"kimlik yok: {dataset}.{row[key]}")
            ids[dataset][row[key]] = found
    return ids


def iso_day(offset: int) -> str:
    day = datetime.now(timezone.utc).date() + timedelta(days=offset)
    return day.isoformat()


def number_of(row: dict | None, field: str, fallback: float = 0) -> float:
    if not row:
        return fallback
    try:
        return float(row.get(field) or fallback)
    except (TypeError, ValueError):
        return fallback


def matrix_level(access: str, score: float) -> tuple[str, int]:
    _, payload = core.request("GET", "/data/api/v1/data/grc_risk_matris?limit=20&expand=false", access)
    for row in core.items(payload):
        low = number_of(row, "minPuan")
        high = number_of(row, "maxPuan")
        if low <= score <= high:
            return str(row.get("ad") or ""), int(number_of(row, "sira"))
    return "", 0


def likelihood(access: str, row_id: str) -> float:
    if not row_id:
        return 0
    _, payload = core.request("GET", f"/data/api/v1/data/grc_risk_olasiliklar/{row_id}?expand=false", access)
    rows = core.items(payload)
    row = rows[0] if rows else (payload if isinstance(payload, dict) else {})
    return number_of(row if isinstance(row, dict) else {}, "deger")


def seed_risks(access: str, seed: dict, owner: str, dict_ids: dict[str, dict[str, str]]) -> None:
    kabul_rows = {row["kod"]: row for row in seed["grc_risk_kabul_seviyeleri"]}
    cevap_rows = {row["kod"]: row for row in seed["grc_risk_cevaplar"]}
    for row in seed["riskler"]:
        existing = core.find_by(access, "grc_riskler", "tanim", row["tanim"])
        process = core.find_by(access, "grc_surecler", "ad", row["surecAd"])
        control_ids = []
        for name in row.get("kontrolAdlar") or []:
            control = core.find_by(access, "grc_kontroller", "ad", name)
            control_id = core.data_id(control)
            if control_id:
                control_ids.append(control_id)
        if existing:
            print(f"tohum duruyor: grc_riskler.{row['tanim']}")
            risk_id = core.data_id(existing)
        else:
            body = {
                "tanim": row["tanim"],
                "kokNeden": row.get("kokNeden"),
                "sorumluId": owner,
                "birim": row.get("birim"),
                "surecId": core.data_id(process),
                "tipId": dict_ids["grc_risk_tipleri"][row["tipKod"]],
                "faaliyetId": dict_ids["grc_risk_faaliyetleri"][row["faaliyetKod"]],
                "kontrolIds": control_ids,
                "olasilikId": dict_ids["grc_risk_olasiliklar"][row["olasilikKod"]],
                "kalanOlasilikId": dict_ids["grc_risk_olasiliklar"][row["kalanOlasilikKod"]],
                "cevapId": dict_ids["grc_risk_cevaplar"][row["cevapKod"]],
                "kabulSeviyeId": dict_ids["grc_risk_kabul_seviyeleri"][row["kabulKod"]],
                "kabulDurum": "yok",
                "durum": row.get("durum") or "yayinda",
                "dogalSkor": 0,
                "kalanSkor": 0,
            }
            _, created = core.request("POST", "/data/api/v1/data/grc_riskler", access, body)
            risk_id = core.data_id(created if isinstance(created, dict) else {}) or core.data_id(core.find_by(access, "grc_riskler", "tanim", row["tanim"]))
            print(f"tohum yazildi: grc_riskler.{row['tanim']}")
        if not risk_id:
            raise RuntimeError(f"risk yazilamadi: {row['tanim']}")

        _, puan_payload = core.request(
            "GET",
            f"/data/api/v1/data/grc_risk_puanlar?limit=50&filter={urllib.parse.quote(f'riskId:eq:{risk_id}')}",
            access,
        )
        existing_puan = core.items(puan_payload)
        if not existing_puan:
            for puan in row.get("puanlar") or []:
                core.request(
                    "POST",
                    "/data/api/v1/data/grc_risk_puanlar",
                    access,
                    {
                        "riskId": risk_id,
                        "sinifId": dict_ids["grc_risk_etki_siniflari"][puan["sinifKod"]],
                        "asama": puan["asama"],
                        "puan": puan["puan"],
                        "ekDegerlendirme": bool(puan.get("ekDegerlendirme")),
                    },
                )
            print(f"tohum yazildi: grc_risk_puanlar.{row['tanim']}")
        else:
            print(f"tohum duruyor: grc_risk_puanlar.{row['tanim']}")

        dogal_max = max((float(p["puan"]) for p in row.get("puanlar") or [] if p["asama"] == "dogal" and not p.get("ekDegerlendirme")), default=0)
        kalan_max = max((float(p["puan"]) for p in row.get("puanlar") or [] if p["asama"] == "kalan" and not p.get("ekDegerlendirme")), default=0)
        dogal_score = dogal_max * likelihood(access, dict_ids["grc_risk_olasiliklar"][row["olasilikKod"]])
        kalan_score = kalan_max * likelihood(access, dict_ids["grc_risk_olasiliklar"][row["kalanOlasilikKod"]])
        dogal_level, _ = matrix_level(access, dogal_score)
        kalan_level, kalan_sira = matrix_level(access, kalan_score)
        esik = int(kabul_rows[row["kabulKod"]].get("esikSira") or 0)
        cevap_kabul = cevap_rows[row["cevapKod"]].get("kod") == "kabul"
        kabul_durum = "talep" if cevap_kabul and kalan_sira > esik else "yok"
        core.request(
            "PUT",
            f"/data/api/v1/data/grc_riskler/{risk_id}",
            access,
            {
                "kontrolIds": control_ids,
                "dogalSkor": dogal_score,
                "dogalSeviye": dogal_level,
                "kalanSkor": kalan_score,
                "kalanSeviye": kalan_level,
                "kabulDurum": kabul_durum,
            },
        )
        for control_id in control_ids:
            _, current = core.request("GET", f"/data/api/v1/data/grc_kontroller/{control_id}?expand=false", access)
            current_rows = core.items(current)
            current_row = current_rows[0] if current_rows else (current if isinstance(current, dict) else {})
            linked = current_row.get("riskIds") if isinstance(current_row, dict) else []
            ids = []
            if isinstance(linked, list):
                ids = [core.data_id(item) if isinstance(item, dict) else str(item) for item in linked]
            elif linked:
                ids = [str(linked)]
            ids = [item for item in ids if item]
            if risk_id not in ids:
                ids.append(risk_id)
                core.request("PUT", f"/data/api/v1/data/grc_kontroller/{control_id}", access, {"riskIds": ids})

        for action in row.get("aksiyonlar") or []:
            current = core.find_by(access, "grc_risk_aksiyonlar", "aciklama", action["aciklama"])
            due = iso_day(int(action.get("hedefGun") or 0))
            status = action.get("durumKod") or "acik"
            late = status != "kapali" and due < iso_day(0)
            if current:
                print(f"tohum duruyor: grc_risk_aksiyonlar.{action['aciklama']}")
                continue
            core.request(
                "POST",
                "/data/api/v1/data/grc_risk_aksiyonlar",
                access,
                {
                    "riskId": risk_id,
                    "aciklama": action["aciklama"],
                    "sorumluId": owner,
                    "birim": action.get("birim"),
                    "hedefTarih": due,
                    "durumId": dict_ids["grc_risk_aksiyon_durumlari"][status],
                    "gecikmeli": late,
                    "kanitIds": [],
                },
            )
            print(f"tohum yazildi: grc_risk_aksiyonlar.{action['aciklama']}")


def upsert_job(access: str, job_id: str, name: str, description: str, cron: str, url: str) -> None:
    body = {
        "jobId": job_id,
        "name": name,
        "description": description,
        "cronExpression": cron,
        "endpointUrl": url,
        "httpMethod": "POST",
        "headers": {"Authorization": "Bearer {{serviceToken}}"},
        "payload": "{}",
        "isActive": True,
        "timeoutSeconds": 180,
    }
    existing = core.find_by(access, "@scheduled_jobs", "jobId", job_id)
    row_id = core.data_id(existing)
    if row_id:
        core.request("PUT", f"/data/api/v1/data/@scheduled_jobs/{row_id}", access, body)
        print(f"is guncellendi: {job_id}")
        return
    core.request("POST", "/data/api/v1/data/@scheduled_jobs", access, body)
    print(f"is olustu: {job_id}")


def main() -> int:
    print(f"hedef: {BASE_URL}")
    access = core.token()
    owner = core.owner_id(access)
    category_id = core.ensure_category(access)
    schemas = json.loads((ROOT / "grc_risk_datasets.json").read_text(encoding="utf-8"))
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
    forms = json.loads((ROOT / "grc_risk_automated_forms.json").read_text(encoding="utf-8"))
    for form in forms:
        existing = core.find_by(access, "@automated_forms", "formCode", form["formCode"])
        row_id = core.data_id(existing)
        if row_id:
            core.request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
            print(f"form guncellendi: {form['formCode']}")
        else:
            core.request("POST", "/data/api/v1/data/@automated_forms", access, form)
            print(f"form olustu: {form['formCode']}")
    seed = json.loads((ROOT / "grc_risk_seed.json").read_text(encoding="utf-8"))
    dict_ids = seed_dicts(access, seed)
    seed_risks(access, seed, owner, dict_ids)
    install_menu(access)
    upsert_job(access, JOB_REMINDER, "GRC risk hatirlatmasi", "Yaklasan ve geciken risk aksiyonlarini tarar.", "0 0 5 * * ?", REMINDER_URL)
    print("GRC-3 kurulumu bitti.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:  # noqa: BLE001
        print(ex, file=sys.stderr)
        raise SystemExit(1)
