"""Publish GRC Tanımlamalar training pages into Document Intelligence.

Folder chain:
  Dökümanlar / MonitraNG / Eğitim / GRC / Tanımlamalar
    00 Tanımlamalar ne işe yarar
    Çekirdek / İç kontrol / İç denetim / Risk / KVKK

Re-running updates the same markdown pages and rewrites inner links.
Default target is the local Docker Desktop gateway.
"""

from __future__ import annotations

import json
import os
import re
import urllib.error
import urllib.parse
import urllib.request
from pathlib import Path

BASE_URL = os.environ.get("GRC_BASE_URL", "http://localhost:5040").rstrip("/")
DOMAIN = "abt"
USERNAME = "abt_admin"
PASSWORD = os.environ.get("GRC_PASSWORD", "Admin123!")
API = "/documents/api/v1/resources"
ROOT = Path(__file__).resolve().parents[1] / "egitim" / "tanimlar"
LINK_RE = re.compile(r"\]\(([^)]+\.md)\)")

PAGES = [
    {"folder": None, "file": "00-tanimlamalar.md", "title": "00 Tanımlamalar ne işe yarar"},
    {"folder": "Çekirdek", "file": "cekirdek/01-kontrol-turleri.md", "title": "01 Kontrol türleri ne işe yarar"},
    {"folder": "Çekirdek", "file": "cekirdek/02-kontrol-sikliklari.md", "title": "02 Kontrol sıklıkları ne işe yarar"},
    {"folder": "İç kontrol", "file": "ic/01-risk-seviyeleri.md", "title": "01 Risk seviyeleri ne işe yarar"},
    {"folder": "İç kontrol", "file": "ic/02-konular.md", "title": "02 Konular ne işe yarar"},
    {"folder": "İç kontrol", "file": "ic/03-bulgu-durumlari.md", "title": "03 Bulgu durumları ne işe yarar"},
    {"folder": "İç kontrol", "file": "ic/04-aksiyon-durumlari.md", "title": "04 Aksiyon durumları ne işe yarar"},
    {"folder": "İç kontrol", "file": "ic/05-bildirim-ayarlari.md", "title": "05 Bildirim ayarları ne işe yarar"},
    {"folder": "İç denetim", "file": "id/01-denetimler.md", "title": "01 Denetimler ne işe yarar"},
    {"folder": "İç denetim", "file": "id/02-risk-seviyeleri.md", "title": "02 Risk seviyeleri ne işe yarar"},
    {"folder": "İç denetim", "file": "id/03-risk-aciklamalari.md", "title": "03 Risk açıklamaları ne işe yarar"},
    {"folder": "İç denetim", "file": "id/04-oneriler.md", "title": "04 Öneriler ne işe yarar"},
    {"folder": "İç denetim", "file": "id/05-bulgu-gruplari.md", "title": "05 Bulgu grupları ne işe yarar"},
    {"folder": "İç denetim", "file": "id/06-bulgu-durumlari.md", "title": "06 Bulgu durumları ne işe yarar"},
    {"folder": "İç denetim", "file": "id/07-aksiyon-durumlari.md", "title": "07 Aksiyon durumları ne işe yarar"},
    {"folder": "İç denetim", "file": "id/08-bildirim-ayarlari.md", "title": "08 Bildirim ayarları ne işe yarar"},
    {"folder": "Risk", "file": "risk/01-tipler.md", "title": "01 Tipler ne işe yarar"},
    {"folder": "Risk", "file": "risk/02-faaliyetler.md", "title": "02 Faaliyetler ne işe yarar"},
    {"folder": "Risk", "file": "risk/03-etki-siniflari.md", "title": "03 Etki sınıfları ne işe yarar"},
    {"folder": "Risk", "file": "risk/04-olasiliklar.md", "title": "04 Olasılıklar ne işe yarar"},
    {"folder": "Risk", "file": "risk/05-cevaplar.md", "title": "05 Cevaplar ne işe yarar"},
    {"folder": "Risk", "file": "risk/06-kabul-seviyeleri.md", "title": "06 Kabul seviyeleri ne işe yarar"},
    {"folder": "Risk", "file": "risk/07-matris.md", "title": "07 Matris ne işe yarar"},
    {"folder": "Risk", "file": "risk/08-aksiyon-durumlari.md", "title": "08 Aksiyon durumları ne işe yarar"},
    {"folder": "Risk", "file": "risk/09-bildirim-ayarlari.md", "title": "09 Bildirim ayarları ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/01-kisi-gruplari.md", "title": "01 Kişi grupları ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/02-veri-kategorileri.md", "title": "02 Veri kategorileri ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/03-amaclar.md", "title": "03 Amaçlar ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/04-hukuki-sebepler.md", "title": "04 Hukuki sebepler ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/05-alici-gruplari.md", "title": "05 Alıcı grupları ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/06-tedbirler.md", "title": "06 Tedbirler ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/07-aktarim-dayanaklari.md", "title": "07 Aktarım dayanakları ne işe yarar"},
    {"folder": "KVKK", "file": "kvkk/08-taraflar.md", "title": "08 Taraflar ne işe yarar"},
]


def request(method: str, path: str, token: str | None = None, body: object | None = None):
    data = None
    headers = {"Accept": "application/json"}
    if token:
        headers["Authorization"] = f"Bearer {token}"
    if body is not None:
        data = json.dumps(body, ensure_ascii=False).encode("utf-8")
        headers["Content-Type"] = "application/json; charset=utf-8"
    req = urllib.request.Request(BASE_URL + path, data=data, headers=headers, method=method)
    try:
        with urllib.request.urlopen(req, timeout=120) as resp:
            raw = resp.read().decode("utf-8")
            return json.loads(raw) if raw else None
    except urllib.error.HTTPError as ex:
        detail = ex.read().decode("utf-8", errors="replace")
        raise RuntimeError(f"{method} {path} -> {ex.code} {detail}") from ex


