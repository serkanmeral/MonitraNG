"""Seed two goods receipts from the live AnkaraBT definitions.

One slip is already stocked. One stays a draft so Stoğa al can be tried.
Existing invoice numbers are left as they are. The password is not printed.
"""

from __future__ import annotations

import importlib.util
import urllib.parse
from datetime import datetime
from pathlib import Path

HELPER = Path(__file__).resolve().parent / "setup-abt-markalar.py"
spec = importlib.util.spec_from_file_location("abt_markalar", HELPER)
if spec is None or spec.loader is None:
    raise RuntimeError("Marka kurulum yardimcisi yuklenemedi")
markalar = importlib.util.module_from_spec(spec)
spec.loader.exec_module(markalar)

DEPOT = "DEP-ANA"
SHELVES = {"laptop": "A-01", "monitor": "A-02", "accessory": "B-01"}


def rows(access: str, dataset: str, query: str = "") -> list[dict]:
    path = f"/data/api/v1/data/{dataset}?limit=200&expand=false"
    if query:
        path += "&filter=" + urllib.parse.quote(query)
    return markalar.items(markalar.request("GET", path, access))


def by_code(access: str, dataset: str, code: str) -> dict:
    found = rows(access, dataset, f"kod:eq:{code}")
    if not found:
        raise RuntimeError(f"Kayit yok: {dataset} {code}")
    return found[0]


def find_invoice(access: str, invoice: str) -> dict | None:
    found = rows(access, "zimmet_giris_fisleri", f"faturaNo:eq:{invoice}")
    return found[0] if found else None


def add_months(iso_date: str, months: int) -> str | None:
    if months <= 0:
        return None
    start = datetime.fromisoformat(iso_date.replace("Z", "+00:00"))
    month_index = start.month - 1 + months
    year = start.year + month_index // 12
    month = month_index % 12 + 1
    day = min(start.day, 28)
    return start.replace(year=year, month=month, day=day).isoformat().replace("+00:00", "Z")


def stock_line(access: str, slip: dict, line: dict, product: dict, group: dict) -> None:
    if line.get("demirbasId"):
        print(f"  satir bagli: {product.get('kod')}")
        return
    serial = str(line.get("seriNo") or "").strip()
    if group.get("trackBySerial") and not serial:
        raise RuntimeError(f"Seri no gerekli: {product.get('kod')}")
    asset_id = ""
    if serial:
        found = rows(access, "zimmet_demirbaslar", f"seriNo:eq:{serial}")
        if found:
            asset_id = markalar.data_id(found[0]) or ""
    if not asset_id:
        warranty = add_months(str(slip["tarih"]), int(product.get("varsayilanGarantiAy") or 0))
        asset = {
            "katalogUrunId": product["__dataId"],
            "urunGrubuId": product.get("urunGrubuId"),
            "markaId": product.get("markaId"),
            "model": product.get("model"),
            "durum": "depoda",
            "depoId": slip.get("depoId"),
            "lokasyonId": line.get("lokasyonId"),
            "girisTarihi": slip["tarih"],
            "tedarikciId": slip.get("tedarikciId"),
            "girisRef": slip.get("no"),
        }
        if serial:
            asset["seriNo"] = serial
        if warranty:
            asset["garantiBitis"] = warranty
        created = markalar.request("POST", "/data/api/v1/data/zimmet_demirbaslar", access, asset)
        asset_id = created_id(created) or ""
        if not asset_id and serial:
            found = rows(access, "zimmet_demirbaslar", f"seriNo:eq:{serial}")
            if found:
                asset_id = markalar.data_id(found[0]) or ""
    if not asset_id:
        raise RuntimeError(f"Demirbas kimligi okunamadi: {product.get('kod')}")
    markalar.request(
        "PUT",
        f"/data/api/v1/data/zimmet_giris_satirlari/{line['__dataId']}",
        access,
        {"demirbasId": asset_id},
    )
    markalar.request(
        "POST",
        "/data/api/v1/data/zimmet_demirbas_hareketleri",
        access,
        {
            "demirbasId": asset_id,
            "olay": "depoya_girdi",
            "tarih": slip["tarih"],
            "depoId": slip.get("depoId"),
            "lokasyonId": line.get("lokasyonId"),
            "isRef": slip.get("no"),
        },
    )
    print(f"  stoklandi: {product.get('kod')} -> {asset_id}")


def created_id(payload: object) -> str | None:
    row: object = payload[0] if isinstance(payload, list) and payload else payload
    if not isinstance(row, dict):
        return None
    for key in ("data", "Data"):
        nested = row.get(key)
        if isinstance(nested, dict):
            found = markalar.data_id(nested)
            if found:
                return found
        if isinstance(nested, list) and nested and isinstance(nested[0], dict):
            found = markalar.data_id(nested[0])
            if found:
                return found
    return markalar.data_id(row)


def ensure_lines(access: str, slip_id: str, spec: dict, products: dict, shelves: dict) -> None:
    current = rows(access, "zimmet_giris_satirlari", f"fisId:eq:{slip_id}")
    present = {line.get("katalogUrunId") for line in current}
    for line in spec["lines"]:
        product = products[line["product"]]
        if product["__dataId"] in present:
            continue
        body = {
            "fisId": slip_id,
            "katalogUrunId": product["__dataId"],
            "lokasyonId": shelves[line["shelf"]]["__dataId"],
        }
        if line.get("seriNo"):
            body["seriNo"] = line["seriNo"]
        markalar.request("POST", "/data/api/v1/data/zimmet_giris_satirlari", access, body)
        print(f"  satir eklendi: {line['product']}")


