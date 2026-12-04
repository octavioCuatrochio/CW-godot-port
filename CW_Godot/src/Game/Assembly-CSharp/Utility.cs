using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Formatters;
using System.Runtime.Serialization.Formatters.Binary;
using System.Text.RegularExpressions;
using CW.Net;
using CW.Port;
using CW.UI;

internal class Utility
{
	private static CW.UI.UiDraw ui => CW.UI.UiDraw.Current;

	public const int MAX_AVAILABLE_RESOLUTION_WIDTH = 1920;

	public const int MAX_AVAILABLE_RESOLUTION_HEIGHT = 1080;

	public static string GetWeaponPrefabName(string baseName, WeaponPrefabType prefabType = WeaponPrefabType.Weapon)
	{
		string text;
		if (CVars.EncryptContent)
		{
			text = ((!CVars.UseUnityCache) ? ("_newWWW_" + baseName) : ("_cache_" + baseName));
		}
		else
		{
			text = baseName;
		}
		if (IsModableWeapon(baseName))
		{
			text += "_cs";
		}
		if (prefabType == WeaponPrefabType.Hands)
		{
			text += "-hands";
		}
		if (prefabType == WeaponPrefabType.Lod)
		{
			text += "-lod";
		}
		return text;
	}

	public static string GetWeaponPrefabName(int weaponIndex, WeaponPrefabType prefabType = WeaponPrefabType.Weapon)
	{
		string text;
		if (CVars.EncryptContent)
		{
			text = ((!CVars.UseUnityCache) ? ("_newWWW_" + EnumNames.Weapons(weaponIndex)) : ("_cache_" + EnumNames.Weapons(weaponIndex)));
		}
		else
		{
			text = EnumNames.Weapons(weaponIndex);
		}
		if (IsModableWeapon(weaponIndex))
		{
			text += "_cs";
		}
		if (prefabType == WeaponPrefabType.Hands)
		{
			text += "-hands";
		}
		if (prefabType == WeaponPrefabType.Lod)
		{
			text += "-lod";
		}
		return text;
	}

	public static string GetWeaponPrefabPath(string baseName, WeaponPrefabType prefabType = WeaponPrefabType.Weapon)
	{
		string text = "Entities/";
		if (IsModableWeapon(baseName))
		{
			text += "mastering/";
		}
		if (prefabType == WeaponPrefabType.Weapon)
		{
			text += "weapons/";
		}
		if (prefabType == WeaponPrefabType.Hands)
		{
			text += "weapons-hands/";
		}
		if (prefabType == WeaponPrefabType.Lod)
		{
			text += "weapons-lods/";
		}
		if (CVars.EncryptContent)
		{
			text = ((!CVars.UseUnityCache) ? (text + "_newWWW_/") : (text + "_cache_/"));
		}
		return text;
	}

	public static string GetModPrefabPath(WeaponPrefabType prefabType = WeaponPrefabType.Weapon)
	{
		string text = "Entities/mastering/";
		if (prefabType == WeaponPrefabType.Weapon)
		{
			text += "mods/";
		}
		if (prefabType == WeaponPrefabType.Lod)
		{
			text += "mods-lods/";
		}
		if (CVars.EncryptContent)
		{
			text = ((!CVars.UseUnityCache) ? (text + "_newWWW_/") : (text + "_cache_/"));
		}
		return text;
	}

	public static string GetModPrefabName(MasteringMod mod, WeaponPrefabType prefabType = WeaponPrefabType.Weapon)
	{
		string text = string.Empty;
		if (CVars.EncryptContent)
		{
			text = ((!CVars.UseUnityCache) ? (text + "_newWWW_") : (text + "_cache_"));
		}
		if (mod.Type == ModType.optic)
		{
			text += "optic_";
		}
		if (mod.Type == ModType.silencer)
		{
			text += "sil_";
		}
		if (mod.Type == ModType.tactical)
		{
			text += "tac_";
		}
		text += mod.EngShortName;
		if (prefabType == WeaponPrefabType.Lod)
		{
			text += "-lod";
		}
		return text;
	}

