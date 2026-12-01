using System;
using System.Collections.Generic;
using System.Reflection;
using JsonFx.Json;
using CW.Port;
using CW.UI;
using cygwin_x32.ObscuredTypes;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
public class ArrayUtility
{
	public static string[] ToStringArray<T>(T[] array)
	{
		string[] array2 = new string[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array2[i] = array[i].ToString();
		}
		return array2;
	}

	public static string[] ToStringArray<T>(List<T> array)
	{
		string[] array2 = new string[array.Count];
		for (int i = 0; i < array.Count; i++)
		{
			array2[i] = array[i].ToString();
		}
		return array2;
	}

	public static void RemoveAt<T>(ref T[] array, int index)
	{
		if (index >= array.Length || array.Length == 0)
		{
			return;
		}
		T[] array2 = new T[array.Length - 1];
		int num = 0;
		for (int i = 0; i < array.Length; i++)
		{
			if (i != index)
			{
				array2[num++] = array[i];
			}
		}
		array = array2;
	}

	public static void Add<T>(ref T[] array, T v)
	{
		T[] array2 = new T[array.Length + 1];
		for (int i = 0; i < array.Length; i++)
		{
			array2[i] = array[i];
		}
		array2[array.Length] = v;
		array = array2;
	}

	public static void AdjustArray(ref List<float> array, double[] copy)
	{
		if (array == null)
		{
			array.Clear();
			for (int i = 0; i < copy.Length; i++)
			{
				array.Add((float)copy[i]);
			}
		}
		else if (array.Count != copy.Length)
		{
			float[] array2 = new float[Math.Max(array.Count, copy.Length)];
			for (int j = 0; j < array2.Length; j++)
			{
				if (copy.Length > j)
				{
					array2[j] = (float)copy[j];
				}
				else
				{
					array2[j] = 0f;
				}
			}
			array = new List<float>(array2);
		}
		else
		{
			for (int k = 0; k < array.Count; k++)
			{
				array[k] = (float)copy[k];
			}
		}
	}

	public static void AdjustArray(ref List<string> array, string[] copy)
	{
		if (array == null)
		{
			array.Clear();
			for (int i = 0; i < copy.Length; i++)
			{
				array.Add(copy[i]);
			}
		}
		else if (array.Count != copy.Length)
		{
			string[] array2 = new string[Math.Max(array.Count, copy.Length)];
			for (int j = 0; j < array2.Length; j++)
			{
				if (copy.Length > j)
				{
					array2[j] = copy[j];
				}
				else
				{
					array2[j] = null;
				}
			}
			array = new List<string>(array2);
		}
		else
		{
			for (int k = 0; k < array.Count; k++)
			{
				array[k] = copy[k];
			}
		}
	}

	public static void AdjustArray(ref float[] array, double[] copy)
	{
		if (array == null)
		{
			array = new float[copy.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = (float)copy[i];
			}
		}
		else if (array.Length != copy.Length)
		{
			float[] array2 = new float[Math.Max(array.Length, copy.Length)];
			for (int j = 0; j < array2.Length; j++)
			{
				if (copy.Length > j)
				{
					array2[j] = (float)copy[j];
				}
				else
				{
					array2[j] = 0f;
				}
			}
			array = array2;
		}
		else
		{
			for (int k = 0; k < array.Length; k++)
			{
				array[k] = (float)copy[k];
			}
		}
	}

	public static void AdjustEnumArray<T>(ref T[] array, string[] copy) where T : struct
	{
		if (array == null)
		{
			array = new T[copy.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = (T)Enum.Parse(typeof(T), copy[i]);
			}
		}
		else if (array.Length != copy.Length)
		{
			T[] array2 = new T[Math.Max(array.Length, copy.Length)];
			for (int j = 0; j < array2.Length; j++)
			{
				if (copy.Length > j)
				{
					array2[j] = (T)Enum.Parse(typeof(T), copy[j]);
				}
				else
				{
					array2[j] = default;
				}
			}
			array = array2;
		}
		else
		{
			for (int k = 0; k < array.Length; k++)
			{
				array[k] = (T)Enum.Parse(typeof(T), copy[k]);
			}
		}
	}

