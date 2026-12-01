using System.Text;

namespace SocketHttp;

internal class ErrorBody : Body
{
	public ErrorBody(string str)
	{
		byte[] bytes = Encoding.UTF8.GetBytes(str);
		_bytes.Write(bytes, 0, bytes.Length);
	}
}
