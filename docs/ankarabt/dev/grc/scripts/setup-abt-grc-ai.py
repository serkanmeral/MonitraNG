"""Install GRC-5 internal-control AI on the abt domain.

Requires GRC-1. Writes the suggestion dataset, AI group, process/control menu,
and expands read rights. Re-running updates schemas.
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

AI_GROUP = "GRC İç Kontrol AI"
SEE = {
    "admins": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "Yonetim": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "GRC İç Kontrol": {"view": True, "create": True, "update": True, "delete": False, "export": True},
}
AI_SEE = {
    "admins": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    "Yonetim": {"view": True, "create": True, "update": True, "delete": True, "export": True},
    AI_GROUP: {"view": True, "create": True, "update": True, "delete": False, "export": True},
}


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


def menu_leaf(page_code: str, title: str, to: str, icon: str, order: int, parent_id: str, permissions: dict) -> dict:
    return {
        "order": order,
        "itemType": "item",
        "level": 2,
        "parentId": parent_id,
        "pageType": "user",
        "pageCode": page_code,
        "title": title,
        "icon": icon,
        "iconType": "tabler",
        "to": to,
        "type": "internal",
        "disabled": False,
        "permissions": {"groups": permissions},
    }


def expand_grc_menu(access: str) -> str:
    existing = core.find_by(access, "@side_menu", "pageCode", "grc")
    row_id = core.data_id(existing)
    if not row_id:
        raise RuntimeError("GRC menu basligi yok; once GRC-1 kurun")
    permissions = dict((existing.get("permissions") or {}).get("groups") or {})
    permissions.update(SEE)
    permissions[AI_GROUP] = {"view": True, "create": False, "update": False, "delete": False, "export": False}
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


def ensure_ai_group(access: str) -> str:
    _, payload = core.request("GET", "/keeper/api/group?page=1&pageSize=200", access)
    group_id = None
    for row in core.items(payload):
        if isinstance(row, dict) and row.get("name") == AI_GROUP:
            group_id = str(row.get("groupId") or row.get("id") or "")
            print(f"grup var: {AI_GROUP}")
            break
    if not group_id:
        _, created = core.request(
            "POST",
            "/keeper/api/group",
            access,
            {"name": AI_GROUP, "description": "GRC ic kontrol yapay zeka onerileri", "permissions": [], "isActive": True},
        )
        group_id = str((created or {}).get("groupId") or (created or {}).get("id") or "")
        if not group_id:
            _, payload = core.request("GET", "/keeper/api/group?page=1&pageSize=200", access)
            for row in core.items(payload):
                if isinstance(row, dict) and row.get("name") == AI_GROUP:
                    group_id = str(row.get("groupId") or row.get("id") or "")
                    break
        print(f"grup olustu: {AI_GROUP}")
    if not group_id:
        raise RuntimeError("GRC Ic Kontrol AI grubu yok")
    owner = core.owner_id(access)
    try:
        core.request("POST", f"/keeper/api/user/{owner}/groups/{group_id}", access, {})
        print("grup uyesi: abt_admin")
    except RuntimeError as ex:
        if "already" not in str(ex).lower() and "409" not in str(ex) and "400" not in str(ex):
            print(f"grup uyesi yazilamadi: {ex}")
        else:
            print("grup uyesi duruyor: abt_admin")
    return group_id


def expand_read(access: str) -> None:
    extra = [AI_GROUP, "GRC İç Kontrol", "Yonetim"]
    for name in (
        "grc_kontrol_turleri",
        "grc_kontrol_sikliklari",
        "grc_surecler",
        "grc_kontroller",
        "grc_ic_bulgular",
        "grc_ic_aksiyonlar",
        "grc_riskler",
        "grc_surec_cizimleri",
        "grc_surec_listeleri",
    ):
        try:
            _, schema = core.request("GET", f"/data/api/v1/datasets/{name}", access)
        except RuntimeError as ex:
            if "-> 404" in str(ex):
                print(f"dataset yok, atlandi: {name}")
                continue
            raise
        if not isinstance(schema, dict):
            raise RuntimeError(f"dataset okunamadi: {name}")
        permissions = dict(schema.get("permissions") or {})
        read = dict(permissions.get("read") or {})
        groups = list(read.get("groups") or [])
        changed = False
        for group in extra:
            if group not in groups:
                groups.append(group)
                changed = True
        if name in ("grc_kontroller", "grc_ic_aksiyonlar"):
            create = dict(permissions.get("create") or {})
            create_groups = list(create.get("groups") or [])
            if AI_GROUP not in create_groups:
                create_groups.append(AI_GROUP)
                create["groups"] = create_groups
                permissions["create"] = create
                changed = True
            update = dict(permissions.get("update") or {})
            update_groups = list(update.get("groups") or [])
            if AI_GROUP not in update_groups:
                update_groups.append(AI_GROUP)
                update["groups"] = update_groups
                permissions["update"] = update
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


def main() -> int:
    print(f"hedef: {BASE_URL}")
    access = core.token()
    ensure_ai_group(access)
    category_id = core.ensure_category(access)
    schemas = json.loads((ROOT / "grc_ic_ai_datasets.json").read_text(encoding="utf-8"))
    schemas += json.loads((ROOT / "grc_kontrol_liste_datasets.json").read_text(encoding="utf-8"))
    schemas += json.loads((ROOT / "grc_surec_cizim_datasets.json").read_text(encoding="utf-8"))
    schemas += json.loads((ROOT / "grc_surec_liste_datasets.json").read_text(encoding="utf-8"))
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
    expand_read(access)
    install_menu(access)
    print("GRC-5 kurulumu bitti.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:  # noqa: BLE001
        print(ex, file=sys.stderr)
        raise SystemExit(1)
