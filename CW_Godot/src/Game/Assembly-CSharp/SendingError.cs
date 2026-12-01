using System.Collections.Generic;
using CW.Port;
using CW.UI;

internal class SendingError
{
	private static Dictionary<string, object> _data = new Dictionary<string, object>();

	private static List<object> _errorList = new List<object>();

	public static void SendError()
	{
		_data.Clear();
		_errorList.Clear();
		_data.Add("SystemInfo", PerformanceMeter.GetSystemInfo());
		for (int i = 0; i < Console.Entries.Count; i++)
		{
			if (Console.Entries[i].IsErrorEntry)
			{
				_errorList.Add(Console.Entries[i].ToDict());
			}
		}
		_data.Add("Errors", _errorList);
		string message = ArrayUtility.ToJSON(_data);
		CW.Port.Log.Info(message);
	}
}
