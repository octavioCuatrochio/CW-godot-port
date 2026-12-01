using CW.Port;
using CW.UI;

internal class WWWUtil
{
	internal const string StandaloneDBRoot = "/";

	internal const string StandaloneDBIp = "gw-01.contractwarsgame.com";

	internal const string StandaloneVanillaDBIp = "cw-revival.contractwarsgame.com";

	internal const string StandaloneTestDBIp = "dev.contractwarsgame.com";

	internal const string StandaloneTestDBIp2 = "dev2.contractwarsgame.com";

	public static string mirror = string.Empty;

	public static bool contentIpLoaded;

	public static string protocol => CVars.n_protocol;

	public static string contentProtocol => CVars.n_contentProtocol;

	public static string extension => (!Main.ExternalContent) ? ".prefab" : ".unity3d";

	public static string ContentHost => contentProtocol + contentWWW;

	public static string databaseWWW => Globals.I.databaseIP + Globals.I.databaseRoot;

	public static string contentWWW
	{
		get
		{
			if (mirror == string.Empty)
			{
				mirror = Globals.I.contentIP[(int)(Random.value * (float)Globals.I.contentIP.Length)];
			}
			return mirror + Globals.I.contentRoot;
		}
	}

	public static string HttpMSWWW()
	{
		return CVars.n_protocol + databaseWWW + "ms/";
	}

	public static string infoWWW(string name)
	{
		return CVars.n_protocol + databaseWWW + "info/" + name;
	}

	public static string musicWWW(string name)
	{
		return contentProtocol + contentWWW + "Music/" + name;
	}

	public static string levelsWWW(string name)
	{
		string text = ((!Main.ExternalContent) ? ".unity" : ".unity3d");
		return contentProtocol + contentWWW + "Levels/" + name + text;
	}

	public static string weaponsWWW(string name)
	{
		return contentProtocol + contentWWW + "Entities/weapons/" + name + extension;
	}

	public static string handsWWW(string name)
	{
		return contentProtocol + contentWWW + "Entities/weapons-hands/" + name + "-hands" + extension;
	}

	public static string lodsWWW(string name)
	{
		return contentProtocol + contentWWW + "Entities/weapons-lods/" + name + "-lod" + extension;
	}

	public static string rootWWW(string name)
	{
		return contentProtocol + contentWWW + name + extension;
	}

	public static string rootWWWNoExtension(string name)
	{
		return contentProtocol + contentWWW + name;
	}

	public static string levelsplashWWW(string name)
	{
		return contentProtocol + contentWWW + "img/levelsplash/" + name + ".jpg";
	}

	public static string leagueAdWWW(string name)
	{
		return contentProtocol + contentWWW + "League/img/ad/" + name + ".jpg";
	}

	public static string leaguePrizeWWW(string name)
	{
		return contentProtocol + contentWWW + "League/img/prize/" + name + ".png";
	}

	public static string leagueRulesWWW()
	{
		return contentProtocol + contentWWW + "League/rules.txt";
	}

	public static string AdditiveAsset(string name)
	{
		return contentProtocol + contentWWW + "Events/Winter/" + name + extension;
	}

	public static string modIconWWW(string name)
	{
		if (mirror == string.Empty)
		{
			mirror = Globals.I.contentIP[(int)(Random.value * (float)Globals.I.contentIP.Length)];
		}
		return CVars.n_contentProtocol + mirror + Globals.I.contentRoot + "files/customization/mod/icons/" + name + ".png";
	}

	public static string camoIconWWW(string name)
	{
		if (mirror == string.Empty)
		{
			mirror = Globals.I.contentIP[(int)(Random.value * (float)Globals.I.contentIP.Length)];
		}
		return CVars.n_contentProtocol + mirror + Globals.I.contentRoot + "files/customization/camo/icons/" + name + ".jpg";
	}

	public static string camoTextureWWW(string name)
	{
		if (mirror == string.Empty)
		{
			mirror = Globals.I.contentIP[(int)(Random.value * (float)Globals.I.contentIP.Length)];
		}
		return CVars.n_contentProtocol + mirror + Globals.I.contentRoot + "files/customization/camo/textures/" + name + ".unity3d";
	}

	public static string levelsUrl(string name)
	{
		if (Main.ExternalContent)
		{
			return "Levels/" + name + ".unity3d";
		}
		return "Levels/" + name + ".unity";
	}

	public static string weaponsUrl(string name)
	{
		return Utility.GetWeaponPrefabPath(name) + Utility.GetWeaponPrefabName(name) + extension;
	}

	public static string handsUrl(string name)
	{
		return Utility.GetWeaponPrefabPath(name, WeaponPrefabType.Hands) + Utility.GetWeaponPrefabName(name, WeaponPrefabType.Hands) + extension;
	}

	public static string lodsUrl(string name)
	{
		return Utility.GetWeaponPrefabPath(name, WeaponPrefabType.Lod) + Utility.GetWeaponPrefabName(name, WeaponPrefabType.Lod) + extension;
	}

	public static string ModsUrl(MasteringMod mod)
	{
		return Utility.GetModPrefabPath() + Utility.GetModPrefabName(mod) + extension;
	}

	public static string ModsLodUrl(MasteringMod mod)
	{
		return Utility.GetModPrefabPath(WeaponPrefabType.Lod) + Utility.GetModPrefabName(mod, WeaponPrefabType.Lod) + extension;
	}

	public static string rootUrl(string name)
	{
		return name + extension;
	}

	public static string rootUrlNoExtension(string name)
	{
		return name;
	}

	public static string levelsplashUrl(string name)
	{
		return "img/levelsplash/" + name + ".jpg";
	}

	public static string leagueAdUrl(string name)
	{
		return "League/img/ad/" + name + ".jpg";
	}

	public static string leaguePrizeUrl(string name)
	{
		return "League/img/prize/" + name + ".png";
	}

	public static string leagueRulesUrl()
	{
		return "League/rules.txt";
	}

	public static string AdditiveAssetUrl(string name)
	{
		return "Events/Winter/" + name + extension;
	}

	public static void ChangeContentServer()
	{
		mirror = Globals.I.contentIP[(int)(Random.value * (float)Globals.I.contentIP.Length)];
	}

	public static string GetRandomContentServer()
	{
		return contentProtocol + Globals.I.contentIP[(int)(Random.value * (float)Globals.I.contentIP.Length)] + Globals.I.contentRoot;
	}
}
