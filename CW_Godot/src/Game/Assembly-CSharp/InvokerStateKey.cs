using System;
using System.Collections.Generic;

[Serializable]
internal class InvokerStateKey : cwNetworkSerializable, Convertible, ReusableClass<InvokerStateKey>
{
	public string name = string.Empty;

	public float elapsed;

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		JSON.ReadWrite(dict, "key", ref name, isWrite);
		JSON.ReadWrite(dict, "elapsed", ref elapsed, isWrite);
	}

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref name);
		stream.Serialize(ref elapsed);
	}

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref name);
		stream.Serialize(ref elapsed);
	}

	public void Clone(InvokerStateKey i)
	{
		name = i.name;
		elapsed = i.elapsed;
	}

	public void Clear()
	{
		name = string.Empty;
		elapsed = 0f;
	}
}
