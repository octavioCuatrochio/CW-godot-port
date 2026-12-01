using System.Globalization;
using System.IO;
using System.Text;

namespace SocketHttp;

internal class HexString
{
	public bool Complete;

	public int IntValue = -1;

	private MemoryStream _rawData = new MemoryStream();

	private ParseItem _eol = new ParseItem("\r\n");

	private bool skipFirst = true;

	public string Text => Encoding.UTF8.GetString(_rawData.ToArray()).Trim('\r', '\n', ' ');

	public bool Parse(byte b)
	{
		if (Complete)
		{
			return Complete;
		}
		if (skipFirst)
		{
			if (b == 10 || b == 13)
			{
				return false;
			}
			skipFirst = false;
		}
		if (!_eol.Parse(b))
		{
			_rawData.WriteByte(b);
		}
		else
		{
			Complete = true;
			if (Text != string.Empty)
			{
				IntValue = int.Parse(Text, NumberStyles.AllowHexSpecifier);
			}
		}
		return false;
	}
}
