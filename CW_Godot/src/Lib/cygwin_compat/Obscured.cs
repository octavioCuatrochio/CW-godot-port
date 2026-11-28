// Replacement for the obfuscated anti-cheat library cygwin_x32 (decompiles to invalid IL).
// Obscured* only hid values from memory editors; semantically they are the wrapped value.
// CygWin32L was the connection-emulation/cheat-check hook; offline it has nothing to check.
using System;
using System.Collections.Generic;

namespace cygwin_x32.ObscuredTypes
{
	public struct ObscuredInt : IEquatable<ObscuredInt>, IComparable<ObscuredInt>
	{
		public static Action onCheatingDetected;
		private int v;
		public ObscuredInt(int value) { v = value; }
		public static void SetNewCryptoKey(int newKey) { }
		public int GetEncrypted() => v;
		public void SetEncrypted(int encrypted) { v = encrypted; }
		public static int Encrypt(int value) => value;
		public static int Decrypt(int value) => value;
		public static int Encrypt(int value, int key) => value;
		public static int Decrypt(int value, int key) => value;
		public static implicit operator ObscuredInt(int value) => new ObscuredInt(value);
		public static implicit operator int(ObscuredInt value) => value.v;
		public static ObscuredInt operator ++(ObscuredInt i) => new ObscuredInt(i.v + 1);
		public static ObscuredInt operator --(ObscuredInt i) => new ObscuredInt(i.v - 1);
		public bool Equals(ObscuredInt o) => v == o.v;
		public override bool Equals(object obj) => obj is ObscuredInt o && o.v == v;
		public int CompareTo(ObscuredInt o) => v.CompareTo(o.v);
		public override int GetHashCode() => v.GetHashCode();
		public override string ToString() => v.ToString();
		public string ToString(string format) => v.ToString(format);
		public string ToString(IFormatProvider provider) => v.ToString(provider);
		public string ToString(string format, IFormatProvider provider) => v.ToString(format, provider);
	}

	public struct ObscuredFloat : IEquatable<ObscuredFloat>, IComparable<ObscuredFloat>
	{
		public static Action onCheatingDetected;
		private float v;
		public ObscuredFloat(float value) { v = value; }
		public static void SetNewCryptoKey(int newKey) { }
		public static implicit operator ObscuredFloat(float value) => new ObscuredFloat(value);
		public static implicit operator float(ObscuredFloat value) => value.v;
		public static ObscuredFloat operator ++(ObscuredFloat i) => new ObscuredFloat(i.v + 1);
		public static ObscuredFloat operator --(ObscuredFloat i) => new ObscuredFloat(i.v - 1);
		public bool Equals(ObscuredFloat o) => v.Equals(o.v);
		public override bool Equals(object obj) => obj is ObscuredFloat o && o.v.Equals(v);
		public int CompareTo(ObscuredFloat o) => v.CompareTo(o.v);
		public override int GetHashCode() => v.GetHashCode();
		public override string ToString() => v.ToString();
		public string ToString(string format) => v.ToString(format);
		public string ToString(IFormatProvider provider) => v.ToString(provider);
		public string ToString(string format, IFormatProvider provider) => v.ToString(format, provider);
	}

	public struct ObscuredDouble : IEquatable<ObscuredDouble>
	{
		private double v;
		public ObscuredDouble(double value) { v = value; }
		public static implicit operator ObscuredDouble(double value) => new ObscuredDouble(value);
		public static implicit operator double(ObscuredDouble value) => value.v;
		public bool Equals(ObscuredDouble o) => v.Equals(o.v);
		public override bool Equals(object obj) => obj is ObscuredDouble o && o.v.Equals(v);
		public override int GetHashCode() => v.GetHashCode();
		public override string ToString() => v.ToString();
	}

	public struct ObscuredBool : IEquatable<ObscuredBool>
	{
		public static Action onCheatingDetected;
		private bool v;
		public ObscuredBool(bool value) { v = value; }
		public static implicit operator ObscuredBool(bool value) => new ObscuredBool(value);
		public static implicit operator bool(ObscuredBool value) => value.v;
		public bool Equals(ObscuredBool o) => v == o.v;
		public override bool Equals(object obj) => obj is ObscuredBool o && o.v == v;
		public override int GetHashCode() => v.GetHashCode();
		public override string ToString() => v.ToString();
	}

	public sealed class ObscuredString : IEquatable<ObscuredString>
	{
		public static Action onCheatingDetected;
		private readonly string v;
		public ObscuredString(string value) { v = value; }
		public static implicit operator ObscuredString(string value) => value == null ? null : new ObscuredString(value);
		public static implicit operator string(ObscuredString value) => value?.v;
		public static bool operator ==(ObscuredString a, ObscuredString b) => (string)a == (string)b;
		public static bool operator !=(ObscuredString a, ObscuredString b) => (string)a != (string)b;
		public bool Equals(ObscuredString o) => (string)o == v;
		public override bool Equals(object obj) => obj is ObscuredString o && o.v == v || obj is string s && s == v;
		public override int GetHashCode() => v?.GetHashCode() ?? 0;
		public override string ToString() => v;
	}

	public struct ObscuredVector3 : IEquatable<ObscuredVector3>
	{
		public static Action onCheatingDetected;
		private UnityEngine.Vector3 v;
		public ObscuredVector3(UnityEngine.Vector3 value) { v = value; }
		public static implicit operator ObscuredVector3(UnityEngine.Vector3 value) => new ObscuredVector3(value);
		public static implicit operator UnityEngine.Vector3(ObscuredVector3 value) => value.v;
		public bool Equals(ObscuredVector3 o) => v == o.v;
		public override bool Equals(object obj) => obj is ObscuredVector3 o && o.v == v;
		public override int GetHashCode() => v.GetHashCode();
		public override string ToString() => v.ToString();
	}
}

namespace cygwin_x32
{
	public class CygWin32L
	{
		public string EmuHost;
		public List<string> SystemInfo;
		public int UserId;
		private static CygWin32L instance;
		public static CygWin32L Instance => instance ??= new CygWin32L();
		public event Action<string> OnEmuFailure;
		public event Action OnJsonDataFalse;
		public int GetEmuState() => 0;
		public void EmulateUniCon(string hostInfo = null) { }
		public bool GayCheck() => false;
	}
}
