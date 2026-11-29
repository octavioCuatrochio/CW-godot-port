using System;
using System.Collections.Generic;
using System.Linq;
using CW.Port;
using CW.UI;

namespace CW.Port
{
	/// Frozen copy of the pre-3.5b Animation.Apply (Unity-API types), made pure: reads the current local pose through `cur`
	/// and returns the new one. Reference for `--cw-selftest` "animation blend". Do not edit.
	internal static class AnimationRef
	{
		class Acc { public Vector3 pos; public Vector4 rot; public Vector3 scl; public float wp, wr, ws; public Quaternion firstRot; public bool hasRot; }
		internal static Dictionary<Transform, (Vector3 pos, Quaternion rot, Vector3 scl)> Evaluate(Animation an, Func<Transform, (Vector3 pos, Quaternion rot, Vector3 scl)> cur)
		{
			var res = new Dictionary<Transform, (Vector3 pos, Quaternion rot, Vector3 scl)>();
			(Vector3 pos, Quaternion rot, Vector3 scl) Now(Transform t) => res.TryGetValue(t, out var p) ? p : cur(t);
			var active = an.m_States.Where(s => s.m_Enabled && s.m_Weight > 0f && s.m_Clip != null).ToList();
			if (active.Count == 0) return res;
			var acc = new Dictionary<(Transform, int), Acc>();
			var consumed = new Dictionary<(Transform, int), float>();
			// Unity: layers from highest to lowest; each layer gets the weight left over by higher layers. Additive layers are
			// applied on top of that result afterwards (they don't consume weight).
			foreach (var layerGroup in active.Where(s => s.blendMode != AnimationBlendMode.Additive).GroupBy(s => s.layer).OrderByDescending(g => g.Key))
			{
				var layerAdds = new Dictionary<(Transform, int), (float wsum, List<(AnimationState s, Vector4 v)> vals)>();
				foreach (var s in layerGroup)
				{
					float t = an.StateTime(s);
					foreach (var tc in s.m_Clip.m_Curves)
					{
						var tr = an.Resolve(tc.path); if (tr == null || !an.Mixes(s, tr)) continue;
						var v = s.m_Clip.Sample(tc, t);
						if (tc.kind == 1) v = v.normalized;
						var key = (tr, tc.kind);
						if (!layerAdds.TryGetValue(key, out var e)) e = (0f, new());
						e.vals.Add((s, v)); e.wsum += s.m_Weight; layerAdds[key] = e;
					}
				}
				foreach (var kv in layerAdds)
				{
					float left = 1f - (consumed.TryGetValue(kv.Key, out var c) ? c : 0f); if (left <= 0f) continue;
					float norm = kv.Value.wsum > 1f ? 1f / kv.Value.wsum : 1f;
					if (!acc.TryGetValue(kv.Key, out var a)) acc[kv.Key] = a = new Acc();
					float used = 0f;
					foreach (var (s, v) in kv.Value.vals)
					{
						float w = s.m_Weight * norm * left; used += w;
						if (kv.Key.Item2 == 0) { a.pos += (Vector3)v * w; a.wp += w; }
						else if (kv.Key.Item2 == 2) { a.scl += (Vector3)v * w; a.ws += w; }
						else
						{
							var q = new Quaternion(v.x, v.y, v.z, v.w);
							Vector4 vv = v;
							if (!a.hasRot) { a.firstRot = q; a.hasRot = true; } else if (Quaternion.Dot(a.firstRot, q) < 0f) vv = -v;
							a.rot += vv * w; a.wr += w;
						}
					}
					consumed[kv.Key] = (consumed.TryGetValue(kv.Key, out var c2) ? c2 : 0f) + used;
				}
			}
			foreach (var kv in acc)
			{
				var tr = kv.Key.Item1; var a = kv.Value;
				switch (kv.Key.Item2)
				{
					case 0: { var p = Now(tr); p.pos = a.wp >= 1f - 1e-5f ? a.pos : a.pos + p.pos * (1f - a.wp); res[tr] = p; break; }
					case 2: { var p = Now(tr); p.scl = a.ws >= 1f - 1e-5f ? a.scl : a.scl + p.scl * (1f - a.ws); res[tr] = p; break; }
					case 1:
					{
						Vector4 r = a.rot;
						if (a.wr < 1f - 1e-5f) { var cr = Now(tr).rot; var cv = new Vector4(cr.x, cr.y, cr.z, cr.w); if (Vector4.Dot(cv, r) < 0) cv = -cv; r += cv * (1f - a.wr); }
						r = r.normalized; { var p = Now(tr); p.rot = Transform.UnitRotationU(new Quaternion(r.x, r.y, r.z, r.w)); res[tr] = p; } break;
					}
				}
			}
			// AnimationBlendMode.Additive: the layer's pose relative to its own first frame, added on top of the blended result.
			// CW authors its "Attack_Shot"/"Hit_Body" additive clips from the standing pose (their frame 0 equals the Wait
			// pose for the same bones), which is how Unity's legacy additive layers are written: value(t) - value(0).
			foreach (var s in active.Where(x => x.blendMode == AnimationBlendMode.Additive))
			{
				float t = an.StateTime(s);
				foreach (var tc in s.m_Clip.m_Curves)
				{
					var tr = an.Resolve(tc.path); if (tr == null || !an.Mixes(s, tr)) continue;
					var v0 = s.m_Clip.Sample(tc, 0f);
					var v = s.m_Clip.Sample(tc, t);
					var p = Now(tr);
					if (tc.kind == 0) p.pos += ((Vector3)v - (Vector3)v0) * s.m_Weight;
					else if (tc.kind == 2) p.scl += ((Vector3)v - (Vector3)v0) * s.m_Weight;
					else
					{
						var d = new Quaternion(v.x, v.y, v.z, v.w) * Quaternion.Inverse(new Quaternion(v0.x, v0.y, v0.z, v0.w));
						if (Quaternion.Dot(d, Quaternion.identity) < 0f) d = new Quaternion(-d.x, -d.y, -d.z, -d.w);
						p.rot = Transform.UnitRotationU(p.rot * Quaternion.Slerp(Quaternion.identity, d, s.m_Weight));
					}
					res[tr] = p;
				}
			}
			return res;
		}
	}
}
