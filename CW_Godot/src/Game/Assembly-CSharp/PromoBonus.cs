using System;
using System.Collections.Generic;

[Serializable]
internal class PromoBonus : Convertible
{
	public PromoBonusType type;

	public int amount;

	public int weapindex = -1;

	public int SkillIndex = -1;

	public int rent_days;

	public PromoBonus(PromoBonusType type, int amount = 0, int weapindex = -1, int skillIndex = -1, int rent_days = 0)
	{
		this.type = type;
		this.amount = amount;
		this.weapindex = weapindex;
		SkillIndex = skillIndex;
		this.rent_days = rent_days;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
	}
}
