using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
public class LogEntry
{
	public string header = "Unknown header";

	public string text = string.Empty;

	private string _lastTime = string.Empty;

	public string LogText = string.Empty;

	public bool opened;

	public bool IsErrorEntry;

	public int count;

	public Color color = Color.gray;

	public float OpenedHeight;

	public float HeadHeight;

	public string LastTime
	{
		get
		{
			return _lastTime;
		}
		set
		{
			_lastTime = value;
			LogText = _lastTime + " " + text;
		}
	}

	public void OnScreeenResolutionChanged()
	{
		HeadHeight = SingletoneForm<Console>.Instance.HeadersStyle.CalcHeight(new UiContent(header), (float)CW.Port.Display.width - 20f) + 8f;
		OpenedHeight = SingletoneForm<Console>.Instance.HeadersStyle.CalcHeight(new UiContent(LogText), (float)CW.Port.Display.width - 20f) + 8f;
	}

	public Dictionary<string, object> ToDict()
	{
		Dictionary<string, object> dictionary = new Dictionary<string, object>();
		dictionary.Add("lastTime", LastTime);
		dictionary.Add("text", text);
		dictionary.Add("count", count.ToString());
		return dictionary;
	}
}
