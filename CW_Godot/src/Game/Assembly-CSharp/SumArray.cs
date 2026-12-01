internal class SumArray
{
	private float[] _vals;

	private int _lastIndex = -1;

	private bool _full;

	public int Length { get; private set; }

	public int CurrentLength { get; private set; }

	public float Sum { get; private set; }

	public SumArray(int length)
	{
		_vals = new float[length];
		Length = length;
	}

	public void AddValue(float val)
	{
		if (!_full)
		{
			_lastIndex++;
			CurrentLength = _lastIndex;
			if (_lastIndex == Length)
			{
				_lastIndex = 0;
				_full = true;
			}
		}
		else
		{
			_lastIndex++;
			if (_lastIndex == Length)
			{
				_lastIndex = 0;
			}
		}
		Sum -= _vals[_lastIndex];
		_vals[_lastIndex] = val;
		Sum += val;
	}
}
