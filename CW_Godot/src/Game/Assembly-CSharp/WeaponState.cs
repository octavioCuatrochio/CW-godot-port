using System;
using System.Collections.Generic;

[Serializable]
internal class WeaponState : cwNetworkSerializable, Convertible, ReusableClass<WeaponState>
{
	public bool isMod;

	public bool singleShot;

	public int bagSize;

	public int clips;

	public float repair_info;

	public bool needReload;

	public string Mods = string.Empty;

	public InvokerState G = new InvokerState();

	private short sBagSize;

	private short sClips;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "isMod", ref isMod, isWrite);
		JSON.ReadWrite(dict, "singleShot", ref singleShot, isWrite);
		JSON.ReadWrite(dict, "bagSize", ref bagSize, isWrite);
		JSON.ReadWrite(dict, "clips", ref clips, isWrite);
		JSON.ReadWrite(dict, "repair_info", ref repair_info, isWrite);
		JSON.ReadWrite(dict, "needReload", ref needReload, isWrite);
		JSON.ReadWrite(dict, "OpticModId", ref Mods, isWrite);
		JSON.ReadWrite(dict, "G", ref G, isWrite);
	}

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref isMod);
		stream.Serialize(ref singleShot);
		sBagSize = (short)bagSize;
		stream.Serialize(ref sBagSize);
		sClips = (short)clips;
		stream.Serialize(ref sClips);
		stream.Serialize(ref repair_info);
		stream.Serialize(ref needReload);
		stream.Serialize(ref Mods);
		if (stream.isFullUpdate)
		{
			G.Serialize(stream);
		}
	}

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref isMod);
		stream.Serialize(ref singleShot);
		stream.Serialize(ref sBagSize);
		bagSize = sBagSize;
		stream.Serialize(ref sClips);
		clips = sClips;
		stream.Serialize(ref repair_info);
		stream.Serialize(ref needReload);
		stream.Serialize(ref Mods);
		if (stream.isFullUpdate)
		{
			G.Deserialize(stream);
		}
	}

	public void Clear()
	{
		isMod = false;
		singleShot = false;
		bagSize = 0;
		clips = 0;
		repair_info = 0f;
		needReload = false;
		Mods = string.Empty;
		G.Clear();
	}

	public void Clone(WeaponState i)
	{
		isMod = i.isMod;
		singleShot = i.singleShot;
		bagSize = i.bagSize;
		clips = i.clips;
		repair_info = i.repair_info;
		needReload = i.needReload;
		Mods = i.Mods;
		G.Clone(i.G);
	}

	public string OnChange(WeaponState i)
	{
		if (isMod != i.isMod)
		{
			return "mod fail";
		}
		if (singleShot != i.singleShot)
		{
			return "singleShot fail";
		}
		if (bagSize != i.bagSize)
		{
			return "bagSize fail";
		}
		if (clips != i.clips)
		{
			return "clips fail";
		}
		if (repair_info != i.repair_info)
		{
			return "repair_info fail";
		}
		if (needReload != i.needReload)
		{
			return "needReload fail";
		}
		if (Mods != i.Mods)
		{
			return "Mods fail";
		}
		return string.Empty;
	}

	public override string ToString()
	{
		return "{ " + isMod + " | " + singleShot + " | " + bagSize + " | " + clips + " | " + repair_info + " | " + needReload + " }";
	}
}
