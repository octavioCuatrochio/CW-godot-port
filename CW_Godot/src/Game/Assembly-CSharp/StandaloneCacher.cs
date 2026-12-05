using System;
using System.IO;
using System.Linq;
using CW.Port;
using CW.UI;

internal static class StandaloneCacher
{
	private static readonly string CachePath = CW.Port.App.dataPath + "/../Cache/";

	internal static bool ShouldUseCache => CVars.IsStandaloneRealm && Main.ExternalContent;

	internal static AssetBundleCreateRequest GetCreateRequest(string url, int version)
	{
		if (!Directory.Exists(CachePath))
		{
			Directory.CreateDirectory(CachePath);
			return null;
		}
		string fileName = Path.GetFileName(url);
		string[] files = Directory.GetFiles(CachePath);
		if (!files.Any((string file) => Path.GetFileName(file) == fileName))
		{
			return null;
		}
		byte[] array = null;
		string path = CachePath + fileName;
		if (File.Exists(path))
		{
			array = File.ReadAllBytes(path);
		}
		if (array == null)
		{
			CW.Port.Log.Warning("cant cache " + fileName + ", from " + url);
			return null;
		}
		// port: a file with the version and no bundle (the port's download hands over no bytes once the content is
		// converted, so Cache wrote 4 bytes) is not a cached bundle: download again, as on the first start. Without this a
		// second start on a machine without the original game's own cache stopped at the splash (DownloadBuild, 0 bytes).
		if (array.Length <= 4)
		{
			return null;
		}
		byte[] array2 = new byte[4];
		Array.Copy(array, array2, 4);
		int num = BitConverter.ToInt32(array2, 0);
		if (version != num)
		{
			return null;
		}
		int num2 = array.Length - 4;
		byte[] array3 = new byte[num2];
		Array.Copy(array, 4, array3, 0, num2);
		return AssetBundle.CreateFromMemory(array3);
	}

	internal static void Cache(byte[] bytes, string url, int version)
	{
		if (!Directory.Exists(CachePath))
		{
			Directory.CreateDirectory(CachePath);
		}
		byte[] bytes2 = BitConverter.GetBytes(version);
		bytes2 = bytes2.Concat(bytes).ToArray();
		string path = CachePath + Path.GetFileName(url);
		using BinaryWriter binaryWriter = new BinaryWriter(File.Open(path, FileMode.Create));
		binaryWriter.Write(bytes2);
	}
}
