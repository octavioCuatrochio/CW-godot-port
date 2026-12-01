public struct BoolToInt
{
	public int Compressed;

	private byte size;

	private byte index;

	public int Count => index;

	public bool IsFull => index >= size;

	public BoolToInt(byte count)
	{
		index = 0;
		Compressed = 0;
		index = count;
		size = 32;
	}

	public bool Push(bool b)
	{
		if (index < size && index >= 0)
		{
			Compressed |= (b ? 1 : 0) << (int)index;
			index++;
			return true;
		}
		return false;
	}

	public bool Pop()
	{
		if (index <= size && index > 0)
		{
			bool result = (Compressed & (1 << index - 1)) != 0;
			Compressed ^= 1 << index - 1;
			index--;
			return result;
		}
		return false;
	}
}
