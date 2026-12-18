#!/usr/bin/env python3
"""One-time bootstrap. The WireGuard private key and agent secret stay on this host."""
import hashlib
import ipaddress
import json
import os
from pathlib import Path
import re
import secrets
import subprocess
import sys
import urllib.error
import urllib.request

from agent import NETWORK, NoRedirect

ROOT = Path("/etc/vela-agent")


def post(site, route, code, body):
    req = urllib.request.Request(site + "/api/enroll" + route,
        data=json.dumps(body).encode(),
        headers={"Authorization": "Bearer " + code, "Content-Type": "application/json"})
    with urllib.request.build_opener(NoRedirect).open(req, timeout=20) as response:
        return json.load(response)


def check_routes(routes):
    for row in routes:
        dst = row.get("dst", "default")
        if dst not in ("default", "0.0.0.0/0") and ipaddress.ip_network(dst, strict=False).overlaps(NETWORK):
            raise SystemExit("Route overlaps 10.96.0.0/12. Use a dedicated VPS.")


def enroll(site, port, code, key):
    # Persist first. A dropped acknowledgement must never destroy the only credential.
    pending = ROOT / "env.pending"
    secret = secrets.token_hex(32)
    with pending.open("x") as out:
        out.write(f"VELA_URL={site}\nVELA_SECRET={secret}\n")
        out.flush()
        os.fsync(out.fileno())
    body = dict(publicKey=key, port=port, secretHash=hashlib.sha256(secret.encode()).hexdigest())
    try:
        ack = post(site, "", code, body)
    except urllib.error.HTTPError as err:
        if err.code in (400, 401, 409, 429):
            pending.unlink()
        raise
    if ack.get("port") != port or ack.get("publicKey") != key or not ack.get("id"):
        raise SystemExit("Unexpected response. Check the admin panel before retrying.")
    pending.replace(ROOT / "env")
    print("Registered gateway:", ack["id"])


def main():
    os.umask(0o077)
    action, site, value = sys.argv[1:]
    code = sys.stdin.readline().strip()
    port = int(value)
    if not (re.fullmatch(r"https://[a-zA-Z0-9.-]+(:[0-9]+)?", site)
            and re.fullmatch(r"[a-f0-9]{64}", code) and 1 <= port <= 65535):
        raise SystemExit("Invalid installation parameters.")
    if action == "check":
        check_routes(json.loads(subprocess.check_output(["ip", "-j", "-4", "route", "show", "table", "all"])))
        if post(site, "/check", code, {}).get("port") != port:
            raise SystemExit("Port mismatch.")
    elif action == "register":
        with (ROOT / "key").open("rb") as src:
            key = subprocess.check_output(["wg", "pubkey"], stdin=src, text=True).strip()
        enroll(site, port, code, key)
    else:
        raise SystemExit("Unknown operation.")


if __name__ == "__main__":
    try:
        main()
    except urllib.error.HTTPError as exc:
        raise SystemExit(f"Registration HTTP {exc.code}. Check the ticket and gateway list.") from None
    except (OSError, ValueError) as exc:
        raise SystemExit("Registration failed: " + type(exc).__name__ +
                         ". Check HTTPS, /etc/vela-agent/env.pending and the admin panel.") from None
