using CW.Port;
using CW.UI;

public class cwGraphicsUtil
{
	private static Texture2D empty;

	private static Texture2D resize;

	private static Texture2D bw;

	private static Texture2D frame;

	private static Texture2D white;

	private static Texture2D prefab;

	private static Texture2D pool;

	private static UiStyle style;

	public static Texture2D Empty
	{
		get
		{
			if (empty == null)
			{
				empty = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\empty.png", typeof(Texture2D)) as Texture2D;
			}
			return empty;
		}
	}

	public static Texture2D Resize
	{
		get
		{
			if (resize == null)
			{
				resize = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\resize.png", typeof(Texture2D)) as Texture2D;
			}
			return resize;
		}
	}

	public static Texture2D BW
	{
		get
		{
			if (bw == null)
			{
				bw = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\bw.tga", typeof(Texture2D)) as Texture2D;
			}
			return bw;
		}
	}

	public static Texture2D Frame
	{
		get
		{
			if (frame == null)
			{
				frame = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\frame.png", typeof(Texture2D)) as Texture2D;
			}
			return frame;
		}
	}

	public static Texture2D White
	{
		get
		{
			if (white == null)
			{
				white = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\white.png", typeof(Texture2D)) as Texture2D;
			}
			return white;
		}
	}

	public static Texture2D Prefab
	{
		get
		{
			if (prefab == null)
			{
				prefab = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\pool_item.png", typeof(Texture2D)) as Texture2D;
			}
			return prefab;
		}
	}

	public static Texture2D Pool
	{
		get
		{
			if (pool == null)
			{
				pool = Resources.LoadAssetAtPath("Assets\\Textures\\GUI\\Editor\\pool.png", typeof(Texture2D)) as Texture2D;
			}
			return pool;
		}
	}

	public static UiStyle editorBack
	{
		get
		{
			if (style == null)
			{
				style = new UiStyle();
				style.normal.background = White;
			}
			return style;
		}
	}
}
