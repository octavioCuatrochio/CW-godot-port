using System;
using System.IO;
using System.Text;

namespace ComponentAce.Compression.Libs.zlib
{
	public class SimpleZlib
	{
		public static int bufsize = 4096;

		public static string Compress(string text, int compressLevel, Encoding encoding = null)
		{
			if (string.IsNullOrEmpty(text))
			{
				return "";
			}
			if (encoding == null)
			{
				encoding = Encoding.UTF8;
			}
			byte[] bytes = encoding.GetBytes(text);
			ZStream zStream = new ZStream();
			zStream.deflateInit(compressLevel);
			byte[] array = new byte[bytes.Length + 30];
			zStream.next_in = bytes;
			zStream.next_in_index = 0;
			zStream.avail_in = bytes.Length;
			zStream.next_out_index = 0;
			zStream.avail_out = array.Length;
			zStream.next_out = array;
			zStream.deflate(4);
			bytes = new byte[zStream.next_out_index];
			Array.Copy(zStream.next_out, 0, bytes, 0, zStream.next_out_index);
			return encoding.GetString(bytes);
		}

		public static byte[] CompressToBytes(string text, int compressLevel, Encoding encoding = null)
		{
			if (encoding == null)
			{
				encoding = Encoding.UTF8;
			}
			byte[] bytes = encoding.GetBytes(text);
			ZStream zStream = new ZStream();
			zStream.deflateInit(compressLevel);
			byte[] array = new byte[bytes.Length + 30];
			zStream.next_in = bytes;
			zStream.next_in_index = 0;
			zStream.avail_in = bytes.Length;
			zStream.next_out_index = 0;
			zStream.avail_out = array.Length;
			zStream.next_out = array;
			zStream.deflate(4);
			bytes = new byte[zStream.next_out_index];
			Array.Copy(zStream.next_out, 0, bytes, 0, zStream.next_out_index);
			return bytes;
		}

		public static byte[] CompressToBytes(byte[] bytes, int compressLevel)
		{
			ZStream zStream = new ZStream();
			zStream.deflateInit(compressLevel);
			byte[] array = new byte[bytes.Length + 30];
			zStream.next_in = bytes;
			zStream.next_in_index = 0;
			zStream.avail_in = bytes.Length;
			zStream.next_out_index = 0;
			zStream.avail_out = array.Length;
			zStream.next_out = array;
			zStream.deflate(4);
			bytes = new byte[zStream.next_out_index];
			Array.Copy(zStream.next_out, 0, bytes, 0, zStream.next_out_index);
			return bytes;
		}

		public static string Decompress(string compressed, Encoding encoding = null)
		{
			if (string.IsNullOrEmpty(compressed))
			{
				return "";
			}
			if (encoding == null)
			{
				encoding = Encoding.UTF8;
			}
			byte[] bytes = encoding.GetBytes(compressed);
			ZStream zStream = new ZStream();
			zStream.inflateInit();
			MemoryStream memoryStream = new MemoryStream();
			int num = 0;
			byte[] next_out = new byte[bufsize];
			zStream.next_in = bytes;
			zStream.next_in_index = 0;
			zStream.avail_in = bytes.Length;
			do
			{
				zStream.avail_out = bufsize;
				zStream.next_out = next_out;
				zStream.next_out_index = 0;
				zStream.total_out = zStream.total_out;
				num = zStream.inflate(0);
				if (num != 0 && num != 1)
				{
					break;
				}
				memoryStream.Write(zStream.next_out, 0, zStream.next_out_index);
			}
			while (zStream.avail_in > 0 || zStream.avail_out == 0);
			bytes = memoryStream.ToArray();
			memoryStream.Close();
			return encoding.GetString(bytes);
		}

		public static string Decompress(byte[] bytes, Encoding encoding = null)
		{
			if (encoding == null)
			{
				encoding = Encoding.UTF8;
			}
			ZStream zStream = new ZStream();
			zStream.inflateInit();
			MemoryStream memoryStream = new MemoryStream();
			int num = 0;
			byte[] next_out = new byte[bufsize];
			zStream.next_in = bytes;
			zStream.next_in_index = 0;
			zStream.avail_in = bytes.Length;
			do
			{
				zStream.avail_out = bufsize;
				zStream.next_out = next_out;
				zStream.next_out_index = 0;
				zStream.total_out = zStream.total_out;
				num = zStream.inflate(0);
				if (num != 0 && num != 1)
				{
					break;
				}
				memoryStream.Write(zStream.next_out, 0, zStream.next_out_index);
			}
			while (zStream.avail_in > 0 || zStream.avail_out == 0);
			bytes = memoryStream.ToArray();
			memoryStream.Close();
			return encoding.GetString(bytes);
		}

		public static byte[] DecompressToBytes(byte[] bytes, Encoding encoding = null)
		{
			if (encoding == null)
			{
				encoding = Encoding.UTF8;
			}
			ZStream zStream = new ZStream();
			zStream.inflateInit();
			MemoryStream memoryStream = new MemoryStream();
			int num = 0;
			byte[] next_out = new byte[bufsize];
			zStream.next_in = bytes;
			zStream.next_in_index = 0;
			zStream.avail_in = bytes.Length;
			do
			{
				zStream.avail_out = bufsize;
				zStream.next_out = next_out;
				zStream.next_out_index = 0;
				zStream.total_out = zStream.total_out;
				num = zStream.inflate(0);
				if (num != 0 && num != 1)
				{
					break;
				}
				memoryStream.Write(zStream.next_out, 0, zStream.next_out_index);
			}
			while (zStream.avail_in > 0 || zStream.avail_out == 0);
			bytes = memoryStream.ToArray();
			memoryStream.Close();
			return bytes;
		}
	}
}
