using System;

internal class EnumNames
{
	public static string[] GameModeNames = new string[4] { "Deathmatch", "TeamElimination", "TargetDesignation", "TacticalConquest" };

	public static string[] PlacementTypeNames = new string[3] { "3-2", "4-7", "5-8" };

	private static string[] WeaponsNames = new string[128]
	{
		"pm", "aps", "glock", "kedr", "mp5k", "kac_pdw", "IJ52", "usp_match", "p226", "SR3M",
		"Bizon2", "SCARL", "rpk74", "tkpd1", "RJ", "mp5sd6", "wilson", "pernach", "veresk", "hk416c",
		"tkpds", "sv98", "m14cqb", "m14s", "val", "benelli", "mr133", "akms", "beretta", "python",
		"scorpion", "saiga", "gsh18", "rfb", "vltor", "ksg", "pdr", "dtsrs", "akms_gold", "ak105",
		"dtsrs2", "vss", "usp", "pmm", "PKP", "aek", "berettaPre", "M40A6", "mp5spec", "p90",
		"DE", "sphinx", "p90_prem", "g36c", "_9a91", "ak12", "iar", "mp7", "sks", "kriss",
		"mosina", "pph", "tt", "svu", "t5000", "spas", "noveske", "glock17", "val_mod3", "sw",
		"scarh", "auga3", "rpd", "vihlop", "saigaFull", "ak74", "acr", "hk417", "fnp45t", "x95",
		"pecheneg", "vityaz", "grach", "svd", "ump", "mdr", "an94", "awm", "c1911", "uzi",
		"sa58", "ij43c", "thor", "mpx", "fseven", "hk243", "qbu", "mdrc", "aksu", "isr",
		"fabarm", "101", "102", "103", "104", "105", "106", "107", "108", "109",
		"110", "111", "112", "113", "114", "115", "116", "117", "118", "119",
		"120", "121", "mortar", "self", "knife", "headshot", "grenade", "none"
	};

	public static string GameModeName(GameMode type)
	{
		if (type == GameMode.dontKnow || type == GameMode.none)
		{
			return "none";
		}
		return GameModeNames[(int)type];
	}

	public static string PlacementTypeName(PlacementType type)
	{
		return PlacementTypeNames[(int)type];
	}

	public static string Weapons(Weapons b)
	{
		return WeaponsNames[(int)b];
	}

	public static string Weapons(byte b)
	{
		if (!isDefined.isWeapons(b))
		{
			return "none";
		}
		return WeaponsNames[b];
	}

	public static string Weapons(int b)
	{
		if (!isDefined.isWeapons(b))
		{
			return "none";
		}
		return WeaponsNames[b];
	}

	public static int WeaponsID(string name)
	{
		Weapons weapons = (Weapons)(int)Enum.Parse(typeof(Weapons), name);
		if (!isDefined.isWeapons((byte)weapons))
		{
			return -1;
		}
		return (int)weapons;
	}

	public static int KillMethodID(string name)
	{
		for (int i = 0; i < WeaponsNames.Length; i++)
		{
			if (WeaponsNames[i] == name)
			{
				return i;
			}
		}
		return 0;
	}
}