	public static void AdjustEnumArray<T>(ref T[] array, int[] copy) where T : struct
	{
		if (array == null)
		{
			array = new T[copy.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = (T)(object)copy[i];
			}
		}
		else if (array.Length != copy.Length)
		{
			T[] array2 = new T[Math.Max(array.Length, copy.Length)];
			for (int j = 0; j < array2.Length; j++)
			{
				if (copy.Length > j)
				{
					array2[j] = (T)(object)copy[j];
				}
				else
				{
					array2[j] = default;
				}
			}
			array = array2;
		}
		else
		{
			for (int k = 0; k < array.Length; k++)
			{
				array[k] = (T)(object)copy[k];
			}
		}
	}

	public static void AdjustArray<T>(ref T[] array, T[] copy) where T : struct
	{
		if (array == null)
		{
			array = copy;
		}
		else if (array.Length != copy.Length)
		{
			T[] array2 = new T[Math.Max(array.Length, copy.Length)];
			for (int i = 0; i < array2.Length; i++)
			{
				if (copy.Length > i)
				{
					array2[i] = copy[i];
				}
				else
				{
					array2[i] = default;
				}
			}
			array = array2;
		}
		else
		{
			for (int j = 0; j < array.Length; j++)
			{
				array[j] = copy[j];
			}
		}
	}

	public static void AdjustArray(ref ObscuredInt[] array, int[] copy)
	{
		if (array.Length != copy.Length)
		{
			ObscuredInt[] array2 = new ObscuredInt[Math.Max(array.Length, copy.Length)];
			for (int i = 0; i < array2.Length; i++)
			{
				if (copy.Length > i)
				{
					ref ObscuredInt reference = ref array2[i];
					reference = copy[i];
				}
				else
				{
					array2[i] = default;
				}
			}
			array = array2;
		}
		else
		{
			for (int j = 0; j < array.Length; j++)
			{
				ref ObscuredInt reference2 = ref array[j];
				reference2 = copy[j];
			}
		}
	}

	public static void AdjustArray(ref string[] array, string[] copy)
	{
		if (array == null)
		{
			array = copy;
		}
		else if (array.Length != copy.Length)
		{
			string[] array2 = new string[Math.Max(array.Length, copy.Length)];
			for (int i = 0; i < array2.Length; i++)
			{
				if (copy.Length > i)
				{
					array2[i] = copy[i];
				}
				else
				{
					array2[i] = null;
				}
			}
			array = array2;
		}
		else
		{
			for (int j = 0; j < array.Length; j++)
			{
				array[j] = copy[j];
			}
		}
	}

	internal static void AdjustArray<T>(ref T[] array, Dictionary<string, object>[] dict) where T : Convertible, new()
	{
		if (array == null)
		{
			array = new T[dict.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = new T();
				array[i].Read(dict[i]);
			}
			return;
		}
		if (array.Length != dict.Length)
		{
			T[] array2 = new T[Math.Max(array.Length, dict.Length)];
			for (int j = 0; j < array2.Length; j++)
			{
				if (array.Length > j && array[j] != null)
				{
					array2[j] = array[j];
				}
				else
				{
					array2[j] = new T();
				}
				if (dict.Length > j)
				{
					array2[j].Read(dict[j]);
				}
			}
			array = array2;
			return;
		}
		for (int k = 0; k < array.Length; k++)
		{
			if (array[k] == null)
			{
				array[k] = new T();
			}
			array[k].Read(dict[k]);
		}
	}

	public static void AdjustArraySize<T>(ref T[] array, int Length) where T : new()
	{
		if (array == null)
		{
			array = new T[Length];
		}
		else if (array.Length != Length)
		{
			T[] array2 = new T[Length];
			for (int i = 0; i < Math.Min(array.Length, Length); i++)
			{
				array2[i] = array[i];
			}
			array = array2;
		}
	}