	public static bool IsModableWeapon(int weaponIndex)
	{
		bool flag = Enum.IsDefined(typeof(ModableWeapons), weaponIndex);
		if (WeaponModsStorage.Instance().Weapons == null)
		{
			return false;
		}
		return WeaponModsStorage.Instance().Weapons.ContainsKey(weaponIndex);
	}

	public static bool IsModableWeapon(Weapons weapon)
	{
		bool flag = Enum.IsDefined(typeof(ModableWeapons), (int)weapon);
		if (WeaponModsStorage.Instance().Weapons == null)
		{
			return false;
		}
		return WeaponModsStorage.Instance().Weapons.ContainsKey((int)weapon);
	}

	public static bool IsModableWeapon(string weaponName)
	{
		if (weaponName.EndsWith("_cs-lod"))
		{
			weaponName = weaponName.Substring(0, weaponName.Length - "_cs-lod".Length);
		}
		bool flag = Enum.IsDefined(typeof(ModableWeapons), weaponName + "_cs");
		if (WeaponModsStorage.Instance().Weapons == null)
		{
			return false;
		}
		return WeaponModsStorage.Instance().Weapons.ContainsKey((int)Enum.Parse(typeof(Weapons), weaponName));
	}

	public static string ModsToString(Dictionary<ModType, int> dict)
	{
		string text = string.Empty;
		if (dict != null)
		{
			foreach (KeyValuePair<ModType, int> item in dict)
			{
				text = text + item.Value + " ";
			}
		}
		return text;
	}

	public static Dictionary<ModType, int> StringToMods(string modsStr)
	{
		Dictionary<ModType, int> dictionary = new Dictionary<ModType, int>();
		if (modsStr != null)
		{
			modsStr = modsStr.Trim();
			if (modsStr != string.Empty)
			{
				string[] array = modsStr.Split(' ');
				foreach (string text in array)
				{
					int result = 0;
					if (int.TryParse(text, out result))
					{
						ModsStorage modsStorage = ModsStorage.Instance();
						MasteringMod mod = modsStorage.GetModById(result);
						if (mod == null)   // port: unknown id (mod table not loaded): skip it instead of throwing inside the server tick
						{
							continue;
						}
						dictionary.Add(mod.Type, result);
					}
					else
					{
						CW.Port.Log.Info("Cant parse " + text);
					}
				}
			}
		}
		return dictionary;
	}

	public static byte[] CaptureScreenshot()
	{
		Texture2D texture2D = new Texture2D(CW.Port.Display.width, CW.Port.Display.height, TextureFormat.RGB24, mipmap: false, linear: false);
		texture2D.ReadPixels(new Rect(0f, 0f, CW.Port.Display.width, CW.Port.Display.height), 0, 0);
		return texture2D.EncodeToPNG();
	}

	public static Texture2D CaptureCustomScreenshot(int width, int height)
	{
		Texture2D texture2D = new Texture2D(width, height, TextureFormat.RGB24, mipmap: true, linear: false);
		texture2D.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
		int num = CW.Port.Display.width / 800;
		Texture2D texture2D2 = new Texture2D(width >> num, height >> num, TextureFormat.RGB24, mipmap: false, linear: false);
		texture2D2.SetPixels32(texture2D.GetPixels32(num));
		texture2D2.Apply();
		return texture2D2;
	}

	public static byte[] CaptureScreenshot(int width, int height)
	{
		Texture2D texture2D = new Texture2D(width, height, TextureFormat.RGB24, mipmap: false, linear: false);
		texture2D.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
		return texture2D.EncodeToPNG();
	}

	public static PlayerClass convertFromWeaponSpecific(WeaponSpecific weaponSpecific)
	{
		return weaponSpecific switch
		{
			WeaponSpecific.scout => PlayerClass.scout, 
			WeaponSpecific.storm_trooper => PlayerClass.storm_trooper, 
			WeaponSpecific.sniper => PlayerClass.sniper, 
			WeaponSpecific.destroyer => PlayerClass.gunsmith, 
			WeaponSpecific.gunsmith => PlayerClass.destroyer, 
			WeaponSpecific.careerist => PlayerClass.careerist, 
			(WeaponSpecific)128 => PlayerClass.sniper, 
			_ => PlayerClass.none, 
		};
	}

