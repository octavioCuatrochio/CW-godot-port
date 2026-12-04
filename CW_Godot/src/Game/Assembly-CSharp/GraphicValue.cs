using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class GraphicValue
{
	private Vector2[] xy = new Vector2[1]
	{
		new Vector2(-1f, -1f)
	};

	private float startTime = -1f;

	private float prevValue = -1f;

	private bool fuck;

	public void Clear()
	{
		xy = new Vector2[1];
		xy[0].x = -1f;
		xy[0].y = -1f;
		startTime = -1f;
		prevValue = -1f;
	}

	public void InitTimer(float maxTime)
	{
		startTime = (CW.Port.GameTime.realtimeSinceStartup);
		prevValue = -1f;
		xy = new Vector2[2];
		ref Vector2 reference = ref xy[0];
		reference = Vector2.zero;
		ref Vector2 reference2 = ref xy[1];
		reference2 = new Vector2(maxTime, maxTime);
	}

	public void InitFastTimer(float realTime, float requiredTime)
	{
		startTime = (CW.Port.GameTime.realtimeSinceStartup);
		prevValue = -1f;
		xy = new Vector2[2];
		ref Vector2 reference = ref xy[0];
		reference = Vector2.zero;
		ref Vector2 reference2 = ref xy[1];
		reference2 = new Vector2(realTime, requiredTime);
	}

	public void ReInitTimer(float maxTime)
	{
		startTime = (CW.Port.GameTime.realtimeSinceStartup);
		prevValue = -1f;
		xy = new Vector2[2];
		ref Vector2 reference = ref xy[0];
		reference = Vector2.zero;
		ref Vector2 reference2 = ref xy[1];
		reference2 = new Vector2(maxTime, maxTime);
	}

	public void Init(Vector2[] v)
	{
		startTime = (CW.Port.GameTime.realtimeSinceStartup);
		prevValue = -1f;
		xy = new Vector2[v.Length];
		v.CopyTo(xy, 0);
	}

	public float Lenght()
	{
		if (xy.Length == 0)
		{
			return -1f;
		}
		return xy[xy.Length - 1].x;
	}

	public bool ExistTime()
	{
		if (xy.Length == 0)
		{
			return false;
		}
		if (GetTime() == -2f)
		{
			return false;
		}
		return true;
	}

	public bool Exist()
	{
		if (Get() > 0f)
		{
			return true;
		}
		return false;
	}

	public bool NotExist()
	{
		return !Exist();
	}

	public bool OnChange()
	{
		float num = Get();
		if (num == -2f && !fuck)
		{
			fuck = true;
			return true;
		}
		if (num < 0f)
		{
			return false;
		}
		if (prevValue != num)
		{
			prevValue = num;
			return true;
		}
		prevValue = num;
		return false;
	}

	public float Get()
	{
		float num = (CW.Port.GameTime.realtimeSinceStartup) - startTime;
		if (xy.Length == 0)
		{
			return -3f;
		}
		if (xy[xy.Length - 1].x < num)
		{
			return -2f;
		}
		for (int i = 1; i < xy.Length; i++)
		{
			if (xy[i].x > num)
			{
				float num2 = (num - xy[i - 1].x) / (xy[i].x - xy[i - 1].x);
				return xy[i - 1].y + num2 * (xy[i].y - xy[i - 1].y);
			}
		}
		return -1f;
	}

	public float GetTime()
	{
		float num = (CW.Port.GameTime.realtimeSinceStartup) - startTime;
		if (xy[xy.Length - 1].x < num)
		{
			return -2f;
		}
		for (int i = 1; i < xy.Length; i++)
		{
			if (xy[i].x > num)
			{
				return num;
			}
		}
		return -1f;
	}
}
