using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Vela;

// RC7 connection management: last-success preference, failure cooldown,
// per-protocol history, manual-stop guard and a sanitized event log.
// Cooldown/streak/history are scoped by (network fingerprint, node id,
// protocol) so a failure on one network or node never cools down another.
// Persisted in the existing HKCU\Software\Vela3 key so upgrades keep config.
public sealed class ConnectionManager
{
	private readonly RegistryKey prefs;

	private static readonly List<string> Lines = new List<string>();

	public bool ManualStop { get; set; }

	public string LastReason { get; private set; } = "";

	public ConnectionManager(RegistryKey prefs)
	{
		this.prefs = prefs;
	}

	public int Strategy => Math.Clamp(Convert.ToInt32(prefs.GetValue("Strategy", 0)), 0, 1);

	public int LastProtocol => Math.Clamp(Convert.ToInt32(prefs.GetValue("LastProtocol", 0)), 0, 3);

	public string LastNode => prefs.GetValue("LastNode", "") as string ?? "";

	public static string Name(int protocol) => protocol switch
	{
		1 => "WireGuard",
		2 => "VLESS Vision",
		3 => "Shadowsocks",
		_ => "自动",
	};

	public static void Log(string message)
	{
		// Never record credentials, keys, tokens or subscription URLs.
		string clean = Regex.Replace(message ?? "", @"[\w.+-]+@[\w-]+\.[\w.]+", "<mail>");
		clean = Regex.Replace(clean, @"[A-Za-z0-9+/]{40,}={0,2}", "<redacted>");
		clean = Regex.Replace(clean, @"https?://\S+", "<url>");
		lock (Lines)
		{
			Lines.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + clean);
			if (Lines.Count > 200)
			{
				Lines.RemoveRange(0, Lines.Count - 200);
			}
		}
	}

	public static string ExportLog()
	{
		lock (Lines)
		{
			return string.Join(Environment.NewLine, Lines);
		}
	}

	// Fingerprint of the current physical network: gateways + DNS servers of
	// up, non-loopback, non-TUN interfaces, hashed. Moving to another Wi-Fi /
	// hotspot / wired network yields a different scope, so old cooldowns do
	// not follow the user. No raw addresses are stored.
	public static string NetworkScope()
	{
		try
		{
			List<string> parts = new List<string>();
			foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (nic.OperationalStatus != OperationalStatus.Up
					|| nic.NetworkInterfaceType == NetworkInterfaceType.Loopback
					|| nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel
					|| nic.Name == "OLVU-RC")
				{
					continue;
				}
				IPInterfaceProperties props = nic.GetIPProperties();
				foreach (GatewayIPAddressInformation gw in props.GatewayAddresses)
				{
					parts.Add("gw:" + gw.Address);
				}
				foreach (System.Net.IPAddress dns in props.DnsAddresses)
				{
					parts.Add("dns:" + dns);
				}
			}
			if (parts.Count == 0)
			{
				return "offline";
			}
			parts.Sort(StringComparer.Ordinal);
			return Hash(string.Join("|", parts.Distinct()));
		}
		catch
		{
			return "unknown";
		}
	}

	private static string Hash(string value)
	{
		using SHA256 sha = SHA256.Create();
		byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(value ?? ""));
		return Convert.ToHexString(digest).Substring(0, 16).ToLowerInvariant();
	}

	// Registry value suffix for one (network, node, protocol) scope.
	private static string Scope(string nodeId, int protocol)
	{
		return "_" + NetworkScope() + "_" + Hash(nodeId ?? "") + "_" + protocol;
	}

	private int Count(string key) => Math.Max(0, Convert.ToInt32(prefs.GetValue(key, 0)));

	// Aggregate stats across all scopes (for settings/diagnostics display).
	public string Stats(int protocol)
	{
		int ok = Count("Ok" + protocol);
		int bad = Count("Bad" + protocol);
		if (ok + bad == 0)
		{
			return Name(protocol) + "：暂无记录";
		}
		return Name(protocol) + "：成功 " + ok + " / 失败 " + bad + "（" + (100 * ok / (ok + bad)) + "%）";
	}

	public bool Cooling(int protocol, string nodeId)
	{
		long until = Convert.ToInt64(prefs.GetValue("Cool" + Scope(nodeId, protocol), 0L));
		return until > DateTimeOffset.UtcNow.ToUnixTimeSeconds();
	}

	// True when every protocol for this node is cooling on this network.
	public bool NodeCooling(string nodeId)
	{
		return Cooling(1, nodeId) && Cooling(2, nodeId) && Cooling(3, nodeId);
	}

	public void RecordSuccess(int protocol, string nodeId)
	{
		string scope = Scope(nodeId, protocol);
		prefs.SetValue("LastProtocol", protocol);
		if (!string.IsNullOrEmpty(nodeId))
		{
			prefs.SetValue("LastNode", nodeId);
		}
		prefs.SetValue("Ok" + protocol, Count("Ok" + protocol) + 1);
		prefs.SetValue("Ok" + scope, Count("Ok" + scope) + 1);
		prefs.SetValue("FailStreak" + scope, 0);
		prefs.SetValue("Cool" + scope, 0L);
		Log("connected " + Name(protocol));
	}

	public void RecordFailure(int protocol, string nodeId, string reason)
	{
		string scope = Scope(nodeId, protocol);
		LastReason = reason ?? "";
		int streak = Count("FailStreak" + scope) + 1;
		prefs.SetValue("FailStreak" + scope, streak);
		prefs.SetValue("Bad" + protocol, Count("Bad" + protocol) + 1);
		prefs.SetValue("Bad" + scope, Count("Bad" + scope) + 1);
		// Cooldown grows with consecutive failures in this scope only:
		// 60s, 180s, then 600s.
		long cool = streak >= 3 ? 600 : streak == 2 ? 180 : 60;
		prefs.SetValue("Cool" + scope, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + cool);
		Log("failed " + Name(protocol) + " streak=" + streak + " cooldown=" + cool + "s " + LastReason);
	}

	public void NoteDisconnect(string reason)
	{
		LastReason = reason ?? "";
		Log("disconnected " + LastReason);
	}

	// Candidate order for auto mode on one node. Stable: last success first,
	// then proven protocols by scoped success rate. Speed: VLESS, WireGuard,
	// Shadowsocks. Protocols cooling in this (network, node) scope are
	// skipped entirely, not merely moved last; the result may be empty when
	// every protocol is cooling. Manual mode always returns the chosen
	// protocol so an explicit user choice is never blocked by cooldown.
	public int[] Order(int mode, int failed, string nodeId)
	{
		if (mode != 0)
		{
			return new int[1] { mode };
		}
		List<int> all = Strategy == 1
			? new List<int> { 2, 1, 3 }
			: new List<int> { 2, 1, 3 }.OrderByDescending(p => p == LastProtocol ? 2 : 0)
				.ThenByDescending(p => Rate(p, nodeId)).ToList();
		if (failed >= 1 && failed <= 3)
		{
			all.Remove(failed);
			all.Add(failed);
		}
		return all.Where(p => !Cooling(p, nodeId)).ToArray();
	}

	private double Rate(int protocol, string nodeId)
	{
		string scope = Scope(nodeId, protocol);
		int ok = Count("Ok" + scope);
		int bad = Count("Bad" + scope);
		if (ok + bad == 0)
		{
			// No scoped history yet: fall back to aggregate history.
			ok = Count("Ok" + protocol);
			bad = Count("Bad" + protocol);
		}
		return ok + bad == 0 ? 0.5 : (double)ok / (ok + bad);
	}
}
