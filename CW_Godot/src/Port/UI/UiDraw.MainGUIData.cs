using CW.Port;
using CW.UI;

namespace CW.UI
{
	/// MainGUI data the converted helpers (UiDraw.MainGUI.cs) read: forwarded from MainGUI.Instance (serialized fields)
	public sealed partial class UiDraw
	{
		static MainGUI M => MainGUI.Instance;
		static Texture2D[] server_window => M.server_window;
		static Texture2D[] settings_window => M.settings_window;
		static Texture2D[] kitMenuButtons => M.kitMenuButtons;
		static Texture2D[] mainMenuButtons => M.mainMenuButtons;
		static Texture2D KrutilkaSmall => M.KrutilkaSmall;
		static Texture2D green => M.green;
		static Texture2D red => M.red;
		static Texture2D black => M.black;
		static Texture2D invisible => M.invisible;
		static Texture2D char_progressbar => M.char_progressbar;
		static Texture2D blue_progressbar => M.blue_progressbar;
		static Material additive => M.additive;
		static UiSkin skin => M.skin;
		static Font fontDNC57 => M.fontDNC57;
		static AudioClip hoverSoundPrefab => M.hoverSoundPrefab;
		static AudioClip clickSoundPrefab => M.clickSoundPrefab;
		static int textMaxSize => M.textMaxSize;
		static string _passwordTextColor => M._passwordTextColor;
		static CarrierGUI _carrierGui { get => M._carrierGui; set => M._carrierGui = value; }
		static Vector2 cursorPosition => M.cursorPosition;
		static Vector2 cursorPositionPrev => M.cursorPositionPrev;
		static MainGUI.Settings GetSettings(string textColor) => M.GetSettings(textColor);
		static float visibility => M.visibility;
		static Alpha weapHelpAlpha => M.weapHelpAlpha;
		static bool inRect(Rect rect, Vector2 upper, Vector2 mouseCursorRelative) => M.inRect(rect, upper, mouseCursorRelative);
	}
}
