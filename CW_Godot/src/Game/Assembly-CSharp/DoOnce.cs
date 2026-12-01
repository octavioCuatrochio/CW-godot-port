internal class DoOnce
{
	private bool _do = true;

	public bool Do()
	{
		if (_do)
		{
			_do = false;
			return true;
		}
		return false;
	}

	public void Clear()
	{
		_do = true;
	}
}
