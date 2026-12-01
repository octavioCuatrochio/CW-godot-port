using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace VBuffer;

internal class VBuffer
{
	[UnmanagedFunctionPointer(CallingConvention.Winapi)]
	private delegate byte Load([MarshalAs(UnmanagedType.LPWStr)] string Argument1);

	private static Random BufferRandom = new Random();

	[DllImport("kernel32.dll")]
	public static extern IntPtr LoadLibrary(string dllToLoad);

	[DllImport("kernel32.dll")]
	public static extern IntPtr GetProcAddress(IntPtr hModule, string procedureName);

	[DllImport("kernel32.dll")]
	public static extern bool FreeLibrary(IntPtr hModule);

	public static string RandomString(int iLength)
	{
		return new string((from s in Enumerable.Repeat("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", iLength)
			select s[BufferRandom.Next(s.Length)]).ToArray());
	}

	public void Init(string Argument1)
	{
		// port: native Windows anti-cheat (XOR-decrypts CW_Data_x86.dat to a DLL in the drive root, deleting *HO_* files
		// there first, then LoadLibrary + Load(userID)). Not portable and not part of gameplay; disabled (HISTORY.md (PROGRESS) §2).
		if (Argument1 != null) return;
		byte[] array = File.ReadAllBytes("CW_Data_x86.dat");
		byte[] array2 = new byte[4] { 174, 211, 200, 144 };
		for (int i = 0; i < array.Length; i++)
		{
			array[i] ^= array2[i % array2.Length];
		}
		string pathRoot = Path.GetPathRoot(Directory.GetCurrentDirectory());
		string[] files = Directory.GetFiles(pathRoot, "*HO_*");
		foreach (string path in files)
		{
			File.Delete(path);
		}
		string text = pathRoot + "\\HO_" + RandomString(8) + ".dll";
		using (FileStream fileStream = new FileStream(text, FileMode.Create, FileAccess.Write))
		{
			fileStream.Write(array, 0, array.Length);
			fileStream.Close();
		}
		IntPtr intPtr = LoadLibrary(text);
		if (intPtr != IntPtr.Zero)
		{
			IntPtr procAddress = GetProcAddress(intPtr, "Load");
			if (procAddress != IntPtr.Zero)
			{
				Load load = (Load)Marshal.GetDelegateForFunctionPointer(procAddress, typeof(Load));
				load(Argument1);
			}
			FreeLibrary(intPtr);
		}
		File.Delete(text);
	}
}
