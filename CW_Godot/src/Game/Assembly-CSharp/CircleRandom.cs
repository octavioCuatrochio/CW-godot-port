using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class CircleRandom
{
	private int counts = -1;

	private int prevI;

	public void InitNew(int count)
	{
		counts = count;
		prevI = 0;
	}

	public void InitStatic(int count)
	{
		if (counts == -1)
		{
			counts = count;
			prevI = 0;
		}
	}

	public int Get()
	{
		int num = (int)(CW.Port.Random.value * (float)counts);
		if (num == prevI)
		{
			num++;
		}
		if (num == counts)
		{
			num = 0;
		}
		prevI = num;
		return num;
	}

	public int GetI()
	{
		int num = (int)(CW.Port.Random.value * (float)counts);
		if (num == prevI)
		{
			num++;
		}
		if (num > counts)
		{
			num = 0;
		}
		prevI = num;
		return num + 1;
	}

	public int GetNonStatic()
	{
		return (int)(CW.Port.Random.value * (float)(counts + 1)) + 1;
	}
}
