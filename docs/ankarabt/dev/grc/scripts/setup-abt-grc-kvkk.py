"""Install GRC-4 KVKK inventory on the abt domain.

Requires GRC-0. Writes datasets, forms, menu, DI folder, and demo seed.
Re-running updates schemas and skips existing seed rows.
Default target is the local Docker Desktop gateway.
"""

from __future__ import annotations

import importlib.util
import json
import os
import sys
import urllib.parse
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
    "GRC KVKK": {"view": True, "create": True, "update": True, "delete": False, "export": True},
    "GRC Uyum": {"view": True, "create": False, "update": True, "delete": False, "export": True},
}
MINE = dict(SEE)
MINE["Abt Calisan"] = {"view": True, "create": True, "update": True, "delete": False, "export": False}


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


def expand_core_read(access: str) -> None:
    extra = ["GRC KVKK", "Abt Calisan"]
    for name in ("grc_surecler",):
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
    for dataset in (
        "grc_kvkk_kisi_gruplari",
        "grc_kvkk_veri_kategorileri",
        "grc_kvkk_isleme_amaclari",
        "grc_kvkk_hukuki_sebepler",
        "grc_kvkk_alici_gruplari",
        "grc_kvkk_tedbirler",
        "grc_kvkk_aktarim_dayanaklari",
    ):
        ids[dataset] = {}
        for row in seed[dataset]:
            existing = core.find_by(access, dataset, "kod", row["kod"])
            if existing:
                found = core.data_id(existing)
                print(f"tohum duruyor: {dataset}.{row['kod']}")
            else:
                _, created = core.request("POST", f"/data/api/v1/data/{dataset}", access, row)
                found = core.data_id(created if isinstance(created, dict) else {}) or core.data_id(core.find_by(access, dataset, "kod", row["kod"]))
                print(f"tohum yazildi: {dataset}.{row['kod']}")
            if not found:
                raise RuntimeError(f"kimlik yok: {dataset}.{row['kod']}")
            ids[dataset][row["kod"]] = found
    return ids


def seed_parties(access: str, seed: dict) -> dict[str, str]:
    ids: dict[str, str] = {}
    for row in seed["taraflar"]:
        existing = core.find_by(access, "grc_kvkk_taraflar", "ad", row["ad"])
        if existing:
            found = core.data_id(existing)
            print(f"tohum duruyor: grc_kvkk_taraflar.{row['ad']}")
        else:
            _, created = core.request("POST", "/data/api/v1/data/grc_kvkk_taraflar", access, row)
            found = core.data_id(created if isinstance(created, dict) else {}) or core.data_id(core.find_by(access, "grc_kvkk_taraflar", "ad", row["ad"]))
            print(f"tohum yazildi: grc_kvkk_taraflar.{row['ad']}")
        if not found:
            raise RuntimeError(f"taraf yok: {row['ad']}")
        ids[row["ad"]] = found
    return ids


