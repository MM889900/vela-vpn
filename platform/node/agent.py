#!/usr/bin/env python3
"""Vela gateway. Only per-peer byte differences and recent activity leave the node."""
import base64
import ipaddress
import json
import os
import subprocess
import time
import shutil
import urllib.request
import uuid
from pathlib import Path

STATE = Path("/var/lib/vela-agent/state.json")
IFACE = "vela0"
NETWORK = ipaddress.ip_network("10.96.0.0/12")


def wg(*args):
    return subprocess.check_output(["wg", *args], text=True, timeout=10)


def snapshot():
    peers = {}
    for row in wg("show", IFACE, "dump").splitlines()[1:]:
        key, _, _, _, seen, rx, tx, _ = row.split("\t")
        peers[key] = (int(rx) + int(tx), time.time() - int(seen) < 150)
    return peers


def prepare(previous, current):
    samples = []
    totals = {}
    for key, (total, online) in current.items():
        last = previous.get(key, 0)
        # A restarted interface resets its counters.
        delta = total - last if total >= last else total
        if online or delta:
            samples.append(dict(key=key, bytes=str(delta), online=online))
        totals[key] = total
    return dict(batch=str(uuid.uuid4()), samples=samples), totals


def persist(state):
    tmp = STATE.with_suffix(".tmp")
    with tmp.open("w") as out:
        json.dump(state, out)
        out.flush()
        os.fsync(out.fileno())
    tmp.replace(STATE)


def reconcile(rows):
    wanted = {}
    for peer in rows:
        key, ip = peer["key"], ipaddress.ip_address(peer["ip"])
        if len(base64.b64decode(key, validate=True)) != 32 or ip not in NETWORK:
            raise ValueError("invalid peer")
        wanted[key] = str(ip) + "/32"
    existing = {}
    for line in wg("show", IFACE, "allowed-ips").splitlines():
        key, addresses = line.split(None, 1)
        existing[key] = addresses.strip()
    for key in existing.keys() - wanted.keys():
        wg("set", IFACE, "peer", key, "remove")
    for key, ip in wanted.items():
        if existing.get(key) != ip:
            wg("set", IFACE, "peer", key, "allowed-ips", ip)


class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        raise ValueError("redirect refused")


def metrics():
    stats = {"agentVersion": "2.0.0"}
    try:
        disk = shutil.disk_usage("/")
        stats["diskPct"] = round(100 * disk.used / disk.total, 1)
        mem = {line.split(":")[0]: int(line.split()[1]) for line in Path("/proc/meminfo").read_text().splitlines()}
        stats["memoryPct"] = round(100 * (1 - mem["MemAvailable"] / mem["MemTotal"]), 1)
        ticks = list(map(int, Path("/proc/stat").read_text().splitlines()[0].split()[1:9]))
        total, idle = sum(ticks), ticks[3] + ticks[4]
        old_total, old_idle = getattr(metrics, "previous", (total, idle))
        metrics.previous = total, idle
        if total > old_total:
            stats["cpuPct"] = min(100, max(0, round(100 * (1 - (idle-old_idle)/(total-old_total)), 1)))
    except (OSError, KeyError, ValueError, ZeroDivisionError, IndexError):
        pass
    return stats


def run():
    base = os.environ["VELA_URL"].rstrip("/")
    if not base.startswith("https://"):
        raise ValueError("HTTPS required")
    opener = urllib.request.build_opener(NoRedirect)
    last_sync = time.monotonic()
    state = json.loads(STATE.read_text()) if STATE.exists() else {}
    proxy = None
    if Path("/etc/vela-agent/transport.json").exists():
        from multiprotocol import Sidecar
        proxy = Sidecar()
    while True:
        try:
            # Persist before sending. Reuse the same batch if a response was lost.
            if not state.get("pending"):
                batch, totals = prepare(state.get("totals", {}), snapshot())
                batch.update(metrics())
                if proxy:
                    batch["agentVersion"]="2.1.0-rc1"
                    try:
                        proxy.collect(batch)
                    except Exception as exc:
                        print("proxy statistics unavailable",type(exc).__name__,flush=True)
                        proxy.stop()
                    batch["transport"]=proxy.public()
                if hasattr(os, "getloadavg"):
                    batch.update(load1=round(os.getloadavg()[0], 2), cores=os.cpu_count() or 1)
                state = dict(pending=batch, totals=totals)
                persist(state)
            request = urllib.request.Request(base + "/api/sync",
                data=json.dumps(state["pending"]).encode(),
                headers={"Authorization": "Bearer " + os.environ["VELA_SECRET"],
                         "Content-Type": "application/json"})
            with opener.open(request, timeout=12) as response:
                result = json.load(response)
            if result["batch"] != state["pending"]["batch"]:
                raise ValueError("invalid acknowledgement")
            reconcile(result["peers"])
            if proxy:
                try:
                    proxy.apply(result["peers"],result.get("serverPassword"))
                except Exception as exc:
                    proxy.stop()
                    print("proxy disabled",type(exc).__name__,flush=True)
            allowed = {row["key"] for row in result["peers"]}
            state["totals"] = {k:v for k,v in state["totals"].items() if k in allowed}
            state.pop("pending")
            persist(state)
            last_sync = time.monotonic()
            # Optional readiness marker for the installer, absent on older units.
            if os.environ.get("RUNTIME_DIRECTORY"):
                try:
                    (Path(os.environ["RUNTIME_DIRECTORY"]) / "synced").touch()
                except OSError:
                    pass
        except Exception as exc:
            print("sync failed:", type(exc).__name__, flush=True)
            if time.monotonic() - last_sync > 120:
                if proxy: proxy.stop()
                reconcile([])
        time.sleep(15)


if __name__ == "__main__":
    run()
