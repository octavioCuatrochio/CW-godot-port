using System;
using System.Collections.Generic;
using System.Reflection;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[Obfuscation(Exclude = true)]
public class JSON
{
	public static bool IsValid(object test)
	{
		if (test == null)
		{
			return false;
		}
		if (test is object[])
		{
			return false;
		}
		return true;
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref bool[] obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && IsValid(value))
			{
				ArrayUtility.AdjustArray(ref obj, (bool[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref string[] obj, bool isWrite)
	{
		try
		{
			object value;
			if (isWrite)
			{
				dict.Add(name, obj);
			}
			else if (dict.TryGetValue(name, out value) && (!(value is object[]) || ((object[])value).Length != 0))
			{
				ArrayUtility.AdjustArray(ref obj, (string[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref List<string> obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && (!(value is object[]) || (value as object[]).Length != 0))
			{
				ArrayUtility.AdjustArray(ref obj, (string[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref int[] obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && (!(value is object[]) || (value as object[]).Length != 0))
			{
				ArrayUtility.AdjustArray(ref obj, (int[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref ObscuredInt[] obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && (!(value is object[]) || (value as object[]).Length != 0))
			{
				ArrayUtility.AdjustArray(ref obj, (int[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref float[] obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && !(value is object[]) && (!(value is object[]) || (value as object[]).Length != 0))
			{
				ArrayUtility.AdjustArray(ref obj, (double[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref List<float> obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && !(value is object[]) && (!(value is object[]) || (value as object[]).Length != 0))
			{
				ArrayUtility.AdjustArray(ref obj, (double[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	internal static void ReadWrite<T>(Dictionary<string, object> dict, string name, ref T[] obj, bool isWrite) where T : Convertible, new()
	{
		try
		{
			if (isWrite)
			{
				if (obj != null)
				{
					Dictionary<string, object>[] array = new Dictionary<string, object>[obj.Length];
					for (int i = 0; i < obj.Length; i++)
					{
						array[i] = new Dictionary<string, object>();
						obj[i].Write(array[i]);
					}
					dict.Add(name, array);
				}
			}
			else
			{
				object value = obj;
				if (dict.TryGetValue(name, out value) && (!(value is object[]) || (value as object[]).Length != 0))
				{
					ArrayUtility.AdjustArray(ref obj, (Dictionary<string, object>[])value);
				}
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWriteEnum<T>(Dictionary<string, object> dict, string name, ref T[] obj, bool isWrite) where T : struct, IConvertible
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value) && (!(value is object[]) || (value as object[]).Length != 0))
			{
				ArrayUtility.AdjustEnumArray(ref obj, (string[])value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref bool obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = (bool)value;
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref byte obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = Convert.ToByte(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref short obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = Convert.ToInt16(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref int obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = Convert.ToInt32(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref ObscuredInt obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, (int)obj);
				return;
			}
			object value = (int)obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = Convert.ToInt32(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref long obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, (int)obj);
				return;
			}
			object value = (int)obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = Convert.ToInt64(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	internal static void ReadWrite(Dictionary<string, object> dict, string name, ref Int obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, (int)obj);
				return;
			}
			object value = 0;
			if (dict.TryGetValue(name, out value))
			{
				if (obj == null)
				{
					obj = new Int((int)value);
				}
				else
				{
					obj = (int)value;
				}
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref float obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, (double)obj);
				return;
			}
			object value = (double)obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = Convert.ToSingle(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	internal static void ReadWrite(Dictionary<string, object> dict, string name, ref Float obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, (double)obj.Value);
				return;
			}
			object value = 0.0;
			if (dict.TryGetValue(name, out value))
			{
				if (obj == null)
				{
					obj = new Float(Convert.ToSingle(value));
				}
				else
				{
					obj = Convert.ToSingle(value);
				}
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref string obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, obj);
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = (string)value;
				if (obj == null)
				{
					obj = string.Empty;
				}
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name + " value = " + obj, innerException));
		}
	}

	internal static void ReadWrite<T>(Dictionary<string, object> dict, string name, ref T obj, bool isWrite) where T : Convertible, new()
	{
		try
		{
			if (isWrite)
			{
				if (obj != null)
				{
					Dictionary<string, object> dictionary = new Dictionary<string, object>();
					obj.Write(dictionary);
					dict.Add(name, dictionary);
				}
				return;
			}
			object value = obj;
			if (dict.TryGetValue(name, out value))
			{
				if (obj == null)
				{
					obj = new T();
				}
				obj.Read((Dictionary<string, object>)value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref KeyCode obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name, (int)(object)obj);
				return;
			}
			object value = (int)(object)obj;
			if (dict.TryGetValue(name, out value))
			{
				obj = (KeyCode)(int)Enum.Parse(typeof(KeyCode), value.ToString());
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWrite(Dictionary<string, object> dict, string name, ref Vector3 obj, bool isWrite)
	{
		try
		{
			if (isWrite)
			{
				dict.Add(name + ".x", (double)obj.x);
				dict.Add(name + ".y", (double)obj.y);
				dict.Add(name + ".z", (double)obj.z);
				return;
			}
			object value = (double)obj.x;
			if (dict.TryGetValue(name + ".x", out value))
			{
				obj.x = Convert.ToSingle(value);
			}
			if (dict.TryGetValue(name + ".y", out value))
			{
				obj.y = Convert.ToSingle(value);
			}
			if (dict.TryGetValue(name + ".z", out value))
			{
				obj.z = Convert.ToSingle(value);
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	public static void ReadWriteEnum<T>(Dictionary<string, object> dict, string name, ref T obj, bool isWrite) where T : struct, IConvertible
	{
		try
		{
			object value;
			if (isWrite)
			{
				dict.Add(name, (int)(object)obj);
			}
			else if (dict.TryGetValue(name, out value))
			{
				obj = (T)Enum.Parse(typeof(T), value.ToString());
			}
		}
		catch (Exception innerException)
		{
			Console.exception(new Exception("Object Name: " + name, innerException));
		}
	}

	internal static void ConvertDict<T>(object obj, ref Dictionary<string, T> dict, Func<object, T> castMethod = null)
	{
		if (obj is object[] array)
		{
			dict = new Dictionary<string, T>();
			if (array.Length != 0)
			{
				for (int i = 0; i < array.Length; i++)
				{
					T value = ((castMethod != null) ? castMethod(array[i]) : ((T)array[i]));
					dict.Add(i.ToString(), value);
				}
			}
			return;
		}
		if (!(obj is Dictionary<string, object> dictionary))
		{
			CW.Port.Log.Error("Can't Convert Dict");
			return;
		}
		dict = new Dictionary<string, T>(dictionary.Count);
		foreach (KeyValuePair<string, object> item in dictionary)
		{
			T value2 = ((castMethod != null) ? castMethod(item.Value) : ((T)item.Value));
			dict.Add(item.Key, value2);
		}
	}
}