def seed_activities(access: str, seed: dict, owner: str, dict_ids: dict[str, dict[str, str]], party_ids: dict[str, str]) -> None:
    for row in seed["faaliyetler"]:
        existing = core.find_by(access, "grc_kvkk_faaliyetler", "ad", row["ad"])
        process = core.find_by(access, "grc_surecler", "ad", row["surecAd"])
        taraf_ids = [party_ids[name] for name in row.get("tarafAdlar") or [] if name in party_ids]
        if existing:
            faaliyet_id = core.data_id(existing)
            print(f"tohum duruyor: grc_kvkk_faaliyetler.{row['ad']}")
        else:
            _, created = core.request(
                "POST",
                "/data/api/v1/data/grc_kvkk_faaliyetler",
                access,
                {
                    "ad": row["ad"],
                    "birim": row.get("birim"),
                    "surecId": core.data_id(process),
                    "sahipId": owner,
                    "urunHizmet": row.get("urunHizmet"),
                    "sistemOrtam": row.get("sistemOrtam"),
                    "tarafIds": taraf_ids,
                    "dokumanIds": [],
                    "durum": row.get("durum") or "taslak",
                },
            )
            faaliyet_id = core.data_id(created if isinstance(created, dict) else {}) or core.data_id(core.find_by(access, "grc_kvkk_faaliyetler", "ad", row["ad"]))
            print(f"tohum yazildi: grc_kvkk_faaliyetler.{row['ad']}")
        if not faaliyet_id:
            raise RuntimeError(f"faaliyet yok: {row['ad']}")
        env = row.get("envanter") or {}
        existing_env = None
        _, payload = core.request(
            "GET",
            f"/data/api/v1/data/grc_kvkk_envanter?limit=20&filter={urllib.parse.quote(f'faaliyetId:eq:{faaliyet_id}')}",
            access,
        )
        rows = core.items(payload)
        existing_env = rows[0] if rows else None
        if existing_env:
            env_id = core.data_id(existing_env)
            print(f"tohum duruyor: grc_kvkk_envanter.{row['ad']}")
        else:
            _, created = core.request(
                "POST",
                "/data/api/v1/data/grc_kvkk_envanter",
                access,
                {
                    "faaliyetId": faaliyet_id,
                    "kisiGrubuIds": [dict_ids["grc_kvkk_kisi_gruplari"][kod] for kod in env.get("kisiKodlar") or []],
                    "veriKategoriIds": [dict_ids["grc_kvkk_veri_kategorileri"][kod] for kod in env.get("kategoriKodlar") or []],
                    "amacIds": [dict_ids["grc_kvkk_isleme_amaclari"][kod] for kod in env.get("amacKodlar") or []],
                    "hukukiSebepIds": [dict_ids["grc_kvkk_hukuki_sebepler"][kod] for kod in env.get("sebepKodlar") or []],
                    "aliciGrubuIds": [dict_ids["grc_kvkk_alici_gruplari"][kod] for kod in env.get("aliciKodlar") or []],
                    "tedbirIds": [dict_ids["grc_kvkk_tedbirler"][kod] for kod in env.get("tedbirKodlar") or []],
                    "saklamaSuresi": env.get("saklamaSuresi"),
                    "yurtDisiAktarim": bool(env.get("yurtDisiAktarim")),
                    "durum": env.get("durum") or "taslak",
                },
            )
            env_id = core.data_id(created if isinstance(created, dict) else {})
            if not env_id:
                _, payload = core.request(
                    "GET",
                    f"/data/api/v1/data/grc_kvkk_envanter?limit=5&filter={urllib.parse.quote(f'faaliyetId:eq:{faaliyet_id}')}",
                    access,
                )
                found_rows = core.items(payload)
                env_id = core.data_id(found_rows[0]) if found_rows else None
            print(f"tohum yazildi: grc_kvkk_envanter.{row['ad']}")
        if not env_id:
            raise RuntimeError(f"envanter yok: {row['ad']}")
        for transfer in env.get("aktarimlar") or []:
            current = core.find_by(access, "grc_kvkk_aktarimlar", "aciklama", transfer["aciklama"])
            if current:
                print(f"tohum duruyor: grc_kvkk_aktarimlar.{transfer['aciklama']}")
                continue
            core.request(
                "POST",
                "/data/api/v1/data/grc_kvkk_aktarimlar",
                access,
                {
                    "envanterId": env_id,
                    "yon": transfer.get("yon") or "yurtIci",
                    "tarafId": party_ids.get(transfer.get("tarafAd") or ""),
                    "dayanakId": dict_ids["grc_kvkk_aktarim_dayanaklari"].get(transfer.get("dayanakKod") or ""),
                    "aciklama": transfer.get("aciklama"),
                    "durum": transfer.get("durum") or "taslak",
                },
            )
            print(f"tohum yazildi: grc_kvkk_aktarimlar.{transfer['aciklama']}")


def main() -> int:
    print(f"hedef: {BASE_URL}")
    access = core.token()
    owner = core.owner_id(access)
    category_id = core.ensure_category(access)
    folders = core.ensure_library(access)
    core.ensure_folder(access, folders["grc"], "Aydınlatma", "KVKK aydinlatma belgeleri")
    schemas = json.loads((ROOT / "grc_kvkk_datasets.json").read_text(encoding="utf-8"))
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
    forms = json.loads((ROOT / "grc_kvkk_automated_forms.json").read_text(encoding="utf-8"))
    for form in forms:
        existing = core.find_by(access, "@automated_forms", "formCode", form["formCode"])
        row_id = core.data_id(existing)
        if row_id:
            core.request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
            print(f"form guncellendi: {form['formCode']}")
        else:
            core.request("POST", "/data/api/v1/data/@automated_forms", access, form)
            print(f"form olustu: {form['formCode']}")
    seed = json.loads((ROOT / "grc_kvkk_seed.json").read_text(encoding="utf-8"))
    dict_ids = seed_dicts(access, seed)
    party_ids = seed_parties(access, seed)
    seed_activities(access, seed, owner, dict_ids, party_ids)
    install_menu(access)
    print("GRC-4 kurulumu bitti.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:  # noqa: BLE001
        print(ex, file=sys.stderr)
        raise SystemExit(1)