	public static float Period(float period, float k = 1f)
	{
		float num = (CW.Port.GameTime.realtimeSinceStartup) * k;
		return num - (float)(int)(num / period) * period;
	}

	public static Vector3 ProjectPointLine(Vector3 point, Vector3 lineStart, Vector3 lineEnd)
	{
		Vector3 rhs = point - lineStart;
		Vector3 vector = lineEnd - lineStart;
		float magnitude = vector.magnitude;
		Vector3 vector2 = vector;
		if (magnitude > 1E-06f)
		{
			vector2 /= magnitude;
		}
		float num = Godot.Mathf.Clamp(Vector3.Dot(vector2, rhs), 0f, magnitude);
		return lineStart + vector2 * num;
	}

	public static float DistancePointLine(Vector3 point, Vector3 lineStart, Vector3 lineEnd)
	{
		return Vector3.Magnitude(ProjectPointLine(point, lineStart, lineEnd) - point);
	}

	public static float CalculateJumpVerticalSpeed()
	{
		return Godot.Mathf.Sqrt(2f * CVars.g_jumpHeight * Physics.gravity.magnitude);
	}

	public static float ClampAngle(float ang, float min, float max)
	{
		if (ang < -360f)
		{
			ang += 360f;
		}
		if (ang > 360f)
		{
			ang -= 360f;
		}
		return Godot.Mathf.Clamp(ang, min, max);
	}

	public static Transform FindHierarchy(Transform current, string name)
	{
		if (current.name == name)
		{
			return current;
		}
		for (int i = 0; i < current.GetChildCount(); i++)
		{
			Transform transform = FindHierarchy(current.GetChild(i), name);
			if (transform != null)
			{
				return transform;
			}
		}
		return null;
	}

	public static void SetLayerRecursively(GameObject current, int layer)
	{
		for (int i = 0; i < current.transform.GetChildCount(); i++)
		{
			SetLayerRecursively(current.transform.GetChild(i).gameObject, layer);
		}
		current.layer = layer;
	}

	public static void SetRenderRecursively(GameObject current, string name, bool visible)
	{
		for (int i = 0; i < current.transform.GetChildCount(); i++)
		{
			SetRenderRecursively(current.transform.GetChild(i).gameObject, name, visible);
		}
		if ((bool)current.renderer && current.name == name)
		{
			current.renderer.enabled = visible;
		}
	}

	public static void DrawLine(Vector3 position, Quaternion rotation, Vector3 p1, Vector3 p2, Color color, float duration)
	{
		p1 = position + rotation * p1;
		p2 = position + rotation * p2;
	}

	public static void DrawLine(Vector3 p1, Vector3 p2, Color color, float duration)
	{
	}

	public static void DrawSphere(Vector3 position, Quaternion rotation, float radius, Color color, float duration = 0f)
	{
		float num = 20f;
		for (float num2 = 0f; num2 <= 360f; num2 += num)
		{
			float num3 = 1f;
			float f = num2 * ((float)Math.PI / 180f);
			float f2 = (num2 - num) * ((float)Math.PI / 180f);
			Vector3 vector = new Vector3(Godot.Mathf.Cos(f) * num3, 0f, Godot.Mathf.Sin(f) * num3);
			DrawLine(p2: new Vector3(Godot.Mathf.Cos(f2) * num3, 0f, Godot.Mathf.Sin(f2) * num3) * radius, position: position, rotation: rotation, p1: vector * radius, color: color, duration: duration);
			vector = new Vector3(0f, Godot.Mathf.Cos(f) * num3, Godot.Mathf.Sin(f) * num3);
			DrawLine(p2: new Vector3(0f, Godot.Mathf.Cos(f2) * num3, Godot.Mathf.Sin(f2) * num3) * radius, position: position, rotation: rotation, p1: vector * radius, color: color, duration: duration);
			vector = new Vector3(Godot.Mathf.Cos(f) * num3, Godot.Mathf.Sin(f) * num3, 0f);
			DrawLine(p2: new Vector3(Godot.Mathf.Cos(f2) * num3, Godot.Mathf.Sin(f2) * num3, 0f) * radius, position: position, rotation: rotation, p1: vector * radius, color: color, duration: duration);
		}
	}

