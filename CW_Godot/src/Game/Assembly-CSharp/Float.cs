using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Float
{
	private float param;

	private float coded;

	private bool logOnce;

	public float Value
	{
		get
		{
			float num = param * 3f + 3f * param - param * param * (1f + param);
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
			coded = param * 3f + 3f * param - param * param * (1f + param);
		}
	}

	public Float()
	{
		param = 0f;
		coded = param * 3f + 3f * param - param * param * (1f + param);
	}

	public Float(float i)
	{
		Value = i;
	}

	public override bool Equals(object i)
	{
		return Value == ((Float)i).Value;
	}

	public override int GetHashCode()
	{
		return Value.GetHashCode();
	}

	public override string ToString()
	{
		return Value.ToString();
	}

	public static Float operator +(Float i1, float i2)
	{
		Float obj = new Float();
		return obj = i1.Value + i2;
	}

	public static Float operator -(Float i1, float i2)
	{
		Float obj = new Float();
		return obj = i1.Value - i2;
	}

	public static Float operator *(Float i1, float i2)
	{
		Float obj = new Float();
		return obj = i1.Value * i2;
	}

	public static Float operator /(Float i1, float i2)
	{
		Float obj = new Float();
		return obj = i1.Value / i2;
	}

	public static Float operator %(Float i1, float i2)
	{
		Float obj = new Float();
		return obj = i1.Value % 2f;
	}

	public static Float operator ++(Float i)
	{
		i.Value++;
		return i;
	}

	public static Float operator --(Float i)
	{
		i.Value--;
		return i;
	}

	public static bool operator >(Float i1, float i2)
	{
		return i1.Value > i2;
	}

	public static bool operator <(Float i1, float i2)
	{
		return i1.Value < i2;
	}

	public static bool operator >=(Float i1, float i2)
	{
		return i1.Value >= i2;
	}

	public static bool operator <=(Float i1, float i2)
	{
		return i1.Value <= i2;
	}

	public static bool operator ==(Float i1, float i2)
	{
		return i1.Value == i2;
	}

	public static bool operator !=(Float i1, float i2)
	{
		return i1.Value != i2;
	}

	public static explicit operator float(Float x)
	{
		return x.Value;
	}

	public static implicit operator Float(float x)
	{
		return new Float(x);
	}
}
