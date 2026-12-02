using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CW.Port.Bundles
{
	/// Big/little endian reader over a byte array (Unity's headers are big-endian, object data follows the file's flag).
	internal sealed class BinReader
	{
		public readonly byte[] Buf; public int Pos; public bool BigEndian;
		public BinReader(byte[] buf, int pos = 0, bool bigEndian = false) { Buf = buf; Pos = pos; BigEndian = bigEndian; }
		public byte U8() => Buf[Pos++];
		public bool Bool() => Buf[Pos++] != 0;
		public short I16() { var v = BigEndian ? (short)(Buf[Pos] << 8 | Buf[Pos + 1]) : BitConverter.ToInt16(Buf, Pos); Pos += 2; return v; }
		public ushort U16() => (ushort)I16();
		public int I32()
		{
			int v = BigEndian ? Buf[Pos] << 24 | Buf[Pos + 1] << 16 | Buf[Pos + 2] << 8 | Buf[Pos + 3] : BitConverter.ToInt32(Buf, Pos);
			Pos += 4; return v;
		}
		public uint U32() => (uint)I32();
		public long I64() { long a = (uint)I32(), b = (uint)I32(); return BigEndian ? a << 32 | b : b << 32 | a; }
		public float F32() { int i = I32(); return BitConverter.Int32BitsToSingle(i); }
		public double F64() => BitConverter.Int64BitsToDouble(I64());
		public string CStr()
		{
			int s = Pos; while (Buf[Pos] != 0) Pos++;
			var r = Encoding.UTF8.GetString(Buf, s, Pos - s); Pos++; return r;
		}
		public byte[] Bytes(int n) { var r = new byte[n]; Buffer.BlockCopy(Buf, Pos, r, 0, n); Pos += n; return r; }
		public void Align4() => Pos = (Pos + 3) & ~3;
	}

	/// A Unity 4 web bundle ("UnityWeb", format 3; Unity 4.1.5f1 for this game): a big-endian header, then one LZMA stream
	/// holding a directory of files (name, offset, size) and the files themselves (SerializedFiles, .resS-less in Unity 4).
	internal sealed class UnityWebBundle
	{
		public sealed class Entry { public string Name; public int Offset, Size; }
		public string Signature, UnityVersion, UnityRevision; public int FormatVersion;
		public readonly List<Entry> Files = new();
		public byte[] Data;   // the unpacked block (directory + files)

		public static UnityWebBundle Read(string path) => Read(File.ReadAllBytes(path));
		public static UnityWebBundle Read(byte[] raw)
		{
			// the game's encrypted bundles (_newWWW_add): every byte XOR 71, Downloader.DecryptionMethod
			if (raw.Length > 8 && (raw[0] ^ 71) == 'U' && (raw[1] ^ 71) == 'n' && (raw[2] ^ 71) == 'i' && raw[0] != 'U')
			{ raw = (byte[])raw.Clone(); for (int i = 0; i < raw.Length; i++) raw[i] ^= 71; }
			var r = new BinReader(raw, 0, bigEndian: true);
			var b = new UnityWebBundle { Signature = r.CStr() };
			if (b.Signature != "UnityWeb" && b.Signature != "UnityRaw") throw new InvalidDataException("not a Unity web bundle: " + b.Signature);
			b.FormatVersion = r.I32(); b.UnityVersion = r.CStr(); b.UnityRevision = r.CStr();
			if (b.FormatVersion >= 4) { r.Pos += 16; r.U32(); }   // hash, crc
			r.U32();                       // minimum streamed bytes
			int headerSize = r.I32();
			r.U32();                       // levels to download before streaming
			int levelCount = r.I32();
			r.Pos += 8 * (levelCount - 1);  // earlier levels' (compressed, uncompressed) sizes: the last level holds everything
			int compressed = r.I32(); int uncompressed = r.I32();
			if (b.FormatVersion >= 2) r.U32();   // complete file size
			if (b.FormatVersion >= 3) r.U32();   // file info header size
			var block = new ReadOnlySpan<byte>(raw, headerSize, Math.Min(compressed, raw.Length - headerSize));
			if (b.Signature == "UnityWeb")
			{
				// LZMA alone: 5 property bytes, 8-byte size (Unity writes the real size or -1), then the stream
				long size = BitConverter.ToInt64(block.Slice(5, 8));
				if (size < 0 || size > int.MaxValue) size = uncompressed;
				b.Data = Lzma.Decode(block.Slice(0, 5), block.Slice(13), size);
			}
			else b.Data = block.ToArray();
			var d = new BinReader(b.Data, 0, bigEndian: true);
			int n = d.I32();
			for (int i = 0; i < n; i++) b.Files.Add(new Entry { Name = d.CStr(), Offset = d.I32(), Size = d.I32() });
			return b;
		}
		public byte[] FileBytes(Entry e) { var r = new byte[e.Size]; Buffer.BlockCopy(Data, e.Offset, r, 0, e.Size); return r; }
	}

	/// One node of a type tree (Unity < 5 layout: type, name, size, index, isArray, version, metaFlag, children).
	internal sealed class TypeNode
	{
		public string Type, Name; public int Size, Index, Version, MetaFlag; public bool IsArray;
		public readonly List<TypeNode> Children = new();
		public bool AlignAfter => (MetaFlag & 0x4000) != 0;
	}

	/// A SerializedFile, format 9 (Unity 3.5-4.x): big-endian header, then metadata and object data in the file's endianness.
	internal sealed class SerializedFile
	{
		public sealed class ObjectInfo { public long PathID; public int ByteStart, ByteSize, TypeID; public int ClassID; }
		public sealed class External { public string Path; public Guid Guid; public int Type; }
		public string Name, UnityVersion; public int Version, Platform;
		public bool BigEndian;
		public readonly Dictionary<int, TypeNode> Types = new();   // by type id (= class id in format 9)
		public readonly List<ObjectInfo> Objects = new();
		public readonly List<External> Externals = new();
		/// per-object trees that replace the type's (stripped files: a MonoBehaviour's tree depends on its script, ClientTypes)
		public readonly Dictionary<long, TypeNode> ObjectTypes = new();
		public byte[] Buf; public int DataOffset;

		public static SerializedFile Read(string name, byte[] buf)
		{
			var f = new SerializedFile { Name = name, Buf = buf };
			var r = new BinReader(buf, 0, bigEndian: true);
			int metaSize = r.I32(); int fileSize = r.I32(); f.Version = r.I32(); f.DataOffset = r.I32();
			if (f.Version < 9) throw new InvalidDataException($"{name}: SerializedFile format {f.Version} not supported");
			f.BigEndian = r.U8() != 0; r.Pos += 3;
			r.BigEndian = f.BigEndian;
			f.UnityVersion = r.CStr();
			f.Platform = r.I32();
			int typeCount = r.I32();
			for (int i = 0; i < typeCount; i++)
			{
				int classId = r.I32();
				f.Types[classId] = ReadTypeNode(r);
			}
			bool bigIds = f.Version >= 7 && f.Version < 14 && r.I32() != 0;   // bigIDEnabled (formats 7-13)
			int objCount = r.I32();
			for (int i = 0; i < objCount; i++)
			{
				var o = new ObjectInfo { PathID = bigIds ? r.I64() : r.I32(), ByteStart = r.I32(), ByteSize = r.I32(), TypeID = r.I32() };
				o.ClassID = r.U16();
				r.U16();   // isDestroyed (format < 11)
				f.Objects.Add(o);
			}
			int extCount = r.I32();
			for (int i = 0; i < extCount; i++)
			{
				r.CStr();   // empty "asset path" (format >= 6)
				var g = r.Bytes(16);
				var e = new External { Guid = new Guid(g), Type = r.I32(), Path = r.CStr() };
				f.Externals.Add(e);
			}
			return f;
		}

		static TypeNode ReadTypeNode(BinReader r)
		{
			var n = new TypeNode { Type = r.CStr(), Name = r.CStr(), Size = r.I32(), Index = r.I32() };
			n.IsArray = r.I32() != 0; n.Version = r.I32(); n.MetaFlag = r.I32();
			int children = r.I32();
			for (int i = 0; i < children; i++) n.Children.Add(ReadTypeNode(r));
			return n;
		}

		public TypeNode TypeOf(ObjectInfo o) => ObjectTypes.TryGetValue(o.PathID, out var ot) ? ot : Types.TryGetValue(o.TypeID, out var t) ? t : null;
		public BinReader ObjectReader(ObjectInfo o) => new BinReader(Buf, DataOffset + o.ByteStart, BigEndian);
	}
}
