"""Write the GRC side-menu tree into @side_menu.

The sidebar reads these rows. Nothing here is hardcoded in the UI.
"""

from __future__ import annotations

FULL = {"view": True, "create": True, "update": True, "delete": True, "export": True}
EDIT = {"view": True, "create": True, "update": True, "delete": False, "export": True}
VIEW = {"view": True, "create": False, "update": False, "delete": False, "export": True}
MINE_EDIT = {"view": True, "create": False, "update": True, "delete": False, "export": False}

IC_SEE = {"admins": FULL, "Yonetim": FULL, "GRC İç Kontrol": EDIT}
IC_MINE = dict(IC_SEE)
IC_MINE["Abt Calisan"] = MINE_EDIT
IC_APPROVE = {
    "admins": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "Yonetim": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "GRC İç Kontrol": {"view": True, "create": False, "update": True, "delete": False, "export": True},
    "Abt Calisan": MINE_EDIT,
}
ID_SEE = {"admins": FULL, "Yonetim": FULL, "GRC İç Denetim": EDIT}
ID_MINE = dict(ID_SEE)
ID_MINE["Abt Calisan"] = MINE_EDIT
RISK_SEE = {"admins": FULL, "Yonetim": FULL, "GRC Risk": EDIT}
RISK_MINE = dict(RISK_SEE)
RISK_MINE["Abt Calisan"] = MINE_EDIT
RISK_APPROVE = dict(RISK_SEE)
RISK_APPROVE["Abt Calisan"] = MINE_EDIT
KVKK_SEE = {"admins": FULL, "Yonetim": FULL, "GRC KVKK": EDIT, "GRC Uyum": {"view": True, "create": False, "update": True, "delete": False, "export": True}}
KVKK_MINE = dict(KVKK_SEE)
KVKK_MINE["Abt Calisan"] = {"view": True, "create": True, "update": True, "delete": False, "export": False}
AI_VIEW = {"view": True, "create": False, "update": False, "delete": False, "export": False}

HEADER_PERMS = {
    "admins": FULL,
    "Yonetim": FULL,
    "GRC İç Kontrol": VIEW,
    "GRC İç Denetim": VIEW,
    "GRC Risk": VIEW,
    "GRC KVKK": VIEW,
    "GRC Uyum": VIEW,
    "GRC İç Kontrol AI": AI_VIEW,
    "Abt Calisan": VIEW,
}
TANIM_PERMS = {
    "admins": FULL,
    "Yonetim": FULL,
    "GRC İç Kontrol": EDIT,
    "GRC İç Denetim": EDIT,
    "GRC Risk": EDIT,
    "GRC KVKK": EDIT,
    "GRC Uyum": VIEW,
}
IC_CORE = dict(IC_SEE)
IC_CORE["GRC İç Kontrol AI"] = AI_VIEW

OLD_TANIMLAR = (
    "grc.ic.tanimlar",
    "grc.id.tanimlar",
    "grc.risk.tanimlar",
    "grc.kvkk.tanimlar",
)


def upsert_menu(core, access: str, body: dict) -> str:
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


def header_body() -> dict:
    return {
        "order": 32,
        "itemType": "header",
        "level": 0,
        "parentId": None,
        "pageType": "user",
        "pageCode": "grc",
        "header": "GRC",
        "title": "GRC",
        "icon": "ShieldCheckIcon",
        "iconType": "tabler",
        "to": "",
        "type": "internal",
        "disabled": False,
        "permissions": {"groups": HEADER_PERMS},
    }


