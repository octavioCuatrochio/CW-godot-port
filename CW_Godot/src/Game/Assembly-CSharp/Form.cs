using System;
using CW.Port;
using CW.UI;

[AddComponentMenu("Scripts/Engine/Foundation/Form")]
public class Form : MonoEvented
{
	internal MainGUI gui;

	private bool rendering;

	private bool updating;

	private bool gameHandler;

	protected int windowID = -1;

	internal GraphicValue alpha = new GraphicValue();

	protected Rect rect = new Rect(0f, 0f, 0f, 0f);

	private bool showing;

	private bool hiding;

	public bool IsFocused => WindowID == gui.FocusedWindow;

	public virtual int Height => 0;

	public virtual int Width => 0;

	public virtual Rect Rect
	{
		get
		{
			if (Globals.I.AdEnabled)
			{
				return new Rect((float)(CW.Port.Display.width / 2 - Width / 2) + rect.x, 10f, Width, Height);
			}
			return new Rect((float)(CW.Port.Display.width / 2 - Width / 2) + rect.x, (float)(CW.Port.Display.height / 2 - Height / 2) + rect.y, Width, Height);
		}
	}

	public bool Showing
	{
		get
		{
			if (alpha.Get() == 1f || alpha.NotExist())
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
			if (alpha.Get() == 1f || alpha.NotExist())
			{
				hiding = false;
			}
			return hiding;
		}
	}

	public float visibility => alpha.Get();

	public bool Visible => alpha.Get() >= 0f;

	public bool FocusVisible => alpha.Get() >= 0.5f;

	public bool MaxVisible => alpha.Get() == 1f;

	public override bool isRendering
	{
		get
		{
			return rendering;
		}
		set
		{
			rendering = value;
		}
	}

	public override bool isUpdating
	{
		get
		{
			return updating;
		}
		set
		{
			updating = value;
		}
	}

	public override bool isGameHandler
	{
		get
		{
			return gameHandler;
		}
		set
		{
			gameHandler = value;
		}
	}

	public override int WindowID
	{
		get
		{
			return windowID;
		}
		set
		{
			windowID = value;
		}
	}

	public void Move(int dx, int dy)
	{
		rect.x += dx;
		rect.y += dy;
	}

	public void MoveTo(int x, int y)
	{
		rect.x = x;
		rect.y = y;
	}

	public virtual void Show(float time = 0.5f, float delay = 0f)
	{
		if (!Showing && !MaxVisible)
		{
			showing = true;
			hiding = false;
			Vector2[] v = new Vector2[4]
			{
				new Vector2(0f, 0f),
				new Vector2(delay, 0f),
				new Vector2(time + delay, 1f),
				new Vector2(float.MaxValue, 1f)
			};
			alpha.Init(v);
			if ((bool)gui)
			{
				gui.FocusWindow(windowID);
			}
		}
	}

	public virtual void Hide(float time = 0.35f)
	{
		if (!Hiding && Visible)
		{
			showing = false;
			hiding = true;
			Vector2[] v = new Vector2[2]
			{
				new Vector2(0f, alpha.Get()),
				new Vector2(time, 0f)
			};
			alpha.Init(v);
			gui.UnFocusWindow(windowID);
		}
	}

	public static int Compare(object a, object b)
	{
		MonoEvented monoEvented = (MonoEvented)a;
		MonoEvented monoEvented2 = (MonoEvented)b;
		return monoEvented.WindowID.CompareTo(monoEvented2.WindowID);
	}

	public override void MainInitialize()
	{
		gui = GameObject.Find("main").GetComponent<Main>().GetComponentInChildren<MainGUI>();
		if (isRendering)
		{
			windowID = (int)Enum.Parse(typeof(WindowsID), GetType().ToString());
		}
		base.MainInitialize();
	}

	public override void Clear()
	{
		alpha = new GraphicValue();
		CW.Port.Routine.StopAll(this);
		CW.Port.Invokes.CancelInvoke(this);
	}
}
