"""Add the Beklemede pocket to installed software workspaces.

Reuses the existing Beklemede state. Adds transitions, board columns,
profile actions and a notification copy of the Geliştirmede policy.
Does not rewrite titles, descriptions, assignees or other work item fields.
"""

from __future__ import annotations

import importlib.util
import json
import sys
import urllib.parse
from pathlib import Path

NEW_TRANSITIONS = (
    ("transition.waitDev", "Geliştirmede", "Beklemede", "Beklet", [], True),
    ("transition.waitTest", "Testte", "Beklemede", "Beklet", [], True),
    ("transition.resumeDev", "Beklemede", "Geliştirmede", "Geliştirmeye dön", ["assignee"], False),
    ("transition.resumeTest", "Beklemede", "Testte", "Teste dön", ["assignee"], False),
    ("transition.rejectWait", "Beklemede", "Reddedildi", "Reddet", [], True),
)
PROFILE_KEYS = [item[0] for item in NEW_TRANSITIONS]
STATE_NAMES = ("Yeni", "Geliştirmede", "Testte", "Beklemede", "Tamamlandı", "Reddedildi")


def load_api():
    path = Path(__file__).resolve().parents[1] / "izin" / "scripts" / "setup-abt-izin.py"
    spec = importlib.util.spec_from_file_location("izin_setup", path)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def ident(value):
    if isinstance(value, list):
        return ident(value[0]) if value else ""
    if isinstance(value, dict):
        return value.get("__dataId") or value.get("dataId") or value.get("id") or ""
    return "" if value is None else str(value)


def pages(api, access: str, dataset: str) -> list[dict]:
    rows = []
    skip = 0
    while True:
        _, payload = api.request(
            "GET",
            f"/data/api/v1/data/{dataset}?limit=200&skip={skip}&expand=false",
            access,
        )
        batch = api.items(payload)
        rows.extend(batch)
        if len(batch) < 200:
            return rows
        skip += 200


def pack_code(row: dict) -> str:
    install = row.get("packInstall")
    if isinstance(install, dict):
        return str(install.get("code") or "")
    return ""


def state_map(rows: list[dict]) -> dict[str, str]:
    found: dict[str, list[str]] = {}
    for row in rows:
        name = row.get("name")
        if name in STATE_NAMES:
            found.setdefault(name, []).append(ident(row))
    duplicates = {name: ids for name, ids in found.items() if len(ids) > 1}
    if duplicates:
        raise RuntimeError(f"durum adi birden fazla: { {name: len(ids) for name, ids in duplicates.items()} }")
    missing = [name for name in ("Geliştirmede", "Testte", "Beklemede", "Reddedildi") if name not in found]
    if missing:
        raise RuntimeError(f"durum yok: {missing}")
    return {name: ids[0] for name, ids in found.items()}


def ensure_transitions(flow: dict, states: dict[str, str]) -> list[dict]:
    current = list(flow.get("transitions") or [])
    keys = {step.get("transitionKey") for step in current}
    permissions = {"groups": []}
    for step in current:
        raw = step.get("permissions")
        if isinstance(raw, dict) and "groups" in raw:
            permissions = raw
            break
    order = max((int(step.get("order") or 0) for step in current), default=-1)
    added = 0
    for key, source, target, label, required, comment in NEW_TRANSITIONS:
        if key in keys:
            continue
        order += 1
        current.append({
            "transitionKey": key,
            "fromStateId": states[source],
            "toStateId": states[target],
            "label": label,
            "order": order,
            "requiredFields": required,
            "requireComment": comment,
            "permissions": permissions,
        })
        added += 1
    return current if added else []


