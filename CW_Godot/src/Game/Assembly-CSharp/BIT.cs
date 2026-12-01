using System.Collections.Generic;

internal class BIT
{
	public static List<int> INDEXES(int f)
	{
		List<int> list = new List<int>();
		int num = 0;
		do
		{
			if (f % 2 == 1)
			{
				list.Add(num);
			}
			f /= 2;
			num++;
		}
		while (f != 0);
		return list;
	}

	public static bool AND(short f, short s)
	{
		return (f & s) != 0;
	}

	public static bool AND(byte f, byte s)
	{
		return (f & s) != 0;
	}

	public static bool AND(int f, int s)
	{
		return (f & s) != 0;
	}

	public static bool AND(ulong f, ulong s)
	{
		return (f & s) != 0;
	}
}
