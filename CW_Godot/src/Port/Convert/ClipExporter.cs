using System;
using System.Collections.Generic;
using System.Text.Json.Nodes;

namespace CW.Port.Bundles
{
	/// AnimationClip (class 74) -> the compact clip JSON UnityLoader.LoadClip reads (the form _tools/unity_to_json.py
	/// made): name, wrapMode, sampleRate, rotation/position/scale curves as [time, values.., inSlopes.., outSlopes..] per
	/// key with pre/post infinity, float curves, events. Unity space (LoadClip converts).
	internal static class ClipExporter
	{
		public static int Compressed;   // clips stored with m_Compressed (their packed rotation curves are not decoded)

		public static JsonObject Export(Node c, Func<Node, JsonObject> pptr)
		{
			if (c.L("m_Compressed") != 0 || (c.A("m_CompressedRotationCurves")?.Count ?? 0) > 0) System.Threading.Interlocked.Increment(ref Compressed);
			var o = new JsonObject
			{
				["name"] = c.S("m_Name") ?? "", ["wrapMode"] = c.L("m_WrapMode"), ["sampleRate"] = Num(c.F("m_SampleRate")),
				["rotation"] = Curves(c.A("m_RotationCurves"), 4), ["position"] = Curves(c.A("m_PositionCurves"), 3), ["scale"] = Curves(c.A("m_ScaleCurves"), 3),
			};
			var floats = new JsonArray();
			foreach (Node fc in c.A("m_FloatCurves") ?? new List<object>())
			{
				var keys = new JsonArray();
				foreach (Node k in fc.N("curve").A("m_Curve")) keys.Add(new JsonArray(Num(k.F("time")), Num(k.F("value")), Num(k.F("inSlope")), Num(k.F("outSlope"))));
				floats.Add(new JsonObject { ["path"] = fc.S("path") ?? "", ["attribute"] = fc.S("attribute") ?? "", ["classID"] = fc.L("classID"), ["script"] = fc.N("script") is { } s ? pptr(s) : null, ["keys"] = keys });
			}
			o["floats"] = floats;
			var events = new JsonArray();
			foreach (Node e in c.A("m_Events") ?? new List<object>())
				events.Add(new JsonObject
				{
					["time"] = Num(e.F("time")), ["functionName"] = e.S("functionName") ?? "", ["data"] = e.S("data") ?? "",
					["objectReferenceParameter"] = e.N("objectReferenceParameter") is { } r ? pptr(r) : null,
					["floatParameter"] = Num(e.F("floatParameter")), ["intParameter"] = e.L("intParameter"), ["messageOptions"] = e.L("messageOptions"),
				});
			o["events"] = events;
			return o;
		}

		static JsonNode Num(float f) => JsonValue.Create(f);

		static JsonArray Curves(List<object> list, int n)
		{
			var arr = new JsonArray();
			if (list == null) return arr;
			string[] comp = { "x", "y", "z", "w" };
			foreach (Node cv in list)
			{
				var curve = cv.N("curve"); var keys = new JsonArray();
				foreach (Node k in curve.A("m_Curve"))
				{
					var row = new JsonArray(Num(k.F("time")));
					foreach (var part in new[] { "value", "inSlope", "outSlope" }) { var v = k.N(part); for (int i = 0; i < n; i++) row.Add(Num(v.F(comp[i]))); }
					keys.Add(row);
				}
				arr.Add(new JsonObject { ["path"] = cv.S("path") ?? "", ["keys"] = keys, ["pre"] = curve.L("m_PreInfinity"), ["post"] = curve.L("m_PostInfinity") });
			}
			return arr;
		}
	}
}
