using System.Collections.Generic;

// RakNet's StringCompressor: Huffman coding with the fixed English frequency table (CWClient.exe 0xcc6bb8), tree built
// as HuffmanEncodingTree::GenerateFromFrequencyTable does (FUN_00985b86).
namespace CW.Net.RakNet
{
	public static class RakHuffman
	{
		static readonly uint[] s_Frequencies =
		{
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 722, 0, 0, 2, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			11084, 58, 63, 1, 0, 31, 0, 317, 64, 64, 44, 0, 695, 62, 980, 266,
			69, 67, 56, 7, 73, 3, 14, 2, 69, 1, 167, 9, 1, 2, 25, 94,
			0, 195, 139, 34, 96, 48, 103, 56, 125, 653, 21, 5, 23, 64, 85, 44,
			34, 7, 92, 76, 147, 12, 14, 57, 15, 39, 15, 1, 1, 1, 2, 3,
			0, 3611, 845, 1077, 1884, 5870, 841, 1057, 2501, 3212, 164, 531, 2019, 1330, 3056, 4037,
			848, 47, 2586, 2919, 4771, 1707, 535, 1106, 152, 1243, 100, 0, 2, 0, 10, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
			0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
		};

		sealed class Node { public byte Value; public uint Weight; public Node Left, Right, Parent; }
		static readonly Node s_Root;
		static readonly bool[][] s_Codes = new bool[256][];

		static RakHuffman()
		{
			var leaves = new Node[256];
			var list = new List<Node>();
			// sorted insert: before the first node whose weight is not smaller
			void Insert(Node n)
			{
				int i = 0;
				while (i < list.Count && n.Weight > list[i].Weight) i++;
				list.Insert(i, n);
			}
			for (int i = 0; i < 256; i++)
			{
				leaves[i] = new Node { Value = (byte)i, Weight = s_Frequencies[i] == 0 ? 1 : s_Frequencies[i] };
				Insert(leaves[i]);
			}
			while (true)
			{
				var a = list[0]; list.RemoveAt(0);
				var b = list[0]; list.RemoveAt(0);
				var n = new Node { Left = a, Right = b, Weight = a.Weight + b.Weight };
				a.Parent = b.Parent = n;
				if (list.Count == 0) { s_Root = n; break; }
				Insert(n);
			}
			var path = new List<bool>();
			for (int i = 0; i < 256; i++)
			{
				path.Clear();
				for (var n = leaves[i]; n != s_Root; n = n.Parent) path.Add(n.Parent.Right == n);
				path.Reverse();
				s_Codes[i] = path.ToArray();
			}
		}

		public static void Encode(byte[] text, int count, RakBits o)
		{
			for (int i = 0; i < count; i++) foreach (var bit in s_Codes[text[i]]) o.WriteBit(bit);
			// the last byte is filled with the start of a code longer than the space left, so it decodes to nothing
			if ((o.BitLength & 7) == 0) return;
			int left = 8 - (o.BitLength & 7);
			for (int c = 0; c < 256; c++)
			{
				if (s_Codes[c].Length <= left) continue;
				for (int k = 0; k < left; k++) o.WriteBit(s_Codes[c][k]);
				break;
			}
		}

		public static void Decode(RakBits r, int bits, List<byte> o, int maxBytes)
		{
			var n = s_Root;
			while (bits-- > 0)
			{
				n = r.ReadBit() ? n.Right : n.Left;
				if (n.Left != null || n.Right != null) continue;
				if (o.Count < maxBytes) o.Add(n.Value);
				n = s_Root;
			}
		}
	}
}
