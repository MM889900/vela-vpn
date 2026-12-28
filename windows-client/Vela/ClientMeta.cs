using System;
using System.Runtime.InteropServices;

namespace Vela;

public class ClientMeta
{
	public string platform = "WINDOWS";

	public string model = "Windows " + Environment.OSVersion.Version?.ToString() + " / " + RuntimeInformation.OSArchitecture;

	public string clientVersion = "3.0.0-rc.7";
}
