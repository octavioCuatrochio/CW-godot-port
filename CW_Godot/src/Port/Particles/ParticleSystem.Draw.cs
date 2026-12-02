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
		ParticleSystemRenderer m_Rend;
		static Camera CameraFor(ParticleSystem ps)
		{
			int layer = ps.gameObject.layer;
			Camera best = null;
			var cams = Camera.AllList;   // perf (HOTSPOTS H08): allCameras without its array
			for (int i = 0; i < cams.Count; i++)
			{
				var c = cams[i];
				if (!Camera.IsActiveCamera(c)) continue;
				if ((c.cullingMask & (1 << layer)) == 0) continue;
				if (c.targetTexture != null) continue;   // reflection/RT cameras don't drive billboarding
				if (best == null || c.depth > best.depth) best = c;
			}
			return best ?? Camera.main;
		}
		// --- drawing: CPU billboards built in Unity space (the simulation's space), mirrored once per vertex to Godot space (UnitySpace.Point)
		// REWRITE.md (4 cores): a draw is three steps. DrawPrepare (main thread, at the system's place in TickAll) decides
		// visibility, makes the node and snapshots what the vertices depend on: the camera vectors, the emitter's world
		// transform and the particle count (later systems' sub-emitter events only append particles, so the first n are
		// what Unity drew). DrawBuild (job thread) computes the vertex arrays from the snapshot, with the same arithmetic as
		// before. DrawFinish (main thread, same order) uploads them to Godot.
		internal sealed class DrawItem
		{
			public ParticleSystem ps; public int n; public bool mesh;
			public ParticleSystemRenderer rend; public Material mat; public G.ArrayMesh pmesh; public Camera cam;
			public Vector3 camPos, camR, camU, horizR;
			public G.Transform3D world; public G.Quaternion rotN;
			public Tuple<G.Vector3[], G.Vector3[], G.Vector2[], int[]> ma;
			public readonly List<G.Vector3> verts = new(), norms = new(); public readonly List<G.Color> cols = new();
			public readonly List<G.Vector2> uvs = new(); public readonly List<int> idx = new();
		}
		DrawItem m_DrawItem;
		/// the snapshot-based Transform.TransformPoint / TransformDirection of UTransformPoint / UTransformDirection
		static Vector3 SPoint(DrawItem d, Vector3 p) => CW.Port.UnitySpace.Point(Transform.FromGodot(d.world * Transform.ToGodot(CW.Port.UnitySpace.Point(p))));
		static Vector3 SDir(DrawItem d, Vector3 v) => CW.Port.UnitySpace.Point(Transform.FromGodot(d.rotN * Transform.ToGodot(CW.Port.UnitySpace.Point(v))));

		/// null: nothing to draw this frame (hidden)
		DrawItem DrawPrepare()
		{
			var rt = Rt;
			// perf (HOTSPOTS H08): the renderer GetComponent found, kept while it is alive on this object (GetComponent returns the
			// first one, which stays first until it is destroyed)
			var rend = m_Rend != null && !m_Rend.m_Destroyed && ReferenceEquals(m_Rend.m_GameObject, m_GameObject) ? m_Rend : (m_Rend = GetComponent<ParticleSystemRenderer>() as ParticleSystemRenderer);
			var cam = CameraFor(this);
			Material mat = rend != null && rend.m_Materials.Length > 0 ? rend.m_Materials[0] : null;
			bool meshMode = rend != null && rend.renderMode == ParticleSystemRenderer.RenderMode.Mesh;
			var pmesh = meshMode ? rend.m_Mesh?.m_Godot as G.ArrayMesh : null;
			bool show = rend != null && rend.m_Enabled && mat != null && cam != null && rt.Parts.Count > 0 && (!meshMode || (pmesh != null && pmesh.GetSurfaceCount() > 0));
			if (!show || !rend.isVisible) { rt.Hide(); return null; }
			rt.EnsureNode(rend, mat);
			var d = m_DrawItem ??= new DrawItem();
			d.ps = this; d.n = rt.Parts.Count; d.mesh = meshMode; d.rend = rend; d.mat = mat; d.pmesh = pmesh; d.cam = cam;
			d.camPos = CW.Port.UnitySpace.Point(cam.transform.position); d.camR = CW.Port.UnitySpace.Point(cam.transform.right); d.camU = CW.Port.UnitySpace.Point(cam.transform.up);
			Vector3 horizR = new Vector3(d.camR.x, 0f, d.camR.z); d.horizR = horizR.sqrMagnitude > 1e-10f ? horizR.normalized : Vector3.right;
			d.world = transform.GodotWorld; d.rotN = transform.GodotRotation.Normalized();
			d.verts.Clear(); d.norms.Clear(); d.cols.Clear(); d.uvs.Clear(); d.idx.Clear();
			d.ma = null;
			if (meshMode)
			{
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
				d.ma = ma;
			}
			return d;
		}

		/// job thread: the vertex arrays of the snapshot (no Godot calls, no shared writes)
		static void DrawBuild(DrawItem d)
		{
			var ps = d.ps; var c = ps.Cfg; var parts = ps.Rt.Parts; var rend = d.rend;
			var verts = d.verts; var cols = d.cols; var uvs = d.uvs; var idx = d.idx;
			if (d.mesh)
			{
				// RenderMode.Mesh: each particle draws the renderer's mesh at its position, rotated by its (Z) rotation and
				// scaled by its size, coloured by the particle colour (baked in Godot space: a mirror in x makes the rotation
				// about z change sign).
				var norms = d.norms;
				var (sv, sn, suv, seq) = (d.ma.Item1, d.ma.Item2, d.ma.Item3, d.ma.Item4);
				for (int pi = 0; pi < d.n; pi++)
				{
					var p = parts[pi];
					float tn = p.Life > 0f ? Mathf.Clamp01(p.Age / p.Life) : 1f;
					float size = p.StartSize * (c.SizeOn ? c.SizeOverLife.Eval(tn, p.R0) : 1f);
					Vector3 wp = c.LocalSpace ? SPoint(d, p.Pos) : p.Pos;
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
				return;
			}
			Vector3 camPos = d.camPos, camR = d.camR, camU = d.camU, horizR = d.horizR;
			Span<Vector3> corners = stackalloc Vector3[4];
			ReadOnlySpan<float> ox = stackalloc float[] { -0.5f, 0.5f, 0.5f, -0.5f }, oy = stackalloc float[] { -0.5f, -0.5f, 0.5f, 0.5f };
			// corner offsets in (x, y) before rotation, bottom-left, bottom-right, top-right, top-left
			for (int pi = 0; pi < d.n; pi++)
			{
				var p = parts[pi];
				float tn = p.Life > 0f ? Mathf.Clamp01(p.Age / p.Life) : 1f;
				float size = p.StartSize * (c.SizeOn ? c.SizeOverLife.Eval(tn, p.R0) : 1f);
				Vector3 wp = c.LocalSpace ? SPoint(d, p.Pos) : p.Pos;
				Vector3 wv = c.LocalSpace ? SDir(d, p.Vel) : p.Vel;
				float speed = wv.magnitude;
				if (c.SizeBySpeedOn) size *= c.SizeBySpeed.Eval(SpeedNorm(c, speed), p.R0);
				Color col = p.StartColor;
				if (c.ColorOn) col = Mul(col, c.ColorOverLife.Eval(tn, p.R2));
				if (c.ColorBySpeedOn) col = Mul(col, c.ColorBySpeed.Eval(SpeedNorm(c, speed), p.R2));
				float cs = Mathf.Cos(p.Rot), sn = Mathf.Sin(p.Rot);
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
						// Unity normalises the side vector (the port used to leave it raw, so a tracer's width shrank with
						// sin(angle to the view) instead of staying `size`)
						Vector3 side = Vector3.CrossRaw(axis, toCam);   // Unity-space island: Unity's own (raw) cross
						side = side.sqrMagnitude > 1e-10f ? side.normalized : camR;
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
		}

		/// main thread: upload, and the debug logs (they read Transforms and cameras)
		void DrawFinish(DrawItem d)
		{
			var rt = Rt; var c = Cfg;
			if (d.mesh)
			{
				rt.Upload(d.verts, d.norms.Count == d.verts.Count ? d.norms : null, d.cols, d.uvs, d.idx);
				rt.LogMeshMode(this, d.rend, d.pmesh, d.mat);
				return;
			}
			rt.Upload(d.verts, null, d.cols, d.uvs, d.idx);
			var cam = d.cam; var camPos = d.camPos; var mat = d.mat; var rend = d.rend;
			if (s_NearDebug && rt.Parts.Count > 0 && CW.Port.GameTime.realtimeSinceStartup - rt.LastNearLog > 1f && (rt.LastNearLog = CW.Port.GameTime.realtimeSinceStartup) > 0f)
			{
				var p0 = rt.Parts[0]; Vector3 w0 = c.LocalSpace ? UTransformPoint(p0.Pos) : p0.Pos;
				float dd = (w0 - camPos).magnitude;
				if (dd < 40f) G.GD.Print($"[shuriken-near] '{name}' (parent '{transform.parent?.name}') n={rt.Parts.Count} d={dd:F2} startSize={p0.StartSize:F3} col={p0.StartColor} shader={mat.shader?.m_Name} layer={gameObject.layer} lossyScale={transform.lossyScale}");
			}
			if (CW.CWBoot.DebugMode && !rt.Logged)
			{
				rt.Logged = true; int onScreen = 0;
				for (int pi = 0; pi < d.n; pi++) { var p = rt.Parts[pi]; var sp = cam.WorldToViewportPoint(CW.Port.UnitySpace.Point(c.LocalSpace ? UTransformPoint(p.Pos) : p.Pos)); if (sp.z > 0 && sp.x >= 0 && sp.x <= 1 && sp.y >= 0 && sp.y <= 1) onScreen++; }
				CW.Port.Log.Info($"[shuriken] '{name}' drawn: {d.n} particles ({onScreen} inside the view), mode {rend.renderMode}, local {c.LocalSpace}, shader {mat.shader?.m_Name}");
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
