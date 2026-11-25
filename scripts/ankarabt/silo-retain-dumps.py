#!/usr/bin/env python3
"""Keep the newest offsite backup runs.

A run folder is {yyyy-MM-dd}/{HH-mm-ss}/. Older runs are deleted.
Objects that are not inside a dated run folder are left in place.
The retention key can list, read, and delete objects in the offsite bucket.
"""

import json
import os
import re
import subprocess
import sys
from collections import defaultdict

KEEP = int(os.environ.get("KEEP_RUNS", os.environ.get("KEEP_DUMPS", "10")))
CONTAINER = os.environ.get("SILO_CONTAINER", "silo-backup")
BUCKET = os.environ.get("OFFSITE_BUCKET", "offsite")
ENDPOINT = os.environ.get("SILO_ENDPOINT", "http://127.0.0.1:9000")
RUN_DATE = re.compile(r"^\d{4}-\d{2}-\d{2}$")
RUN_TIME = re.compile(r"^\d{2}-\d{2}-\d{2}$")


def run_mc(args):
    access = os.environ["MINIO_ACCESS_KEY"]
    secret = os.environ["MINIO_SECRET_KEY"]
    command = [
        "docker", "exec", "-i",
        "-e", "MINIO_ACCESS_KEY",
        "-e", "MINIO_SECRET_KEY",
        "-e", "SILO_ENDPOINT",
        CONTAINER,
        "sh", "-s",
    ]
    script = "mc alias set retain \"$SILO_ENDPOINT\" \"$MINIO_ACCESS_KEY\" \"$MINIO_SECRET_KEY\" >/dev/null\nmc " + " ".join(args) + "\n"
    completed = subprocess.run(
        command,
        input=script,
        text=True,
        capture_output=True,
        env={
            **os.environ,
            "MINIO_ACCESS_KEY": access,
            "MINIO_SECRET_KEY": secret,
            "SILO_ENDPOINT": ENDPOINT,
        },
    )
    if completed.returncode != 0:
        message = (completed.stderr or completed.stdout or "mc failed").strip()
        if args[:1] == ["ls"] and "exist" in message.lower():
            return ""
        raise RuntimeError(message)
    return completed.stdout


def list_objects():
    raw = run_mc(["ls", "--recursive", "--json", f"retain/{BUCKET}"])
    rows = []
    for line in raw.splitlines():
        line = line.strip()
        if not line.startswith("{"):
            continue
        item = json.loads(line)
        key = (item.get("key") or "").lstrip("/")
        if key and not key.endswith("/"):
            rows.append(key)
    return rows


def run_groups(keys):
    grouped = defaultdict(list)
    for key in keys:
        parts = key.split("/", 2)
        if len(parts) < 3:
            continue
        if RUN_DATE.fullmatch(parts[0]) and RUN_TIME.fullmatch(parts[1]):
            grouped[(parts[0], parts[1])].append(key)
    return grouped


def main():
    if KEEP < 1:
        raise SystemExit("KEEP_RUNS must be at least 1")

    grouped = run_groups(list_objects())
    runs = sorted(grouped, reverse=True)
    deleted = 0
    for run in runs[KEEP:]:
        for key in grouped[run]:
            run_mc(["rm", "--force", f"retain/{BUCKET}/{key}"])
            deleted += 1
        print(f"{run[0]}/{run[1]} deleted={len(grouped[run])}")
    print(f"runs_kept={min(len(runs), KEEP)} deleted_total={deleted}")


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"retain_failed {exc}", file=sys.stderr)
        raise SystemExit(1)
