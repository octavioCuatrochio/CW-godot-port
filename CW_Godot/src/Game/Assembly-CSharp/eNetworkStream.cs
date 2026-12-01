using System;
using System.Text;
using CW.Net;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

internal class eNetworkStream
{
	private NetStream bitStream;

	private ListStream listStream;

	public float halfPing;

	public int ID = IDUtil.NoID;

	/// 32-bit values left in the current message: the state stream can carry a trailer this reader does not consume.
	/// Both transports report it (bytes: bits/32, the game's own virtual-player ListStream: value count).
	internal int RemainingInts => bitStream != null ? bitStream.RemainingBits / 32 : listStream?.Remaining ?? 0;

	private UpdateType update = UpdateType.NoUpdate;

	public bool isReading
	{
		get
		{
			if (bitStream != null)
			{
				return bitStream.IsReading;
			}
			return listStream.isReading;
		}
	}

	public bool isWriting
	{
		get
		{
			if (bitStream != null)
			{
				return bitStream.IsWriting;
			}
			return listStream.isWriting;
		}
	}

	public bool isFullUpdate => BIT.AND((int)update, 2);

	public bool isNoUpdate => BIT.AND((int)update, 1);

	public eNetworkStream(NetStream bitStream, double timestamp)
	{
		this.bitStream = bitStream;
		if (isReading)
		{
			halfPing = (float)(GameNet.Time - timestamp);
		}
		Serialize(ref update);
	}

	public eNetworkStream(UpdateType update, NetStream bitStream, double timestamp)
	{
		this.update = update;
		this.bitStream = bitStream;
		if (isReading)
		{
			halfPing = (float)(GameNet.Time - timestamp);
		}
		Serialize(ref this.update);
	}

	public eNetworkStream(ListStream listStream)
	{
		this.listStream = listStream;
		if (isReading)
		{
			halfPing = (float)(GameNet.Time - listStream.timestamp);
		}
		Serialize(ref update);
	}

	public eNetworkStream(UpdateType update, ListStream listStream)
	{
		this.update = update;
		this.listStream = listStream;
		if (isReading)
		{
			halfPing = (float)(GameNet.Time - listStream.timestamp);
		}
		Serialize(ref this.update);
	}

