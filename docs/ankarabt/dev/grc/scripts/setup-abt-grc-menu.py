"""Rewrite GRC side-menu rows as a GRC header tree.

Reads and writes @side_menu. Default target is the local Docker Desktop gateway.
"""

from __future__ import annotations

import importlib.util
import os
from pathlib import Path

HERE = Path(__file__).resolve().parent
CORE = HERE / "setup-abt-grc.py"
MENU = HERE / "grc_menu.py"

core_spec = importlib.util.spec_from_file_location("grc_core", CORE)
if core_spec is None or core_spec.loader is None:
    raise RuntimeError("GRC-0 kurulum betigi yok")
core = importlib.util.module_from_spec(core_spec)
core_spec.loader.exec_module(core)

menu_spec = importlib.util.spec_from_file_location("grc_menu", MENU)
if menu_spec is None or menu_spec.loader is None:
    raise RuntimeError("GRC menu betigi yok")
menu = importlib.util.module_from_spec(menu_spec)
menu_spec.loader.exec_module(menu)

BASE_URL = os.environ.get("GRC_BASE_URL", core.BASE_URL).rstrip("/")
core.BASE_URL = BASE_URL


def main() -> int:
    access = core.token()
    menu.install_grc_menu(core, access)
    print("GRC menu kurulumu bitti.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