def ensure_column(config: dict, states: dict[str, str]) -> dict | None:
    columns = list(config.get("columns") or [])
    waiting = states["Beklemede"]
    if any(ident(column.get("stateId")) == waiting for column in columns):
        return None
    column = {
        "stateId": waiting,
        "title": "Beklemede",
        "queryKey": "wi_board_column",
        "defaultTransitionKey": None,
    }
    test = states["Testte"]
    insert_at = len(columns)
    for index, item in enumerate(columns):
        if ident(item.get("stateId")) == test:
            insert_at = index + 1
            break
    columns.insert(insert_at, column)
    updated = dict(config)
    updated["columns"] = columns
    return updated


def ensure_actions(actions: list) -> list | None:
    keys = []
    objects = isinstance(actions[0], dict) if actions else True
    for action in actions:
        keys.append(action.get("transitionKey") if isinstance(action, dict) else action)
    missing = [key for key in PROFILE_KEYS if key not in keys]
    if not missing:
        return None
    order = max((int(action.get("order") or 0) for action in actions if isinstance(action, dict)), default=-1)
    updated = list(actions)
    for key in missing:
        order += 1
        updated.append({"transitionKey": key, "order": order} if objects else key)
    return updated


def policy_signature(row: dict) -> str:
    return json.dumps({
        "event": row.get("eventType"),
        "mail": row.get("emailTemplateKey"),
        "app": row.get("notificationTemplateKey"),
        "channels": row.get("channels"),
    }, ensure_ascii=False, sort_keys=True)


def business(row: dict) -> dict:
    return {key: value for key, value in row.items() if not str(key).startswith("_")}


def check(api, access: str, states: dict[str, str], workspaces: list[dict]) -> int:
    flows = pages(api, access, "op_state_flows")
    boards = pages(api, access, "op_boards")
    policies = pages(api, access, "op_notification_policies")
    bad = 0
    for workspace in workspaces:
        workspace_id = ident(workspace)
        flow = next(
            row for row in flows
            if ident(row.get("workspaceId")) == workspace_id
            and any(step.get("transitionKey") == "transition.waitDev" for step in row.get("transitions") or [])
        )
        steps = {
            step.get("transitionKey"): step
            for step in flow.get("transitions") or []
        }
        columns_ok = 0
        own_boards = [row for row in boards if ident(row.get("workspaceId")) == workspace_id]
        for board in own_boards:
            ids = [ident(column.get("stateId")) for column in (board.get("config") or {}).get("columns") or []]
            if states["Beklemede"] in ids and ids[ids.index(states["Beklemede"]) - 1] == states["Testte"]:
                columns_ok += 1
        own_policies = [row for row in policies if ident(row.get("workspaceId")) == workspace_id]
        dev = sum(1 for row in own_policies if ident(row.get("toStateId")) == states["Geliştirmede"] and not row.get("transitionKey"))
        hold = sum(1 for row in own_policies if ident(row.get("toStateId")) == states["Beklemede"])
        comment_ok = steps.get("transition.waitDev", {}).get("requireComment") is True and steps.get("transition.waitTest", {}).get("requireComment") is True
        if not comment_ok or columns_ok != len(own_boards) or len(steps) < 14:
            bad += 1
        print(
            f"{workspace.get('name')} gecis={len(steps)} not={comment_ok} "
            f"kolon={columns_ok}/{len(own_boards)} politika_dev={dev} politika_bekle={hold} toplam={len(own_policies)}"
        )
    print(f"hatali={bad}")
    return 1 if bad else 0


