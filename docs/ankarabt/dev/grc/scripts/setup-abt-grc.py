"""Install GRC-0 core on the abt domain.

Creates groups, datasets, hidden automated forms, DI folders, and demo seed.
Does not write side-menu rows. Re-running updates schemas and skips existing seed.
Default target is the local Docker Desktop gateway.
"""

from __future__ import annotations

import json
import os
import sys
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

BASE_URL = os.environ.get("GRC_BASE_URL", "http://localhost:5040").rstrip("/")
DOMAIN = "abt"
USERNAME = "abt_admin"
PASSWORD = os.environ.get("GRC_PASSWORD", "Admin123!")
OWNER_USERNAME = "abt_admin"
ROOT = Path(__file__).resolve().parents[1] / "datasets"
GROUPS = [
    ("GRC İç Kontrol", "GRC iç kontrol kayıtları"),
    ("GRC İç Denetim", "GRC iç denetim kayıtları"),
    ("GRC Risk", "GRC risk kütüğü"),
    ("GRC KVKK", "GRC kişisel veri envanteri"),
    ("GRC Uyum", "GRC süreç ve kontrol çekirdeği"),
]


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
            return resp.status, json.loads(raw) if raw else None
    except urllib.error.HTTPError as ex:
        detail = ex.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"{method} {path} -> {ex.code} {detail}") from ex


def items(payload):
    if payload is None:
        return []
    if isinstance(payload, list):
        return payload
    if isinstance(payload, dict):
        for key in ("data", "Data", "items", "Items", "results", "Results", "groups", "users"):
            value = payload.get(key)
            if isinstance(value, list):
                return value
            if isinstance(value, dict):
                nested = value.get("items") or value.get("data")
                if isinstance(nested, list):
                    return nested
                return [value]
        if payload.get("__dataId") or payload.get("dataId") or payload.get("id"):
            return [payload]
    return []


def data_id(row: dict | None) -> str | None:
    if not isinstance(row, dict):
        return None
    value = row.get("__dataId") or row.get("dataId") or row.get("DataId") or row.get("id")
    return str(value) if value else None


def token() -> str:
    _, payload = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": USERNAME, "password": PASSWORD, "domain": DOMAIN},
    )
    access = payload.get("accessToken") if isinstance(payload, dict) else None
    if not access:
        raise RuntimeError("Token yanitinda accessToken yok")
    return access


def find_by(access: str, dataset: str, field: str, value: str) -> dict | None:
    encoded = urllib.parse.quote(dataset, safe="@")
    filt = urllib.parse.quote(f"{field}:eq:{value}")
    _, found = request("GET", f"/data/api/v1/data/{encoded}?limit=5&filter={filt}", access)
    rows = items(found)
    return rows[0] if rows else None


def ensure_groups(access: str) -> None:
    _, payload = request("GET", "/keeper/api/group?page=1&pageSize=200", access)
    known = {row.get("name") for row in items(payload) if isinstance(row, dict)}
    for name, description in GROUPS:
        if name in known:
            print(f"grup var: {name}")
            continue
        request(
            "POST",
            "/keeper/api/group",
            access,
            {"name": name, "description": description, "permissions": [], "isActive": True},
        )
        print(f"grup olustu: {name}")


def owner_id(access: str) -> str:
    query = urllib.parse.quote(OWNER_USERNAME)
    _, payload = request(
        "GET",
        f"/keeper/api/user?page=1&pageSize=20&searchTerm={query}",
        access,
    )
    for row in items(payload):
        if row.get("username") == OWNER_USERNAME and row.get("userId"):
            return str(row["userId"])
    raise RuntimeError(f"Sahip bulunamadi: {OWNER_USERNAME}")


def ensure_category(access: str) -> str:
    _, payload = request("GET", "/data/api/v1/dataset-categories?pageSize=200", access)
    for row in items(payload):
        if row.get("categoryName") == "GRC" or row.get("name") == "GRC":
            found = data_id(row)
            print(f"kategori var: {found}")
            return found or ""
    _, created = request(
        "POST",
        "/data/api/v1/dataset-categories",
        access,
        {
            "categoryName": "GRC",
            "categoryDescription": "Yonetisim, risk ve uyum kayitlari",
            "isSystemCategory": False,
        },
    )
    created_id = data_id(created if isinstance(created, dict) else {})
    if not created_id:
        rows = items(created)
        created_id = data_id(rows[0]) if rows else None
    if not created_id:
        _, payload = request("GET", "/data/api/v1/dataset-categories?pageSize=200", access)
        for row in items(payload):
            if row.get("categoryName") == "GRC":
                created_id = data_id(row)
                break
    if not created_id:
        raise RuntimeError("GRC kategorisi olusmadi")
    print(f"kategori olustu: {created_id}")
    return created_id