def fill_serials(access: str, slip_id: str, spec: dict, products: dict) -> None:
    current = rows(access, "zimmet_giris_satirlari", f"fisId:eq:{slip_id}")
    by_product = {line.get("katalogUrunId"): line for line in current}
    for line in spec["lines"]:
        serial = str(line.get("seriNo") or "").strip()
        if not serial:
            continue
        product = products[line["product"]]
        row = by_product.get(product["__dataId"])
        if not row or str(row.get("seriNo") or "").strip() == serial:
            continue
        markalar.request(
            "PUT",
            f"/data/api/v1/data/zimmet_giris_satirlari/{row['__dataId']}",
            access,
            {"seriNo": serial},
        )
        print(f"  seri no: {line['product']} -> {serial}")


def ensure_slip(access: str, spec: dict, products: dict, groups: dict, shelves: dict) -> None:
    existing = find_invoice(access, spec["faturaNo"])
    if existing and str(existing.get("durum")) == "stoklandi":
        print(f"fis var ve stoklu: {spec['faturaNo']} {existing.get('no')}")
        return
    if existing and not spec["stock"]:
        fill_serials(access, markalar.data_id(existing) or "", spec, products)
        print(f"taslak var: {spec['faturaNo']} {existing.get('no')}")
        return

    slip_id = markalar.data_id(existing or {})
    if not slip_id:
        created = markalar.request(
            "POST",
            "/data/api/v1/data/zimmet_giris_fisleri",
            access,
            {
                "tarih": spec["tarih"],
                "tedarikciId": spec["supplierId"],
                "faturaNo": spec["faturaNo"],
                "depoId": spec["depotId"],
                "durum": "taslak",
                "notlar": spec["notlar"],
            },
        )
        slip_id = created_id(created) or markalar.data_id(find_invoice(access, spec["faturaNo"]) or {})
        if not slip_id:
            raise RuntimeError(f"Fis kimligi okunamadi: {spec['faturaNo']}")
        print(f"fis acildi: {spec['faturaNo']}")

    ensure_lines(access, slip_id, spec, products, shelves)
    if not spec["stock"]:
        return

    slip = markalar.request("GET", f"/data/api/v1/data/zimmet_giris_fisleri/{slip_id}?expand=false", access)
    if isinstance(slip, list):
        slip = slip[0]
    line_rows = rows(access, "zimmet_giris_satirlari", f"fisId:eq:{slip_id}")
    for line in line_rows:
        product = next(item for item in products.values() if item["__dataId"] == line.get("katalogUrunId"))
        group = groups[product["urunGrubuId"]]
        stock_line(access, slip, line, product, group)
    markalar.request(
        "PUT",
        f"/data/api/v1/data/zimmet_giris_fisleri/{slip_id}",
        access,
        {"durum": "stoklandi", "depoId": spec["depotId"]},
    )
    print(f"fis stoklandi: {slip.get('no')} {spec['faturaNo']}")


def main() -> None:
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    depot = by_code(access, "zimmet_depolar", DEPOT)
    shelves = {code: by_code(access, "zimmet_depo_lokasyonlari", code) for code in SHELVES.values()}
    suppliers = {
        "TED-001": by_code(access, "tedarikciler", "TED-001"),
        "TED-004": by_code(access, "tedarikciler", "TED-004"),
    }
    products = {
        code: by_code(access, "zimmet_urunler", code)
        for code in ("PRD-DELL-5520", "PRD-DELL-U2722D", "PRD-LOG-MX", "PRD-LENOVO-BAG")
    }
    groups = {row["__dataId"]: row for row in rows(access, "zimmet_urun_gruplari")}

    ensure_slip(
        access,
        {
            "faturaNo": "FTR-2026-1202",
            "tarih": "2026-12-02T06:00:00.000Z",
            "supplierId": suppliers["TED-001"]["__dataId"],
            "depotId": depot["__dataId"],
            "notlar": "Kuzey Bilişim Aralık alımı. Ana IT deposuna, laptop ve monitör raflarına.",
            "stock": True,
            "lines": [
                {"product": "PRD-DELL-5520", "seriNo": "ABT26-5520-0142", "shelf": "A-01"},
                {"product": "PRD-DELL-U2722D", "seriNo": "ABT26-U2722D-0088", "shelf": "A-02"},
            ],
        },
        products,
        groups,
        shelves,
    )
    ensure_slip(
        access,
        {
            "faturaNo": "FTR-2026-1209",
            "tarih": "2026-12-09T06:00:00.000Z",
            "supplierId": suppliers["TED-004"]["__dataId"],
            "depotId": depot["__dataId"],
            "notlar": "Kuzey Çevre Birimleri. Taslak. Stoğa al ile aksesuar rafına indirilir.",
            "stock": False,
            "lines": [
                {"product": "PRD-LOG-MX", "seriNo": "ABT26-MX3S-0031", "shelf": "B-01"},
                {"product": "PRD-LENOVO-BAG", "seriNo": "ABT26-BAG-0074", "shelf": "B-01"},
            ],
        },
        products,
        groups,
        shelves,
    )


if __name__ == "__main__":
    main()
