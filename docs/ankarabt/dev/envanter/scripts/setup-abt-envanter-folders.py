"""Place the inventory library under Dökümanlar and open its sections.

Existing Envanter content stays. Product, asset and delivery folders are
created from the live rows. The password is not printed.
"""

from __future__ import annotations

import importlib.util
import urllib.parse
from pathlib import Path

HELPER = Path(__file__).resolve().parent / "setup-abt-markalar.py"
spec = importlib.util.spec_from_file_location("abt_markalar", HELPER)
if spec is None or spec.loader is None:
    raise RuntimeError("Marka kurulum yardimcisi yuklenemedi")
markalar = importlib.util.module_from_spec(spec)
spec.loader.exec_module(markalar)

DOCS_NAMES = {"dökümanlar", "dokumanlar", "documents"}
FOLDER_FIELD = {
    "fieldType": "text",
    "name": "diFolderId",
    "title": "Belge klasoru",
    "mandatory": False,
    "unique": False,
    "isArray": False,
    "validation": {"maxLength": 80},
}


def items(payload) -> list[dict]:
    if isinstance(payload, list):
        return [row for row in payload if isinstance(row, dict)]
    if isinstance(payload, dict):
        for key in ("items", "data"):
            value = payload.get(key)
            if isinstance(value, list):
                return [row for row in value if isinstance(row, dict)]
            if isinstance(value, dict):
                nested = value.get("items") or value.get("data")
                if isinstance(nested, list):
                    return [row for row in nested if isinstance(row, dict)]
        return [payload]
    return []


def resource_id(row: dict) -> str:
    return str(row.get("id") or row.get("__dataId") or "")


def children(access: str, parent_id: str | None) -> list[dict]:
    path = "/documents/api/v1/resources/children?limit=200"
    if parent_id:
        path += "&parentId=" + urllib.parse.quote(parent_id)
    return items(markalar.request("GET", path, access))


def find_named(rows: list[dict], name: str) -> dict | None:
    wanted = name.casefold()
    for row in rows:
        if str(row.get("type") or "") != "folder":
            continue
        if str(row.get("name") or "").casefold() == wanted:
            return row
    return None


def ensure_folder(access: str, parent_id: str, name: str, description: str) -> str:
    found = find_named(children(access, parent_id), name)
    if found:
        folder_id = resource_id(found)
        print(f"klasor var: {name} {folder_id}")
        return folder_id
    created = markalar.request(
        "POST",
        "/documents/api/v1/resources/folder",
        access,
        {"parentId": parent_id, "name": name, "description": description},
    )
    row = created if isinstance(created, dict) and resource_id(created) else {}
    if not row:
        nested = created.get("data") if isinstance(created, dict) else None
        row = nested if isinstance(nested, dict) else {}
    folder_id = resource_id(row) or resource_id(find_named(children(access, parent_id), name) or {})
    if not folder_id:
        raise RuntimeError(f"Klasor acilamadi: {name}")
    print(f"klasor acildi: {name} {folder_id}")
    return folder_id


def add_folder_field(access: str, dataset: str) -> None:
    current = markalar.request("GET", f"/data/api/v1/datasets/{dataset}", access)
    schema = current[0] if isinstance(current, list) else current
    if not isinstance(schema, dict):
        raise RuntimeError(f"Sema okunamadi: {dataset}")
    fields = list(schema.get("fields") or [])
    if any(isinstance(field, dict) and field.get("name") == "diFolderId" for field in fields):
        print(f"alan var: {dataset}.diFolderId")
        return
    fields.append(FOLDER_FIELD)
    schema["fields"] = fields
    body = {
        "description": schema.get("description"),
        "forceSchema": schema.get("forceSchema", True),
        "logging": schema.get("logging") or "self",
        "publishMode": schema.get("publishMode") or schema.get("publish_mode") or "none",
        "fields": fields,
        "validations": schema.get("validations") or [],
        "queries": schema.get("queries") or [],
        "queryActions": schema.get("queryActions") or [],
        "indexList": schema.get("indexList") or [],
    }
    markalar.request("PUT", f"/data/api/v1/datasets/{dataset}", access, body)
    print(f"alan eklendi: {dataset}.diFolderId")


def data_rows(access: str, dataset: str) -> list[dict]:
    return items(markalar.request("GET", f"/data/api/v1/data/{dataset}?limit=200&expand=false", access))


def patch_form(access: str, code: str, mutate) -> None:
    filt = urllib.parse.quote(f"formCode:eq:{code}")
    rows = items(markalar.request("GET", f"/data/api/v1/data/@automated_forms?limit=5&filter={filt}", access))
    if not rows:
        raise RuntimeError(f"Form yok: {code}")
    form = rows[0]
    config = dict(form.get("formConfig") or {})
    mutate(config)
    markalar.request(
        "PUT",
        f"/data/api/v1/data/@automated_forms/{markalar.data_id(form)}",
        access,
        {
            "formName": form.get("formName"),
            "formCode": form.get("formCode"),
            "description": form.get("description"),
            "datasetName": form.get("datasetName"),
            "isActive": form.get("isActive", True),
            "sideMenuConfig": form.get("sideMenuConfig") or {"enabled": False},
            "listConfig": form.get("listConfig") or {},
            "formConfig": config,
        },
    )
    print(f"form guncellendi: {code}")