	public static Dictionary<string, object> FromJSON(string text, string name = "")
	{
		try
		{
			if (name == string.Empty)
			{
				return (Dictionary<string, object>)JsonReader.Deserialize(text);
			}
			return (Dictionary<string, object>)((Dictionary<string, object>)JsonReader.Deserialize(text))[name];
		}
		catch (Exception innerException)
		{
			throw new Exception("NAME = " + ((name != null) ? name : "NULL"), innerException);
		}
	}

	public static Dictionary<string, object>[] ArrayFromJSON(string text, string name)
	{
		return (Dictionary<string, object>[])((Dictionary<string, object>)JsonReader.Deserialize(text))[name];
	}

	public static string ToJSON<T, V>(Dictionary<T, V> dict)
	{
		return JsonWriter.Serialize(dict);
	}

	internal static void SerializeList<T>(eNetworkStream stream, List<T> list) where T : cwID, cwEntityType, cwNetworkSerializable
	{
		short v = (short)list.Count;
		stream.Serialize(ref v);
		for (int i = 0; i < list.Count; i++)
		{
			int v2 = list[i].ID;
			stream.Serialize(ref v2);
			EntityType v3 = list[i].EntityType;
			stream.Serialize(ref v3);
			list[i].Serialize(stream);
		}
	}

	internal static void DeserializeList<T>(eNetworkStream stream, List<T> list, CreateForSyncList<T> New) where T : Component, cwID, cwEntityType, cwNetworkSerializable
	{
		short v = 0;
		stream.Serialize(ref v);
		List<int> list2 = new List<int>();
		for (int i = 0; i < v; i++)
		{
			int v2 = 0;
			stream.Serialize(ref v2);
			EntityType v3 = EntityType.none;
			stream.Serialize(ref v3);
			bool flag = false;
			for (int j = 0; j < list.Count; j++)
			{
				T val = list[j];
				if ((int)val.ID == v2)
				{
					T val2 = list[j];
					val2.Deserialize(stream);
					flag = true;
					break;
				}
			}
			if (!flag)
			{
				T item = New(v2, v3);
				item.Deserialize(stream);
				list.Add(item);
			}
			list2.Add(v2);
		}
		for (int k = 0; k < list.Count; k++)
		{
			T val3 = list[k];
			if (EntityNetPlayer.IsClientPlayer(val3.ID))
			{
				continue;
			}
			bool flag2 = false;
			for (int l = 0; l < list2.Count; l++)
			{
				T val4 = list[k];
				if ((int)val4.ID == list2[l])
				{
					flag2 = true;
				}
			}
			if (!flag2)
			{
				PoolManager instance = SingletoneForm<PoolManager>.Instance;
				T val5 = list[k];
				Pool pool = instance[val5.name];
				T val6 = list[k];
				pool.Despawn(val6.GetComponent<PoolItem>());
				list.RemoveAt(k);
				k = -1;
			}
		}
	}

	internal static void Interpolate<T>(ClassArray<T> times, out T child, out T father, float interpolateTime, out float k) where T : class, ReusableClass<T>, cwTime, new()
	{
		father = times[times.Length - 1];
		child = times[times.Length - 1];
		k = 1f;
		if (times.Length < 2)
		{
			return;
		}
		for (int i = 1; i < times.Length; i++)
		{
			T val = times[i];
			if (!(val.Time >= interpolateTime))
			{
				continue;
			}
			T val2 = times[i - 1];
			if (!(val2.Time <= interpolateTime))
			{
				continue;
			}
			father = times[i];
			child = times[i - 1];
			int index = i;
			int index2 = i - 1;
			T val3 = times[index2];
			float num = interpolateTime - val3.Time;
			T val4 = times[index];
			float time = val4.Time;
			T val5 = times[index2];
			k = num / (time - val5.Time);
			if (!float.IsNaN(k))
			{
				T val6 = times[index];
				float time2 = val6.Time;
				T val7 = times[index2];
				if (time2 != val7.Time)
				{
					break;
				}
			}
			k = 1f;
			break;
		}
	}

	public static int IndexOf<T>(List<T> list, T t)
	{
		int count = list.Count;
		for (int i = 0; i < count; i++)
		{
			if ((object)list[i] == (object)t)
			{
				return i;
			}
		}
		return -1;
	}
}
