namespace DataTypes;

internal struct BoolArray : cwNetworkSerializable
{
	private int _size;

	private int[] mass;

	private int _intCapacity;

	public int Lenght => _size;

	public bool this[int i]
	{
		get
		{
			return (mass[i / _intCapacity] & (1 << i)) != 0;
		}
		set
		{
			if (value)
			{
				mass[i / _intCapacity] |= 1 << i;
			}
			else
			{
				mass[i / _intCapacity] ^= 1 << i;
			}
		}
	}

	public BoolArray(int size)
	{
		_size = size;
		_intCapacity = 32;
		int num = size / _intCapacity;
		if (size % _intCapacity != 0)
		{
			num++;
		}
		mass = new int[num];
	}

	public void Serialize(eNetworkStream stream)
	{
		stream.Serialize(ref _intCapacity);
		for (int i = 0; i < _intCapacity; i++)
		{
			stream.Serialize(ref mass[i]);
		}
	}

	public void Deserialize(eNetworkStream stream)
	{
		stream.Serialize(ref _intCapacity);
		for (int i = 0; i < _intCapacity; i++)
		{
			stream.Serialize(ref mass[i]);
		}
	}
}
