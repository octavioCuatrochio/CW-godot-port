using System;
using System.Collections.Generic;

[Serializable]
internal class PackageElements : Convertible
{
	public WeaponBlockUnlocked set = WeaponBlockUnlocked.none;

	public Weapons weapon = Weapons.none;

	public Skills skill = Skills.none;

	public PackagesType type;

	public string name = string.Empty;

	public string description = string.Empty;

	public float price;

	public int current;

	public PackageElements()
	{
	}

	public PackageElements(Dictionary<string, object> dict)
	{
		JSON.ReadWriteEnum(dict, "type", ref type, isWrite: false);
		if (type == PackagesType.twoSkills)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
		}
		else if (type == PackagesType.threeSkills)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
		}
		else if (type == PackagesType.fourSkills)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
		}
		else if (type == PackagesType.primaryOneSkill)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
		}
		else if (type == PackagesType.primaryTwoSkills)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "skills", ref skill, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
		}
		else if (type == PackagesType.twoPrimary)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
		}
		else if (type == PackagesType.threeSecondary)
		{
			JSON.ReadWrite(dict, "name", ref name, isWrite: false);
			JSON.ReadWrite(dict, "description", ref description, isWrite: false);
			JSON.ReadWrite(dict, "price", ref price, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
			JSON.ReadWriteEnum(dict, "weapon", ref weapon, isWrite: false);
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "current", ref current, isWrite);
	}

	private void F()
	{
	}
}
