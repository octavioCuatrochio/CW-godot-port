using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// NATIVE_PLAN 1.2: pre-parsed Unity data. `_tools/bake_unity_data.py` writes every `data/unity/**/*.json` as a compact
	/// binary tree (string table + tag/offset nodes) under `data/unity_bin/`; UnityLoader reads that instead of parsing JSON.
	/// JVal is the node type and keeps the System.Text.Json member names the loader already used; a JVal made from a
	/// JsonElement (files without a baked copy, and the 1.2 self-check) answers from the JSON document instead.
	///
	/// Binary layout (little-endian): "CWB2", u32 stringCount, per string u32 length + UTF-8 bytes, u32 root offset, then
	/// the rest of the buffer, addressed by absolute byte offsets:
	///   0 null · 1 false · 2 true · 3 i64 (8 bytes) · 4 f64 (8 bytes) · 5 string (u32 string index)
	///   6 array (u32 count, count × u32 child offset) · 7 object (u32 count, count × (u32 key index, u32 child offset))
	///   8 f64 array (u32 count, count × f64) · 9 i32 array (u32 count, count × i32)
	/// Object/array children are stored before their parent, so a node never has to be skipped to be read. Arrays of
	/// numbers are 8/9 (the loader reads those elements as plain numbers); their elements are answered as inline JVals.
	public readonly struct JVal
	{
		internal sealed class Data
		{
			internal readonly byte[] Buf;
			internal readonly string[] Str;
			internal readonly int Root;   // offset of the root node, after the string table
			internal Data(byte[] buf)
			{
				Buf = buf;
				if (buf.Length < 12 || buf[0] != 'C' || buf[1] != 'W' || buf[2] != 'B' || buf[3] != '2')
					throw new InvalidOperationException("not a CWB2 data file");
				int p = 4;
				int n = ReadU32(buf, ref p);
				Str = new string[n];
				for (int i = 0; i < n; i++) { int len = ReadU32(buf, ref p); Str[i] = Encoding.UTF8.GetString(buf, p, len); p += len; }
				Root = ReadU32(buf, ref p);
			}
			internal static int ReadU32(byte[] b, ref int p) { int v = (int)(b[p] | b[p + 1] << 8 | b[p + 2] << 16 | (uint)b[p + 3] << 24); p += 4; return v; }
		}

		const byte Bin = 0, Json = 1, InlineInt = 2, InlineFloat = 3;
		readonly Data m_D; readonly JsonElement m_E; readonly int m_O; readonly double m_N; readonly byte m_M;
		JVal(Data d, int o) { m_D = d; m_O = o; m_E = default; m_N = 0; m_M = Bin; }
		JVal(JsonElement e) { m_D = null; m_O = 0; m_E = e; m_N = 0; m_M = Json; }
		JVal(double n, byte m) { m_D = null; m_O = 0; m_E = default; m_N = n; m_M = m; }

		/// a baked file from res:// (throws when the file is not a CWB1 file)
		public static JVal Load(string resPath) { var d = new Data(G.FileAccess.GetFileAsBytes(resPath)); return new JVal(d, d.Root); }
		/// the JSON fallback (JsonElement inside a parsed JsonDocument)
		public static JVal FromJson(JsonElement e) => new JVal(e);

		int U32(int p) => (int)(m_D.Buf[p] | m_D.Buf[p + 1] << 8 | m_D.Buf[p + 2] << 16 | (uint)m_D.Buf[p + 3] << 24);
		long I64(int p) => BitConverter.ToInt64(m_D.Buf, p);
		double F64(int p) => BitConverter.ToDouble(m_D.Buf, p);
		int I32(int p) => BitConverter.ToInt32(m_D.Buf, p);
		byte Tag => m_D.Buf[m_O];

		public JsonValueKind ValueKind
		{
			get
			{
				switch (m_M)
				{
					case Json: return m_E.ValueKind;
					case InlineInt:
					case InlineFloat: return JsonValueKind.Number;
				}
				switch (Tag)
				{
					case 0: return JsonValueKind.Null;
					case 1: return JsonValueKind.False;
					case 2: return JsonValueKind.True;
					case 5: return JsonValueKind.String;
					case 6:
					case 8:
					case 9: return JsonValueKind.Array;
					case 7: return JsonValueKind.Object;
					default: return JsonValueKind.Number;
				}
			}
		}

		public bool TryGetProperty(string name, out JVal v)
		{
			if (m_M == Json)
			{
				if (m_E.ValueKind == JsonValueKind.Object && m_E.TryGetProperty(name, out var je)) { v = new JVal(je); return true; }
				v = default; return false;
			}
			if (m_M == Bin && Tag == 7)
			{
				int n = U32(m_O + 1);
				for (int i = 0; i < n; i++)
				{
					int e = m_O + 5 + i * 8;
					if (m_D.Str[U32(e)] == name) { v = new JVal(m_D, U32(e + 4)); return true; }
				}
			}
			v = default; return false;
		}
		public JVal GetProperty(string name) =>
			TryGetProperty(name, out var v) ? v : throw new KeyNotFoundException("no property \"" + name + "\" (kind " + ValueKind + ")");

		public string GetString()
		{
			switch (m_M)
			{
				case Json: return m_E.GetString();
				case InlineFloat: return m_N.ToString("R", CultureInfo.InvariantCulture);
				case InlineInt: return ((long)m_N).ToString(CultureInfo.InvariantCulture);
			}
			switch (Tag)
			{
				case 5: return m_D.Str[U32(m_O + 1)];
				case 3: return I64(m_O + 1).ToString(CultureInfo.InvariantCulture);
				case 4: return F64(m_O + 1).ToString("R", CultureInfo.InvariantCulture);
				case 0: return null;
				default: throw new InvalidOperationException("not a string: " + ValueKind);
			}
		}
		public double GetDouble()
		{
			switch (m_M)
			{
				case Json: return m_E.GetDouble();
				case InlineFloat:
				case InlineInt: return m_N;
			}
			switch (Tag) { case 3: return I64(m_O + 1); case 4: return F64(m_O + 1); }
			throw new InvalidOperationException("not a number: " + ValueKind);
		}
		public long GetInt64()
		{
			switch (m_M)
			{
				case Json: return m_E.GetInt64();
				case InlineFloat:
				case InlineInt: return (long)m_N;
			}
			switch (Tag) { case 3: return I64(m_O + 1); case 4: return (long)F64(m_O + 1); }
			throw new InvalidOperationException("not a number: " + ValueKind);
		}
		/// JsonElement.GetRawText: numbers and keywords as written, strings JSON-quoted. Objects/arrays are not used by the
		/// loader for raw text (only fileIDs and name fallbacks are), so they come back as "{}"/"[]".
		public string GetRawText()
		{
			switch (m_M)
			{
				case Json: return m_E.GetRawText();
				case InlineFloat: return m_N.ToString("R", CultureInfo.InvariantCulture);
				case InlineInt: return ((long)m_N).ToString(CultureInfo.InvariantCulture);
			}
			switch (Tag)
			{
				case 0: return "null";
				case 1: return "false";
				case 2: return "true";
				case 3: return I64(m_O + 1).ToString(CultureInfo.InvariantCulture);
				case 4: return F64(m_O + 1).ToString("R", CultureInfo.InvariantCulture);
				case 5: return "\"" + JsonEncodedText.Encode(m_D.Str[U32(m_O + 1)]) + "\"";
				case 6:
				case 8:
				case 9: return "[]";
				default: return "{}";
			}
		}
		public int GetArrayLength()
		{
			if (m_M == Json) return m_E.GetArrayLength();
			if (m_M != Bin || Tag < 6 || Tag > 9) throw new InvalidOperationException("not an array: " + ValueKind);
			return U32(m_O + 1);
		}
		public JVal this[int i]
		{
			get
			{
				if (m_M == Json) return new JVal(m_E[i]);
				if (m_M != Bin || Tag < 6 || Tag > 9) throw new InvalidOperationException("not an array: " + ValueKind);
				int n = U32(m_O + 1);
				if ((uint)i >= (uint)n) throw new IndexOutOfRangeException($"array index {i} of {n}");
				switch (Tag)
				{
					case 8: return new JVal(F64(m_O + 5 + i * 8), InlineFloat);
					case 9: return new JVal(I32(m_O + 5 + i * 4), InlineInt);
					default: return new JVal(m_D, U32(m_O + 5 + i * 4));
				}
			}
		}

		public IEnumerable<JProp> EnumerateObject()
		{
			if (m_M == Json)
			{
				foreach (var p in m_E.EnumerateObject()) yield return new JProp(p.Name, new JVal(p.Value));
				yield break;
			}
			if (m_M != Bin || Tag != 7) yield break;
			int n = U32(m_O + 1);
			for (int i = 0; i < n; i++)
			{
				int e = m_O + 5 + i * 8;
				yield return new JProp(m_D.Str[U32(e)], new JVal(m_D, U32(e + 4)));
			}
		}
		public IEnumerable<JVal> EnumerateArray()
		{
			if (m_M == Json)
			{
				foreach (var e in m_E.EnumerateArray()) yield return new JVal(e);
				yield break;
			}
			if (m_M != Bin || Tag < 6 || Tag > 9) yield break;
			int n = U32(m_O + 1);
			for (int i = 0; i < n; i++)
			{
				if (Tag == 8) yield return new JVal(F64(m_O + 5 + i * 8), InlineFloat);
				else if (Tag == 9) yield return new JVal(I32(m_O + 5 + i * 4), InlineInt);
				else yield return new JVal(m_D, U32(m_O + 5 + i * 4));
			}
		}
	}

	/// one object entry (name + value), the JsonProperty equivalent
	public readonly struct JProp
	{
		public readonly string Name;
		public readonly JVal Value;
		public JProp(string name, JVal value) { Name = name; Value = value; }
	}
}