def dataset_body(schema: dict, category_id: str | None) -> dict:
    body = {
        "description": schema.get("description"),
        "forceSchema": schema.get("forceSchema", True),
        "logging": schema.get("logging", "self"),
        "publishMode": schema.get("publish_mode", "none"),
        "fields": schema.get("fields") or [],
        "validations": schema.get("validations") or [],
        "queries": schema.get("queries") or [],
        "queryActions": schema.get("queryActions") or [],
        "indexList": schema.get("indexList") or [],
        "permissions": schema.get("permissions"),
    }
    if category_id:
        body["category"] = category_id
    return body


def install_datasets(access: str, category_id: str) -> None:
    schemas = json.loads((ROOT / "grc_datasets.json").read_text(encoding="utf-8"))
    for schema in schemas:
        name = schema["name"]
        body = dataset_body(schema, category_id)
        encoded = urllib.parse.quote(name)
        try:
            request("GET", f"/data/api/v1/datasets/{encoded}", access)
            exists = True
        except RuntimeError as ex:
            if "-> 404" not in str(ex):
                raise
            exists = False
        if exists:
            request("PUT", f"/data/api/v1/datasets/{encoded}", access, body)
            action = "guncellendi"
        else:
            body["name"] = name
            request("POST", "/data/api/v1/datasets", access, body)
            action = "olustu"
        print(f"dataset {name} {action}")


def children(access: str, parent_id: str | None) -> list[dict]:
    path = "/documents/api/v1/resources/children?limit=200"
    if parent_id:
        path += "&parentId=" + urllib.parse.quote(parent_id)
    _, payload = request("GET", path, access)
    return items(payload)


def find_folder(rows: list[dict], name: str) -> dict | None:
    wanted = name.casefold()
    for row in rows:
        if str(row.get("type") or "") != "folder":
            continue
        if str(row.get("name") or "").casefold() == wanted:
            return row
    return None


def ensure_folder(access: str, parent_id: str, name: str, description: str) -> str:
    found = find_folder(children(access, parent_id), name)
    if found:
        folder_id = data_id(found)
        print(f"klasor var: {name}")
        return folder_id or ""
    _, created = request(
        "POST",
        "/documents/api/v1/resources/folder",
        access,
        {"parentId": parent_id, "name": name, "description": description},
    )
    row = created if isinstance(created, dict) else {}
    folder_id = data_id(row)
    if not folder_id and isinstance(created, dict):
        folder_id = data_id(created.get("data") if isinstance(created.get("data"), dict) else {})
    if not folder_id:
        folder_id = data_id(find_folder(children(access, parent_id), name))
    if not folder_id:
        raise RuntimeError(f"Klasor acilamadi: {name}")
    print(f"klasor acildi: {name}")
    return folder_id


def ensure_library(access: str) -> dict[str, str]:
    roots = children(access, None)
    docs = find_folder(roots, "Dökümanlar") or find_folder(roots, "Dokumanlar")
    if not docs:
        raise RuntimeError("Dokumanlar klasoru yok")
    docs_id = data_id(docs)
    if not docs_id:
        raise RuntimeError("Dokumanlar kimligi yok")
    grc_id = ensure_folder(access, docs_id, "GRC", "GRC surec ve kanit klasoru")
    surec_id = ensure_folder(access, grc_id, "Süreçler", "Surec dokumanlari")
    kanit_id = ensure_folder(access, grc_id, "Kanıtlar", "GRC-1 kanit yer tutucu")
    return {"grc": grc_id, "surecler": surec_id, "kanitlar": kanit_id}


def install_forms(access: str) -> None:
    forms = json.loads((ROOT / "grc_automated_forms.json").read_text(encoding="utf-8"))
    for form in forms:
        code = form["formCode"]
        existing = find_by(access, "@automated_forms", "formCode", code)
        row_id = data_id(existing)
        if row_id:
            request("PUT", f"/data/api/v1/data/@automated_forms/{row_id}", access, form)
            print(f"form guncellendi: {code}")
            continue
        request("POST", "/data/api/v1/data/@automated_forms", access, form)
        print(f"form olustu: {code}")


