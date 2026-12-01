using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Int
{
	private int param;

	private int coded;

	private bool logOnce;

	public int Value
	{
		get
		{
			int num = (param * 4 + 50) & (param >> 3) & ((param << 11) - param * param);
			if (coded == num)
			{
				return param;
			}
			if (logOnce)
			{
				return param;
			}
			logOnce = true;
			EventFactory.Call("ShowPopup", new Popup(WindowsID.BANNED, Language.BadlyFinishedBoy, string.Empty, PopupState.banned, isError: false, Closable: false, string.Empty, string.Empty));
			Main.AddDatabaseRequest<HoneyPot>(new object[2]
			{
				"Cheats use attempt",
				ViolationType.CeArtmoney
			});
			return param;
		}
		set
		{
			param = value;
			coded = (param * 4 + 50) & (param >> 3) & ((param << 11) - param * param);
		}
	}

	public Int()
	{
		param = 0;
		coded = (param * 4 + 50) & (param >> 3) & ((param << 11) - param * param);
	}

	public Int(int i)
	{
		Value = i;
	}

	public override bool Equals(object i)
	{
		return Value == ((Int)i).Value;
	}

	public override int GetHashCode()
	{
		return Value.GetHashCode();
	}

	public override string ToString()
	{
		return Value.ToString();
	}

	public static Int operator +(Int i1, int i2)
	{
		Int obj = new Int();
		return obj = i1.Value + i2;
	}

	public static Int operator -(Int i1, int i2)
	{
		Int obj = new Int();
		return obj = i1.Value - i2;
	}

	public static Int operator *(Int i1, int i2)
	{
		Int obj = new Int();
		return obj = i1.Value * i2;
	}

	public static Int operator /(Int i1, int i2)
	{
		Int obj = new Int();
		return obj = i1.Value / i2;
	}

	public static Int operator %(Int i1, int i2)
	{
		Int obj = new Int();
		return obj = i1.Value % i2;
	}

	public static Int operator ++(Int i)
	{
		i.Value++;
		return i;
	}

	public static Int operator --(Int i)
	{
		i.Value--;
		return i;
	}

	public static bool operator >(Int i1, int i2)
	{
		return i1.Value > i2;
	}

	public static bool operator <(Int i1, int i2)
	{
		return i1.Value < i2;
	}

	public static bool operator >=(Int i1, int i2)
	{
		return i1.Value >= i2;
	}

	public static bool operator <=(Int i1, int i2)
	{
		return i1.Value <= i2;
	}

	public static bool operator ==(Int i1, int i2)
	{
		return i1.Value == i2;
	}

	public static bool operator !=(Int i1, int i2)
	{
		return i1.Value != i2;
	}

	public static implicit operator int(Int x)
	{
		return x.Value;
	}

	public static implicit operator Int(int x)
	{
		return new Int(x);
	}
}
