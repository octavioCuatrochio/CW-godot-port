using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Balancer : ReusableClass<Balancer>
{
	private bool grow;

	private int stepDelay;

	private int currentHeight;

	private int maxHeight;

	private int ticked;

	private float GameStartTimeSinceStartup = -1f;

	private int Rate => CVars.g_tickrate;

	public int Count
	{
		get
		{
			int result = 0;
			if (GameStartTimeSinceStartup == -1f)
			{
				GameStartTimeSinceStartup = (CW.Port.GameTime.realtimeSinceStartup);
			}
			if ((CW.Port.GameTime.realtimeSinceStartup) > GameStartTimeSinceStartup + 1f)
			{
				GameStartTimeSinceStartup++;
				ticked -= Rate;
			}
			int num = (int)(((CW.Port.GameTime.realtimeSinceStartup) - GameStartTimeSinceStartup) / (1f / (float)Rate));
			int num2 = num - ticked;
			if (num2 > 0)
			{
				if (stepDelay == 0)
				{
					if (num2 > Rate / 2)
					{
						maxHeight = 3;
					}
					else if (num2 > Rate / 4)
					{
						maxHeight = 2;
					}
					else if (num2 > 2)
					{
						maxHeight = 1;
					}
					else
					{
						maxHeight = 0;
					}
					stepDelay = maxHeight;
					if (stepDelay != 0)
					{
						grow = true;
					}
				}
				if (grow)
				{
					currentHeight++;
				}
				else if (currentHeight != 0)
				{
					currentHeight--;
				}
				if (currentHeight == maxHeight && grow)
				{
					grow = false;
				}
				if (currentHeight == 0 && stepDelay != 0)
				{
					stepDelay--;
				}
				result = currentHeight + 1;
			}
			else if (num2 > 0)
			{
			}
			return result;
		}
	}

	public virtual void AdvanceTick()
	{
		ticked++;
	}

	public void Clear()
	{
		grow = false;
		stepDelay = 0;
		currentHeight = 0;
		maxHeight = 0;
		ticked = 0;
		GameStartTimeSinceStartup = -1f;
	}

	public void Clone(Balancer i)
	{
		grow = i.grow;
		stepDelay = i.stepDelay;
		currentHeight = i.currentHeight;
		maxHeight = i.maxHeight;
		ticked = i.ticked;
		GameStartTimeSinceStartup = i.GameStartTimeSinceStartup;
	}
}
