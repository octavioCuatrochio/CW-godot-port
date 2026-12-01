using System.Collections.Generic;
using JsonFx.Json;

internal static class JSONExtensions
{
	public static void Read(this Convertible obj, Dictionary<string, object> dict)
	{
		obj.Convert(dict, isWrite: false);
	}

	public static void Write(this Convertible obj, Dictionary<string, object> dict)
	{
		obj.Convert(dict, isWrite: true);
	}

	public static string ToJSON(this Convertible obj)
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		obj.Write(dictionary);
		return JsonWriter.Serialize(dictionary);
	}

	public static void FromJSON(this Convertible obj, string json)
	{
		Dictionary<string, object> dict = (Dictionary<string, object>)JsonReader.Deserialize(json);
		obj.Convert(dict, isWrite: false);
	}
}
