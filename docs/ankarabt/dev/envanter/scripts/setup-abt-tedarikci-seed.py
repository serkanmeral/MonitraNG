"""Seed a few supplier rows for the AnkaraBT inventory definitions.

Existing codes are left as they are. The password is read from the izin
setup script and is not printed.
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

ROWS = [
    {
        "kod": "TED-001",
        "unvan": "Kuzey Bilişim A.Ş.",
        "tedarikciTipi": "Malzeme",
        "vergiNo": "6110000001",
        "odemeVadesiGun": 30,
        "ilgiliKisi": "Deniz Acar",
        "email": "satis@kuzey-bilisim.example",
        "telefon": "+90 312 555 01 01",
        "webSitesi": "https://kuzey-bilisim.example",
        "ulke": "Türkiye",
        "sehir": "Ankara",
        "ilce": "Çankaya",
        "adres": "Mustafa Kemal Mah. Dumlupınar Blv. No:12",
        "notlar": "Dizüstü bilgisayar ve monitör.",
        "isActive": True,
    },
    {
        "kod": "TED-002",
        "unvan": "Hat Ağ Sistemleri Ltd. Şti.",
        "tedarikciTipi": "Malzeme",
        "vergiNo": "6110000002",
        "odemeVadesiGun": 45,
        "ilgiliKisi": "Ece Yıldız",
        "email": "siparis@hat-ag.example",
        "telefon": "+90 312 555 02 02",
        "ulke": "Türkiye",
        "sehir": "Ankara",
        "ilce": "Yenimahalle",
        "adres": "İvedik OSB 1474. Cad. No:8",
        "notlar": "Anahtar, erişim noktası ve kabin.",
        "isActive": True,
    },
    {
        "kod": "TED-003",
        "unvan": "Saha Servis Hizmetleri",
        "tedarikciTipi": "Hizmet",
        "vergiNo": "6110000003",
        "odemeVadesiGun": 15,
        "ilgiliKisi": "Kerem Usta",
        "email": "destek@saha-servis.example",
        "telefon": "+90 312 555 03 03",
        "ulke": "Türkiye",
        "sehir": "Ankara",
        "ilce": "Çankaya",
        "adres": "Çukurambar Mah. Öğretmenler Cad. No:4",
        "notlar": "Yerinde kurulum ve bakım.",
        "isActive": True,
    },
    {
        "kod": "TED-004",
        "unvan": "Kuzey Çevre Birimleri",
        "tedarikciTipi": "Malzeme",
        "anaTedarikciKod": "TED-001",
        "vergiNo": "6110000004",
        "odemeVadesiGun": 30,
        "ilgiliKisi": "Deniz Acar",
        "email": "cevre@kuzey-bilisim.example",
        "telefon": "+90 312 555 01 04",
        "ulke": "Türkiye",
        "sehir": "Ankara",
        "ilce": "Çankaya",
        "notlar": "Klavye, fare ve çanta. Kuzey Bilişim alt tedarikçisi.",
        "isActive": True,
    },
]


def existing_id(access: str, kod: str) -> str | None:
    filt = urllib.parse.quote(f"kod:eq:{kod}")
    rows = markalar.items(
        markalar.request("GET", f"/data/api/v1/data/tedarikciler?limit=1&filter={filt}", access)
    )
    return markalar.data_id(rows[0]) if rows else None


def main() -> None:
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    ids: dict[str, str] = {}
    for row in ROWS:
        kod = row["kod"]
        current = existing_id(access, kod)
        if current:
            ids[kod] = current
            print(f"var: {kod}")
            continue
        body = {key: value for key, value in row.items() if key != "anaTedarikciKod"}
        created = markalar.request("POST", "/data/api/v1/data/tedarikciler", access, body)
        created_row = created[0] if isinstance(created, list) else created
        row_id = markalar.data_id(created_row if isinstance(created_row, dict) else {})
        if not row_id:
            row_id = existing_id(access, kod)
        if not row_id:
            raise RuntimeError(f"Kayit kimligi okunamadi: {kod}")
        ids[kod] = row_id
        print(f"eklendi: {kod}")

    for row in ROWS:
        parent_kod = row.get("anaTedarikciKod")
        if not parent_kod:
            continue
        child_id = ids[row["kod"]]
        parent_id = ids.get(parent_kod) or existing_id(access, parent_kod)
        if not parent_id:
            raise RuntimeError(f"Ana tedarikci yok: {parent_kod}")
        markalar.request(
            "PUT",
            f"/data/api/v1/data/tedarikciler/{child_id}",
            access,
            {"anaTedarikciId": parent_id},
        )
        print(f"bag: {row['kod']} -> {parent_kod}")


if __name__ == "__main__":
    main()
