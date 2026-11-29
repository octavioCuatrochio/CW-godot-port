using CW.Port;
using CW.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	public static partial class UnityLoader
	{
		// ------------------------------------------------------------ scalars
		static double Num(JVal v) => v.ValueKind switch
		{
			JsonValueKind.Number => v.GetDouble(),
			JsonValueKind.String => double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : v.GetString() switch { "inf" or "Infinity" => double.PositiveInfinity, "-inf" or "-Infinity" => double.NegativeInfinity, _ => 0 },
			JsonValueKind.True => 1, _ => 0
		};
		static float F(JVal e, string k) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? (float)Num(v) : 0f;
		static int I(JVal e, string k, int def = 0) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(k, out var v) ? unchecked((int)(long)Num(v)) : def;
		static int AsInt(JVal v) => unchecked((int)(long)Num(v));
		static Vector3 V3(JVal e) => new Vector3(F(e, "x"), F(e, "y"), F(e, "z"));
		static Vector4 V4(JVal e) => new Vector4(F(e, "x"), F(e, "y"), F(e, "z"), F(e, "w"));
		static Quaternion Q(JVal e) => new Quaternion(F(e, "x"), F(e, "y"), F(e, "z"), F(e, "w"));
		static Color C(JVal e) => new Color(F(e, "r"), F(e, "g"), F(e, "b"), F(e, "a"));

		// ------------------------------------------------------------ NATIVE_PLAN 1.2 self-check
		/// Compares the baked tree of a data file with the JSON tree it was made from: every object key (name and order),
		/// array element, value kind, number and string. Same tree -> the loader assigns the same serialized fields, since
		/// field assignment (Convert/ReadFields) only reads the tree. Returns (nodes compared, mismatches, first mismatch).
		internal static (int nodes, int bad, string first) CompareBaked(string jsonRel)
		{
			var bin = JVal.Load(BinRoot + jsonRel + ".jb");
			var json = JVal.FromJson(JsonDocument.Parse(G.FileAccess.GetFileAsString(Root + jsonRel)).RootElement);
			int nodes = 0, bad = 0; string first = null;
			void Bad(string path, string what) { bad++; first ??= path + ": " + what; }
			void Cmp(JVal a, JVal b, string path)
			{
				nodes++;
				if (a.ValueKind != b.ValueKind) { Bad(path, $"kind {a.ValueKind} vs {b.ValueKind}"); return; }
				switch (a.ValueKind)
				{
					case JsonValueKind.Object:
					{
						var la = a.EnumerateObject().ToList(); var lb = b.EnumerateObject().ToList();
						if (la.Count != lb.Count) { Bad(path, $"object keys {la.Count} vs {lb.Count}"); return; }
						for (int i = 0; i < la.Count; i++)
						{
							if (la[i].Name != lb[i].Name) { Bad(path, $"key {i} '{la[i].Name}' vs '{lb[i].Name}'"); return; }
							Cmp(la[i].Value, lb[i].Value, path + "." + la[i].Name);
						}
						return;
					}
					case JsonValueKind.Array:
					{
						if (a.GetArrayLength() != b.GetArrayLength()) { Bad(path, $"array length {a.GetArrayLength()} vs {b.GetArrayLength()}"); return; }
						for (int i = 0; i < a.GetArrayLength(); i++) Cmp(a[i], b[i], path + "[" + i + "]");
						return;
					}
					case JsonValueKind.String: { string x = a.GetString(), y = b.GetString(); if (x != y) Bad(path, $"string '{x}' vs '{y}'"); return; }
					case JsonValueKind.Number: { double x = a.GetDouble(), y = b.GetDouble(); if (x != y && !(double.IsNaN(x) && double.IsNaN(y))) Bad(path, $"number {x:R} vs {y:R}"); return; }
				}
			}
			Cmp(bin, json, "$");
			return (nodes, bad, first);
		}
	}
}
