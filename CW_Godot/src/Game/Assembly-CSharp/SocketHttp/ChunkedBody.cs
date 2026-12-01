namespace SocketHttp;

internal class ChunkedBody : Body
{
	private HexString chunkedLenght = new HexString();

	private bool _increaseLen = true;

	public override bool Parse(byte b)
	{
		if (chunkedLenght.Parse(b))
		{
			if (_maxLenght == 0)
			{
				_increaseLen = true;
			}
			if (_increaseLen)
			{
				_maxLenght += chunkedLenght.IntValue;
				Complete = false;
				_increaseLen = false;
			}
			if (base.Parse(b))
			{
				chunkedLenght = new HexString();
				_increaseLen = true;
			}
		}
		return chunkedLenght.IntValue == 0;
	}
}