	public void Serialize<T>(ref T v) where T : struct, IConvertible
	{
		if (bitStream != null)
		{
			if (isWriting)
			{
				int value = (int)(object)v;
				bitStream.Serialize(ref value);
			}
			else
			{
				int value2 = 0;
				bitStream.Serialize(ref value2);
				v = (T)(object)value2;
			}
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize<T>(ref T[] v) where T : class, cwNetworkSerializable, new()
	{
		if (isWriting)
		{
			short v2 = (short)v.Length;
			Serialize(update, ref v2);
			for (int i = 0; i < v2; i++)
			{
				v[i].Serialize(this);
			}
			return;
		}
		short v3 = 0;
		Serialize(update, ref v3);
		if (v == null || v.Length != v3)
		{
			v = new T[v3];
		}
		for (int j = 0; j < v3; j++)
		{
			if (v[j] == null)
			{
				v[j] = new T();
			}
			v[j].Deserialize(this);
		}
	}

	public void Serialize<T>(ref ClassArray<T> v) where T : class, ReusableClass<T>, cwNetworkSerializable, new()
	{
		if (isWriting)
		{
			for (int i = 0; i < v.Length; i++)
			{
				T val = v[i];
				val.Serialize(this);
			}
		}
		else
		{
			for (int j = 0; j < v.Length; j++)
			{
				T val2 = v[j];
				val2.Deserialize(this);
			}
		}
	}

	public void Serialize(ref bool v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref char v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref float v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref int v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref ObscuredInt v)
	{
		if (bitStream != null)
		{
			if (isWriting)
			{
				int value = v;
				bitStream.Serialize(ref value);
			}
			else
			{
				int value2 = 0;
				bitStream.Serialize(ref value2);
				v = value2;
			}
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref Quaternion v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref short v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(ref Vector3 v)
	{
		if (bitStream != null)
		{
			bitStream.Serialize(ref v);
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	/// a real network stream carrying the original game's world (RakNet): see WireSpace. Virtual players' list streams and ENet stay in the port's space.
	private bool WireMirror => bitStream != null && WireSpace.On;

	/// a position, velocity or direction (x mirrored on the RakNet wire)
	public void SerializePos(ref Vector3 v)
	{
		if (!WireMirror)
		{
			Serialize(ref v);
		}
		else if (isWriting)
		{
			Vector3 w = WireSpace.Pos(v);
			Serialize(ref w);
		}
		else
		{
			Serialize(ref v);
			v = WireSpace.Pos(v);
		}
	}

	public void Serialize(ref string v)
	{
		if (isWriting)
		{
			byte[] bytes = Encoding.Unicode.GetBytes(v);
			int v2 = bytes.Length;
			Serialize(ref v2);
			for (int i = 0; i < v2; i++)
			{
				char v3 = (char)bytes[i];
				Serialize(ref v3);
			}
			return;
		}
		int v4 = 0;
		Serialize(ref v4);
		byte[] array = new byte[v4];
		for (int j = 0; j < v4; j++)
		{
			char v5 = ' ';
			Serialize(ref v5);
			array[j] = (byte)v5;
		}
		v = CW.Port.WebRequest.UnEscapeURL(Encoding.Unicode.GetString(array));
	}

	public void Serialize<T>(UpdateType update, ref T v) where T : struct, IConvertible
	{
		if (!BIT.AND((int)this.update, (int)update))
		{
			return;
		}
		if (bitStream != null)
		{
			if (isWriting)
			{
				int value = (int)(object)v;
				bitStream.Serialize(ref value);
			}
			else
			{
				int value2 = 0;
				bitStream.Serialize(ref value2);
				v = (T)(object)value2;
			}
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize(UpdateType update, ref ObscuredInt v)
	{
		if (!BIT.AND((int)this.update, (int)update))
		{
			return;
		}
		if (bitStream != null)
		{
			if (isWriting)
			{
				int value = v;
				bitStream.Serialize(ref value);
			}
			else
			{
				int value2 = 0;
				bitStream.Serialize(ref value2);
				v = value2;
			}
		}
		else
		{
			listStream.Serialize(ref v);
		}
	}

	public void Serialize<T>(UpdateType update, ref T[] v) where T : class, cwNetworkSerializable, new()
	{
		if (!BIT.AND((int)this.update, (int)update))
		{
			return;
		}
		if (isWriting)
		{
			int v2 = v.Length;
			Serialize(update, ref v2);
			for (int i = 0; i < v2; i++)
			{
				v[i].Serialize(this);
			}
			return;
		}
		int v3 = 0;
		Serialize(update, ref v3);
		if (v == null || v.Length != v3)
		{
			v = new T[v3];
		}
		for (int j = 0; j < v3; j++)
		{
			if (v[j] == null)
			{
				v[j] = new T();
			}
			v[j].Deserialize(this);
		}
	}

	public void Serialize<T>(UpdateType update, ref ClassArray<T> v) where T : class, ReusableClass<T>, cwNetworkSerializable, new()
	{
		if (!BIT.AND((int)this.update, (int)update))
		{
			return;
		}
		if (isWriting)
		{
			int v2 = v.Length;
			Serialize(update, ref v2);
			for (int i = 0; i < v2; i++)
			{
				T val = v[i];
				val.Serialize(this);
			}
			return;
		}
		int v3 = 0;
		Serialize(update, ref v3);
		if (v == null || v.Length != v3)
		{
			v = new ClassArray<T>(v3);
		}
		for (int j = 0; j < v3; j++)
		{
			if (v[j] == null)
			{
				v[j] = new T();
			}
			T val2 = v[j];
			val2.Deserialize(this);
		}
	}

	public void Serialize(UpdateType update, ref bool[] v)
	{
		if (!BIT.AND((int)this.update, (int)update))
		{
			return;
		}
		if (isWriting)
		{
			int v2 = v.Length;
			Serialize(update, ref v2);
			for (int i = 0; i < v2; i++)
			{
				Serialize(ref v[i]);
			}
			return;
		}
		int v3 = 0;
		Serialize(update, ref v3);
		v = new bool[v3];
		for (int j = 0; j < v3; j++)
		{
			Serialize(ref v[j]);
		}
	}

	public void Serialize(UpdateType update, ref bool v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref char v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref float v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref int v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref Quaternion v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref short v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref Vector3 v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				bitStream.Serialize(ref v);
			}
			else
			{
				listStream.Serialize(ref v);
			}
		}
	}

	public void Serialize(UpdateType update, ref string v)
	{
		if (BIT.AND((int)this.update, (int)update))
		{
			if (bitStream != null)
			{
				Serialize(ref v);
			}
			else
			{
				Serialize(ref v);
			}
		}
	}
}
