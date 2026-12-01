using System;
using System.Collections.Generic;

[Serializable]
internal class ContractsState : Convertible
{
	private bool bContractDatbaseSend;

	public ContractInfo[] easy;

	public ContractInfo[] normal;

	public ContractInfo[] hard;

	private int easyIndex;

	private int normalIndex;

	private int hardIndex;

	public int easyCounter = -1;

	public int normalCounter = -1;

	public int hardCounter = -1;

	private int timerEnd = -1;

	public ContractInfo[] Easy => easy;

	public ContractInfo[] Normal => normal;

	public ContractInfo[] Hard => hard;

	public ContractInfo CurrentEasy
	{
		get
		{
			if (easyIndex >= 0)
			{
				return easy[easyIndex];
			}
			return easy[0];
		}
	}

	public ContractInfo CurrentNormal
	{
		get
		{
			if (easyIndex >= 0)
			{
				return normal[normalIndex];
			}
			return normal[0];
		}
	}

	public ContractInfo CurrentHard
	{
		get
		{
			if (easyIndex >= 0)
			{
				return hard[hardIndex];
			}
			return hard[0];
		}
	}

	public int CurrentEasyIndex
	{
		get
		{
			return easyIndex;
		}
		set
		{
			easyIndex = value;
		}
	}

	public int CurrentNormalIndex
	{
		get
		{
			return normalIndex;
		}
		set
		{
			normalIndex = value;
		}
	}

	public int CurrentHardIndex
	{
		get
		{
			return hardIndex;
		}
		set
		{
			hardIndex = value;
		}
	}

	public int CurrentEasyCount
	{
		get
		{
			return easyCounter;
		}
		set
		{
			easyCounter = value;
		}
	}

	public int CurrentNormalCount
	{
		get
		{
			return normalCounter;
		}
		set
		{
			normalCounter = value;
		}
	}

	public int CurrentHardCount
	{
		get
		{
			return hardCounter;
		}
		set
		{
			hardCounter = value;
		}
	}

	public int DeltaTime
	{
		get
		{
			int num = timerEnd - HtmlLayer.serverUtc;
			if (num < 0)
			{
				if (!Main.IsGameLoaded && !bContractDatbaseSend)
				{
					Main.AddDatabaseRequest<LoadProfile>(new object[0]);
					bContractDatbaseSend = true;
				}
				return num;
			}
			if (timerEnd - HtmlLayer.serverUtc >= 0)
			{
				bContractDatbaseSend = false;
			}
			return timerEnd - HtmlLayer.serverUtc;
		}
		set
		{
			timerEnd = value;
		}
	}

	public ContractsState()
	{
	}

	public ContractsState(Dictionary<string, object> dict)
	{
		easy = ParseContractArray(dict, "easy");
		normal = ParseContractArray(dict, "normal");
		hard = ParseContractArray(dict, "hard");
	}

	private ContractInfo[] ParseContractArray(Dictionary<string, object> dict, string name)
	{
		Dictionary<string, object>[] array = (Dictionary<string, object>[])dict[name];
		ContractInfo[] array2 = new ContractInfo[array.Length];
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i] = new ContractInfo(array[i], name, i);
		}
		return array2;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "current_easy", ref easyIndex, isWrite);
		JSON.ReadWrite(dict, "current_normal", ref normalIndex, isWrite);
		JSON.ReadWrite(dict, "current_hard", ref hardIndex, isWrite);
		JSON.ReadWrite(dict, "easy_counter", ref easyCounter, isWrite);
		JSON.ReadWrite(dict, "normal_counter", ref normalCounter, isWrite);
		JSON.ReadWrite(dict, "hard_counter", ref hardCounter, isWrite);
		JSON.ReadWrite(dict, "timer_end", ref timerEnd, isWrite);
	}

	public int getCurrentCount(int index)
	{
		return index switch
		{
			0 => easyCounter, 
			1 => normalCounter, 
			2 => hardCounter, 
			_ => 0, 
		};
	}
}
