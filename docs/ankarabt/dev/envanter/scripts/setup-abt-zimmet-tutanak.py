"""Seed the zimmet handover record template and its docx.

The password is read from the izin setup script and is not printed.
"""

from __future__ import annotations

import importlib.util
import json
from pathlib import Path
from xml.sax.saxutils import escape
from zipfile import ZIP_DEFLATED, ZipFile

HELPER = Path(__file__).resolve().parent / "setup-abt-markalar.py"
ROOT = Path(__file__).resolve().parents[4]
DOCX = ROOT / "odak" / "zimmet" / "templates" / "ZIMMET-TUTANAK-template-seed.docx"
CODE = "ZIMMET-TUTANAK"

spec = importlib.util.spec_from_file_location("abt_markalar", HELPER)
if spec is None or spec.loader is None:
    raise RuntimeError("Marka kurulum yardimcisi yuklenemedi")
markalar = importlib.util.module_from_spec(spec)
spec.loader.exec_module(markalar)

INK = "1F2937"
MUTED = "4B5563"
LINE = "D1D5DB"
WASH = "F3F4F6"


def paragraph(text: str, size: int, color: str, bold: bool, align: str, before: int, after: int) -> str:
    weight = "<w:b/><w:bCs/>" if bold else ""
    return (
        "<w:p><w:pPr>"
        f'<w:spacing w:before="{before}" w:after="{after}"/>'
        f'<w:jc w:val="{align}"/></w:pPr><w:r><w:rPr>'
        '<w:rFonts w:ascii="Calibri" w:hAnsi="Calibri" w:cs="Calibri"/>'
        f"{weight}<w:color w:val=\"{color}\"/>"
        f'<w:sz w:val="{size}"/><w:szCs w:val="{size}"/></w:rPr>'
        f'<w:t xml:space="preserve">{escape(text)}</w:t></w:r></w:p>'
    )


def borders() -> str:
    edge = f'<w:top w:val="single" w:sz="4" w:space="0" w:color="{LINE}"/>'
    return (
        "<w:tblBorders>"
        + edge
        + edge.replace("top", "left")
        + edge.replace("top", "bottom")
        + edge.replace("top", "right")
        + edge.replace("top", "insideH")
        + edge.replace("top", "insideV")
        + "</w:tblBorders>"
    )


def table(widths: list[int], rows: str) -> str:
    total = sum(widths)
    grid = "".join(f'<w:gridCol w:w="{width}"/>' for width in widths)
    return (
        "<w:tbl><w:tblPr>"
        f'<w:tblW w:w="{total}" w:type="dxa"/>'
        '<w:tblLayout w:type="fixed"/>'
        + borders()
        + "<w:tblCellMar>"
        '<w:top w:w="40" w:type="dxa"/>'
        '<w:left w:w="80" w:type="dxa"/>'
        '<w:bottom w:w="40" w:type="dxa"/>'
        '<w:right w:w="80" w:type="dxa"/>'
        "</w:tblCellMar></w:tblPr><w:tblGrid>"
        + grid
        + "</w:tblGrid>"
        + rows
        + "</w:tbl>"
    )


def cell(width: int, text: str, *, header: bool = False, fill: str = "") -> str:
    return cell_lines(width, [text], header=header, fill=fill)


def cell_lines(width: int, lines: list[str], *, header: bool = False, fill: str = "") -> str:
    shade = f'<w:shd w:val="clear" w:color="auto" w:fill="{fill}"/>' if fill else ""
    body = "".join(
        paragraph(text, 16 if header else 18, MUTED if header else INK, header, "left", 20, 20)
        for text in lines
    )
    return (
        "<w:tc><w:tcPr>"
        f'<w:tcW w:w="{width}" w:type="dxa"/>'
        + shade
        + '<w:vAlign w:val="center"/></w:tcPr>'
        + body
        + "</w:tc>"
    )


def row(widths: list[int], values: list[str], *, header: bool = False, fill: str = "") -> str:
    cells = "".join(cell(width, value, header=header, fill=fill) for width, value in zip(widths, values, strict=True))
    return f"<w:tr>{cells}</w:tr>"


