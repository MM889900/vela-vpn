namespace Vela;

public static class Order
{
	public static int[] Try(int mode, int failed)
	{
		if (mode != 0)
		{
			return new int[1] { mode };
		}
		return failed switch
		{
			1 => new int[3] { 2, 3, 1 }, 
			2 => new int[3] { 1, 3, 2 }, 
			_ => new int[3] { 2, 1, 3 }, 
		};
	}
}
