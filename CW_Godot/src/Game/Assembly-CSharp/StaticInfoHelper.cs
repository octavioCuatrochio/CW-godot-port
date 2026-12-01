using System;
using System.Reflection;
using CW.Port;
using CW.UI;

[Obfuscation(Exclude = true)]
public static class StaticInfoHelper
{
	private const string INVALID_ID = "INVALID_ID";

	public static string GetUserID()
	{
		if (SingletoneComponent<Main>.Instance == null || Main.UserInfo.userID == IDUtil.NoID || Main.UserInfo.userID == IDUtil.NoID2)
		{
			return "INVALID_ID";
		}
		return Main.UserInfo.userID.ToString();
	}

	public static string GetUserDeviceIdMd5()
	{
		try
		{
			return Godot.OS.GetUniqueId();
		}
		catch (Exception ex)
		{
			CW.Port.Log.Error(ex.Message);
			return "INVALID_ID";
		}
	}
}
