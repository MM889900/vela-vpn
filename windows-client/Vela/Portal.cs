using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Vela;

public class Portal : IDisposable
{
	private readonly HttpClient client;

	private readonly CookieContainer jar = new CookieContainer();

	public bool Remember;

	private const string Store = "Software\\Vela3";

	private static byte[] Entropy = Encoding.UTF8.GetBytes("Vela.Session.v2");

	public static void Forget()
	{
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Vela3");
		registryKey.DeleteValue("Session", throwOnMissingValue: false);
	}

	public static Portal Resume(out string origin)
	{
		origin = "https://ios3.cn";
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Vela3");
		if (!(registryKey.GetValue("Session") is byte[] array))
		{
			return null;
		}
		string[] array2 = Encoding.UTF8.GetString(ProtectedData.Unprotect(array, Entropy, (DataProtectionScope)0)).Split('|');
		if (array2.Length != 2 || array2[0] != "https://ios3.cn" || !Regex.IsMatch(array2[1], "\\A[a-f0-9]{64}\\z"))
		{
			throw new InvalidDataException();
		}
		Portal portal = new Portal(array2[0])
		{
			Remember = true
		};
		portal.jar.Add(portal.client.BaseAddress, new Cookie("vela_refresh", array2[1], "/api/auth"));
		origin = array2[0];
		return portal;
	}

	private void Save()
	{
		Cookie cookie = jar.GetCookies(new Uri(client.BaseAddress, "auth/refresh"))["vela_refresh"];
		if (cookie == null)
		{
			throw new InvalidDataException("会话不可用");
		}
		byte[] bytes = Encoding.UTF8.GetBytes(client.BaseAddress.GetLeftPart(UriPartial.Authority) + "|" + cookie.Value);
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Vela3");
		registryKey.SetValue("Session", ProtectedData.Protect(bytes, Entropy, (DataProtectionScope)0));
	}

	public Portal(string site)
	{
		if (!Uri.TryCreate(site.Trim(), UriKind.Absolute, out Uri result) || result.Scheme != "https" || result.UserInfo != "" || result.AbsolutePath != "/" || result.Query != "" || result.Fragment != "" || !Profile.Host(result.Host))
		{
			throw new ArgumentException("请输入完整的 HTTPS 站点地址，不含路径");
		}
		HttpClientHandler handler = new HttpClientHandler
		{
			AllowAutoRedirect = false,
			UseCookies = true,
			CookieContainer = jar,
			UseProxy = false
		};
		client = new HttpClient(handler)
		{
			BaseAddress = new Uri(result.GetLeftPart(UriPartial.Authority) + "/api/"),
			Timeout = TimeSpan.FromSeconds(12L),
			MaxResponseContentBufferSize = 1048576L
		};
		client.DefaultRequestHeaders.Add("Origin", result.GetLeftPart(UriPartial.Authority));
	}

	public static T Parse<T>(byte[] b)
	{
		if (typeof(T) == typeof(JsonElement))
		{
			return JsonSerializer.Deserialize<T>(b);
		}
		using MemoryStream stream = new MemoryStream(b);
		return (T)new DataContractJsonSerializer(typeof(T)).ReadObject((Stream)stream);
	}

	public async Task<T> Call<T>(string path, object data = null, bool retry = true)
	{
		using HttpRequestMessage request = new HttpRequestMessage((data == null) ? HttpMethod.Get : HttpMethod.Post, path);
		if (data != null)
		{
			using MemoryStream memoryStream = new MemoryStream();
			JsonSerializer.Serialize(memoryStream, data, data.GetType(), new JsonSerializerOptions
			{
				IncludeFields = true
			});
			request.Content = new ByteArrayContent(memoryStream.ToArray());
			request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
		}
		using HttpResponseMessage response = await client.SendAsync(request);
		if (((response.StatusCode == HttpStatusCode.Unauthorized) & retry) && !path.StartsWith("auth/"))
		{
			await Call<Result>("auth/refresh", new object(), retry: false);
			return await Call<T>(path, data, retry: false);
		}
		byte[] b = await response.Content.ReadAsByteArrayAsync();
		if (!response.IsSuccessStatusCode)
		{
			string text = "请求失败 · HTTP " + (int)response.StatusCode;
			try
			{
				Result result = Parse<Result>(b);
				if (result.data != null && result.data.message != null)
				{
					text = result.data.message;
				}
			}
			catch (Exception)
			{
			}
			if (path == "auth/refresh" && response.StatusCode == HttpStatusCode.Unauthorized && Remember)
			{
				Forget();
			}
			if (response.StatusCode == HttpStatusCode.Forbidden || response.StatusCode == HttpStatusCode.Unauthorized)
			{
				throw new Denied(text);
			}
			if (LinkHealth.Temporary((int)response.StatusCode))
			{
				throw new HttpRequestException(text);
			}
			if (path == "desktop" || path == "desktop/profile")
			{
				throw new Denied(text);
			}
			throw new InvalidOperationException(text);
		}
		if (Remember && (path == "auth/login" || path == "auth/refresh"))
		{
			Save();
		}
		return Parse<T>(b);
	}

	public void Dispose()
	{
		client.Dispose();
	}
}
