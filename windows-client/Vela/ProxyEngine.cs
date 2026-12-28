using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Vela;

internal static class ProxyEngine
{
	private static Process worker;

	public static bool Running => worker != null;

	public static bool Alive
	{
		get
		{
			if (worker != null)
			{
				return !worker.HasExited;
			}
			return false;
		}
	}

	private static NetworkInterface Nic()
	{
		return NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault((NetworkInterface n) => n.Name == "OLVU-RC" && n.OperationalStatus == OperationalStatus.Up);
	}

	public static long[] Usage()
	{
		IPInterfaceStatistics iPInterfaceStatistics = Nic()?.GetIPStatistics();
		if (iPInterfaceStatistics != null)
		{
			return new long[2] { iPInterfaceStatistics.BytesSent, iPInterfaceStatistics.BytesReceived };
		}
		return null;
	}

	public static void Stop()
	{
		if (worker == null)
		{
			return;
		}
		if (!worker.HasExited)
		{
			worker.Kill(entireProcessTree: true);
			if (!worker.WaitForExit(5000))
			{
				throw new IOException("无法停止代理");
			}
		}
		worker.Dispose();
		worker = null;
		for (int i = 0; i < 12 && Nic() != null; i++)
		{
			Thread.Sleep(250);
		}
	}

