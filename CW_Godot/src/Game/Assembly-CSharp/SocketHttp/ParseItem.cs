using System.Text;

namespace SocketHttp;

internal class ParseItem
{
	private byte[] _patternBytes;

	private int _index;

	public bool Complete;

	public ParseItem(byte[] pattern)
	{
		_patternBytes = pattern;
	}

	public ParseItem(string pattern)
		: this(Encoding.UTF8.GetBytes(pattern))
	{
	}

	public bool Parse(byte b)
	{
		if (Complete)
		{
			return Complete;
		}
		if (_patternBytes[_index] == b)
		{
			_index++;
			if (_index >= _patternBytes.Length)
			{
				Complete = true;
				return Complete;
			}
		}
		else
		{
			_index = 0;
			if (_patternBytes[_index] == b)
			{
				_index++;
				if (_index >= _patternBytes.Length)
				{
					Complete = true;
					return Complete;
				}
			}
		}
		return false;
	}
}
