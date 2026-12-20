using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Vela
{
public class Gateway
{
    public string id, name, host, publicKey;
    public int port;
    public int latency = -1;
    public override string ToString()
    {
        return name + (latency < 0 ? "   ·   未测得延迟" : "   ·   " + latency + " ms");
    }
    public async Task Probe()
    {
        latency = -1;
        try
        {
            if (!Profile.Host(host))
                return;
            using (var p = new Ping())
            {
                var reply = await p.SendPingAsync(host, 1200);
                if (reply.Status == IPStatus.Success)
                    latency = (int)reply.RoundtripTime;
            }
        }
        catch (Exception)
        {
        }
    }
}
public class Device
{
    public int id;
    public string name, revision, label, displayName, platform, model, clientVersion, created, seen, lastClientAt;
    public string DisplayName => string.IsNullOrWhiteSpace(label) ? name : label;
    public bool paused;
    public override string ToString()
    {
        return DisplayName + "  #" + id + (paused ? " · 已暂停" : "");
    }
}
public class Plan
{
    public string title, until, used, quota;
    public int slots, deviceManagement;
    public Device[] devices;
    public Gateway[] nodes;
    public DateTime Expires
    {
        get {
            return DateTimeOffset.Parse(until, System.Globalization.CultureInfo.InvariantCulture).UtcDateTime;
        }
    }
    public bool Valid(int device, Gateway node, string revision)
    {
        return Expires > DateTime.UtcNow && long.Parse(used) < long.Parse(quota) &&
               devices.Any(x => x.id == device && !x.paused && x.revision == revision) &&
               nodes.Any(n => n.id == node.id && n.publicKey == node.publicKey && n.host == node.host &&
                              n.port == node.port);
    }
}
public class ProxySettings
{
    public int vlessPort, ssPort;
    public string uuid, password, serverPassword, serverName, realityKey, shortId;
}
public class Profile
{
    public ProxySettings proxy;
    public string address, privateKey, publicKey, host, revision;
    public int port;
    public static bool Host(string s)
    {
        return s != null && Regex.IsMatch(s, @"\A[a-zA-Z0-9][a-zA-Z0-9.-]{0,189}\z") &&
               (Uri.CheckHostName(s) == UriHostNameType.Dns || Uri.CheckHostName(s) == UriHostNameType.IPv4);
    }
    static bool Key(string s)
    {
        return s != null && Regex.IsMatch(s, @"\A[A-Za-z0-9+/]{43}=\z") &&
               Convert.ToBase64String(Convert.FromBase64String(s)) == s;
    }
    // Never pass arbitrary configuration or script directives from a server to a privileged service.
    public static string SplitRoutes()
    {
        // Embedded only. Never read an editable route file from the installation folder.
        var b = new StringBuilder("::/1, 8000::/1");
        using (var stream = typeof(Profile).Assembly.GetManifestResourceStream("Smart.txt"))
        {
            if (stream == null) throw new InvalidDataException("缺少分流规则");
            using (var r = new StreamReader(stream))
            {
                int i = 0;
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    if (!Regex.IsMatch(line, @"^[0-9.]+/[0-9]{1,2}$")) throw new InvalidDataException("分流规则异常");
                    b.Append(i++ % 64 == 0 ? "\r\nAllowedIPs = " : ", ").Append(line);
                }
                if (i < 1000) throw new InvalidDataException("分流规则不完整");
            }
        }
        return b.ToString();
    }
    public string Config(bool smart=false)
    {
        IPAddress ip;
        if (!Host(host) || !Key(privateKey) || !Key(publicKey) || port < 1 || port > 65535 ||
            !IPAddress.TryParse(address, out ip) || ip.ToString() != address)
            throw new InvalidDataException("节点配置无效");
        byte[] b = ip.GetAddressBytes();
        if (b.Length != 4 || b[0] != 10 || b[1] < 96 || b[1] > 111)
            throw new InvalidDataException("地址不在 Vela 地址池中");
        return "[Interface]\r\nPrivateKey = " + privateKey + "\r\nAddress = " + address +
               "/32\r\nDNS = 1.1.1.1\r\nMTU = 1380\r\n\r\n[Peer]\r\nPublicKey = " + publicKey +
               "\r\nEndpoint = " + host + ":" + port +
               "\r\nAllowedIPs = " + (smart ? SplitRoutes() : "0.0.0.0/0, ::/0") + "\r\nPersistentKeepalive = 25\r\n";
    }
}
public class Notice
{
    public string message;
}
public class Result
{
    public bool ok;
    public int deviceId;
    public Notice data;
}
public class Login
{
    public string email, password;
}
public class ClientMeta
{
    public string platform = "WINDOWS", model = "Windows " + Environment.OSVersion.Version + " / " + System.Runtime.InteropServices.RuntimeInformation.OSArchitecture, clientVersion = "3.0.0-rc.2";
}
public class DeviceInventory
{
    public int slots, deviceManagement;
    public bool active;
    public Device[] devices;
}
public class DeviceAccess
{
    public DeviceInventory access;
}
public class SelectProfile
{
    public ClientMeta meta = new ClientMeta();
    public int deviceId;
    public string nodeId;
}
public class AddDevice
{
    public ClientMeta meta = new ClientMeta();
    public string name;
}
public class Denied : Exception
{
    public Denied(string s) : base(s)
    {
    }
}
public class Portal : IDisposable
{
    readonly HttpClient client;
    readonly CookieContainer jar = new CookieContainer();
    public bool Remember;
    const string Store = @"Software\Vela3";
    // Encrypt the origin and refresh token together for the current Windows account.
    public static void Forget()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Store)) k.DeleteValue("Session", false);
    }
    static byte[] Entropy = Encoding.UTF8.GetBytes("Vela.Session.v2");
    public static Portal Resume(out string origin)
    {
        origin = "https://ios3.cn";
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Store))
        {
            var data = k.GetValue("Session") as byte[];
            if (data == null)
                return null;
            var parts = Encoding.UTF8
                            .GetString(System.Security.Cryptography.ProtectedData.Unprotect(
                                data, Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser))
                            .Split('|');
            if (parts.Length != 2 || parts[0] != "https://ios3.cn" || !Regex.IsMatch(parts[1], @"\A[a-f0-9]{64}\z"))
                throw new InvalidDataException();
            var portal = new Portal(parts[0]) { Remember = true };
            portal.jar.Add(portal.client.BaseAddress, new Cookie("vela_refresh", parts[1], "/api/auth"));
            origin = parts[0];
            return portal;
        }
    }
    void Save()
    {
        var c = jar.GetCookies(new Uri(client.BaseAddress, "auth/refresh"))["vela_refresh"];
        if (c == null)
            throw new InvalidDataException("会话不可用");
        byte[] data = Encoding.UTF8.GetBytes(client.BaseAddress.GetLeftPart(UriPartial.Authority) + "|" + c.Value);
        using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Store))
            k.SetValue("Session", System.Security.Cryptography.ProtectedData.Protect(
                                      data, Entropy, System.Security.Cryptography.DataProtectionScope.CurrentUser));
    }
    public Portal(string site)
    {
        Uri u;
        if (!Uri.TryCreate(site.Trim(), UriKind.Absolute, out u) || u.Scheme != "https" || u.UserInfo != "" ||
            u.AbsolutePath != "/" || u.Query != "" || u.Fragment != "" || !Profile.Host(u.Host))
            throw new ArgumentException("请输入完整的 HTTPS 站点地址，不含路径");
        var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = true, CookieContainer = jar,
                                              UseProxy = false };
        client = new HttpClient(handler) { BaseAddress = new Uri(u.GetLeftPart(UriPartial.Authority) + "/api/"),
                                           Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 1048576 };
        client.DefaultRequestHeaders.Add("Origin", u.GetLeftPart(UriPartial.Authority));
    }
    public static T Parse<T>(byte[] b)
    {
        if(typeof(T)==typeof(System.Text.Json.JsonElement))return System.Text.Json.JsonSerializer.Deserialize<T>(b);
        using (var stream = new MemoryStream(b)) return (T) new DataContractJsonSerializer(typeof(T)).ReadObject(
            stream);
    }
    public async Task<T> Call<T>(string path, object data = null, bool retry = true)
    {
        using (var request = new HttpRequestMessage(data == null ? HttpMethod.Get : HttpMethod.Post, path))
        {
            if (data != null)
            {
                using (var mem = new MemoryStream())
                {
                    System.Text.Json.JsonSerializer.Serialize(mem,data,data.GetType(),new System.Text.Json.JsonSerializerOptions{IncludeFields=true});
                    request.Content = new ByteArrayContent(mem.ToArray());
                    request.Content.Headers.ContentType =
                        new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
                }
            }
            using (var response = await client.SendAsync(request))
            {
                if (response.StatusCode == HttpStatusCode.Unauthorized && retry && !path.StartsWith("auth/"))
                {
                    await Call<Result>("auth/refresh", new object(), false);
                    return await Call<T>(path, data, false);
                }
                var bytes = await response.Content.ReadAsByteArrayAsync();
                if (!response.IsSuccessStatusCode)
                {
                    string reason = "请求失败 · HTTP " + (int)response.StatusCode;
                    try
                    {
                        var error = Parse<Result>(bytes);
                        if (error.data != null && error.data.message != null)
                            reason = error.data.message;
                    }
                    catch (Exception)
                    {
                    }
                    if (response.StatusCode == HttpStatusCode.Forbidden ||
                        response.StatusCode == HttpStatusCode.Unauthorized)
                        throw new Denied(reason);
                    throw new InvalidOperationException(reason);
                }
                if (Remember && (path == "auth/login" || path == "auth/refresh"))
                    Save();
                return Parse<T>(bytes);
            }
        }
    }
    public void Dispose()
    {
        client.Dispose();
    }
}
}
