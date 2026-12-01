using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class eVector3 : Convertible
{
	private Vector3 vector;

	public Vector3 Value
	{
		get
		{
			return vector;
		}
		set
		{
			vector = value;
		}
	}

	public eVector3()
	{
	}

	public eVector3(Vector3 vector)
	{
		this.vector = vector;
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "x", ref vector.x, isWrite);
		JSON.ReadWrite(dict, "y", ref vector.y, isWrite);
		JSON.ReadWrite(dict, "z", ref vector.z, isWrite);
	}

	public static explicit operator Vector3(eVector3 x)
	{
		return x.Value;
	}

	public static implicit operator eVector3(Vector3 x)
	{
		return new eVector3(x);
	}
}
