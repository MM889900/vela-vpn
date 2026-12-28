using System;
using System.Net.NetworkInformation;
using System.Threading.Tasks;

namespace Vela;

public class Gateway
{
	public string id;

	public string name;

	public string host;

	public string publicKey;

	public int port;

	public int latency = -1;

	public override string ToString()
	{
		return name + ((latency < 0) ? "   ·   未测得延迟" : ("   ·   " + latency + " ms"));
	}

	public async Task Probe()
	{
		latency = -1;
		try
		{
			if (!Profile.Host(host))
			{
				return;
			}
			using Ping p = new Ping();
			PingReply pingReply = await p.SendPingAsync(host, 1200);
			if (pingReply.Status == IPStatus.Success)
			{
				latency = (int)pingReply.RoundtripTime;
			}
		}
		catch (Exception)
		{
		}
	}
}
