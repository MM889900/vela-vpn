"""No network access or interface changes are needed for this test."""
import sys
from pathlib import Path
import base64
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "node"))
import agent

key = base64.b64encode(b"a" * 32).decode()
batch, totals = agent.prepare({key: 1024}, {key: (2048, True)})
assert batch["samples"] == [dict(key=key, bytes="1024", online=True)]
assert agent.prepare(totals, {key: (2048, False)})[0]["samples"] == []
assert agent.prepare(totals, {key: (10, False)})[0]["samples"][0]["bytes"] == "10"
print("PASS traffic increments, counter reset")

# WireGuard is removed: no wg helper/interface/peers, legacy policy forced off.
assert not hasattr(agent, "wg") and not hasattr(agent, "reconcile")
legacy = dict(wg=True, wgPort=51888, vless=True, vlessPort=24443, ss=True, ssPort=24444)
normalized = agent.normalize(legacy)
assert normalized["wg"] is False and normalized["vless"] and normalized["ss"]
assert agent.defaults(dict(vlessPort=24443, ssPort=24444))["wg"] is False
try:
    agent.validate(dict(vless=False, vlessPort=24443, ss=False, ssPort=24444))
    raise AssertionError("empty protocol set accepted")
except ValueError:
    pass
print("PASS WireGuard removed, legacy policy normalized off")

m = agent.metrics()
assert m["agentVersion"] == agent.VERSION
assert all(0 <= m[k] <= 100 for k in ("memoryPct", "diskPct") if k in m)
print("PASS node resource metrics")