def items(payload):
    if payload is None:
        return []
    if isinstance(payload, list):
        return payload
    if isinstance(payload, dict):
        for key in ("items", "Items", "data", "Data"):
            value = payload.get(key)
            if isinstance(value, list):
                return value
        return [payload]
    return []


def token() -> str:
    payload = request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": USERNAME, "password": PASSWORD, "domain": DOMAIN},
    )
    access = payload.get("accessToken") if isinstance(payload, dict) else None
    if not access:
        raise RuntimeError("Token yanitinda accessToken yok")
    return access


def children(access: str, parent_id: str | None) -> list:
    path = API + "/children?limit=200"
    if parent_id:
        path += "&parentId=" + urllib.parse.quote(parent_id)
    return items(request("GET", path, access))


def ensure_folder(access: str, name: str, parent_id: str | None) -> str:
    for row in children(access, parent_id):
        if row.get("type") == "folder" and row.get("name") == name:
            print(f"klasor duruyor: {name} {row.get('id')}")
            return row["id"]
    body: dict = {"name": name}
    if parent_id:
        body["parentId"] = parent_id
    created = request("POST", API + "/folder", access, body)
    folder_id = created.get("id") if isinstance(created, dict) else None
    if not folder_id:
        raise RuntimeError(f"Klasor olusmadi: {name} {created}")
    print(f"klasor olustu: {name} {folder_id}")
    return folder_id


def save_page(access: str, parent_id: str, title: str, content: str) -> str:
    existing = None
    for row in children(access, parent_id):
        if row.get("type") == "markdown" and row.get("title") == title:
            existing = row
            break
    if existing:
        version = existing.get("currentVersionNumber") or 1
        request(
            "PUT",
            f"{API}/markdown/{existing['id']}",
            access,
            {
                "title": title,
                "content": content,
                "expectedVersionNumber": version,
                "isDraft": False,
            },
        )
        print(f"sayfa guncellendi: {title}")
        return existing["id"]
    created = request(
        "POST",
        API + "/markdown",
        access,
        {"parentId": parent_id, "title": title, "content": content, "isDraft": False},
    )
    page_id = created.get("id") if isinstance(created, dict) else None
    if not page_id:
        raise RuntimeError(f"Sayfa olusmadi: {title} {created}")
    print(f"sayfa olustu: {title}")
    return page_id


def resolve_href(src_file: str, href: str) -> str:
    base = Path(src_file).parent
    joined = (base / href).as_posix()
    parts: list[str] = []
    for part in joined.split("/"):
        if part in ("", "."):
            continue
        if part == "..":
            if parts:
                parts.pop()
            continue
        parts.append(part)
    return "/".join(parts)


def rewrite_links(content: str, src_file: str, id_by_file: dict[str, str]) -> str:
    def replace(match: re.Match[str]) -> str:
        href = match.group(1)
        target = resolve_href(src_file, href)
        page_id = id_by_file.get(target)
        if not page_id:
            raise RuntimeError(f"Ic link cozulemedi: {src_file} -> {href}")
        return f"](/apps/document-intelligence/r/{page_id})"

    return LINK_RE.sub(replace, content)


def index_folder(access: str, folder_id: str) -> None:
    try:
        request("POST", f"{API}/{folder_id}/index-batch", access)
        print("indeks isi basladi")
    except Exception as ex:
        print(f"indeks atlandi: {ex}")


def main() -> int:
    print(f"hedef: {BASE_URL}")
    access = token()
    print("token alindi")
    roots = children(access, None)
    library = next(
        (
            row
            for row in roots
            if row.get("type") == "folder" and row.get("name") in ("Dokümanlar", "Dökümanlar", "Dokumanlar")
        ),
        None,
    )
    if not library:
        raise RuntimeError("Dökümanlar klasoru yok")
    parent = library["id"]
    for name in ("MonitraNG", "Eğitim", "GRC", "Tanımlamalar"):
        parent = ensure_folder(access, name, parent)
    tanim_id = parent

    folder_ids: dict[str | None, str] = {None: tanim_id}
    for name in ("Çekirdek", "İç kontrol", "İç denetim", "Risk", "KVKK"):
        folder_ids[name] = ensure_folder(access, name, tanim_id)

    id_by_file: dict[str, str] = {}
    raw_by_file: dict[str, str] = {}
    parent_by_file: dict[str, str] = {}
    title_by_file: dict[str, str] = {}
    for page in PAGES:
        content = (ROOT / page["file"]).read_text(encoding="utf-8")
        folder_id = folder_ids[page["folder"]]
        page_id = save_page(access, folder_id, page["title"], content)
        id_by_file[page["file"]] = page_id
        raw_by_file[page["file"]] = content
        parent_by_file[page["file"]] = folder_id
        title_by_file[page["file"]] = page["title"]

    for page in PAGES:
        linked = rewrite_links(raw_by_file[page["file"]], page["file"], id_by_file)
        if linked == raw_by_file[page["file"]]:
            continue
        save_page(access, parent_by_file[page["file"]], title_by_file[page["file"]], linked)

    index_folder(access, tanim_id)
    print(f"yol: Dökümanlar / MonitraNG / Eğitim / GRC / Tanımlamalar ({len(PAGES)} sayfa)")
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:
        print(f"HATA: {ex}")
        raise SystemExit(1)