def main() -> None:
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    roots = children(access, None)
    docs = next((row for row in roots if str(row.get("name") or "").casefold() in DOCS_NAMES), None)
    envanter = find_named(roots, "Envanter") or find_named(children(access, resource_id(docs or {})), "Envanter")
    if not docs or not envanter:
        raise RuntimeError("Dökümanlar veya Envanter klasoru yok")
    docs_id = resource_id(docs)
    envanter_id = resource_id(envanter)
    if str(envanter.get("parentId") or "") != docs_id:
        markalar.request(
            "PUT",
            f"/documents/api/v1/resources/{envanter_id}/move",
            access,
            {"newParentId": docs_id},
        )
        print(f"tasindi: Envanter -> Dokumanlar {envanter_id}")
    else:
        print(f"yerinde: Dokumanlar/Envanter {envanter_id}")

    kataloglar = find_named(children(access, envanter_id), "Kataloglar")
    if not kataloglar:
        raise RuntimeError("Kataloglar klasoru yok")
    kataloglar_id = resource_id(kataloglar)
    demirbaslar_id = ensure_folder(
        access,
        envanter_id,
        "Demirbaşlar",
        "Teslim fotoğrafı ve garanti belgesi. Altında demirbaş numarası, onun altında teslim fişi.",
    )
    giris_id = ensure_folder(
        access,
        envanter_id,
        "Giriş",
        "Fatura ve irsaliye. Altında giriş fişi numarası.",
    )

    for dataset in ("zimmet_urunler", "zimmet_demirbaslar", "zimmet_teslim_satirlari"):
        add_folder_field(access, dataset)

    for product in data_rows(access, "zimmet_urunler"):
        code = str(product.get("kod") or "").strip()
        if not code:
            continue
        folder_id = ensure_folder(access, kataloglar_id, code, product.get("ad") or code)
        if str(product.get("diFolderId") or "") != folder_id:
            markalar.request(
                "PUT",
                f"/data/api/v1/data/zimmet_urunler/{product['__dataId']}",
                access,
                {"diFolderId": folder_id},
            )

    asset_folders: dict[str, str] = {}
    for asset in data_rows(access, "zimmet_demirbaslar"):
        number = str(asset.get("demirbasNo") or "").strip()
        if not number:
            continue
        folder_id = ensure_folder(access, demirbaslar_id, number, number)
        asset_folders[asset["__dataId"]] = folder_id
        if str(asset.get("diFolderId") or "") != folder_id:
            markalar.request(
                "PUT",
                f"/data/api/v1/data/zimmet_demirbaslar/{asset['__dataId']}",
                access,
                {"diFolderId": folder_id},
            )

    slips = {row["__dataId"]: str(row.get("no") or "").strip() for row in data_rows(access, "zimmet_teslim_fisleri")}
    for line in data_rows(access, "zimmet_teslim_satirlari"):
        asset_id = str(line.get("demirbasId") or "")
        slip_no = slips.get(str(line.get("fisId") or ""), "")
        parent = asset_folders.get(asset_id)
        if not parent or not slip_no:
            continue
        folder_id = ensure_folder(access, parent, slip_no, slip_no)
        if str(line.get("diFolderId") or "") != folder_id:
            markalar.request(
                "PUT",
                f"/data/api/v1/data/zimmet_teslim_satirlari/{line['__dataId']}",
                access,
                {"diFolderId": folder_id},
            )

    def catalog(config: dict) -> None:
        scope = dict(config.get("documentScope") or {})
        scope["rootFolderId"] = kataloglar_id
        scope["recordFolder"] = {"idField": "diFolderId", "nameFields": ["kod"]}
        config["documentScope"] = scope

    def delivery(config: dict) -> None:
        lines = dict(config.get("lines") or {})
        lines["documents"] = {
            "rootFolderId": demirbaslar_id,
            "assetField": "demirbasId",
            "assetLabelField": "demirbasNo",
            "slipLabelField": "no",
            "idField": "diFolderId",
            "title": "Teslim belgeleri",
            "hint": "Bu malın bu teslimine ait fotoğraf ve evrak. Klasör demirbaş numarasının altında fiş numarasıdır.",
        }
        config["lines"] = lines

    patch_form(access, "zimmet-urunler-form", catalog)
    patch_form(access, "zimmet-teslim-fisleri-form", delivery)
    print(f"KATALOGLAR {kataloglar_id}")
    print(f"DEMIRBASLAR {demirbaslar_id}")
    print(f"GIRIS {giris_id}")


if __name__ == "__main__":
    main()
