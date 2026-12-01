using System;

[Serializable]
internal class ClassArray<T> where T : class, ReusableClass<T>, new()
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

	internal ClassArray(int size)
	{
		array = new T[size];
		indexes = new int[size];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = new T();
			array[i].Clear();
			indexes[i] = IDUtil.NoID;
		}
	}

	public void RemoveAt(int index)
	{
		for (int i = 0; i < indexes.Length; i++)
		{
			if (indexes[i] == index)
			{
				array[i].Clear();
				indexes[i] = IDUtil.NoID;
			}
			else if (indexes[i] > index)
			{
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
				array[i].Clone(t);
				indexes[i] = Length;
				return;
			}
		}
		throw new IndexOutOfRangeException();
	}

	public int IndexOf(T t)
	{
		for (int i = 0; i < indexes.Length; i++)
		{
			if (array[i] == t)
			{
				return indexes[i];
			}
		}
		return -1;
	}

	public void Clone(ClassArray<T> i)
	{
		if (array.Length != i.array.Length)
		{
			throw new ArrayTypeMismatchException();
		}
		for (int j = 0; j < array.Length; j++)
		{
			ref T reference = ref array[j];
			T i2 = i.array[j];
			reference.Clone(i2);
			indexes[j] = i.indexes[j];
		}
	}
}
