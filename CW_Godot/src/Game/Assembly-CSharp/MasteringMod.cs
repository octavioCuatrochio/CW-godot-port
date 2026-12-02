using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class MasteringMod
{
	internal class ModVal
	{
		public string StrVal = string.Empty;

		public bool Multiplication => StrVal.Contains("%");

		public float Val
		{
			get
			{
				if (string.IsNullOrEmpty(StrVal))
				{
					return 0f;
				}
				if (!Multiplication)
				{
					return float.Parse(StrVal);
				}
				if (float.TryParse(StrVal.Substring(0, StrVal.Length - 1), out var result))
				{
					if (result > 0f)
					{
						return 1f + result / 100f;
					}
					return 1f - Godot.Mathf.Abs(result) / 100f;
				}
				return 0f;
			}
		}

		public float PercentVal
		{
			get
			{
				if (!Multiplication)
				{
					return 0f;
				}
				if (float.TryParse(StrVal.Substring(0, StrVal.Length - 1), out var result))
				{
					return result;
				}
				return 0f;
			}
		}
	}

	private int _typeAsInt;

	private int _sightTypeAsInt;

	private int _barrelDeviceTypeAsInt;

	private int _tacticalDeviceTypeAsInt;

	private int _ammoTypeAsInt;

	private string _rarity;

	private float _sensitivity = 1f;

	public string ShortName;

	public string EngShortName;

	public string FullName;

	public string Description;

	public int Id;

	public ModVal Accuracy = new ModVal();

	public ModVal Recoil = new ModVal();

	public ModVal Damage = new ModVal();

	public ModVal Penetration = new ModVal();

	public ModVal Mobility = new ModVal();

	public ModVal EffectiveDistance = new ModVal();

	public ModVal HearDistance = new ModVal();

	public ModVal AimFov = new ModVal();

	public ModVal OpticFov = new ModVal();

	public ModVal ShotGrouping = new ModVal();

	public Dictionary<int, WeaponSpecificModInfo> WeaponSpecificInfo = new Dictionary<int, WeaponSpecificModInfo>();

	public Texture2D SmallIcon;

	public Texture2D BigIcon;

	public Texture Texture;

	public GameObject Prefab;

	public bool IsBasic;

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

	public bool IsCamo => Type == ModType.camo;

	public bool IsAmmo => Type == ModType.ammo;

	public bool IsOpticSight => SightType == SightType.Optic;

	public bool IsCollimatorSight => SightType == SightType.Collimator;

	public bool IsHybridSight => SightType == SightType.Hybrid;

	public bool IsSilencer => BarrelDeviceType == BarrelDeviceType.Silencer;

	public bool IsFlashHider => BarrelDeviceType == BarrelDeviceType.Flashhider;

	public bool IsLtp => TacticalDeviceType == TacticalDeviceType.Ltp;

	public bool IsBullet => AmmoType == AmmoType.Bullet;

	public bool IsFlechette => AmmoType == AmmoType.Flechette;

	public bool IsBuckshot => AmmoType == AmmoType.Buckshot;

	public float Sensitivity => _sensitivity;

	public ModType Type => (ModType)_typeAsInt;

	public SightType SightType => (SightType)_sightTypeAsInt;

	public BarrelDeviceType BarrelDeviceType => (BarrelDeviceType)_barrelDeviceTypeAsInt;

	public TacticalDeviceType TacticalDeviceType => (TacticalDeviceType)_tacticalDeviceTypeAsInt;

	public AmmoType AmmoType => (AmmoType)_ammoTypeAsInt;

	public CamouflageRarity Rarity => (!string.IsNullOrEmpty(_rarity)) ? _rarityConverter[_rarity.ToLower()] : CamouflageRarity.Common;

	public MasteringMod(Dictionary<string, object> dict)
	{
		Convert(dict, isWrite: false);
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "id", ref Id, isWrite);
		JSON.ReadWrite(dict, "mod_short_name", ref ShortName, isWrite);
		JSON.ReadWrite(dict, "naming", ref EngShortName, isWrite);
		JSON.ReadWrite(dict, "mod_name", ref FullName, isWrite);
		JSON.ReadWrite(dict, "description", ref Description, isWrite);
		JSON.ReadWrite(dict, "type", ref _typeAsInt, isWrite);
		JSON.ReadWrite(dict, "accuracy", ref Accuracy.StrVal, isWrite);
		JSON.ReadWrite(dict, "kickback", ref Recoil.StrVal, isWrite);
		JSON.ReadWrite(dict, "killpower", ref Damage.StrVal, isWrite);
		JSON.ReadWrite(dict, "efficiency", ref Penetration.StrVal, isWrite);
		JSON.ReadWrite(dict, "mobility", ref Mobility.StrVal, isWrite);
		JSON.ReadWrite(dict, "effective_distance", ref EffectiveDistance.StrVal, isWrite);
		JSON.ReadWrite(dict, "hear_distance", ref HearDistance.StrVal, isWrite);
		JSON.ReadWrite(dict, "aim_fov", ref AimFov.StrVal, isWrite);
		JSON.ReadWrite(dict, "optic_fov", ref OpticFov.StrVal, isWrite);
		JSON.ReadWrite(dict, "shot_grouping", ref ShotGrouping.StrVal, isWrite);
		JSON.ReadWrite(dict, "is_basic", ref IsBasic, isWrite);
		JSON.ReadWrite(dict, "rarity", ref _rarity, isWrite);
		JSON.ReadWrite(dict, "sense", ref _sensitivity, isWrite);
		JSON.ReadWrite(dict, "sight_type", ref _sightTypeAsInt, isWrite);
		JSON.ReadWrite(dict, "muzzle_type", ref _barrelDeviceTypeAsInt, isWrite);
		JSON.ReadWrite(dict, "tactical_type", ref _tacticalDeviceTypeAsInt, isWrite);
		JSON.ReadWrite(dict, "ammo_type", ref _ammoTypeAsInt, isWrite);
		if (!isWrite) SpanishTables.Mod(Id, ref FullName, ref ShortName, ref Description);
	}

	public override string ToString()
	{
		return string.Concat(EngShortName, "- type: ", Type, " id: ", Id);
	}
}