def field_table() -> str:
    widths = [2200, 6116]
    pairs = [
        ("Fiş no", "{{fisNo}}"),
        ("Tarih", "{{tarih}}"),
        ("Personel", "{{personel}}"),
        ("Teslim notu", "{{teslimNotu}}"),
        ("Teslim eden", "{{teslimEden}}"),
    ]
    rows = "".join(
        row(widths, [label, token], fill=WASH if index % 2 == 0 else "")
        for index, (label, token) in enumerate(pairs)
    )
    return table(widths, rows)


def line_table() -> str:
    widths = [1900, 1400, 2100, 1500, 1416]
    headers = ["Ürün", "Demirbaş no", "Seri no", "Raf", "Durum"]
    header_row = row(widths, headers, header=True, fill=WASH)
    data_row = (
        "<w:tr>"
        + cell_lines(widths[0], ["{{satirlar.urunTuru}}", "{{satirlar.marka}} {{satirlar.model}}"])
        + cell(widths[1], "{{satirlar.demirbasNo}}")
        + cell(widths[2], "{{satirlar.seriNo}}")
        + cell(widths[3], "{{satirlar.raf}}")
        + cell_lines(widths[4], ["{{satirlar.fizikiDurum}}", "{{satirlar.durumNotu}}"])
        + "</w:tr>"
    )
    return table(widths, header_row + data_row)


def build_docx(path: Path) -> None:
    body = (
        paragraph("Zimmet Tutanağı", 40, INK, True, "center", 0, 80)
        + paragraph("Bu tutanak, aşağıdaki personelin teslim aldığı demirbaşları gösterir. İmzalar ayrı sayfada alınır.", 22, MUTED, False, "center", 0, 240)
        + field_table()
        + paragraph("Teslim edilen demirbaşlar", 24, INK, True, "left", 280, 80)
        + line_table()
    )
    document = (
        '<?xml version="1.0" encoding="UTF-8" standalone="yes"?>'
        '<w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"><w:body>'
        + body
        + '<w:sectPr><w:pgSz w:w="11910" w:h="16840"/>'
        '<w:pgMar w:top="1440" w:right="1797" w:bottom="1440" w:left="1797" w:header="709" w:footer="658" w:gutter="0"/>'
        "</w:sectPr></w:body></w:document>"
    )
    content_types = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
  <Default Extension="xml" ContentType="application/xml"/>
  <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
</Types>"""
    rels = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
</Relationships>"""
    document_rels = """<?xml version="1.0" encoding="UTF-8" standalone="yes"?>
<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
</Relationships>"""
    path.parent.mkdir(parents=True, exist_ok=True)
    with ZipFile(path, "w", ZIP_DEFLATED) as archive:
        archive.writestr("[Content_Types].xml", content_types)
        archive.writestr("_rels/.rels", rels)
        archive.writestr("word/document.xml", document)
        archive.writestr("word/_rels/document.xml.rels", document_rels)


def nodes(payload) -> list:
    if isinstance(payload, list):
        return payload
    if isinstance(payload, dict):
        for key in ("items", "data", "children"):
            value = payload.get(key)
            if isinstance(value, list):
                return value
    return []


def category_id(access: str, parent_id: str | None, name: str, description: str) -> str:
    tree = nodes(markalar.request("GET", "/documents/api/v1/template-categories/tree", access))
    found = None
    if parent_id:
        def walk(items: list) -> dict | None:
            for item in items:
                if str(item.get("id") or "") == parent_id:
                    for child in item.get("children") or []:
                        if child.get("name") == name:
                            return child
                nested = walk(item.get("children") or [])
                if nested:
                    return nested
            return None
        found = walk(tree)
    else:
        found = next((item for item in tree if item.get("name") == name), None)
    if found and found.get("id"):
        print(f"kategori var: {name}")
        return str(found["id"])
    body = {"name": name, "description": description}
    if parent_id:
        body["parentId"] = parent_id
    created = markalar.request("POST", "/documents/api/v1/template-categories", access, body)
    row = created if isinstance(created, dict) else {}
    identifier = str(row.get("id") or row.get("__dataId") or "")
    if not identifier and isinstance(row.get("data"), dict):
        identifier = str(row["data"].get("id") or "")
    if not identifier:
        raise RuntimeError(f"Kategori acilamadi: {name}")
    print(f"kategori acildi: {name}")
    return identifier


