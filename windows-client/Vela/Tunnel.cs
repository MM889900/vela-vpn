using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vela;

public static class Tunnel
{
	private const string Name = "VelaDesk";

	private const string Service = "WireGuardTunnel$VelaDesk";

	private static readonly string PF = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

	private static readonly string Folder = Path.Combine(PF, "VelaDesktop", "Tunnel");

	private static readonly string Config = Path.Combine(Folder, "VelaDesk.conf");

	private static readonly string Wg = Path.Combine(PF, "WireGuard", "wg.exe");

	private static readonly string App = Path.Combine(PF, "WireGuard", "wireguard.exe");

	public static bool Installed
	{
		get
		{
			if (File.Exists(Wg))
			{
				return File.Exists(App);
			}
			return false;
		}
	}

	private static bool Exists()
	{
		ServiceController[] services = ServiceController.GetServices();
		try
		{
			return services.Any((ServiceController s) => s.ServiceName.Equals("WireGuardTunnel$VelaDesk", StringComparison.OrdinalIgnoreCase));
		}
		finally
		{
			ServiceController[] array = services;
			for (int num = 0; num < array.Length; num++)
			{
				((Component)(object)array[num]).Dispose();
			}
		}
	}

	private static string Run(string exe, string args)
	{
		using Process process = Process.Start(new ProcessStartInfo(exe, args)
		{
			UseShellExecute = false,
			CreateNoWindow = true,
			RedirectStandardOutput = true,
			WorkingDirectory = Path.GetDirectoryName(exe)
		});
		Task<string> task = process.StandardOutput.ReadToEndAsync();
		if (!process.WaitForExit(args.StartsWith("/installtunnelservice") ? 60000 : 12000))
		{
			try
			{
				process.Kill();
			}
			catch
			{
			}
			throw new System.TimeoutException("服务响应超时");
		}
		if (process.ExitCode != 0)
		{
			throw new IOException("WireGuard 操作失败，请检查权限和服务状态。");
		}
		return task.Result;
	}

	private static void Protect()
	{
		DirectorySecurity directorySecurity = new DirectorySecurity();
		directorySecurity.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
		WellKnownSidType[] array = new WellKnownSidType[2]
		{
			WellKnownSidType.BuiltinAdministratorsSid,
			WellKnownSidType.LocalSystemSid
		};
		foreach (WellKnownSidType sidType in array)
		{
			directorySecurity.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sidType, null), FileSystemRights.FullControl, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
		}
		new DirectoryInfo(Folder).Create(directorySecurity);
		if ((File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0)
		{
			throw new IOException("配置目录不可为链接");
		}
		new DirectoryInfo(Folder).SetAccessControl(directorySecurity);
	}

	public static bool Leftover()
	{
		return File.Exists(Config);
	}

	public static void Stop()
	{
		if (!File.Exists(Config))
		{
			if (Exists())
			{
				throw new IOException("同名服务存在，无法确认归属，请手动检查 VelaDesk。");
			}
			return;
		}
		if (Exists())
		{
			Run(App, "/uninstalltunnelservice VelaDesk");
			for (int i = 0; i < 40; i++)
			{
				if (!Exists())
				{
					break;
				}
				Thread.Sleep(200);
			}
			if (Exists())
			{
				throw new IOException("尚未确认断开，请检查 VelaDesk 服务。");
			}
		}
		File.Delete(Config);
	}

	public static void Start(Profile p, bool smart)
	{
		if (!Installed)
		{
			throw new IOException("请先安装官方 WireGuard for Windows x64。");
		}
		string s = p.Config(smart);
		if (Exists() || Leftover())
		{
			throw new IOException("发现已有 VelaDesk 配置，请先断开。");
		}
		Protect();
		using (FileStream fileStream = new FileStream(Config, FileMode.CreateNew, FileAccess.Write, FileShare.None))
		{
			byte[] bytes = Encoding.ASCII.GetBytes(s);
			fileStream.Write(bytes, 0, bytes.Length);
		}
		try
		{
			Run(App, "/installtunnelservice \"" + Config + "\"");
			Run(Path.Combine(Environment.SystemDirectory, "sc.exe"), "config WireGuardTunnel$VelaDesk start= demand");
		}
		catch
		{
			Stop();
			throw;
		}
	}

	public static long Stamp()
	{
		return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
	}

	public static bool Fresh(string output, string key, long start, long now)
	{
		string[] array = output.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			string[] array2 = array[i].Trim().Split(new char[2] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
			if (array2.Length == 2 && array2[0] == key && long.TryParse(array2[1], out var result) && result > 0 && result >= start - 2 && result <= now + 2 && now - result < 180)
			{
				return true;
			}
		}
		return false;
	}

	public static bool Connected(string key, long start)
	{
		return Fresh(Run(Wg, "show VelaDesk latest-handshakes"), key, start, Stamp());
	}

	public static string Rate(long rx, long tx, long seconds)
	{
		double num = 8E-06 / (double)Math.Max(1L, seconds);
		return string.Format(CultureInfo.InvariantCulture, "速率  ↓ {0:F2} Mbps    ↑ {1:F2} Mbps", (double)Math.Max(0L, rx) * num, (double)Math.Max(0L, tx) * num);
	}

	public static long[] Usage()
	{
		string[] array = Run(Wg, "show VelaDesk transfer").Trim().Split(new char[2] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Length != 3)
		{
			return null;
		}
		return new long[2]
		{
			long.Parse(array[1]),
			long.Parse(array[2])
		};
	}
}
