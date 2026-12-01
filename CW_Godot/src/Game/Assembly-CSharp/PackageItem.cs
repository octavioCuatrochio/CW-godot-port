using System;
using System.Collections.Generic;

[Serializable]
internal class PackageItem : Convertible
{
	public PackageItemType type;

	public int ID;

	public int rentTime = -1;

	public PackageItem()
	{
	}

	public PackageItem(Dictionary<string, object> dict)
	{
		JSON.ReadWriteEnum(dict, "type", ref type, isWrite: false);
		JSON.ReadWrite(dict, "id", ref ID, isWrite: false);
		JSON.ReadWrite(dict, "rentTime", ref rentTime, isWrite: false);
	}

	public void Unlock()
	{
		if (type == PackageItemType.skill)
		{
			if (rentTime > 0)
			{
				if (Main.UserInfo.skillsInfos[ID].rentEnd - HtmlLayer.serverUtc < 0 && Main.UserInfo.skillsInfos[ID].Unlocked)
				{
					return;
				}
				if (Main.UserInfo.skillsInfos[ID].rentEnd - HtmlLayer.serverUtc > 0)
				{
					Main.UserInfo.skillsInfos[ID].rentEnd = Main.UserInfo.skillsInfos[ID].rentEnd - HtmlLayer.serverUtc + rentTime * 24 * 60 * 60 + HtmlLayer.serverUtc;
				}
				else
				{
					Main.UserInfo.skillsInfos[ID].rentEnd = rentTime * 24 * 60 * 60 + HtmlLayer.serverUtc;
				}
				Main.UserInfo.skillsInfos[ID].Unlocked = true;
			}
			else
			{
				Main.UserInfo.skillsInfos[ID].Unlocked = true;
			}
		}
		if (type != PackageItemType.weapon || (Main.UserInfo.weaponsStates[ID].rentEnd - HtmlLayer.serverUtc < 0 && Main.UserInfo.weaponsStates[ID].Unlocked))
		{
			return;
		}
		if (rentTime > 0)
		{
			if (Main.UserInfo.weaponsStates[ID].rentEnd - HtmlLayer.serverUtc > 0)
			{
				Main.UserInfo.weaponsStates[ID].rentEnd = Main.UserInfo.weaponsStates[ID].rentEnd - HtmlLayer.serverUtc + rentTime * 24 * 60 * 60 + HtmlLayer.serverUtc;
			}
			else
			{
				Main.UserInfo.weaponsStates[ID].rentEnd = rentTime * 24 * 60 * 60 + HtmlLayer.serverUtc;
			}
			Main.UserInfo.weaponsStates[ID].Unlocked = true;
		}
		else
		{
			Main.UserInfo.weaponsStates[ID].Unlocked = true;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
	}
}
