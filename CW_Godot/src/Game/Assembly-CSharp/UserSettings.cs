using System;
using System.Collections.Generic;
using CW.Port;
using CW.UI;

[Serializable]
internal class UserSettings : Convertible
{
	public UserGraphics graphics = new UserGraphics();

	public Resolution resolution;

	public bool fullScreenOnStart;

	public bool disableShadows;

	public bool disableBlur;

	public float radarAlpha = 1f;

	public float fov = 60f;

	public float globalLoudness = 1f;

	public float soundLoudness = 1f;

	public float musicLoudness = 1f;

	public UserBinds binds = new UserBinds();

	public LoaderSettings loaderSettings;

	public bool LoaderBool(LoaderSettings s)
	{
		return s switch
		{
			LoaderSettings.average => loaderSettings == LoaderSettings.average, 
			LoaderSettings.full => loaderSettings == LoaderSettings.full, 
			LoaderSettings.lq => loaderSettings == LoaderSettings.lq, 
			_ => false, 
		};
	}

	// Client-side preferences (resolution, volumes, FOV, binds, ...) are stored locally so they survive even when the
	// profile DB save is unavailable (e.g. Record mode blocks writes to the live server). Written on Apply/OK, overlaid
	// over the loaded profile at startup. Account data is never touched here.
	private static string LocalPath => Godot.ProjectSettings.GlobalizePath("user://settings.json");

	public void SaveLocal()
	{
		try
		{
			System.IO.File.WriteAllText(LocalPath, this.ToJSON());
		}
		catch (Exception ex)
		{
			CW.Port.Log.Warning("[UserSettings] local save failed: " + ex.Message);
		}
	}

	public void LoadLocal()
	{
		try
		{
			if (!System.IO.File.Exists(LocalPath))
			{
				return;
			}
			string json = System.IO.File.ReadAllText(LocalPath);
			if (!string.IsNullOrEmpty(json))
			{
				this.FromJSON(json);
			}
		}
		catch (Exception ex)
		{
			CW.Port.Log.Warning("[UserSettings] local load failed: " + ex.Message);
		}
	}

	public void Convert(Dictionary<string, object> dict, bool isWrite)
	{
		if (isWrite)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>();
			int obj = resolution.width;
			int obj2 = resolution.height;
			JSON.ReadWrite(dictionary, "width", ref obj, isWrite);
			JSON.ReadWrite(dictionary, "height", ref obj2, isWrite);
			dict.Add("res", dictionary);
		}
		else
		{
			Dictionary<string, object> dict2 = (Dictionary<string, object>)dict["res"];
			int obj3 = resolution.width;
			int obj4 = resolution.height;
			JSON.ReadWrite(dict2, "width", ref obj3, isWrite);
			JSON.ReadWrite(dict2, "height", ref obj4, isWrite);
			resolution.width = obj3;
			resolution.height = obj4;
		}
		JSON.ReadWrite(dict, "fullScreenOnStart", ref fullScreenOnStart, isWrite);
		JSON.ReadWrite(dict, "gr", ref graphics, isWrite);
		JSON.ReadWrite(dict, "disableShadows", ref disableShadows, isWrite);
		JSON.ReadWrite(dict, "disableBlur", ref disableBlur, isWrite);
		JSON.ReadWrite(dict, "radarAlpha", ref radarAlpha, isWrite);
		JSON.ReadWrite(dict, "fov", ref fov, isWrite);
		JSON.ReadWrite(dict, "globalLoudness", ref globalLoudness, isWrite);
		JSON.ReadWrite(dict, "soundLoudness", ref soundLoudness, isWrite);
		JSON.ReadWrite(dict, "musicLoudness", ref musicLoudness, isWrite);
		JSON.ReadWrite(dict, "binds", ref binds, isWrite);
		JSON.ReadWriteEnum(dict, "loaderSettings", ref loaderSettings, isWrite);
	}
}
