namespace Vela;

public class Device
{
	public int id;

	public string name;

	public string revision;

	public string label;

	public string displayName;

	public string platform;

	public string model;

	public string clientVersion;

	public string created;

	public string seen;

	public string lastClientAt;

	public bool paused;

	public string DisplayName
	{
		get
		{
			if (!string.IsNullOrWhiteSpace(label))
			{
				return label;
			}
			return name;
		}
	}

	public override string ToString()
	{
		return DisplayName + "  #" + id + (paused ? " · 已暂停" : "");
	}
}
