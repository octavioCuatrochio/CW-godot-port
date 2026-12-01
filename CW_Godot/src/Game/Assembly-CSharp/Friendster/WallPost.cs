using System;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using CW.Port;
using CW.UI;

namespace Friendster;

internal class WallPost
{
	public string api_key = string.Empty;

	public string sig = string.Empty;

	public string session_key = string.Empty;

	public string nonce = string.Empty;

	public string event_icon_id = string.Empty;

	public string template = "<fb:me/>";

	public string subject = string.Empty;

	public string label = string.Empty;

	public string url_fragment = string.Empty;

	public string format = string.Empty;

	private string _type = "wall?";

	private string _presig = string.Empty;

	public string GetParam(string paramName, string param)
	{
		if (param.Length > 0)
		{
			return paramName + "=" + param;
		}
		return string.Empty;
	}

	private string ReflectionCollectFiled()
	{
		StringBuilder stringBuilder = new StringBuilder();
		FieldInfo[] fields = typeof(WallPost).GetFields(BindingFlags.Instance | BindingFlags.Public);
		Array.Sort(fields, (FieldInfo info1, FieldInfo info2) => string.Compare(info1.Name, info2.Name, StringComparison.Ordinal));
		stringBuilder.Append(_type);
		for (int num = 0; num < fields.Length; num++)
		{
			FieldInfo fieldInfo = fields[num];
			string param = GetParam(fieldInfo.Name, (fieldInfo.FieldType != typeof(float)) ? fieldInfo.GetValue(this).ToString() : ((float)fieldInfo.GetValue(this)).ToString("G"));
			if (param.Length > 0)
			{
				if (num > 0 && num < fields.Length - 1)
				{
					stringBuilder.Append("&");
				}
				stringBuilder.Append(param);
			}
		}
		return stringBuilder.ToString();
	}

	public string Query(string path)
	{
		Uri uri = new Uri(path);
		CW.Port.Log.Info(uri.PathAndQuery + _type);
		sig = CalculateSig(uri.PathAndQuery + _type).ToLower();
		return path + ReflectionCollectFiled();
	}

	private string CalculateSig(string prefix)
	{
		StringBuilder stringBuilder = new StringBuilder();
		FieldInfo[] fields = typeof(WallPost).GetFields(BindingFlags.Instance | BindingFlags.Public);
		Array.Sort(fields, (FieldInfo info1, FieldInfo info2) => string.Compare(info1.Name, info2.Name, StringComparison.Ordinal));
		foreach (FieldInfo fieldInfo in fields)
		{
			string param = GetParam(fieldInfo.Name, (fieldInfo.FieldType != typeof(float)) ? fieldInfo.GetValue(this).ToString() : ((float)fieldInfo.GetValue(this)).ToString("G"));
			if (param.Length > 0 && fieldInfo.Name != "sig")
			{
				stringBuilder.Append(param);
			}
		}
		_presig = stringBuilder.ToString();
		CW.Port.Log.Info("SIG FROM: " + prefix + _presig);
		return CalculateMD5Hash(prefix + _presig);
	}

	public string CalculateMD5Hash(string input)
	{
		MD5 mD = MD5.Create();
		byte[] bytes = Encoding.ASCII.GetBytes(input);
		byte[] array = mD.ComputeHash(bytes);
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < array.Length; i++)
		{
			stringBuilder.Append(array[i].ToString("X2"));
		}
		return stringBuilder.ToString();
	}
}
