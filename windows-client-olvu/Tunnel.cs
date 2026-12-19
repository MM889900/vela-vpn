using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;

namespace Vela
{
public static class Tunnel
{
    const string Name = "VelaDesk";
    const string Service = "WireGuardTunnel$" + Name;
    static readonly string PF = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static readonly string Folder = Path.Combine(PF, "VelaDesktop", "Tunnel");
    static readonly string Config = Path.Combine(Folder, Name + ".conf");
    static readonly string Wg = Path.Combine(PF, "WireGuard", "wg.exe");
    static readonly string App = Path.Combine(PF, "WireGuard", "wireguard.exe");
    public static bool Installed
    {
        get {
            return File.Exists(Wg) && File.Exists(App);
        }
    }
    static bool Exists()
    {
        var services = ServiceController.GetServices();
        try
        {
            return services.Any(s => s.ServiceName.Equals(Service, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            foreach (var s in services)
                s.Dispose();
        }
    }
    static string Run(string exe, string args)
    {
        var info = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true,
                                                     RedirectStandardOutput = true,
                                                     WorkingDirectory = Path.GetDirectoryName(exe) };
        using (var p = Process.Start(info))
        {
            var output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(args.StartsWith("/installtunnelservice") ? 60000 : 12000))
            {
                try
                {
                    p.Kill();
                }
                catch
                {
                }
                throw new System.TimeoutException("服务响应超时");
            }
            if (p.ExitCode != 0)
                throw new IOException("WireGuard 操作失败，请检查权限和服务状态。");
            return output.Result;
        }
    }
    static void Protect()
    {
        var acl = new DirectorySecurity();
        acl.SetAccessRuleProtection(true, false);
        foreach (var sid in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
        {
            acl.AddAccessRule(
                new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                                         InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                                         PropagationFlags.None, AccessControlType.Allow));
        }
        new DirectoryInfo(Folder).Create(acl);
        if ((File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("配置目录不可为链接");
        new DirectoryInfo(Folder).SetAccessControl(acl);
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
                throw new IOException("同名服务存在，无法确认归属，请手动检查 VelaDesk。");
            return;
        }
        if (Exists())
        {
            Run(App, "/uninstalltunnelservice " + Name);
            for (int i = 0; i < 40 && Exists(); i++)
                Thread.Sleep(200);
            if (Exists())
                throw new IOException("尚未确认断开，请检查 VelaDesk 服务。");
        }
        File.Delete(Config);
    }
    public static void Start(Profile p, bool smart)
    {
        if (!Installed)
            throw new IOException("请先安装官方 WireGuard for Windows x64。");
        var data = p.Config(smart);
        if (Exists() || Leftover())
            throw new IOException("发现已有 VelaDesk 配置，请先断开。");
        Protect();
        using (var file = new FileStream(Config, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            byte[] bytes = Encoding.ASCII.GetBytes(data);
            file.Write(bytes, 0, bytes.Length);
        }
        try
        {
            Run(App, "/installtunnelservice \"" + Config + "\"");
            // The service must not reconnect on the next system boot.
            Run(Path.Combine(Environment.SystemDirectory, "sc.exe"), "config " + Service + " start= demand");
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
        foreach (var line in output.Split('\n'))
        {
            var parts = line.Trim().Split(new char[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            long t;
            if (parts.Length == 2 && parts[0] == key && Int64.TryParse(parts[1], out t) && t > 0 && t >= start - 2 &&
                t <= now + 2 && now - t < 180)
                return true;
        }
        return false;
    }
    public static bool Connected(string key, long start)
    {
        return Fresh(Run(Wg, "show " + Name + " latest-handshakes"), key, start, Stamp());
    }
    public static string Rate(long rx, long tx, long seconds)
    {
        double scale = 8.0 / 1000000 / Math.Max(1L, seconds);
        return String.Format(System.Globalization.CultureInfo.InvariantCulture, "速率  ↓ {0:F2} Mbps    ↑ {1:F2} Mbps",
                             Math.Max(0L, rx) * scale, Math.Max(0L, tx) * scale);
    }
    public static long[] Usage()
    {
        var fields = Run(Wg, "show " + Name + " transfer")
                         .Trim()
                         .Split(new char[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 3)
            return null;
        return new long[] { Int64.Parse(fields[1]), Int64.Parse(fields[2]) };
    }
}
}
