using System;

namespace Vela;

public class Denied : Exception
{
	public Denied(string s)
		: base(s)
	{
	}
}
