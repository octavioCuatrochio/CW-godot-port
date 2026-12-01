using System.Security.Cryptography;
using System.Text;

internal class Crypt
{
	public static ulong Int32ToInt64(int buttonsH, int buttonsL)
	{
		return ((ulong)(uint)buttonsH << 32) | (uint)buttonsL;
	}

	public static void Int64ToInt32(ulong buttons, out int buttonsH, out int buttonsL)
	{
		buttonsH = (int)(buttons >> 32);
		buttonsL = (int)(buttons & 0xFFFFFFFFu);
	}

	public static object ResolveVariable(object[] args, object Default, int n)
	{
		if (args.Length > n)
		{
			return args[n];
		}
		return Default;
	}

	public static string getMD5Hash(string input)
	{
		MD5 mD = new MD5CryptoServiceProvider();
		byte[] array = mD.ComputeHash(Encoding.UTF8.GetBytes(input));
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < array.Length; i++)
		{
			stringBuilder.Append(array[i].ToString("x2"));
		}
		return stringBuilder.ToString();
	}
}
