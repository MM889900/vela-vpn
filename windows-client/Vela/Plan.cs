using System;
using System.Globalization;
using System.Linq;

namespace Vela;

public class Plan
{
	public string title;

	public string until;

	public string used;

	public string quota;

	public int slots;

	public int deviceManagement;

	public Device[] devices;

	public Gateway[] nodes;

	public DateTime Expires => DateTimeOffset.Parse(until, CultureInfo.InvariantCulture).UtcDateTime;

	public bool Valid(int device, Gateway node, string revision)
	{
		if (Expires > DateTime.UtcNow && long.Parse(used) < long.Parse(quota) && devices.Any((Device x) => x.id == device && !x.paused && x.revision == revision))
		{
			return nodes.Any((Gateway n) => n.id == node.id && n.publicKey == node.publicKey && n.host == node.host && n.port == node.port);
		}
		return false;
	}
}