	public static async Task Start(Profile p, bool smart, int protocol)
	{
		ProxySettings proxy = p.proxy ?? throw new IOException("节点尚未启用此协议");
		int port = ((protocol == 2) ? proxy.vlessPort : proxy.ssPort);
		if (port < 1 || port > 65535 || !Profile.Host(p.host))
		{
			throw new IOException("协议不可用");
		}
		if (protocol == 3 && !ValidSsKey(proxy.serverPassword, proxy.password))
		{
			throw new IOException("Shadowsocks 授权格式异常，请刷新套餐后重试。");
		}
		string text = (await Dns.GetHostAddressesAsync(p.host)).First((IPAddress x) => x.AddressFamily == AddressFamily.InterNetwork).ToString();
		object obj = ((protocol != 2) ? ((object)new
		{
			type = "shadowsocks",
			server = text,
			server_port = port,
			method = "2022-blake3-aes-256-gcm",
			password = proxy.serverPassword + ":" + proxy.password
		}) : ((object)new
		{
			type = "vless",
			server = text,
			server_port = port,
			uuid = Guid.Parse(proxy.uuid).ToString(),
			flow = "xtls-rprx-vision",
			tls = new
			{
				enabled = true,
				server_name = proxy.serverName,
				utls = new
				{
					enabled = true,
					fingerprint = "chrome"
				},
				reality = new
				{
					enabled = true,
					public_key = proxy.realityKey,
					short_id = proxy.shortId
				}
			}
		}));
		string[] route_address = (smart ? Profile.SplitRoutes().Replace("\r\nAllowedIPs = ", ", ").Split(", ") : new string[2] { "0.0.0.0/0", "::/0" });
		JsonNode jsonNode = JsonNode.Parse(JsonSerializer.Serialize(new
		{
			log = new
			{
				level = "warn",
				output = CoreLog(),
				timestamp = true
			},
			inbounds = new[]
			{
				new
				{
					type = "tun",
					interface_name = "OLVU-RC",
					address = new string[2] { "172.29.252.1/30", "fdfe:ab12::1/126" },
					mtu = 1380,
					stack = "gvisor",
					auto_route = true,
					strict_route = true,
					route_address = route_address,
					route_exclude_address = new string[1] { text + "/32" }
				}
			},
			outbounds = new object[1] { obj },
			route = new
			{
				auto_detect_interface = true,
				rules = new[]
				{
					new
					{
						port = 53,
						action = "hijack-dns"
					}
				}
			},
			dns = new
			{
				servers = new[]
				{
					new
					{
						type = "tcp",
						server = "1.1.1.1",
						detour = "remote"
					}
				}
			}
		}));
		jsonNode["outbounds"][0]["tag"] = "remote";
		if (worker != null)
		{
			throw new IOException("已有代理接口");
		}
		KillStaleCore();
		for (int i = 0; i < 12 && Nic() != null; i++)
		{
			await Task.Delay(250);
		}
		if (Nic() != null)
		{
			throw new IOException("已有代理接口");
		}
		worker = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "olvu-core.exe"), "run -c stdin")
		{
			UseShellExecute = false,
			RedirectStandardInput = true,
			CreateNoWindow = true,
			WorkingDirectory = AppContext.BaseDirectory
		});
		try
		{
			await worker.StandardInput.WriteAsync(jsonNode.ToJsonString());
			worker.StandardInput.Close();
			for (int i = 0; i < 30; i++)
			{
				if (worker.HasExited)
				{
					break;
				}
				if (Nic() != null)
				{
					break;
				}
				await Task.Delay(250);
			}
			bool verified = false;
			for (int attempt = 0; attempt < 3 && !verified; attempt++)
			{
				if (attempt > 0)
				{
					await Task.Delay(2000);
				}
				verified = await Probe();
			}
			if (!verified)
			{
				throw new IOException("代理通道验证失败（多目标检测均未通过）");
			}
		}
		catch
		{
			Stop();
			throw;
		}
	}

	public static async Task<bool> Probe()
	{
		if (!Alive || Nic() == null)
		{
			return false;
		}
		return await TestAddress("172.29.252.1");
	}

	// Multi-target health check: any target succeeding means the tunnel is
	// up, so one blocked/slow endpoint cannot cause a false disconnect.
	private static readonly (string Ip, string Host)[] Targets = new[]
	{
		("1.1.1.1", "one.one.one.one"),
		("8.8.8.8", "dns.google"),
		("9.9.9.9", "dns.quad9.net"),
	};

	public static async Task<bool> TestAddress(string address)
	{
		Task<bool>[] tasks = Targets.Select(t => TestOne(address, t.Ip, t.Host)).ToArray();
		while (tasks.Length > 0)
		{
			Task<bool> done = await Task.WhenAny(tasks);
			if (await done)
			{
				return true;
			}
			tasks = tasks.Where(t => t != done).ToArray();
		}
		return false;
	}

	private static async Task<bool> TestOne(string source, string ip, string host)
	{
		try
		{
			using CancellationTokenSource timeout = new CancellationTokenSource(6000);
			using TcpClient client = new TcpClient(new IPEndPoint(IPAddress.Parse(source), 0));
			await client.ConnectAsync(IPAddress.Parse(ip), 443, timeout.Token);
			using SslStream ssl = new SslStream(client.GetStream());
			await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
			{
				TargetHost = host
			}, timeout.Token);
			return ssl.IsAuthenticated;
		}
		catch
		{
			return false;
		}
	}

	public static bool ValidSsKey(string server, string user)
	{
		return IsKey(server) && IsKey(user);
	}

	private static bool IsKey(string value)
	{
		try
		{
			return value != null && Convert.FromBase64String(value).Length == 32;
		}
		catch
		{
			return false;
		}
	}

	public static string CoreLog()
	{
		string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OLVU");
		Directory.CreateDirectory(dir);
		string path = Path.Combine(dir, "core.log");
		try
		{
			if (File.Exists(path) && new FileInfo(path).Length > 1048576)
			{
				File.Delete(path);
			}
		}
		catch
		{
		}
		return path;
	}

	private static void KillStaleCore()
	{
		string mine = Path.Combine(AppContext.BaseDirectory, "olvu-core.exe");
		foreach (Process proc in Process.GetProcessesByName("olvu-core"))
		{
			try
			{
				if (string.Equals(proc.MainModule?.FileName, mine, StringComparison.OrdinalIgnoreCase))
				{
					proc.Kill(entireProcessTree: true);
					proc.WaitForExit(3000);
				}
			}
			catch
			{
			}
			finally
			{
				proc.Dispose();
			}
		}
	}
}
