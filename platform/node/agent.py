#!/usr/bin/env python3
"""Vela gateway. Only per-peer byte differences and recent activity leave the node."""
import socket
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


def listening(port):
    if not port:return False
    try:
        with socket.create_connection(("127.0.0.1",port),timeout=1):return True
    except OSError:return False

def defaults(cfg,port):
    return dict(wg=True,wgPort=port,vless=bool(cfg['vlessPort']),vlessPort=cfg['vlessPort'] or 24443,ss=bool(cfg['ssPort']),ssPort=cfg['ssPort'] or 24444)

def validate(policy):
    ports=[policy[k+'Port'] for k in ('wg','vless','ss')]
    if len(set(ports))!=3 or not all(type(v)==int and 1024<=v<=65535 and v!=39851 for v in ports):
        raise ValueError("port")
    if not all(type(policy[k])==bool for k in ('wg','vless','ss')) or not any(policy[k] for k in ('wg','vless','ss')):
        raise ValueError("enabled")

def configure(proxy,policy,peers,password):
    validate(policy)
    if int(wg("show",IFACE,"listen-port"))!=policy["wgPort"]:
        wg("set",IFACE,"listen-port",str(policy["wgPort"]))
    reconcile(peers if policy["wg"] else [])
    proxy.cfg.update(vlessPort=policy["vlessPort"] if policy["vless"] else 0,
                     ssPort=policy["ssPort"] if policy["ss"] else 0)
    proxy.apply(peers,password)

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
        applied=defaults(proxy.cfg,int(wg("show",IFACE,"listen-port")))
        revision=""
        error="waiting"
        events=[]
    while True:
        try:
            # Persist before sending. Reuse the same batch if a response was lost.
            if not state.get("pending"):
                batch, totals = prepare(state.get("totals", {}), snapshot())
                batch.update(metrics())
                if proxy:
                    batch["agentVersion"]="2.2.0-rc1"
                    amount=sum(int(x["bytes"]) for x in batch["samples"])
                    ready=error not in ("apply","waiting") and int(wg("show",IFACE,"listen-port"))==applied["wgPort"]
                    batch["managed"]=dict(config=applied.copy(),revision=revision,wgReady=ready,
                        error=error,bytes=dict(wg=str(amount),vless="0",ss="0"))
                    try:
                        proxy.collect(batch)
                    except Exception as exc:
                        print("proxy statistics unavailable",type(exc).__name__,flush=True)
                        proxy.stop()
                        batch["managed"]["error"]="stats"
                    batch["transport"]=proxy.public()
                    for kind in ("vless","ss"):
                        port=kind+"Port"
                        if not listening(batch["transport"][port]):
                            batch["transport"][port]=0
                            if error=="" and applied[kind]:
                                batch["managed"]["error"]="core"
                    label=batch["managed"]["error"] or "ok"
                    if not events or (label,revision)!=(events[0]["state"],events[0]["revision"]):
                        events.insert(0,dict(at=int(time.time()),state=label,revision=revision))
                        events=events[:8]
                    batch["managed"]["events"]=events.copy()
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
            if not proxy:
                reconcile(result["peers"])
            else:
                try:
                    target=result.get("policy",applied).copy()
                    rev=target.pop("revision","")
                    configure(proxy,target,result["peers"],result.get("serverPassword"))
                    applied,revision=target,rev
                    error="" if result["peers"] else "idle"
                except Exception as exc:
                    proxy.stop()
                    error="apply"
                    reconcile([])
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
