using CW.Port;
using CW.UI;

public class Colors
{
	public static string RadarWhiteWeb = "#FFFFFF";

	public static string RadarGrayWeb = "#AAAAAA";

	public static string RadarYellowWeb = "#FFAE00";

	public static string RadarGreenWeb = "#6daf07";

	public static string RadarRedWeb = "#ad0505";

	public static string RadarBlueWeb = "#62aeea";

	public static string standartGrey = "#a1a1a1";

	public static string standartBlueGary = "#b9c3d0";

	public static string greyDDDDDD = "#DDDDDD";

	public static Color consoleServerCmds => new Color(0.7f, 1f, 0.7f);

	public static Color consoleUnityLog => new Color(0.5f, 0.8f, 1f);

	public static Color RadarWhite => new Color(1f, 1f, 1f);

	public static Color RadarYellow => new Color(1f, 0.682f, 0f);

	public static Color RadarGreen => new Color(0.427f, 0.686f, 0.027f);

	public static Color RadarRed => new Color(0.678f, 0.019f, 0.019f);

	public static Color RadarBlue => new Color(0.146f, 0.197f, 0.255f);

	public static Color RadarGold => new Color(0.255f, 0.201f, 0.041f);

	public static Color Chat => new Color(0.8f, 0.87f, 0.9f);

	public static Color ChatYouTalk => new Color(0.9f, 0.5f, 0.5f);

	public static Color alpha(Color color, float alpha)
	{
		return new Color(color.r, color.g, color.b, alpha);
	}
}
