using System.Collections.Generic;

namespace Assets.Scripts.Camouflage;

internal class CamouflageInfo
{
	private int _id;

	private int _currency;

	private int _price;

	private bool _free;

	private int _freeType;

	private int _freeCount;

	private float _scale;

	private string _rarity = "common";

	public string ShortName = "STANDART";

	public string FullName = "Default PMC color (no camo)";

	private Dictionary<string, CamouflageRarity> _rarityConverter = new Dictionary<string, CamouflageRarity>
	{
		{
			CamouflageRarity.Common.ToString().ToLower(),
			CamouflageRarity.Common
		},
		{
			CamouflageRarity.Rare.ToString().ToLower(),
			CamouflageRarity.Rare
		},
		{
			CamouflageRarity.Infrequent.ToString().ToLower(),
			CamouflageRarity.Infrequent
		},
		{
			CamouflageRarity.Pro.ToString().ToLower(),
			CamouflageRarity.Pro
		},
		{
			CamouflageRarity.Legendary.ToString().ToLower(),
			CamouflageRarity.Legendary
		},
		{
			CamouflageRarity.Secret.ToString().ToLower(),
			CamouflageRarity.Secret
		},
		{
			CamouflageRarity.Unique.ToString().ToLower(),
			CamouflageRarity.Unique
		}
	};

	public Currency CurrencyType => (Currency)_currency;

	public CamouflageRarity Rarity => _rarityConverter[_rarity];

	public int Id => _id;

	public int Price => _price;

	public bool Free => _free;

	public int FreeCount => _freeCount;

	public FreeType FreeType => (FreeType)_freeType;

	public float Scale => _scale;

	public bool Locked => !Main.UserInfo.Mastering.WearStates.ContainsKey(_id);

	public bool Available
	{
		get
		{
			if (_free)
			{
				if (FreeType == FreeType.Level)
				{
					return Main.UserInfo.PlayerLevel >= _freeCount;
				}
				if (FreeType == FreeType.Achievement)
				{
					return Main.UserInfo.achievementsInfos[_freeCount].Complete;
				}
			}
			return false;
		}
	}

	public CamouflageInfo()
	{
		FullName = SpanishTables.DefaultCamo(FullName);
	}

	public CamouflageInfo(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "id", ref _id, isWrite);
		JSON.ReadWrite(dict, "mod_short_name", ref ShortName, isWrite);
		JSON.ReadWrite(dict, "mod_name", ref FullName, isWrite);
		JSON.ReadWrite(dict, "currency_for_character", ref _currency, isWrite);
		JSON.ReadWrite(dict, "price_for_character", ref _price, isWrite);
		JSON.ReadWrite(dict, "rarity", ref _rarity, isWrite);
		JSON.ReadWrite(dict, "free", ref _free, isWrite);
		JSON.ReadWrite(dict, "free_for", ref _freeType, isWrite);
		JSON.ReadWrite(dict, "free_counter", ref _freeCount, isWrite);
		JSON.ReadWrite(dict, "scale_for_character", ref _scale, isWrite);
		if (_scale <= 0f)
		{
			_scale = 8f;
		}
		if (!isWrite) { string desc = null; SpanishTables.Mod(_id, ref FullName, ref ShortName, ref desc); }
	}
}
