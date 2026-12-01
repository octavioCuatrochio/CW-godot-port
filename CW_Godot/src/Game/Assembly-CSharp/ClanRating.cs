using System;
using System.Collections.Generic;

[Serializable]
internal class ClanRating : Convertible
{
	public string tag;

	public string name;

	public float gamers_count;

	public float exp;

	public int ID;

	public int create_date;

	private static float tag_width = 86.8f;

	private static float name_width = 174f;

	private static float gamers_count_width = 58.2f;

	public static float Tag_Width => (!(tag_width < 200f)) ? 200f : tag_width;

	public static float Name_Width => (!(name_width < 300f)) ? 300f : name_width;

	public static float Gamers_Count_Width
	{
		get
		{
			float result;
			if (gamers_count_width > 50f)
			{
				result = ((!(gamers_count_width < 200f)) ? 200f : gamers_count_width);
			}
			else
			{
				result = 50f;
			}
			return result;
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "tag", ref tag, isWrite);
		JSON.ReadWrite(dict, "name", ref name, isWrite);
		JSON.ReadWrite(dict, "clan_exp", ref exp, isWrite);
		JSON.ReadWrite(dict, "gamers_count", ref gamers_count, isWrite);
		JSON.ReadWrite(dict, "id", ref ID, isWrite);
		JSON.ReadWrite(dict, "create_date", ref create_date, isWrite);
		if (tag_width < (float)tag.Length * 6.2f)
		{
			tag_width = (float)tag.Length * 6.2f;
		}
		if (name_width < (float)name.Length * 6.2f + 50f)
		{
			name_width = (float)name.Length * 6.2f + 50f;
		}
		if (gamers_count_width < (float)gamers_count.ToString().Length * 8.2f + 50f)
		{
			gamers_count_width = (float)gamers_count.ToString().Length * 8.2f + 50f;
		}
	}
}
