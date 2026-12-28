namespace Vela;

public sealed class LinkHealth
{
	public int Misses { get; private set; }

	public bool Failed(bool success)
	{
		Misses = ((!success) ? (Misses + 1) : 0);
		return Misses >= 4;
	}

	public void Reset()
	{
		Misses = 0;
	}

	public static int Delay(int attempt)
	{
		return attempt switch
		{
			0 => 2, 
			1 => 4, 
			2 => 8, 
			3 => 15, 
			_ => 30, 
		};
	}

	public static bool Temporary(int status)
	{
		if (status != 408 && status != 429)
		{
			if (status >= 500)
			{
				return status < 600;
			}
			return false;
		}
		return true;
	}
}
