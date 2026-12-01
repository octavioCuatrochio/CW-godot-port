using System.IO;
using System.Text;

namespace SocketHttp;

internal class Body
{
	protected MemoryStream _bytes = new MemoryStream();

	public int _index;

	public bool Complete;

	public int _maxLenght;

	public virtual string Text => Encoding.UTF8.GetString(_bytes.ToArray());

	public byte[] Data => _bytes.ToArray();

	public int Lenght => _index;

	public Body(int bytes)
	{
		_maxLenght = bytes;
	}

	public Body()
	{
	}

	public virtual bool Parse(byte b)
	{
		if (Complete)
		{
			return Complete;
		}
		_bytes.WriteByte(b);
		_index++;
		if (_index == _maxLenght)
		{
			Complete = true;
			return true;
		}
		return false;
	}

	public bool Parse(byte[] bytes)
	{
		if (Complete)
		{
			return Complete;
		}
		if (_index + _bytes.Length < _maxLenght)
		{
			_bytes.Write(bytes, 0, bytes.Length);
		}
		else
		{
			_bytes.Write(bytes, 0, _maxLenght - _index);
			Complete = true;
		}
		return Complete;
	}
}
