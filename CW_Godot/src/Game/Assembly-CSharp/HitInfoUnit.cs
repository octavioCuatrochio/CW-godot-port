using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class HitInfoUnit : ReusableClass<HitInfoUnit>
{
	public Vector3 pos;

	public Vector3 euler;

	public void Clear()
	{
		pos = Vector3.zero;
		euler = Vector3.zero;
	}

	public void Clone(HitInfoUnit i)
	{
		pos = i.pos;
		euler = i.euler;
	}
}
