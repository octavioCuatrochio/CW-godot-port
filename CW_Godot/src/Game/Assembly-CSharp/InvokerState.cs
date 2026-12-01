using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class InvokerState : cwNetworkSerializable, Convertible, ReusableClass<InvokerState>
{
	internal ClassArray<InvokerStateKey> keys = new ClassArray<InvokerStateKey>(16);

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		CW.Port.Log.Warning("oops!");
	}

	public void Serialize(eNetworkStream stream)
	{
		short v = (short)keys.Length;
		stream.Serialize(ref v);
		stream.Serialize(ref keys);
	}

	public void Deserialize(eNetworkStream stream)
	{
		short v = (short)keys.Length;
		stream.Serialize(ref v);
		keys.Clear();
		eCache.InvokerStateKey.Clear();
		for (int i = 0; i < v; i++)
		{
			keys.Add(eCache.InvokerStateKey);
		}
		stream.Serialize(ref keys);
	}

	public void Clone(InvokerState i)
	{
		keys.Clone(i.keys);
	}

	public void Clear()
	{
		keys.Clear();
	}
}
