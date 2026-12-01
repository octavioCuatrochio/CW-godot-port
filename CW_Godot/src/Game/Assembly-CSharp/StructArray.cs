using System;

[Serializable]
internal class StructArray<T> where T : struct, eStruct<T>
{
	private T[] array;

	private int[] indexes;

	public T this[int index]
	{
		get
		{
			for (int i = 0; i < indexes.Length; i++)
			{
				if (indexes[i] == index)
				{
					return array[i];
				}
			}
			throw new IndexOutOfRangeException();
		}
		set
		{
			for (int i = 0; i < indexes.Length; i++)
			{
				if (indexes[i] == index)
				{
					array[i].Clone(value);
					return;
				}
			}
			throw new IndexOutOfRangeException();
		}
	}

	public int Length
	{
		get
		{
			int num = 0;
			for (int i = 0; i < indexes.Length; i++)
			{
				if (indexes[i] != IDUtil.NoID)
				{
					num++;
				}
			}
			return num;
		}
	}

	public int Count => Length;

	public StructArray(int size)
	{
		array = new T[size];
		indexes = new int[size];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = default;
			array[i].Clear();
			indexes[i] = IDUtil.NoID;
		}
	}

	public void RemoveAt(int index)
	{
		for (int i = 0; i < indexes.Length; i++)
		{
			if (indexes[i] >= index)
			{
				array[i].Clear();
				indexes[i]--;
			}
		}
	}

	public void RemoveRange(int startIndex, int count)
	{
		for (int i = 0; i < count; i++)
		{
			RemoveAt(startIndex);
		}
	}

	public void Clear()
	{
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Clear();
			indexes[i] = IDUtil.NoID;
		}
	}

	public void Add(T t)
	{
		if (Length == indexes.Length)
		{
			RemoveAt(0);
		}
		for (int i = 0; i < indexes.Length; i++)
		{
			if (indexes[i] == IDUtil.NoID)
			{
				indexes[i] = Length;
				array[i].Clone(t);
				return;
			}
		}
		throw new IndexOutOfRangeException();
	}
}
