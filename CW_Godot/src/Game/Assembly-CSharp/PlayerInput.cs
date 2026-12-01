using System;

[Serializable]
internal class PlayerInput
{
	private ClassArray<CWInput> buffer = new ClassArray<CWInput>(10);

	public CWInput Current => (buffer.Length <= 0) ? new CWInput() : buffer[0];

	public PlayerInput()
	{
		buffer.Add(new CWInput());
	}

	public void Update()
	{
		eCache.cwInput.Clear();
		eCache.cwInput.Update();
		buffer.Add(eCache.cwInput);
		if (buffer.Length > 1)
		{
			buffer.RemoveAt(0);
		}
	}

	public void Tick()
	{
		if (buffer.Length > 1)
		{
			buffer.RemoveAt(0);
		}
		else
		{
			Current.FixedUpdate();
		}
	}

	public void Clear()
	{
		buffer.Clear();
	}
}
