using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	public partial class ParticleSystem : Component
	{
		/// Unity draws billboards per rendering camera. CW's overlay cameras (hands/weapon/optic) see only their own layers, so
		/// a system is oriented to the first active camera whose culling mask contains its layer (falling back to Camera.main);
		/// a system seen by several cameras at once is oriented to that one camera only.
		static Camera CameraFor(ParticleSystem ps)
		{
			int layer = ps.gameObject.layer;
			Camera best = null;
			foreach (var c in Camera.allCameras)
			{
				if ((c.cullingMask & (1 << layer)) == 0) continue;
				if (c.targetTexture != null) continue;   // reflection/RT cameras don't drive billboarding
				if (best == null || c.depth > best.depth) best = c;
			}
			return best ?? Camera.main;
		}
		// --- drawing: CPU billboards built in Unity space (the simulation's space), mirrored once per vertex to Godot space (UnitySpace.Point)
		void Draw()
		{
			var rt = Rt;
			var rend = GetComponent<ParticleSystemRenderer>() as ParticleSystemRenderer;
			var cam = CameraFor(this);
			Material mat = rend != null && rend.m_Materials.Length > 0 ? rend.m_Materials[0] : null;
			bool meshMode = rend != null && rend.renderMode == ParticleSystemRenderer.RenderMode.Mesh;
			var pmesh = meshMode ? rend.m_Mesh?.m_Godot as G.ArrayMesh : null;
			bool show = rend != null && rend.m_Enabled && mat != null && cam != null && rt.Parts.Count > 0 && (!meshMode || (pmesh != null && pmesh.GetSurfaceCount() > 0));
			if (!show || !rend.isVisible) { rt.Hide(); return; }
			rt.EnsureNode(rend, mat);
			var c = Cfg;
			Vector3 camPos = CW.Port.UnitySpace.Point(cam.transform.position), camR = CW.Port.UnitySpace.Point(cam.transform.right), camU = CW.Port.UnitySpace.Point(cam.transform.up);
			Vector3 horizR = new Vector3(camR.x, 0f, camR.z); horizR = horizR.sqrMagnitude > 1e-10f ? horizR.normalized : Vector3.right;
			var verts = new List<G.Vector3>(); var cols = new List<G.Color>(); var uvs = new List<G.Vector2>(); var idx = new List<int>();
			List<G.Vector3> norms = null;
			if (meshMode)
			{
				// RenderMode.Mesh: each particle draws the renderer's mesh at its position, rotated by its (Z) rotation and
				// scaled by its size, coloured by the particle colour (baked in Godot space: a mirror in x makes the rotation
				// about z change sign).
				norms = new List<G.Vector3>();
				// perf: the source mesh arrays are read from Godot once per mesh (they were copied over interop every frame)
				if (!s_MeshArrays.TryGetValue(pmesh, out var ma))
				{
					var src = pmesh.SurfaceGetArrays(0);
					var av = src[(int)G.Mesh.ArrayType.Vertex].AsVector3Array();
					var ai = src[(int)G.Mesh.ArrayType.Index].AsInt32Array();
					ma = Tuple.Create(av, src[(int)G.Mesh.ArrayType.Normal].AsVector3Array(), src[(int)G.Mesh.ArrayType.TexUV].AsVector2Array(),
						ai.Length == 0 ? Enumerable.Range(0, av.Length).ToArray() : ai);   // non-indexed mesh
					s_MeshArrays.AddOrUpdate(pmesh, ma);
				}
				var (sv, sn, suv, seq) = (ma.Item1, ma.Item2, ma.Item3, ma.Item4);
				foreach (var p in rt.Parts)
				{
					float tn = p.Life > 0f ? Mathf.Clamp01(p.Age / p.Life) : 1f;
					float size = p.StartSize * (c.SizeOn ? c.SizeOverLife.Eval(tn, p.R0) : 1f);
					Vector3 wp = c.LocalSpace ? UTransformPoint(p.Pos) : p.Pos;
					Color col = p.StartColor;
					if (c.ColorOn) col = Mul(col, c.ColorOverLife.Eval(tn, p.R2));
					var bp = new G.Basis(G.Vector3.Back, -p.Rot).Scaled(new G.Vector3(size, size, size));
					var gp = Transform.ToGodot(CW.Port.UnitySpace.Point(wp));   // Unity-space simulation -> Godot space
					int b = verts.Count;
					for (int k = 0; k < sv.Length; k++) { verts.Add(gp + bp * sv[k]); cols.Add(new G.Color(col.r, col.g, col.b, col.a)); }
					for (int k = 0; k < sn.Length; k++) norms.Add((bp * sn[k]).Normalized());
					for (int k = 0; k < suv.Length; k++) uvs.Add(suv[k]);
					for (int k = 0; k < seq.Length; k++) idx.Add(b + seq[k]);
				}
				rt.Upload(verts.ToArray(), norms?.Count == verts.Count ? norms.ToArray() : null, cols.ToArray(), uvs.ToArray(), idx.ToArray());
				rt.LogMeshMode(this, rend, pmesh, mat);
				return;
			}
			foreach (var p in rt.Parts)
			{
				float tn = p.Life > 0f ? Mathf.Clamp01(p.Age / p.Life) : 1f;
				float size = p.StartSize * (c.SizeOn ? c.SizeOverLife.Eval(tn, p.R0) : 1f);
				Vector3 wp = c.LocalSpace ? UTransformPoint(p.Pos) : p.Pos;
				Vector3 wv = c.LocalSpace ? UTransformDirection(p.Vel) : p.Vel;
				float speed = wv.magnitude;
				if (c.SizeBySpeedOn) size *= c.SizeBySpeed.Eval(SpeedNorm(c, speed), p.R0);
				Color col = p.StartColor;
				if (c.ColorOn) col = Mul(col, c.ColorOverLife.Eval(tn, p.R2));
				if (c.ColorBySpeedOn) col = Mul(col, c.ColorBySpeed.Eval(SpeedNorm(c, speed), p.R2));
				var corners = new Vector3[4];
				float cs = Mathf.Cos(p.Rot), sn = Mathf.Sin(p.Rot);
				// corner offsets in (x, y) before rotation, bottom-left, bottom-right, top-right, top-left
				float[] ox = { -0.5f, 0.5f, 0.5f, -0.5f }, oy = { -0.5f, -0.5f, 0.5f, 0.5f };
				bool stretch = rend.renderMode == ParticleSystemRenderer.RenderMode.Stretch && speed > 1e-4f;
				for (int k = 0; k < 4; k++)
				{
					float x = ox[k], y = oy[k];
					if (rend.renderMode == ParticleSystemRenderer.RenderMode.HorizontalBillboard)
						corners[k] = wp + (new Vector3(cs, 0f, -sn) * x + new Vector3(sn, 0f, cs) * y) * size;
					else if (rend.renderMode == ParticleSystemRenderer.RenderMode.VerticalBillboard)
						corners[k] = wp + (horizR * (cs * x - sn * y) + Vector3.up * (sn * x + cs * y)) * size;
					else if (stretch)
					{
						Vector3 axis = wv / speed;
						float len = size * rend.lengthScale + speed * rend.velocityScale;
						Vector3 toCam = (camPos - wp); toCam = toCam.sqrMagnitude > 1e-10f ? toCam.normalized : -camU;
						Vector3 side = Vector3.CrossRaw(axis, toCam);   // Unity-space island: Unity's own (raw) cross side = side.sqrMagnitude > 1e-10f ? side.normalized : camR;
						corners[k] = wp + axis * (y * len) + side * (x * size);
					}
					else corners[k] = wp + (camR * (cs * x - sn * y) + camU * (sn * x + cs * y)) * size;
				}
				// UV: tile rectangle from the UVModule (glTF convention: v grows downwards, the shader flips it)
				float u0 = 0f, u1 = 1f, v0 = 0f, v1 = 1f;
				if (c.UvOn) GetTile(c, p, tn, out u0, out v0, out u1, out v1);
				int b = verts.Count;
				for (int k = 0; k < 4; k++) verts.Add(Transform.ToGodot(CW.Port.UnitySpace.Point(corners[k])));
				cols.Add(new G.Color(col.r, col.g, col.b, col.a)); cols.Add(new G.Color(col.r, col.g, col.b, col.a));
				cols.Add(new G.Color(col.r, col.g, col.b, col.a)); cols.Add(new G.Color(col.r, col.g, col.b, col.a));
				uvs.Add(new G.Vector2(u0, v1)); uvs.Add(new G.Vector2(u1, v1)); uvs.Add(new G.Vector2(u1, v0)); uvs.Add(new G.Vector2(u0, v0));
				idx.Add(b); idx.Add(b + 1); idx.Add(b + 2); idx.Add(b); idx.Add(b + 2); idx.Add(b + 3);
			}
			rt.Upload(verts.ToArray(), null, cols.ToArray(), uvs.ToArray(), idx.ToArray());
			if (s_NearDebug && rt.Parts.Count > 0 && CW.Port.GameTime.realtimeSinceStartup - rt.LastNearLog > 1f && (rt.LastNearLog = CW.Port.GameTime.realtimeSinceStartup) > 0f)
			{
				var p0 = rt.Parts[0]; Vector3 w0 = c.LocalSpace ? UTransformPoint(p0.Pos) : p0.Pos;
				float d = (w0 - camPos).magnitude;
				if (d < 40f) G.GD.Print($"[shuriken-near] '{name}' (parent '{transform.parent?.name}') n={rt.Parts.Count} d={d:F2} startSize={p0.StartSize:F3} col={p0.StartColor} shader={mat.shader?.m_Name} layer={gameObject.layer} lossyScale={transform.lossyScale}");
			}
			if (CW.CWBoot.DebugMode && !rt.Logged)
			{
				rt.Logged = true; int onScreen = 0;
				foreach (var p in rt.Parts) { var sp = cam.WorldToViewportPoint(CW.Port.UnitySpace.Point(c.LocalSpace ? UTransformPoint(p.Pos) : p.Pos)); if (sp.z > 0 && sp.x >= 0 && sp.x <= 1 && sp.y >= 0 && sp.y <= 1) onScreen++; }
				CW.Port.Log.Info($"[shuriken] '{name}' drawn: {rt.Parts.Count} particles ({onScreen} inside the view), mode {rend.renderMode}, local {c.LocalSpace}, shader {mat.shader?.m_Name}");
			}
		}

		static readonly System.Runtime.CompilerServices.ConditionalWeakTable<G.ArrayMesh, Tuple<G.Vector3[], G.Vector3[], G.Vector2[], int[]>> s_MeshArrays = new();
		static readonly bool s_NearDebug = CW.Dev.DevFlags.ParticlesNear;
		static Color Mul(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);

		static void GetTile(PsConfig c, PsPart p, float tn, out float u0, out float v0, out float u1, out float v1)
		{
			int total = c.AnimType == 0 ? c.TilesX * c.TilesY : c.TilesX;
			float f = c.Frame.Eval(tn, p.R3) * c.Cycles * total;
			int idx = (int)Math.Floor(f);
			idx = ((idx % total) + total) % total;
			int col, row;
			if (c.AnimType == 0) { col = idx % c.TilesX; row = idx / c.TilesX; }
			else { col = idx; row = c.RandomRow ? Math.Min(c.TilesY - 1, (int)(p.R1 * c.TilesY)) : Math.Min(c.TilesY - 1, c.RowIndex); }
			u0 = col / (float)c.TilesX; u1 = (col + 1) / (float)c.TilesX;
			v0 = row / (float)c.TilesY; v1 = (row + 1) / (float)c.TilesY;
		}
	}
}