	public static void DrawCapsule(CapsuleCollider capsule, Vector3 position, Quaternion rotation, Color color, float duration = 0f)
	{
		Vector3 vector = Vector3.up;
		if (capsule.direction == 0)
		{
			vector = Vector3.left;
		}
		if (capsule.direction == 1)
		{
			vector = Vector3.up;
		}
		if (capsule.direction == 2)
		{
			vector = Vector3.forward;
		}
		DrawSphere(rotation * (vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) + capsule.center) + position, rotation, capsule.radius, color, duration);
		DrawSphere(rotation * (-vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) + capsule.center) + position, rotation, capsule.radius, color, duration);
		Vector3 p = vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) + Vector3.Cross(vector, Vector3.up) * capsule.radius;
		Vector3 p2 = -vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) + Vector3.Cross(vector, Vector3.up) * capsule.radius;
		DrawLine(position + rotation * capsule.center, rotation, p, p2, color, duration);
		p = vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) - Vector3.Cross(vector, Vector3.up) * capsule.radius;
		p2 = -vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) - Vector3.Cross(vector, Vector3.up) * capsule.radius;
		DrawLine(position + rotation * capsule.center, rotation, p, p2, color, duration);
		p = vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) + Vector3.Cross(vector, Vector3.forward) * capsule.radius;
		p2 = -vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) + Vector3.Cross(vector, Vector3.forward) * capsule.radius;
		DrawLine(position + rotation * capsule.center, rotation, p, p2, color, duration);
		p = vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) - Vector3.Cross(vector, Vector3.forward) * capsule.radius;
		p2 = -vector * Mathf.Max(capsule.height / 2f - capsule.radius, 0f) - Vector3.Cross(vector, Vector3.forward) * capsule.radius;
		DrawLine(position + rotation * capsule.center, rotation, p, p2, color, duration);
	}

	public static void ShowDisconnectReason(string title, string desc)
	{
		if (!PopupGUI.thisObject.IsShowingQuickGame)
		{
			EventFactory.Call("ShowInterface");
			EventFactory.Call("HidePopup", new Popup(WindowsID.Connection, Language.Connection, Language.ConnectionFailed, PopupState.information, isError: false, Closable: true, string.Empty, string.Empty));
			EventFactory.Call("ShowPopup", new Popup(WindowsID.Connection, title, desc, PopupState.information, isError: true, Closable: true, string.Empty, string.Empty));
		}
	}

	public static void ChangeParent(Transform target, Transform parent)
	{
		Vector3 localPosition = target.localPosition;
		Quaternion localRotation = target.localRotation;
		Vector3 localScale = target.localScale;
		target.parent = parent;
		target.localPosition = localPosition;
		target.localRotation = localRotation;
		target.localScale = localScale;
	}

	public static void ChangeParentWorld(Transform target, Transform parent)
	{
		Vector3 position = target.position;
		Quaternion rotation = target.rotation;
		target.parent = parent;
		target.position = position;
		target.rotation = rotation;
	}

	public static void DrawLine(Vector2 lineStart, Vector2 lineEnd, Texture2D texture, int thickness)
	{
		Vector2 vector = lineEnd - lineStart;
		float num = 57.29578f * Godot.Mathf.Atan(vector.y / vector.x);
		if (vector.x < 0f)
		{
			num += 180f;
		}
		if (!float.IsNaN(num) && !float.IsNaN(lineStart.x) && !float.IsNaN(lineStart.y) && !float.IsNaN(lineEnd.x) && !float.IsNaN(lineEnd.y))
		{
			if (thickness < 1)
			{
				thickness = 1;
			}
			int num2 = (int)Godot.Mathf.Ceil(thickness / 2);
			ui.GuiRotateAroundPivot(num, lineStart);
			ui.DrawTexture(new Rect(lineStart.x, lineStart.y - (float)num2, vector.magnitude, thickness), texture);
			ui.GuiRotateAroundPivot(0f - num, lineStart);
		}
	}

	public static PlayerClass TranslatePlayerClass(int plClass)
	{
		return plClass switch
		{
			5 => PlayerClass.careerist, 
			2 => PlayerClass.destroyer, 
			4 => PlayerClass.gunsmith, 
			0 => PlayerClass.scout, 
			3 => PlayerClass.sniper, 
			1 => PlayerClass.storm_trooper, 
			_ => PlayerClass.none, 
		};
	}

	public static int TranslatePlayerClass(PlayerClass plClass)
	{
		return plClass switch
		{
			PlayerClass.careerist => 5, 
			PlayerClass.destroyer => 2, 
			PlayerClass.gunsmith => 4, 
			PlayerClass.scout => 0, 
			PlayerClass.sniper => 3, 
			PlayerClass.storm_trooper => 1, 
			_ => 0, 
		};
	}

	public static string PrintHierarchy(Transform transform, int depth)
	{
		string text = transform.name;
		Component[] components = transform.GetComponents<Component>();
		for (int i = 0; i < components.Length; i++)
		{
			// phase 5.10: Unity's engine components are CW.Port types; name them as Unity did ("UnityEngine.<type>")
			string text2 = (components[i].GetType().Namespace == "CW.Port") ? ("UnityEngine." + components[i].GetType().Name) : components[i].GetType().ToString();
			if (!text2.Contains("UnityEngine") || text2.Contains("Network"))
			{
				if (components[i] is NetView)
				{
					string text3 = text;
					text = string.Concat(text3, " <", text2, " ", (components[i] as NetView).ViewId, ">");
				}
				else
				{
					text = text + " <" + text2 + ">";
				}
			}
		}
		for (int j = 0; j < transform.GetChildCount(); j++)
		{
			text = text + "\n" + new string(' ', depth) + PrintHierarchy(transform.GetChild(j), depth + 1);
		}
		return text;
	}

	public static byte[] BinarySerializeObject<T>(T objectToSerialize)
	{
		BinaryFormatter binaryFormatter = new BinaryFormatter();
		binaryFormatter.TypeFormat = FormatterTypeStyle.TypesWhenNeeded;
		MemoryStream memoryStream = new MemoryStream();
		binaryFormatter.Serialize(memoryStream, objectToSerialize);
		return memoryStream.ToArray();
	}

	public static T BinaryDeserializeObject<T>(byte[] bytes)
	{
		BinaryFormatter binaryFormatter = new BinaryFormatter();
		binaryFormatter.TypeFormat = FormatterTypeStyle.TypesWhenNeeded;
		MemoryStream serializationStream = new MemoryStream(bytes);
		return (T)binaryFormatter.Deserialize(serializationStream);
	}

	public static bool ValidColor(string str)
	{
		if (str.Length <= 0)
		{
			return false;
		}
		if (str.Length != 6)
		{
			return false;
		}
		Regex regex = new Regex("[^a-fA-F0-9]");
		return !regex.IsMatch(str);
	}

	public static int IntPlatform()
	{
		switch (CVars.realm)
		{
		case "standalone":
			return 0;
		case "vk":
			return 1;
		case "kg":
		case "ag":
		case "mc":
		case "fb":
			return 2;
		case "ok":
			return 3;
		case "mailru":
			return 4;
		case "omega":
			return -1;
		default:
			return -2;
		}
	}

	public static void SetResolution(int width, int height, bool fullScreen)
	{
		CW.Port.Display.SetResolution(width, height, fullScreen);
	}

	public static void SetResolution(Resolution resolution)
	{
		CW.Port.Display.SetResolution(resolution.width, resolution.height, fullscreen: true);
	}

	public static void FixResolution()
	{
		if (CW.Port.Display.width > 1920 || CW.Port.Display.height > 1080)
		{
			SetResolution(1920, 1920, CW.Port.Display.fullScreen);
		}
	}

	public static void DeleteDirectory(string targetDir)
	{
		try
		{
			string[] files = Directory.GetFiles(targetDir);
			string[] directories = Directory.GetDirectories(targetDir);
			string[] array = files;
			foreach (string path in array)
			{
				File.SetAttributes(path, FileAttributes.Normal);
				File.Delete(path);
			}
			string[] array2 = directories;
			foreach (string targetDir2 in array2)
			{
				DeleteDirectory(targetDir2);
			}
			Directory.Delete(targetDir, recursive: false);
		}
		catch (Exception exception)
		{
			CW.Port.Log.Error("Cant delete " + targetDir);
			CW.Port.Log.Exception(exception);
		}
	}
}
