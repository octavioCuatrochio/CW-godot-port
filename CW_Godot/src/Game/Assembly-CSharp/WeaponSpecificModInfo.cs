using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class WeaponSpecificModInfo
{
	public int Mp;

	public int Level;

	public int Index;

	public int ParentLevel;

	public int ParentIndex;

	public bool HasParent;

	public int AimFov;

	public string Device;

	public string[] DisabledGameObjects = new string[0];

	public Vector3 Scale = Vector3.zero;

	public Vector3 Shift = Vector3.zero;

	public Vector3 AimDelta = Vector3.zero;

	public WeaponSpecificModInfo(Dictionary<string, object> modData, int metaId, int index)
	{
		HasParent = modData.ContainsKey("p_meta") && modData.ContainsKey("p_col");
		if (modData.ContainsKey("device"))
		{
			Device = modData["device"].ToString();
		}
		if (modData.ContainsKey("p_meta"))
		{
			ParentLevel = int.Parse(modData["p_meta"].ToString());
		}
		if (modData.ContainsKey("p_col"))
		{
			ParentIndex = int.Parse(modData["p_col"].ToString());
		}
		if (modData.ContainsKey("mp"))
		{
			Mp = int.Parse(modData["mp"].ToString());
		}
		if (modData.ContainsKey("aimfov"))
		{
			AimFov = int.Parse(modData["aimfov"].ToString());
		}
		Level = metaId;
		Index = index;
		if (modData.ContainsKey("scale"))
		{
			float num = float.Parse(modData["scale"].ToString());
			Scale = new Vector3(num, num, num);
		}
		float x = 0f;
		if (modData.ContainsKey("xshift"))
		{
			x = float.Parse(modData["xshift"].ToString());
		}
		float y = 0f;
		if (modData.ContainsKey("yshift"))
		{
			y = float.Parse(modData["yshift"].ToString());
		}
		float z = 0f;
		if (modData.ContainsKey("zshift"))
		{
			z = float.Parse(modData["zshift"].ToString());
		}
		Shift = new Vector3(0f - x, y, z);   // REWRITE 4.1b-2: server mod data is a Unity-local offset
		float x2 = 0f;
		if (modData.ContainsKey("xdelta"))
		{
			x2 = float.Parse(modData["xdelta"].ToString());
		}
		float y2 = 0f;
		if (modData.ContainsKey("ydelta"))
		{
			y2 = float.Parse(modData["ydelta"].ToString());
		}
		float z2 = 0f;
		if (modData.ContainsKey("zdelta"))
		{
			z2 = float.Parse(modData["zdelta"].ToString());
		}
		AimDelta = new Vector3(0f - x2, y2, z2);   // REWRITE 4.1b-2: Unity-local offset
		if (modData.ContainsKey("disabled"))
		{
			DisabledGameObjects = modData["disabled"].ToString().Split(new char[2] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
		}
	}
}
