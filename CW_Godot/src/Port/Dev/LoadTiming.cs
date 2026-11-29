using CW.Port;
using CW.UI;
using System.Collections.Generic;
using G = Godot;

namespace CW.Port
{
	/// NATIVE_PLAN 1.1 (`--cw-loadprofile`): times the content-loading stages the native-Godot migration is meant to
	/// remove and prints a per-category summary (calls, total ms, ms per call): JSON parsing, UnityLoader.LoadFile/Asset,
	/// SceneVisuals binding, mesh/texture/audio loads, generated-material creation and CDN (web-bundle) texture loads.
	/// Categories nest (Asset() includes the resource it loads); a cached call is counted as "… (cache hit)" with no time.
	internal static class LoadTiming
	{
		public static bool On;
		sealed class Cat { public int Calls; public long Ticks; }
		static readonly Dictionary<string, Cat> s_Cats = new();
		static readonly List<string> s_Order = new();   // printed in first-use order

		public static long Start() => On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
		static Cat Get(string cat)
		{
			if (!s_Cats.TryGetValue(cat, out var c)) { c = new(); s_Cats[cat] = c; s_Order.Add(cat); }
			return c;
		}
		public static void Stop(string cat, long t0)
		{
			if (t0 == 0) return;
			var c = Get(cat); c.Calls++; c.Ticks += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
		}
		/// a call that is not timed (cache hit), so the counts next to the timings stay meaningful
		public static void Note(string cat) { if (On) Get(cat).Calls++; }

		static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

		public static void Print(string why)
		{
			if (!On) return;
			G.GD.Print($"[cw-loadprofile] summary ({why}):");
			foreach (var name in s_Order)
			{
				var c = s_Cats[name];
				G.GD.Print($"[cw-loadprofile]   {name,-36} {c.Calls,7} calls {Ms(c.Ticks),10:F1} ms {Ms(c.Ticks) / System.Math.Max(1, c.Calls),8:F2} ms/call");
			}
		}
	}
}