def group_body(page_code: str, title: str, icon: str, order: int, parent_id: str, permissions: dict) -> dict:
    return {
        "order": order,
        "itemType": "item",
        "level": 1,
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


def leaf_body(page_code: str, title: str, to: str, icon: str, order: int, parent_id: str, level: int, permissions: dict) -> dict:
    body = group_body(page_code, title, icon, order, parent_id, permissions)
    body["level"] = level
    body["to"] = to
    return body


def disable_old_tanimlar(core, access: str) -> None:
    for page_code in OLD_TANIMLAR:
        existing = core.find_by(access, "@side_menu", "pageCode", page_code)
        row_id = core.data_id(existing)
        if not row_id:
            continue
        core.request("DELETE", f"/data/api/v1/data/@side_menu/{row_id}", access)
        print(f"menu silindi: {page_code}")


def install_grc_menu(core, access: str) -> None:
    header_id = upsert_menu(core, access, header_body())
    groups = [
        ("grc.group.ic", "İç kontrol", "ShieldCheckIcon", 1, IC_CORE),
        ("grc.group.id", "İç denetim", "ClipboardCheckIcon", 2, ID_SEE),
        ("grc.group.risk", "Risk", "AlertTriangleIcon", 3, RISK_SEE),
        ("grc.group.kvkk", "KVKK", "LockIcon", 4, KVKK_SEE),
    ]
    group_ids = {}
    for page_code, title, icon, order, permissions in groups:
        group_ids[page_code] = upsert_menu(core, access, group_body(page_code, title, icon, order, header_id, permissions))

    pages = [
        ("grc.ic.dashboard", "İç kontrol özeti", "/apps/grc/ic/dashboard", "ChartBarIcon", 1, group_ids["grc.group.ic"], IC_SEE),
        ("grc.ic.surecler", "Süreçler", "/apps/grc/ic/surecler", "SitemapIcon", 2, group_ids["grc.group.ic"], IC_CORE),
        ("grc.ic.kontroller", "Kontroller", "/apps/grc/ic/kontroller", "CheckboxIcon", 3, group_ids["grc.group.ic"], IC_CORE),
        ("grc.ic.bulgular", "Bulgular", "/apps/grc/ic", "AlertTriangleIcon", 4, group_ids["grc.group.ic"], IC_SEE),
        ("grc.ic.bulgularim", "Bulgularım", "/apps/grc/ic/bulgularim", "UserIcon", 5, group_ids["grc.group.ic"], IC_MINE),
        ("grc.ic.onay", "Kapanış onayları", "/apps/grc/ic/onay", "ChecklistIcon", 6, group_ids["grc.group.ic"], IC_APPROVE),
        ("grc.ic.takvim", "Takvim", "/apps/grc/ic/takvim", "CalendarIcon", 7, group_ids["grc.group.ic"], IC_MINE),
        ("grc.ic.rapor", "Dönem raporu", "/apps/grc/ic/rapor", "ReportIcon", 8, group_ids["grc.group.ic"], IC_SEE),
        ("grc.id.dashboard", "İç denetim özeti", "/apps/grc/id/dashboard", "ChartBarIcon", 1, group_ids["grc.group.id"], ID_SEE),
        ("grc.id.bulgular", "Denetim bulguları", "/apps/grc/id", "AlertTriangleIcon", 2, group_ids["grc.group.id"], ID_SEE),
        ("grc.id.bulgularim", "Denetim bulgularım", "/apps/grc/id/bulgularim", "UserIcon", 3, group_ids["grc.group.id"], ID_MINE),
        ("grc.id.onay", "Denetim kapanış onayları", "/apps/grc/id/onay", "ChecklistIcon", 4, group_ids["grc.group.id"], ID_SEE),
        ("grc.id.takvim", "Denetim takvimi", "/apps/grc/id/takvim", "CalendarIcon", 5, group_ids["grc.group.id"], ID_MINE),
        ("grc.id.rapor", "Dönem raporu", "/apps/grc/id/rapor", "ReportIcon", 6, group_ids["grc.group.id"], ID_SEE),
        ("grc.risk.dashboard", "Risk özeti", "/apps/grc/risk/dashboard", "ChartBarIcon", 1, group_ids["grc.group.risk"], RISK_SEE),
        ("grc.risk.liste", "Riskler", "/apps/grc/risk", "AlertTriangleIcon", 2, group_ids["grc.group.risk"], RISK_SEE),
        ("grc.risk.risklerim", "Risklerim", "/apps/grc/risk/risklerim", "UserIcon", 3, group_ids["grc.group.risk"], RISK_MINE),
        ("grc.risk.onay", "Risk onayları", "/apps/grc/risk/onay", "ChecklistIcon", 4, group_ids["grc.group.risk"], RISK_APPROVE),
        ("grc.kvkk.rapor", "KVKK özeti", "/apps/grc/kvkk/rapor", "ChartBarIcon", 1, group_ids["grc.group.kvkk"], KVKK_SEE),
        ("grc.kvkk.faaliyetler", "Faaliyetler", "/apps/grc/kvkk", "ClipboardListIcon", 2, group_ids["grc.group.kvkk"], KVKK_MINE),
        ("grc.kvkk.envanterim", "Envanterim", "/apps/grc/kvkk/envanterim", "UserIcon", 3, group_ids["grc.group.kvkk"], KVKK_MINE),
        ("grc.kvkk.aktarimlar", "Aktarımlar", "/apps/grc/kvkk/aktarimlar", "ArrowsExchangeIcon", 4, group_ids["grc.group.kvkk"], KVKK_SEE),
    ]
    for page_code, title, to, icon, order, parent_id, permissions in pages:
        upsert_menu(core, access, leaf_body(page_code, title, to, icon, order, parent_id, 2, permissions))

    upsert_menu(
        core,
        access,
        leaf_body("grc.tanimlar", "Tanımlamalar", "/apps/grc/tanimlar", "SettingsIcon", 5, header_id, 1, TANIM_PERMS),
    )
    disable_old_tanimlar(core, access)
