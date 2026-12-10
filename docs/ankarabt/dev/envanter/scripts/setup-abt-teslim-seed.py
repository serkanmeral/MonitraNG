"""Seed two delivery slips from stock that came in through the goods receipt.

One slip is already delivered and waits for the person's acceptance.
One stays a draft so Teslim et can be tried. The password is not printed.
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

PEOPLE = {
    "laptop": "kcayir",
    "monitor": "mguler",
}


def rows(access: str, dataset: str, query: str = "") -> list[dict]:
    path = f"/data/api/v1/data/{dataset}?limit=50&expand=false"
    if query:
        path += "&filter=" + urllib.parse.quote(query)
    return markalar.items(markalar.request("GET", path, access))


def document(payload: object) -> dict:
    if isinstance(payload, list):
        return payload[0] if payload and isinstance(payload[0], dict) else {}
    if not isinstance(payload, dict):
        return {}
    nested = payload.get("data") or payload.get("Data")
    if isinstance(nested, dict) and ("__dataId" in nested or "no" in nested):
        return nested
    if isinstance(nested, list) and nested and isinstance(nested[0], dict):
        return nested[0]
    return payload


def created_id(payload: object) -> str | None:
    row = document(payload)
    return markalar.data_id(row)


def user_id(access: str, username: str) -> str:
    raw = markalar.request("GET", "/keeper/api/user?page=1&pageSize=200&isActive=true", access) or {}
    users = raw.get("users") or raw.get("Users") or []
    for user in users:
        name = user.get("username") or user.get("Username")
        if name != username:
            continue
        person = user.get("userId") or user.get("UserId") or user.get("id")
        if person:
            return str(person)
    raise RuntimeError(f"Kullanici yok: {username}")


def asset_by_serial(access: str, serial: str) -> dict:
    found = rows(access, "zimmet_demirbaslar", f"seriNo:eq:{serial}")
    if not found:
        raise RuntimeError(f"Demirbas yok: {serial}")
    return found[0]


def find_slip(access: str, note: str, asset_id: str) -> dict | None:
    for slip in rows(access, "zimmet_teslim_fisleri"):
        if slip.get("notlar") == note:
            return slip
    linked = rows(access, "zimmet_teslim_satirlari", f"demirbasId:eq:{asset_id}")
    if not linked:
        return None
    slip_id = linked[0].get("fisId")
    for slip in rows(access, "zimmet_teslim_fisleri"):
        if markalar.data_id(slip) == slip_id:
            return slip
    return None


def ensure_line(access: str, slip_id: str, asset_id: str) -> None:
    current = rows(access, "zimmet_teslim_satirlari", f"fisId:eq:{slip_id}")
    if any(line.get("demirbasId") == asset_id for line in current):
        return
    markalar.request(
        "POST",
        "/data/api/v1/data/zimmet_teslim_satirlari",
        access,
        {"fisId": slip_id, "demirbasId": asset_id},
    )


def deliver(access: str, slip: dict, asset: dict, person_id: str) -> None:
    asset_id = markalar.data_id(asset) or ""
    slip_no = str(slip.get("no") or "")
    state = str(asset.get("durum") or "")
    if state == "kabul_bekliyor" and str(asset.get("zimmetRef") or "") == slip_no:
        print(f"  demirbas zaten bu fiste: {asset.get('demirbasNo')}")
    elif state != "depoda":
        raise RuntimeError(f"{asset.get('demirbasNo')} depoda degil ({state})")
    else:
        markalar.request(
            "PUT",
            f"/data/api/v1/data/zimmet_demirbaslar/{asset_id}",
            access,
            {"durum": "kabul_bekliyor", "zimmetliPersonelId": person_id, "zimmetRef": slip_no},
        )
        markalar.request(
            "POST",
            "/data/api/v1/data/zimmet_demirbas_hareketleri",
            access,
            {
                "demirbasId": asset_id,
                "olay": "teslim_edildi",
                "tarih": slip.get("tarih"),
                "personelId": person_id,
                "depoId": asset.get("depoId"),
                "lokasyonId": asset.get("lokasyonId"),
                "isRef": slip_no,
            },
        )
        print(f"  teslim edildi: {asset.get('demirbasNo')} -> {slip_no}")
    if str(slip.get("durum") or "") != "teslim_edildi":
        markalar.request(
            "PUT",
            f"/data/api/v1/data/zimmet_teslim_fisleri/{markalar.data_id(slip)}",
            access,
            {"durum": "teslim_edildi"},
        )


def ensure_slip(access: str, spec: dict, people: dict[str, str]) -> None:
    asset = asset_by_serial(access, spec["serial"])
    asset_id = markalar.data_id(asset) or ""
    existing = find_slip(access, spec["notlar"], asset_id)
    if existing and str(existing.get("durum")) == "teslim_edildi":
        print(f"fis var: {existing.get('no')}")
        return
    if existing and not spec["deliver"]:
        print(f"taslak var: {existing.get('no')}")
        return

    person_id = people[spec["person"]]
    slip_id = markalar.data_id(existing or {})
    if not slip_id:
        created = markalar.request(
            "POST",
            "/data/api/v1/data/zimmet_teslim_fisleri",
            access,
            {
                "tarih": spec["tarih"],
                "personelId": person_id,
                "durum": "taslak",
                "notlar": spec["notlar"],
            },
        )
        slip_id = created_id(created) or markalar.data_id(find_slip(access, spec["notlar"], asset_id) or {})
        if not slip_id:
            raise RuntimeError(f"Fis kimligi okunamadi: {spec['serial']}")
        print(f"fis acildi: {spec['serial']}")

    ensure_line(access, slip_id, asset_id)
    if not spec["deliver"]:
        return

    slip = document(
        markalar.request("GET", f"/data/api/v1/data/zimmet_teslim_fisleri/{slip_id}?expand=false", access)
    )
    current_asset = document(
        markalar.request("GET", f"/data/api/v1/data/zimmet_demirbaslar/{asset_id}?expand=false", access)
    )
    deliver(access, slip, current_asset, person_id)


def main() -> None:
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    people = {username: user_id(access, username) for username in PEOPLE.values()}
    ensure_slip(
        access,
        {
            "serial": "ABT26-5520-0142",
            "person": "kcayir",
            "tarih": "2026-12-08T06:00:00.000Z",
            "notlar": "SEED-TSL-001 Kadir Çayır, Dell Latitude. Teslim edildi, kabul bekler.",
            "deliver": True,
        },
        people,
    )
    ensure_slip(
        access,
        {
            "serial": "ABT26-U2722D-0088",
            "person": "mguler",
            "tarih": "2026-12-10T06:00:00.000Z",
            "notlar": "SEED-TSL-002 Mehmet Güler, Dell monitör. Taslak.",
            "deliver": False,
        },
        people,
    )


if __name__ == "__main__":
    main()