def template_ids(access: str) -> list[str]:
    listed = markalar.request("GET", "/documents/api/v1/templates", access)
    found = []
    for item in nodes(listed):
        code = str(item.get("code") or "").upper()
        name = str(item.get("name") or "")
        if code == CODE or name == "Zimmet Tutanağı":
            identifier = str(item.get("id") or "")
            if identifier:
                found.append(identifier)
    return found


def main() -> None:
    build_docx(DOCX)
    token_payload = markalar.request(
        "POST",
        "/keeper/api/auth/token",
        body={"username": "abt_admin", "password": markalar.password(), "domain": "abt"},
    )
    access = token_payload.get("accessToken") if isinstance(token_payload, dict) else None
    if not access:
        raise RuntimeError("Token alinamadi")

    parent = category_id(access, None, "Envanter", "Zimmet ve envanter belge şablonları")
    category = category_id(access, parent, "Tutanaklar", "Zimmet teslim tutanağı")
    for existing in template_ids(access):
        markalar.request("DELETE", f"/documents/api/v1/templates/{existing}", access)
        print(f"eski sablon silindi: {existing}")

    content = DOCX.read_bytes()
    created = markalar.request(
        "POST",
        "/documents/api/v1/templates/from-reference",
        access,
        {
            "categoryId": category,
            "name": "Zimmet Tutanağı",
            "description": "Teslim fişindeki personel ve demirbaş satırlarından üretilen tutanak.",
            "content": __import__("base64").b64encode(content).decode("ascii"),
            "fileName": DOCX.name,
            "size": len(content),
        },
    )
    row = created if isinstance(created, dict) else {}
    template_id = str(row.get("id") or "")
    if not template_id and isinstance(row.get("data"), dict):
        template_id = str(row["data"].get("id") or "")
    if not template_id:
        raise RuntimeError(f"Sablon kimligi okunamadi: {json.dumps(row, ensure_ascii=False)[:400]}")

    markalar.request(
        "PUT",
        f"/documents/api/v1/templates/{template_id}/metadata",
        access,
        {"name": "Zimmet Tutanağı", "code": CODE},
    )
    markalar.request(
        "PUT",
        f"/documents/api/v1/templates/{template_id}/parameters",
        access,
        {
            "parameters": [
                {"key": "fisNo", "label": "Fiş no", "dataType": "text", "valueSourceMode": "manual"},
                {"key": "tarih", "label": "Tarih", "dataType": "text", "valueSourceMode": "manual"},
                {"key": "personel", "label": "Personel", "dataType": "text", "valueSourceMode": "manual"},
                {"key": "teslimNotu", "label": "Teslim notu", "dataType": "text", "valueSourceMode": "manual"},
                {"key": "teslimEden", "label": "Teslim eden", "dataType": "text", "valueSourceMode": "manual"},
                {
                    "key": "satirlar",
                    "label": "Demirbaş satırları",
                    "dataType": "table",
                    "kind": "table",
                    "valueSourceMode": "manual",
                    "docBinding": {
                        "regionKind": "table",
                        "tableIndex": 1,
                        "headerRowIndex": 0,
                        "templateRowIndex": 1,
                    },
                },
            ]
        },
    )
    markalar.request(
        "PUT",
        f"/documents/api/v1/templates/{template_id}/letterhead",
        access,
        {"letterhead": {"enabled": False}},
    )
    markalar.request(
        "PUT",
        f"/documents/api/v1/templates/{template_id}/footer",
        access,
        {"footer": {"enabled": False}},
    )
    markalar.request("POST", f"/documents/api/v1/templates/{template_id}/publish", access)
    print(f"sablon yayinlandi: {CODE} {template_id}")


if __name__ == "__main__":
    main()
