using System;
using System.Collections.Generic;

[Serializable]
internal class AmmoState : cwNetworkSerializable, Convertible, ReusableClass<AmmoState>
{
	public WeaponEquipedState equiped;

	public WeaponEquipedState preSupportEquiped;

	public int primaryIndex = 127;

	public bool primaryMod;

	public WeaponState primaryState = new WeaponState();

	public int secondaryIndex = 127;

	public bool secondaryMod;

	public WeaponState secondaryState = new WeaponState();

	public int randomSeed;

	public int grenadeCount;

	public bool isAim;

	public bool supportReady;

	public bool ServerReloadStart;

	public bool BlockFireByServer;

	public int WeaponKit;

	public InvokerState G = new InvokerState();

	private short _sPrimaryIndex;

	private short _sSecondaryIndex;

	private short _sGrenadeCount;

	private short _sWeaponKit;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWriteEnum(dict, "equiped", ref equiped, isWrite);
		JSON.ReadWriteEnum(dict, "preSupportEquiped", ref preSupportEquiped, isWrite);
		JSON.ReadWrite(dict, "primaryIndex", ref primaryIndex, isWrite);
		JSON.ReadWrite(dict, "primaryMod", ref primaryMod, isWrite);
		JSON.ReadWrite(dict, "primaryState", ref primaryState, isWrite);
		JSON.ReadWrite(dict, "secondaryIndex", ref secondaryIndex, isWrite);
		JSON.ReadWrite(dict, "secondaryMod", ref secondaryMod, isWrite);
		JSON.ReadWrite(dict, "secondaryState", ref secondaryState, isWrite);
		JSON.ReadWrite(dict, "RandomSeed", ref randomSeed, isWrite);
		JSON.ReadWrite(dict, "grenadeCount", ref grenadeCount, isWrite);
		JSON.ReadWrite(dict, "isAim", ref isAim, isWrite);
		JSON.ReadWrite(dict, "supportReady", ref supportReady, isWrite);
		JSON.ReadWrite(dict, "ServerReloadStart", ref ServerReloadStart, isWrite);
		JSON.ReadWrite(dict, "WeaponKit", ref WeaponKit, isWrite);
		JSON.ReadWrite(dict, "G", ref G, isWrite);
	}

	public void Serialize(eNetworkStream stream)
	{
		BoolToInt boolToInt = new BoolToInt(0);
		char v = (char)equiped;
		stream.Serialize(ref v);
		_sSecondaryIndex = (short)secondaryIndex;
		stream.Serialize(ref _sSecondaryIndex);
		boolToInt.Push(secondaryMod);
		boolToInt.Push(primaryMod);
		boolToInt.Push(isAim);
		boolToInt.Push(supportReady);
		boolToInt.Push(ServerReloadStart);
		stream.Serialize(ref boolToInt.Compressed);
		if (secondaryIndex != 127)
		{
			secondaryState.Serialize(stream);
		}
		_sPrimaryIndex = (short)primaryIndex;
		stream.Serialize(ref _sPrimaryIndex);
		if (primaryIndex != 127)
		{
			primaryState.Serialize(stream);
		}
		stream.Serialize(ref randomSeed);
		_sGrenadeCount = (short)grenadeCount;
		stream.Serialize(ref _sGrenadeCount);
		_sWeaponKit = (short)WeaponKit;
		stream.Serialize(ref _sWeaponKit);
		if (stream.isFullUpdate)
		{
			G.Serialize(stream);
		}
	}

	public void Deserialize(eNetworkStream stream)
	{
		BoolToInt boolToInt = new BoolToInt(5);
		char v = (char)equiped;
		stream.Serialize(ref v);
		equiped = (WeaponEquipedState)v;
		stream.Serialize(ref _sSecondaryIndex);
		secondaryIndex = _sSecondaryIndex;
		stream.Serialize(ref boolToInt.Compressed);
		ServerReloadStart = boolToInt.Pop();
		supportReady = boolToInt.Pop();
		isAim = boolToInt.Pop();
		primaryMod = boolToInt.Pop();
		secondaryMod = boolToInt.Pop();
		if (secondaryIndex != 127)
		{
			secondaryState.Clear();
			secondaryState.Deserialize(stream);
		}
		stream.Serialize(ref _sPrimaryIndex);
		primaryIndex = _sPrimaryIndex;
		if (primaryIndex != 127)
		{
			primaryState.Clear();
			primaryState.Deserialize(stream);
		}
		stream.Serialize(ref randomSeed);
		stream.Serialize(ref _sGrenadeCount);
		grenadeCount = _sGrenadeCount;
		stream.Serialize(ref _sWeaponKit);
		WeaponKit = _sWeaponKit;
		if (stream.isFullUpdate)
		{
			G.Deserialize(stream);
		}
	}

	public void Clear()
	{
		equiped = WeaponEquipedState.none;
		preSupportEquiped = WeaponEquipedState.none;
		primaryIndex = 127;
		primaryMod = false;
		primaryState.Clear();
		secondaryIndex = 127;
		secondaryMod = false;
		secondaryState.Clear();
		randomSeed = 0;
		grenadeCount = 0;
		isAim = false;
		supportReady = false;
		ServerReloadStart = false;
		BlockFireByServer = false;
		WeaponKit = 0;
		G.Clear();
	}

	public void Clone(AmmoState i)
	{
		equiped = i.equiped;
		preSupportEquiped = i.preSupportEquiped;
		primaryIndex = i.primaryIndex;
		primaryMod = i.primaryMod;
		primaryState.Clone(i.primaryState);
		secondaryIndex = i.secondaryIndex;
		secondaryMod = i.secondaryMod;
		secondaryState.Clone(i.secondaryState);
		randomSeed = i.randomSeed;
		grenadeCount = i.grenadeCount;
		isAim = i.isAim;
		supportReady = i.supportReady;
		ServerReloadStart = i.ServerReloadStart;
		WeaponKit = i.WeaponKit;
		G.Clone(i.G);
	}

	public void Restore(AmmoState i)
	{
		primaryState.Clone(i.primaryState);
		secondaryState.Clone(i.secondaryState);
		randomSeed = i.randomSeed;
		grenadeCount = i.grenadeCount;
		WeaponKit = i.WeaponKit;
		G.Clone(i.G);
	}

	public string OnChange(AmmoState i)
	{
		if (i == null)
		{
			return string.Empty;
		}
		bool flag = true;
		if (Peer.ClientGame.LocalPlayer.Ammo != null)
		{
			if (i.primaryState != null && i.primaryState.clips != primaryState.clips && Peer.ClientGame.LocalPlayer.Ammo.cPrimary != null)
			{
				Peer.ClientGame.LocalPlayer.Ammo.cPrimary.state.clips = i.primaryState.clips;
				Peer.ClientGame.LocalPlayer.Ammo.cPrimary.state.bagSize = i.primaryState.bagSize;
			}
			if (i.secondaryState != null && i.secondaryState.clips != secondaryState.clips)
			{
				Peer.ClientGame.LocalPlayer.Ammo.cSecondary.state.clips = i.secondaryState.clips;
				Peer.ClientGame.LocalPlayer.Ammo.cSecondary.state.bagSize = i.secondaryState.bagSize;
			}
			if (randomSeed != i.randomSeed)
			{
				Peer.ClientGame.LocalPlayer.Ammo.state.randomSeed = i.randomSeed;
			}
			if (Peer.ClientGame.LocalPlayer.Ammo.state.ServerReloadStart != i.ServerReloadStart && Globals.I.ReloadScheme == ReloadScheme.Asynchronous)
			{
				Peer.ClientGame.LocalPlayer.Ammo.state.ServerReloadStart = i.ServerReloadStart;
				if (i.ServerReloadStart)
				{
					Peer.ClientGame.LocalPlayer.Ammo.Reload();
				}
			}
			if (Globals.I.ReloadScheme != ReloadScheme.OldSynchronous)
			{
				BlockFireByServer = i.ServerReloadStart;
			}
		}
		if (grenadeCount != i.grenadeCount)
		{
			flag = true;
		}
		if (isAim != i.isAim)
		{
		}
		if (supportReady != i.supportReady)
		{
			flag = true;
		}
		if (primaryIndex != i.primaryIndex)
		{
			flag = true;
		}
		else if (primaryMod != i.primaryMod)
		{
			flag = true;
		}
		if (secondaryIndex != i.secondaryIndex)
		{
			flag = true;
		}
		else if (secondaryMod != i.secondaryMod)
		{
			flag = true;
		}
		if (flag)
		{
			Peer.ClientGame.LocalPlayer.Ammo.state.Restore(i);
		}
		return string.Empty;
	}

	public override string ToString()
	{
		return string.Concat("\nEquiped: ", equiped, " \nRandomSeed: ", randomSeed, " \nGrenadeCount: ", grenadeCount, " \nIsAim: ", isAim, " \nSupportReady: ", supportReady, "\n", secondaryIndex, " ", secondaryMod, " ", secondaryState, " ", primaryIndex, " ", primaryMod, " ", primaryState, "\n");
	}

	public string ToStringTest()
	{
		return string.Concat("Equiped: ", equiped, " RandomSeed: ", randomSeed, " GrenadeCount: ", grenadeCount, " IsAim: ", isAim, " SupportReady: ", supportReady, " ", secondaryIndex, " ", secondaryMod, " ", secondaryState, " ", primaryIndex, " ", primaryMod, " ", primaryState);
	}
}