def main() -> int:
    stamp = len(sys.argv) > 1 and sys.argv[1] == "stamp"
    verify = len(sys.argv) > 1 and sys.argv[1] == "check"
    api = load_api()
    access = api.token()
    states = state_map(pages(api, access, "op_states"))
    workspaces = [row for row in pages(api, access, "op_workspaces") if pack_code(row) == "software"]
    if not workspaces:
        raise RuntimeError("yazilim calisma alani yok")
    flows = pages(api, access, "op_state_flows")
    boards = pages(api, access, "op_boards")
    profiles = pages(api, access, "op_profiles")
    policies = pages(api, access, "op_notification_policies")
    print(f"alan={len(workspaces)}")

    if verify:
        return check(api, access, states, workspaces)

    if stamp:
        for workspace in workspaces:
            install = dict(workspace.get("packInstall") or {})
            if install.get("version") == "1.7.0":
                continue
            install["version"] = "1.7.0"
            api.request(
                "PUT",
                f"/data/api/v1/data/op_workspaces/{ident(workspace)}",
                access,
                {"packInstall": install},
            )
        print("surum 1.7.0")
        return 0

    for workspace in workspaces:
        workspace_id = ident(workspace)
        name = workspace.get("name")
        flow_rows = [
            row for row in flows
            if ident(row.get("workspaceId")) == workspace_id
            and any(step.get("transitionKey") == "transition.test" for step in row.get("transitions") or [])
        ]
        if len(flow_rows) != 1:
            raise RuntimeError(f"{name} akis sayisi {len(flow_rows)}")
        flow = flow_rows[0]
        transitions = ensure_transitions(flow, states)
        if transitions:
            api.request(
                "PUT",
                f"/data/api/v1/data/op_state_flows/{ident(flow)}",
                access,
                {"transitions": transitions},
            )
        enabled = [ident(item) for item in workspace.get("enabledStateIds") or []]
        if states["Beklemede"] not in enabled:
            api.request(
                "PUT",
                f"/data/api/v1/data/op_workspaces/{workspace_id}",
                access,
                {"enabledStateIds": enabled + [states["Beklemede"]]},
            )
        board_count = 0
        for board in boards:
            if ident(board.get("workspaceId")) != workspace_id:
                continue
            config = board.get("config") if isinstance(board.get("config"), dict) else {}
            updated = ensure_column(config, states)
            if updated is None:
                continue
            api.request(
                "PUT",
                f"/data/api/v1/data/op_boards/{ident(board)}",
                access,
                {"config": updated},
            )
            board_count += 1
        profile_count = 0
        for profile in profiles:
            if ident(profile.get("workspaceId")) != workspace_id:
                continue
            actions = profile.get("actions") or []
            if not actions:
                continue
            updated = ensure_actions(actions)
            if updated is None:
                continue
            api.request(
                "PUT",
                f"/data/api/v1/data/op_profiles/{ident(profile)}",
                access,
                {"actions": updated},
            )
            profile_count += 1
        own_policies = [row for row in policies if ident(row.get("workspaceId")) == workspace_id]
        waiting_signatures = {
            policy_signature(row)
            for row in own_policies
            if ident(row.get("toStateId")) == states["Beklemede"]
        }
        policy_count = 0
        for policy in own_policies:
            if ident(policy.get("toStateId")) != states["Geliştirmede"]:
                continue
            if policy.get("transitionKey") or policy.get("fromStateId"):
                continue
            if policy_signature(policy) in waiting_signatures:
                continue
            body = business(policy)
            body.pop("dataId", None)
            body.pop("DataId", None)
            source_name = str(body.get("name") or "Geliştirmede")
            body["name"] = source_name.replace("Geliştirmede", "Beklemede") if "Geliştirmede" in source_name else f"{source_name} Beklemede"
            body["toStateId"] = states["Beklemede"]
            api.request("POST", "/data/api/v1/data/op_notification_policies", access, body)
            waiting_signatures.add(policy_signature(body))
            policy_count += 1
        _, reload = api.request(
            "POST",
            f"/operations/api/v1/workspaces/{workspace_id}/metadata-cache/reload",
            access,
            {},
        )
        print(
            f"{name} gecis={len(transitions)} pano={board_count} "
            f"profil={profile_count} bildirim={policy_count} onbellek={reload.get('keysRemoved') if isinstance(reload, dict) else reload}"
        )
    return 0


if __name__ == "__main__":
    try:
        raise SystemExit(main())
    except Exception as ex:
        print(f"HATA: {ex}", file=sys.stderr)
        raise SystemExit(1)
