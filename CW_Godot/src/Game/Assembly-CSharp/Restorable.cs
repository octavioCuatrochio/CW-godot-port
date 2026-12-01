public struct Restorable<T>(T val)
{
	public delegate bool Check();

	public T value = val;

	private T restoredValue = val;

	public T Original => restoredValue;

	public T GetChecked(Check ch)
	{
		if (ch())
		{
			return value;
		}
		return restoredValue;
	}

	public void Restore()
	{
		value = restoredValue;
	}
}
