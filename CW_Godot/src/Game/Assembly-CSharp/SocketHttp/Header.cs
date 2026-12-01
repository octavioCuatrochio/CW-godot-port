using System.IO;
using System.Text;

namespace SocketHttp;

internal class Header
{
	private ParseItem _headerName;

	private ParseItem _eol;

	private MemoryStream _headerValue;

	public bool EqualValue;

	private string _comparableValue = string.Empty;

	public bool Complete;

	public string HeaderValue => Encoding.UTF8.GetString(_headerValue.ToArray()).Trim();

	public Header(string headerName)
	{
		_headerName = new ParseItem(headerName + ": ");
		_eol = new ParseItem("\r\n");
		_headerValue = new MemoryStream();
	}

	public Header(string headerName, string headerValue)
	{
		_headerName = new ParseItem(headerName + ": ");
		_eol = new ParseItem("\r\n");
		_headerValue = new MemoryStream();
		_comparableValue = headerValue;
	}

	public bool Parse(byte b)
	{
		if (Complete)
		{
			return Complete;
		}
		if (_headerName.Parse(b))
		{
			if (!_eol.Parse(b))
			{
				_headerValue.WriteByte(b);
			}
			else
			{
				if (!string.IsNullOrEmpty(_comparableValue) && _comparableValue.ToLower() == HeaderValue.ToLower())
				{
					EqualValue = true;
				}
				Complete = true;
			}
		}
		return Complete;
	}
}
