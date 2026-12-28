using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Vela;

public class Profile
{
	public ProxySettings proxy;

	public string address;

	public string privateKey;

	public string publicKey;

	public string host;

	public string revision;

	public int port;

	public static bool Host(string s)
	{
		if (s != null && Regex.IsMatch(s, "\\A[a-zA-Z0-9][a-zA-Z0-9.-]{0,189}\\z"))
		{
			if (Uri.CheckHostName(s) != UriHostNameType.Dns)
			{
				return Uri.CheckHostName(s) == UriHostNameType.IPv4;
			}
			return true;
		}
		return false;
	}

	private static bool Key(string s)
	{
		if (s != null && Regex.IsMatch(s, "\\A[A-Za-z0-9+/]{43}=\\z"))
		{
			return Convert.ToBase64String(Convert.FromBase64String(s)) == s;
		}
		return false;
	}

	public static string SplitRoutes()
	{
		StringBuilder stringBuilder = new StringBuilder("::/1, 8000::/1");
		using (Stream stream = typeof(Profile).Assembly.GetManifestResourceStream("Smart.txt"))
		{
			if (stream == null)
			{
				throw new InvalidDataException("缺少分流规则");
			}
			using StreamReader streamReader = new StreamReader(stream);
			int num = 0;
			string text;
			while ((text = streamReader.ReadLine()) != null)
			{
				if (!Regex.IsMatch(text, "^[0-9.]+/[0-9]{1,2}$"))
				{
					throw new InvalidDataException("分流规则异常");
				}
				stringBuilder.Append((num++ % 64 == 0) ? "\r\nAllowedIPs = " : ", ").Append(text);
			}
			if (num < 1000)
			{
				throw new InvalidDataException("分流规则不完整");
			}
		}
		return stringBuilder.ToString();
	}

	public string Config(bool smart = false)
	{
		if (!Host(host) || !Key(privateKey) || !Key(publicKey) || port < 1 || port > 65535 || !IPAddress.TryParse(address, out IPAddress iPAddress) || iPAddress.ToString() != address)
		{
			throw new InvalidDataException("节点配置无效");
		}
		byte[] addressBytes = iPAddress.GetAddressBytes();
		if (addressBytes.Length != 4 || addressBytes[0] != 10 || addressBytes[1] < 96 || addressBytes[1] > 111)
		{
			throw new InvalidDataException("地址不在 Vela 地址池中");
		}
		return "[Interface]\r\nPrivateKey = " + privateKey + "\r\nAddress = " + address + "/32\r\nDNS = 1.1.1.1\r\nMTU = 1380\r\n\r\n[Peer]\r\nPublicKey = " + publicKey + "\r\nEndpoint = " + host + ":" + port + "\r\nAllowedIPs = " + (smart ? SplitRoutes() : "0.0.0.0/0, ::/0") + "\r\nPersistentKeepalive = 25\r\n";
	}
}
