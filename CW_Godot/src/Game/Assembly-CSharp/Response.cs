using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

[Obfuscation(Exclude = true, ApplyToMembers = true)]
internal class Response
{
	public int status = 200;

	public string message = "OK";

	public byte[] bytes;

	public string req = string.Empty;

	private Dictionary<string, List<string>> headers = new Dictionary<string, List<string>>();

	private Stopwatch _timer = new Stopwatch();

	public string Text
	{
		get
		{
			if (bytes == null)
			{
				return string.Empty;
			}
			return Encoding.UTF8.GetString(bytes);
		}
	}

	public string Asset
	{
		get
		{
			throw new NotSupportedException("This can't be done, yet.");
		}
	}

	public Response()
	{
	}

	public Response(Stream stream)
	{
		ReadFromStream(stream);
	}

	public Response(Stream stream, string req)
	{
		this.req = req;
		ReadFromStream(stream);
	}

	private void AddHeader(string name, string value)
	{
		name = name.ToLower().Trim();
		value = value.Trim();
		if (!headers.ContainsKey(name))
		{
			headers[name] = new List<string>();
		}
		headers[name].Add(value);
	}

	public List<string> GetHeaders(string name)
	{
		name = name.ToLower().Trim();
		if (!headers.ContainsKey(name))
		{
			headers[name] = new List<string>();
		}
		return headers[name];
	}

	public string GetHeader(string name)
	{
		name = name.ToLower().Trim();
		if (!headers.ContainsKey(name))
		{
			return string.Empty;
		}
		return headers[name][headers[name].Count - 1];
	}

	private string ReadLine(Stream stream)
	{
		int num = 0;
		List<byte> list = new List<byte>();
		_timer.Start();
		while (_timer.ElapsedMilliseconds < 30000)
		{
			num = stream.ReadByte();
			if (num != -1)
			{
				_timer.Reset();
				_timer.Start();
				byte b = (byte)num;
				if (b == Request.EOL[1])
				{
					break;
				}
				list.Add(b);
			}
		}
		return Encoding.UTF8.GetString(list.ToArray()).Trim();
	}

	private string[] ReadKeyValue(Stream stream)
	{
		string text = ReadLine(stream);
		if (text == string.Empty)
		{
			return null;
		}
		int num = text.IndexOf(':');
		if (num == -1)
		{
			return null;
		}
		return new string[2]
		{
			text.Substring(0, num).Trim(),
			text.Substring(num + 1).Trim()
		};
	}

	private void ReadFromStream(Stream inputStream)
	{
		string text = ReadLine(inputStream);
		string[] array = text.Split(' ');
		if (array == null || array.Length < 1 || text == " ")
		{
			bytes = new byte[0];
			return;
		}
		MemoryStream memoryStream = new MemoryStream();
		try
		{
			if (!int.TryParse(array[1], out status))
			{
				throw new HTTPException("Bad Status Code: [" + text + "]");
			}
			message = string.Join(" ", array, 2, array.Length - 2);
			headers.Clear();
		}
		catch (Exception innerException)
		{
			string text2 = string.Empty;
			for (int i = 0; i < array.Length; i++)
			{
				text2 = text2 + array[0] + "|";
			}
			throw new Exception("Request:" + req + "\nResponce:" + text + "\nLen = " + array.Length + " " + text2, innerException);
		}
		while (true)
		{
			string[] array2 = ReadKeyValue(inputStream);
			if (array2 == null || array2.Length == 0)
			{
				break;
			}
			AddHeader(array2[0], array2[1]);
		}
		if (GetHeader("transfer-encoding") == "chunked")
		{
			while (true)
			{
				string text3 = ReadLine(inputStream);
				if (text3 == "0")
				{
					break;
				}
				int num = int.Parse(text3, NumberStyles.AllowHexSpecifier);
				for (int j = 0; j < num; j++)
				{
					memoryStream.WriteByte((byte)inputStream.ReadByte());
				}
				inputStream.ReadByte();
				inputStream.ReadByte();
			}
			while (true)
			{
				string[] array3 = ReadKeyValue(inputStream);
				if (array3 == null)
				{
					break;
				}
				AddHeader(array3[0], array3[1]);
			}
		}
		else
		{
			int result = 0;
			if (!int.TryParse(GetHeader("content-length"), out result))
			{
				throw new HTTPException("fail parsing content-length");
			}
			_timer.Reset();
			_timer.Start();
			for (int k = 0; k < result; k++)
			{
				int num2 = inputStream.ReadByte();
				while (_timer.ElapsedMilliseconds < 30000 && num2 == -1)
				{
					num2 = inputStream.ReadByte();
				}
				memoryStream.WriteByte((byte)num2);
			}
		}
		if (GetHeader("content-encoding").Contains("gzip"))
		{
			MemoryStream memoryStream2 = new MemoryStream();
			memoryStream.Seek(0L, SeekOrigin.Begin);
			bytes = memoryStream2.ToArray();
		}
		else
		{
			bytes = memoryStream.ToArray();
		}
	}
}
