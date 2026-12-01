using System;
using System.Collections.Generic;
using CW.Net;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

internal class ListStream
{
	private List<object> values = new List<object>();

	private int streamIndex;

	public double timestamp;

	public bool isReading;

	public bool isWriting => !isReading;

	/// Values written but not read yet (the state stream can carry a trailer the reader does not know).
	public int Remaining => values.Count - streamIndex;

	public ListStream(bool isReading)
	{
		timestamp = GameNet.Time;
		this.isReading = isReading;
	}

	public void Serialize<T>(ref T v) where T : struct, IConvertible
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (T)values[streamIndex++];
		}
	}

	public void Serialize(ref ObscuredInt v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (ObscuredInt)values[streamIndex++];
		}
	}

	public void Serialize(ref bool v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (bool)values[streamIndex++];
		}
	}

	public void Serialize(ref char v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (char)values[streamIndex++];
		}
	}

	public void Serialize(ref float v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (float)values[streamIndex++];
		}
	}

	public void Serialize(ref int v)
	{
		if (isWriting)
		{
			values.Add(v);
			return;
		}
		if (streamIndex >= values.Count)
		{
			v = 0;
		}
		else
		{
			v = (int)values[streamIndex];
		}
		streamIndex++;
	}

	public void Serialize(ref Quaternion v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (Quaternion)values[streamIndex++];
		}
	}

	public void Serialize(ref short v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (short)values[streamIndex++];
		}
	}

	public void Serialize(ref Vector3 v)
	{
		if (isWriting)
		{
			values.Add(v);
		}
		else
		{
			v = (Vector3)values[streamIndex++];
		}
	}
}
