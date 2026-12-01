using System;
using System.Collections.Generic;
using System.Text;

namespace CW.Port.Bundles
{
	/// An array of a primitive leaf type wider than a byte (Int16/Int32/UInt32/float/...), kept raw: little-endian values
	/// of ElemSize bytes. The JSON writer emits it as a hex string (AssetRipper's YAML form for primitive arrays).
	internal sealed class PrimArray { public string ElemType; public int ElemSize; public byte[] Raw; public int Count => ElemSize == 0 ? 0 : Raw.Length / ElemSize; }

	/// A Unity map (type tree "map": an array of pair{first, second}); the JSON writer emits it as AssetRipper's YAML did
	internal sealed class MapList : List<object> { public MapList(List<object> items) : base(items) { } }

	/// A parsed object field tree: ordered fields (name -> value); values are long / ulong / double / bool / string /
	/// byte[] (byte and char arrays, TypelessData) / List<object> / Node.
	internal sealed class Node
	{
		public readonly string Type;
		public readonly List<KeyValuePair<string, object>> Fields = new();
		public Node(string type) { Type = type; }
		public object this[string name] { get { foreach (var kv in Fields) if (kv.Key == name) return kv.Value; return null; } }
		public Node N(string name) => this[name] as Node;
		public long L(string name) => this[name] switch { long l => l, ulong u => (long)u, bool b => b ? 1 : 0, double d => (long)d, _ => 0 };
		public float F(string name) => this[name] switch { double d => (float)d, long l => l, _ => 0f };
		public string S(string name) => this[name] as string;
		public List<object> A(string name) => this[name] as List<object>;
	}

	/// Reads one object's data by its type tree (Unity < 5 rules: fields in tree order, little-endian here, a field whose
	/// meta flag has 0x4000 is followed by alignment to 4 bytes; arrays are an "Array" node with "size" and "data").
	internal static class TypeTreeReader
	{
		public static Node Read(SerializedFile f, SerializedFile.ObjectInfo o)
		{
			var t = f.TypeOf(o) ?? throw new InvalidOperationException($"{f.Name}: no type tree for type {o.TypeID}");
			var r = f.ObjectReader(o);
			int start = r.Pos;
			var n = (Node)ReadValue(r, t, start);
			int read = r.Pos - start;
			if (read != o.ByteSize) throw new InvalidOperationException($"{f.Name}: path {o.PathID} class {o.ClassID} read {read} of {o.ByteSize} bytes");
			return n;
		}

		static object ReadValue(BinReader r, TypeNode t, int objStart)
		{
			object v;
			if (t.Children.Count == 0) v = Primitive(r, t);
			else if (t.Type == "string") { v = ReadString(r, t); if (t.Children[0].AlignAfter) Align(r, objStart); }
			else if (t.Children.Count == 1 && t.Children[0].IsArray) { v = ReadArray(r, t.Children[0], objStart); if (t.Type == "map" && v is List<object> ml) v = new MapList(ml); }
			else if (t.IsArray) v = ReadArray(r, t, objStart);
			else if (t.Type == "TypelessData") { int n = r.I32(); v = r.Bytes(n); }
			else
			{
				var node = new Node(t.Type);
				foreach (var c in t.Children) node.Fields.Add(new(c.Name, ReadValue(r, c, objStart)));
				v = node;
			}
			if (t.AlignAfter) Align(r, objStart);
			return v;
		}

		static void Align(BinReader r, int objStart) { int rel = r.Pos - objStart; r.Pos += (4 - (rel & 3)) & 3; }

		static string ReadString(BinReader r, TypeNode t)
		{
			int n = r.I32(); var s = Encoding.UTF8.GetString(r.Buf, r.Pos, n); r.Pos += n;
			return s;
		}

		static object ReadArray(BinReader r, TypeNode arr, int objStart)
		{
			// arr: IsArray node, children "size" (int) and "data" (element)
			int count = r.I32();
			var elem = arr.Children[1];
			object v;
			if (elem.Children.Count == 0 && elem.Size == 1) { v = r.Bytes(count); }
			else if (elem.Children.Count == 0 && elem.Size is 2 or 4 or 8 && elem.Type != "bool") { v = new PrimArray { ElemType = elem.Type, ElemSize = elem.Size, Raw = r.Bytes(count * elem.Size) }; }
			else
			{
				var list = new List<object>(Math.Min(count, 1 << 20));
				for (int i = 0; i < count; i++) list.Add(ReadValue(r, elem, objStart));
				v = list;
			}
			if (arr.AlignAfter) Align(r, objStart);
			return v;
		}

		static object Primitive(BinReader r, TypeNode t)
		{
			switch (t.Type)
			{
				case "bool": return r.Bool();
				case "SInt8": return (long)(sbyte)r.U8();
				case "UInt8": case "char": return (long)r.U8();
				case "SInt16": case "short": return (long)r.I16();
				case "UInt16": case "unsigned short": return (long)r.U16();
				case "SInt32": case "int": return (long)r.I32();
				case "UInt32": case "unsigned int": return (long)r.U32();
				case "SInt64": case "long long": return r.I64();
				case "UInt64": case "unsigned long long": return (ulong)r.I64();
				case "float": return (double)r.F32();
				case "double": return r.F64();
			}
			// unknown leaf: skip by its declared size
			if (t.Size > 0) { r.Pos += t.Size; return null; }
			if (t.Size <= 0) return new Node(t.Type);   // an empty base class (LevelGameManager's 'GameManager' Base)
			throw new InvalidOperationException($"type tree: unknown leaf type '{t.Type}' ({t.Name})");
		}
	}
}
