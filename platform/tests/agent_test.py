"""No network access or interface changes are needed for this test."""
import sys
from pathlib import Path
from unittest.mock import patch
import base64
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "node"))
import agent

key = base64.b64encode(b"a" * 32).decode()
other = base64.b64encode(b"b" * 32).decode()
batch, totals = agent.prepare({key: 1024}, {key: (2048, True)})
assert batch["samples"] == [dict(key=key, bytes="1024", online=True)]
assert agent.prepare(totals, {key: (2048, False)})[0]["samples"] == []
assert agent.prepare(totals, {key: (10, False)})[0]["samples"][0]["bytes"] == "10"
with patch.object(agent,"wg",return_value=other+"\t10.96.0.9/32\n") as mock:
    agent.reconcile([{"key": key, "ip":"10.96.0.2"}])
    assert mock.call_args_list[1].args == ("set","vela0","peer",other,"remove")
    assert mock.call_args_list[2].args == ("set","vela0","peer",key,"allowed-ips","10.96.0.2/32")
try:
    agent.reconcile([{"key": key, "ip": "127.0.0.1"}])
    raise AssertionError("unexpected address accepted")
except ValueError:
    pass
print("PASS traffic increments, counter reset, peer removal, peer addition, address validation")
m = agent.metrics()
assert m["agentVersion"] == "2.0.0"
assert all(0 <= m[k] <= 100 for k in ("memoryPct","diskPct") if k in m)
print("PASS node resource metrics")
