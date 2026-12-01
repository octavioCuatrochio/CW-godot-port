using System;
using CW.Port;
using CW.UI;

public static class UtilsScreen
{
	public static Vector2 Size { get; private set; }

	public static Rect Rect { get; private set; }

	public static int Width { get; private set; }

	public static int Height { get; private set; }

	public static event Action OnScreenChange = () =>
	{
	};

	public static void Check()
	{
		if (Width != CW.Port.Display.width || Height != CW.Port.Display.height)
		{
			Width = CW.Port.Display.width;
			Height = CW.Port.Display.height;
			Size = new Vector2(Width, Height);
			Rect = new Rect(0f, 0f, Width, Height);
			OnScreenChange();
		}
	}
}
