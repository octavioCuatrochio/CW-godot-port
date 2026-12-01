using System;
using CW.Port;
using CW.UI;

[Serializable]
internal class Alpha
{
	private GraphicValue GNAME = new GraphicValue();

	private bool showing;

	private bool hiding;

	private Vector2[] showList = new Vector2[4]
	{
		new Vector2(0f, 0f),
		new Vector2(0f, 0f),
		new Vector2(0f, 1f),
		new Vector2(float.MaxValue, 1f)
	};

	private Vector2[] hideList = new Vector2[3]
	{
		new Vector2(0f, 1f),
		new Vector2(0f, 1f),
		new Vector2(0f, 0f)
	};

	private Vector2[] onceList = new Vector2[4]
	{
		new Vector2(0f, 0f),
		new Vector2(0f, 1f),
		new Vector2(0f, 1f),
		new Vector2(0f, 0f)
	};

	private Vector2[] onceList2 = new Vector2[4]
	{
		new Vector2(0f, 0f),
		new Vector2(0f, 1f),
		new Vector2(0f, 1f),
		new Vector2(0f, 0f)
	};

	public bool Showing
	{
		get
		{
			if (GNAME.Get() == 1f || GNAME.NotExist())
			{
				showing = false;
			}
			return showing;
		}
	}

	public bool Hiding
	{
		get
		{
			if (GNAME.Get() == 1f || GNAME.NotExist())
			{
				hiding = false;
			}
			return hiding;
		}
	}

	public float visibility_clean => Mathf.Max(GNAME.Get(), 0f);

	public float visibility => GNAME.Get();

	public bool Visible => GNAME.Get() >= 0f;

	public bool MaxVisible => GNAME.Get() == 1f;

	public void Show(float time = 0.5f, float delay = 0f)
	{
		if (!showing && !MaxVisible)
		{
			showing = true;
			hiding = false;
			showList[1].x = delay;
			showList[2].x = time + delay;
			GNAME.Init(showList);
		}
	}

	public void Hide(float time = 0.5f, float delay = 0f)
	{
		if (!hiding && Visible)
		{
			showing = false;
			hiding = true;
			hideList[0].y = visibility;
			hideList[1].y = visibility;
			hideList[1].x = delay;
			hideList[2].x = time + delay;
			GNAME.Init(hideList);
			hideList[0].y = 1f;
			hideList[1].y = 1f;
		}
	}

	public void Once(float time = 0f)
	{
		onceList2[0].y = ((!GNAME.Exist()) ? 0f : GNAME.Get());
		onceList2[1].x = 0.5f;
		onceList2[2].x = 1f + time;
		onceList2[3].x = 1.5f + time;
		GNAME.Init(onceList2);
	}

	public void Once(float start, float stay, float fade)
	{
		onceList[1].x = start;
		onceList[2].x = start + stay;
		onceList[3].x = start + stay + fade;
		GNAME.Init(onceList);
	}

	public void OnceLong(float fade, float stay)
	{
		onceList[1].x = fade;
		onceList[2].x = fade + stay;
		onceList[3].x = fade + stay + fade;
		GNAME.Init(onceList);
	}

	public void Pulse(float time = 0f)
	{
		if (!GNAME.ExistTime())
		{
			onceList[1].x = 0.5f;
			onceList[2].x = 1f + time;
			onceList[3].x = 1.5f + time;
			GNAME.Init(onceList);
		}
	}

	public void FastOnce()
	{
		onceList2[0].y = ((!GNAME.Exist()) ? 0f : GNAME.Get());
		onceList2[1].x = 0.05f;
		onceList2[2].x = 0.08f;
		onceList2[3].x = 1.12f;
		GNAME.Init(onceList2);
	}
}