def seed_dictionaries(access: str, seed: dict) -> dict[str, dict[str, str]]:
    ids: dict[str, dict[str, str]] = {}
    for dataset in ("grc_kontrol_turleri", "grc_kontrol_sikliklari"):
        ids[dataset] = {}
        for row in seed[dataset]:
            existing = find_by(access, dataset, "kod", row["kod"])
            if existing:
                found = data_id(existing)
                print(f"tohum duruyor: {dataset}.{row['kod']}")
            else:
                _, created = request("POST", f"/data/api/v1/data/{dataset}", access, row)
                found = data_id(created if isinstance(created, dict) else {})
                if not found:
                    found = data_id(find_by(access, dataset, "kod", row["kod"]))
                print(f"tohum yazildi: {dataset}.{row['kod']}")
            if not found:
                raise RuntimeError(f"Sozluk kimligi yok: {dataset}.{row['kod']}")
            ids[dataset][row["kod"]] = found
    return ids


def seed_processes(access: str, seed: dict, owner: str, folders: dict[str, str]) -> dict[str, dict]:
    by_name: dict[str, dict] = {}
    for row in seed["grc_surecler"]:
        existing = find_by(access, "grc_surecler", "ad", row["ad"])
        if existing:
            current = existing
            print(f"tohum duruyor: grc_surecler.{row['ad']}")
        else:
            body = {
                "ad": row["ad"],
                "ozet": row.get("ozet"),
                "birim": row.get("birim"),
                "durum": row.get("durum") or "yayinda",
                "sahipId": owner,
                "dokumanIds": [],
            }
            _, created = request("POST", "/data/api/v1/data/grc_surecler", access, body)
            current = created if isinstance(created, dict) and data_id(created) else find_by(access, "grc_surecler", "ad", row["ad"])
            print(f"tohum yazildi: grc_surecler.{row['ad']}")
        if not current or not data_id(current):
            raise RuntimeError(f"Surec yazilamadi: {row['ad']}")
        kod = current.get("kod")
        if not kod:
            refreshed = find_by(access, "grc_surecler", "ad", row["ad"])
            kod = (refreshed or {}).get("kod")
            current = refreshed or current
        if kod:
            ensure_folder(access, folders["surecler"], str(kod), f"{row['ad']} surec dokumanlari")
        by_name[row["ad"]] = current
    for row in seed["grc_surecler"]:
        current = by_name[row["ad"]]
        related = []
        for name in row.get("etkilenenAdlar") or []:
            other = by_name.get(name)
            if other and data_id(other):
                related.append(data_id(other))
        request(
            "PUT",
            f"/data/api/v1/data/grc_surecler/{data_id(current)}",
            access,
            {"etkilenenSurecIds": related},
        )
    return by_name


def seed_controls(access: str, seed: dict, owner: str, processes: dict[str, dict], dict_ids: dict[str, dict[str, str]]) -> None:
    for row in seed["grc_kontroller"]:
        existing = find_by(access, "grc_kontroller", "ad", row["ad"])
        if existing:
            print(f"tohum duruyor: grc_kontroller.{row['ad']}")
            continue
        process = processes.get(row["surecAd"])
        if not process or not data_id(process):
            raise RuntimeError(f"Kontrol sureci yok: {row['surecAd']}")
        body = {
            "ad": row["ad"],
            "aciklama": row.get("aciklama"),
            "surecId": data_id(process),
            "turId": dict_ids["grc_kontrol_turleri"].get(row["turKod"]),
            "siklikId": dict_ids["grc_kontrol_sikliklari"].get(row["siklikKod"]),
            "sahipId": owner,
            "seviye": row.get("seviye") or "birinci",
            "durum": row.get("durum") or "yayinda",
        }
        request("POST", "/data/api/v1/data/grc_kontroller", access, body)
        print(f"tohum yazildi: grc_kontroller.{row['ad']}")


def main() -> int:
    print(f"hedef: {BASE_URL}")
    access = token()
    ensure_groups(access)
    owner = owner_id(access)
    category_id = ensure_category(access)
    install_datasets(access, category_id)
    folders = ensure_library(access)
    install_forms(access)
    seed = json.loads((ROOT / "grc_seed.json").read_text(encoding="utf-8"))
    dict_ids = seed_dictionaries(access, seed)
    processes = seed_processes(access, seed, owner, folders)
    seed_controls(access, seed, owner, processes, dict_ids)
    print("GRC-0 kurulumu bitti. Menu yazilmadi.")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:  # noqa: BLE001
        print(ex, file=sys.stderr)
        raise SystemExit(1)
