using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;
using G = Godot;

namespace CW.Port
{
	/// Dev switch `--cw-selftest <when>`: exercises shim APIs from HISTORY.md (PLAN)'s `[c]` items inside a running match and prints
	/// `[selftest] PASS|FAIL|INFO <item>: <measured values>`. Phase 1 runs at the trigger, phase 2 ~90 frames later
	/// (render callbacks, screenshot file, physics). Expected values are Unity's documented behaviour, nothing invented.
	internal static class SelfTest
	{
		internal sealed class Probe : MonoBehaviour
		{
			internal int pings, upward, broadcast, preCull, preRender, postRender;
			internal object lastValue;
			void Ping(object v) { pings++; lastValue = v; }
			void Up() { upward++; }
			void Down() { broadcast++; }
			void OnPreCull() { preCull++; }
			void OnPreRender() { preRender++; }
			void OnPostRender() { postRender++; }
		}

		static int s_CheckFrame = -1; static float s_CheckAt; static int s_StartFrame;
		static List<(Animation a, float t)> s_AutoAnims = new();
		static Probe s_CamProbe; static GameObject s_Fall; static float s_FallY0; static string s_Shot;
		static readonly List<string> s_LogSeen = new();

		static void R(bool ok, string item, string detail) => G.GD.Print($"[selftest] {(ok ? "PASS" : "FAIL")} {item}: {detail}");
		static void I(string item, string detail) => G.GD.Print($"[selftest] INFO {item}: {detail}");
		static void Try(string item, Action a) { try { a(); } catch (Exception e) { R(false, item, "exception " + e.GetType().Name + ": " + e.Message); } }

		internal static void Start(int frame)
		{
			G.GD.Print($"[selftest] start frame {frame} level={CW.Port.App.loadedLevelName}");
			Try("math", () => CW.Port.MathSelfTest.Run(R));
			Try("waits", CW.Port.WaitProbe.Begin);
			Try("transform", () => CW.Port.TransformSelfTest.Run(R));
			Try("space", () => CW.Port.SpaceSelfTest.Run(R));
			Try("physx", () => CW.Port.Px.PxSelfTest.Run(R));
			Try("animation", () => CW.Port.AnimationSelfTest.Run(R));
			Try("net wire", () => CW.Net.WireSelfTest.Run(R));
			Try("animation blend", () => CW.Port.AnimationBlend.BeginCompare(60));   // reported after 60 frames
			Try("SendMessage options", () =>
			{
				var parent = new GameObject("selftest_parent"); var go = new GameObject("selftest_obj"); var child = new GameObject("selftest_child");
				go.transform.parent = parent.transform; child.transform.parent = go.transform;
				var p = go.AddComponent<Probe>(); var pp = parent.AddComponent<Probe>(); var pc = child.AddComponent<Probe>();
				go.SendMessage("Ping", 42);
				go.SendMessage("NoSuchMethod", SendMessageOptions.DontRequireReceiver);
				go.SendMessageUpwards("Up", null, SendMessageOptions.DontRequireReceiver);
				go.BroadcastMessage("Down", null, SendMessageOptions.DontRequireReceiver);
				p.enabled = false; go.SendMessage("Ping", 7);   // Unity calls disabled components too
				bool ok = p.pings == 2 && Equals(p.lastValue, 7) && p.upward == 1 && pp.upward == 1 && pc.upward == 0 && p.broadcast == 1 && pc.broadcast == 1 && pp.broadcast == 0;
				R(ok, "SendMessage options", $"pings={p.pings} last={p.lastValue} up(self,parent,child)=({p.upward},{pp.upward},{pc.upward}) down(self,child,parent)=({p.broadcast},{pc.broadcast},{pp.broadcast})");
				Object.Destroy(parent);
			});
			Try("message traversal", () =>
			{
				// REWRITE 3.6d: node-tree order must equal the Unity hierarchy order for every live object
				int roots = 0, bad = 0; string first = "";
				foreach (var go in Object.FindObjectsOfType<GameObject>())
				{
					var t = go.transform;
					var down = UnityRuntime.NodeDescendants(t); var want = t.SelfAndDescendants(true).ToList();
					var up = UnityRuntime.NodeAncestors(t).ToList(); var wantUp = new List<Transform>(); for (var a = t; a != null; a = a.parent) wantUp.Add(a);
					if (!down.SequenceEqual(want) || !up.SequenceEqual(wantUp)) { if (bad++ == 0) { int k = 0; while (k < Math.Min(down.Count, want.Count) && down[k] == want[k]) k++; first = $"{go.name}: down {down.Count}/{want.Count} up {up.Count}/{wantUp.Count}, first diff at {k}: node {(k < down.Count ? down[k].name : "-")} unity {(k < want.Count ? want[k].name : "-")}"; if (k < want.Count && want[k].parent is Transform wp) first += $" | parent {wp.name} unity [{string.Join(",", wp.m_Children.Select(c => c.name))}] node [{string.Join(",", wp.m_Node.GetChildren().Select(c => (Transform.OfNode(c)?.name ?? "~" + c.Name)))}] parentNode={wp.m_Node.Name} placeholder={wp.m_NodePlaceholder} bone={wp.m_Bone}"; } }
					roots++;
				}
				R(bad == 0 && roots > 0, "message traversal", $"{roots} objects, {bad} differ {first}");
			});
			Try("audio listener", () =>
			{
				// a looping clip at the AudioListener as a 3D source for 1 s, then as a 2D source: the Master peak shows whether
				// Godot hears 3D players at all (its listener is the current camera of an audio-listener viewport)
				var clip = Object.FindObjectsOfType<AudioSource>().Select(x => x.clip).FirstOrDefault(c => c != null && c.m_Stream != null);
				var lis = AudioListener.s_Current;
				if (clip == null || lis == null) { R(false, "audio listener", $"clip={clip != null} listener={lis != null}"); return; }
				var go = new GameObject("selftest_audio"); go.transform.position = lis.transform.position + lis.transform.forward * 0.5f;
				var src = go.AddComponent<AudioSource>(); src.clip = clip; src.loop = true; src.panLevel = 1f; src.Play();
				var tree = (G.SceneTree)G.Engine.GetMainLoop(); float peak3 = -200f, peak2 = -200f;
				void Sample(ref float pk) => pk = Math.Max(pk, G.AudioServer.GetBusPeakVolumeLeftDb(0, 0));
				for (int k = 1; k <= 10; k++) tree.CreateTimer(0.1 * k).Timeout += () => Sample(ref peak3);
				tree.CreateTimer(1.05).Timeout += () => { src.Stop(); src.panLevel = 0f; src.Play(); };
				for (int k = 1; k <= 10; k++) tree.CreateTimer(1.05 + 0.1 * k).Timeout += () => Sample(ref peak2);
				tree.CreateTimer(2.2).Timeout += () => { R(peak3 > -100f && peak2 > -100f, "audio listener", $"clip '{clip.name}': 3D peak {peak3:F1} dB, 2D peak {peak2:F1} dB"); Object.Destroy(go); };
			});
			Try("shared materials", () => I("shared materials", $"generated ShaderMaterials shared: built {GeneratedShaders.SharedBuilt}, reused {GeneratedShaders.SharedReused}; not shared (u_radius) {GeneratedShaders.Unshared} (REWRITE 1.4)"));
			Try("Ping", () =>
			{
				// REWRITE 3.8: ICMP like Unity; loopback answers, a public address is never pinged offline (stays not done)
				var lo = new Ping("127.0.0.1"); var pub = new Ping("8.8.8.8");
				((G.SceneTree)G.Engine.GetMainLoop()).CreateTimer(2.0).Timeout += () =>
					R(lo.isDone && lo.time >= 0 && !pub.isDone && pub.time == -1, "Ping", $"127.0.0.1 done={lo.isDone} time={lo.time}; 8.8.8.8 done={pub.isDone} time={pub.time} (offline: not sent)");
			});
			Try("RegisterLogCallback", () =>
			{
				CW.Port.Log.Callback cb = (c, st, t) => { if (c.StartsWith("selftest-log")) s_LogSeen.Add(c + "/" + t); };
				CW.Port.Log.RegisterCallback(cb);
				CW.Port.Log.Info("selftest-log 1"); CW.Port.Log.Warning("selftest-log 2");
				CW.Port.Log.UnregisterCallback(cb);
				R(s_LogSeen.Count == 2 && s_LogSeen[1].EndsWith("Warning"), "RegisterLogCallback", string.Join(", ", s_LogSeen));
			});
			Try("Shader/Material keywords", () =>
			{
				Shader.EnableKeyword("SELFTEST_KW"); bool on = Shader.IsKeywordEnabled("SELFTEST_KW");
				Shader.DisableKeyword("SELFTEST_KW"); bool off = !Shader.IsKeywordEnabled("SELFTEST_KW");
				var m = new Material(Shader.Find("Diffuse")); m.EnableKeyword("A"); m.EnableKeyword("B"); m.DisableKeyword("A");
				var m2 = new Material(m);
				R(on && off && m.shaderKeywords.SequenceEqual(new[] { "B" }) && m2.shaderKeywords.SequenceEqual(new[] { "B" }), "Shader/Material keywords",
					$"global on={on} off={off} material=[{string.Join(",", m.shaderKeywords)}] copy=[{string.Join(",", m2.shaderKeywords)}]");
			});
			Try("Texture3D", () =>
			{
				var t = new Texture3D(4, 2, 3, TextureFormat.ARGB32, false);
				var px = Enumerable.Range(0, 24).Select(i => new Color(i / 24f, 0, 0, 1)).ToArray();
				t.SetPixels(px); t.Apply(); var back = t.GetPixels();
				R(t.depth == 3 && back.Length == 24 && Mathf.Abs(back[23].r - 23 / 24f) < 1e-6f, "Texture3D", $"w={t.width} h={t.height} d={t.depth} n={back.Length} last.r={back[23].r:F4}");
			});
			Try("Camera.ResetAspect/ResetProjectionMatrix", () =>
			{
				var c = Camera.main; float a0 = c.aspect; c.aspect = 3f; float a1 = c.aspect; c.ResetAspect(); float a2 = c.aspect;
				var p0 = c.projectionMatrix; c.projectionMatrix = Matrix4x4.identity; c.ResetProjectionMatrix(); var p2 = c.projectionMatrix;
				R(Mathf.Approximately(a1, 3f) && Mathf.Approximately(a2, (float)c.pixelWidth / c.pixelHeight) && p2 == p0, "Camera.ResetAspect/ResetProjectionMatrix",
					$"aspect {a0:F4} -> set 3 -> {a1} -> reset {a2:F4} (screen {c.pixelWidth}x{c.pixelHeight}); projection restored={p2 == p0}");
			});
			Try("Camera.layerCullDistances", () =>
			{
				var d = Camera.main.layerCullDistances;
				I("Camera.layerCullDistances", "non-zero: " + string.Join(" ", d.Select((v, i) => (v, i)).Where(x => x.v > 0).Select(x => $"{LayerMask.LayerToName(x.i)}({x.i})={x.v}")));
			});
			Try("WindZone", () => I("WindZone", $"{Object.FindObjectsOfType<WindZone>().Length} in scene"));
			Try("QualitySettings", () =>
			{
				var msaa = CameraBridge.MsaaMode;
				I("QualitySettings", $"level={QualitySettings.GetQualityLevel()} names=[{string.Join(",", QualitySettings.names)}] AA={QualitySettings.antiAliasing} -> viewport {msaa} pixelLights={QualitySettings.pixelLightCount} shadows={QualitySettings.shadows} shadowDistance={QualitySettings.shadowDistance} lodBias={QualitySettings.lodBias}");
			});
			Try("Caching.IsVersionCached", () =>
			{
				var urls = new[] { "http://cdn-01.contractwarsgame.com/standalone/Entities/bay7.unity3d", "http://nowhere.invalid/none.unity3d" };
				I("Caching.IsVersionCached", string.Join(", ", urls.Select(u => $"{u.Split('/').Last()}={Caching.IsVersionCached(u, 0)}")) + $" spaceOccupied={Caching.spaceOccupied}");
			});
			Try("Mesh.CombineMeshes", () =>
			{
				var a = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up }, triangles = new[] { 0, 1, 2 } };
				var b = new Mesh { vertices = new[] { Vector3.zero, Vector3.forward, Vector3.up }, triangles = new[] { 0, 1, 2 }, colors = new[] { Color.red, Color.red, Color.red } };
				var c = new Mesh();
				c.CombineMeshes(new[] { new CombineInstance { mesh = a, transform = Matrix4x4.identity }, new CombineInstance { mesh = b, transform = Matrix4x4.TRS(Vector3.one, Quaternion.identity, Vector3.one) } });
				bool ok = c.vertexCount == 6 && c.uv.Length == 6 && c.colors.Length == 6 && c.colors[0] == Color.white && c.colors[3] == Color.red && c.vertices[4] == new Vector3(1, 1, 2) && c.triangles.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 });
				R(ok, "Mesh.CombineMeshes", $"verts={c.vertexCount} uv={c.uv.Length} colors={c.colors.Length} (c0={c.colors[0]}, c3={c.colors[3]}) v4={c.vertices[4]} tris=[{string.Join(",", c.triangles)}]");
			});
			Try("glb mesh attributes", () =>
			{
				var mf = Object.FindObjectsOfType<MeshFilter>().FirstOrDefault(f => f.sharedMesh != null && f.sharedMesh.m_FromGlb && f.sharedMesh.vertexCount > 3);
				var m = mf?.sharedMesh;
				R(m != null && m.normals.Length == m.vertexCount && m.uv.Length == m.vertexCount, "glb mesh attributes",
					m == null ? "no glb mesh" : $"'{m.name}' verts={m.vertexCount} normals={m.normals.Length} uv={m.uv.Length} uv2={m.uv2.Length} tangents={m.tangents.Length}");
			});
			Try("StaticBatchingUtility.Combine", () =>
			{
				var b = Object.FindObjectsOfType<MeshRenderer>().Where(r => r.gameObject.name.StartsWith("StaticBatch")).ToList();
				I("StaticBatchingUtility.Combine", $"{b.Count} batch renderers; lightmapIndex " + string.Join(" ", b.GroupBy(r => r.lightmapIndex).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())));
			});
			Try("Shader.SetGlobal fallback", () =>
			{
				// generated material uniforms with no value of their own must follow the global, including later changes
				var gv = Material.Global("_WeaponScale"); var users = GeneratedShaders.GlobalUsers("_WeaponScale");
				if (gv is not Vector4 g4) { I("Shader.SetGlobal fallback", $"global _WeaponScale={gv}, {users.Count} materials fall back to it"); return; }
				int ok = users.Count(x => x.m.GetShaderParameter(SN.Of(x.u)).AsVector4().IsEqualApprox(new G.Vector4(g4.x, g4.y, g4.z, g4.w)));
				var probe = new Vector4(g4.x, g4.y, g4.z + 0.125f, g4.w); Shader.SetGlobalVector("_WeaponScale", probe);
				int ok2 = users.Count(x => x.m.GetShaderParameter(SN.Of(x.u)).AsVector4().IsEqualApprox(new G.Vector4(probe.x, probe.y, probe.z, probe.w)));
				Shader.SetGlobalVector("_WeaponScale", g4);
				R(users.Count > 0 && ok == users.Count && ok2 == users.Count, "Shader.SetGlobal fallback", $"_WeaponScale={g4}: {ok}/{users.Count} materials carry it; after a change {ok2}/{users.Count} follow");
			});
			Try("Projector", () =>
			{
				var pjs = Object.FindObjectsOfType<Projector>(); int nodes = 0;
				void Scan(G.Node nd) { if (nd.Name.ToString().StartsWith("Projector_")) nodes++; foreach (var ch in nd.GetChildren()) Scan(ch); }
				Scan(((G.SceneTree)G.Engine.GetMainLoop()).Root);
				if (pjs.Length == 0) I("Projector", "none in this map"); else R(nodes >= pjs.Length, "Projector", $"{pjs.Length} components, {nodes} Godot projector nodes; first: ortho={pjs[0].orthographic} size={pjs[0].orthographicSize} far={pjs[0].farClipPlane} mat={pjs[0].material?.name}/{pjs[0].material?.shader?.name}");
			});
			Try("Audio components", () => I("Audio components", $"AudioReverbZone={Object.FindObjectsOfType<AudioReverbZone>().Length} AudioLowPassFilter={Object.FindObjectsOfType<AudioLowPassFilter>().Length} AudioSource={Object.FindObjectsOfType<AudioSource>().Length}"));
			Try("Physics components", () =>
			{
				var cols = Object.FindObjectsOfType<Collider>(); var withMat = cols.Count(c => c.sharedMaterial != null);
				var joints = Object.FindObjectsOfType<Joint>(); var bodies = Object.FindObjectsOfType<Rigidbody>();
				I("Physics components", $"colliders={cols.Length} with PhysicMaterial={withMat} rigidbodies={bodies.Length} joints={joints.Length} (bridged {joints.Count(j => j.m_Joint != null)})" +
					(withMat > 0 ? $"; e.g. '{cols.First(c => c.sharedMaterial != null).sharedMaterial.name}' dyn={cols.First(c => c.sharedMaterial != null).sharedMaterial.dynamicFriction} bounce={cols.First(c => c.sharedMaterial != null).sharedMaterial.bounciness}" : ""));
			});
			Try("Animation", () =>
			{
				var anims = Object.FindObjectsOfType<Animation>();
				var auto = anims.Where(a => a.playAutomatically && a.clip != null && a.gameObject.activeInHierarchy).ToList();
				s_AutoAnims = auto.Where(a => a.isPlaying).Select(a => (a, a[a.clip.name]?.time ?? -1f)).ToList();
				var additive = anims.SelectMany(a => a.Cast<AnimationState>()).Where(st => st.blendMode == AnimationBlendMode.Additive).ToList();
				I("Animation", $"{anims.Length} Animation components; playAutomatically with clip (active) {auto.Count}, playing {s_AutoAnims.Count}" +
					(s_AutoAnims.Count > 0 ? $" e.g. '{s_AutoAnims[0].a.gameObject.name}' clip '{s_AutoAnims[0].a.clip.name}' t={s_AutoAnims[0].t:F2}" : "") +
					$"; additive states {additive.Count} (enabled {additive.Count(st => st.enabled)}, weight>0 {additive.Count(st => st.enabled && st.weight > 0)})");
			});
			Try("Camera.Render targets", () =>
			{
				var cams = Camera.allCameras.Where(c => c.targetTexture != null).ToList();
				I("Camera.Render targets", $"{cams.Count} enabled cameras with a targetTexture: " + string.Join(", ", cams.Take(6).Select(c => $"{c.name}->{c.targetTexture.name} {c.targetTexture.width}x{c.targetTexture.height}")));
			});
			Try("Shadow casters", () =>
			{
				var rs = Object.FindObjectsOfType<Renderer>().Where(r => r.castShadows && r.isVisible && r.m_Godot is G.VisualInstance3D vi && G.GodotObject.IsInstanceValid(vi) && vi.IsVisibleInTree()).ToList();
				var miss = rs.Where(r => (((G.VisualInstance3D)r.m_Godot).Layers & RenderLayers.CasterBits) == 0).ToList();
				I("Shadow casters", $"{rs.Count} visible castShadows renderers, {miss.Count} without caster layers" + (miss.Count > 0 ? ": " + string.Join(", ", miss.Take(12).Select(r => $"{r.gameObject.name}[{r.sharedMaterial?.shader?.name}]")) : ""));
			});
			Try("Render callbacks", () => { s_CamProbe = Camera.main.gameObject.AddComponent<Probe>(); });
			Try("Rigidbody", () =>
			{
				var cam = Camera.main.transform;
				s_Fall = GameObject.CreatePrimitive(PrimitiveType.Cube);
				s_Fall.transform.position = cam.position + cam.forward * 3f + Vector3.up * 3f;
				s_Fall.AddComponent<Rigidbody>(); s_FallY0 = s_Fall.transform.position.y;
			});
			Try("CaptureScreenshot", () => { s_Shot = "/tmp/v/selftest_capture.png"; System.IO.File.Delete(s_Shot); CW.Port.App.CaptureScreenshot(s_Shot); });
			Try("Texture2D.ReadPixels", () =>
			{
				RenderTexture.active = null;
				var t = new Texture2D(64, 64, TextureFormat.RGB24, false);
				t.ReadPixels(new Rect(CW.Port.Display.width / 2 - 32, CW.Port.Display.height / 2 - 32, 64, 64), 0, 0); t.Apply();
				var px = t.GetPixels(); float mean = px.Average(c => (c.r + c.g + c.b) / 3f);
				R(px.Length == 4096 && mean > 0.001f, "Texture2D.ReadPixels", $"64x64 centre of the back buffer: mean {mean:F3}, distinct {px.Select(c => c.GetHashCode()).Distinct().Count()}");
			});
			Try("AudioListener.pause", () => { AudioListener.pause = true; bool a = AudioListener.pause; AudioListener.pause = false; R(a && !AudioListener.pause, "AudioListener.pause", $"set true -> {a}, false -> {AudioListener.pause}"); });
			Try("AudioClip.GetData", () =>
			{
				var src = Object.FindObjectsOfType<AudioSource>().FirstOrDefault(s => s.clip != null);
				if (src == null) { I("AudioClip.GetData", "no AudioSource with a clip"); return; }
				var c = src.clip; var buf = new float[Math.Min(4096, c.samples * c.channels)]; bool got = c.GetData(buf, 0);
				R(got && buf.Any(v => v != 0f), "AudioClip.GetData", $"'{c.name}' samples={c.samples} ch={c.channels} f={c.frequency} read={got} peak={buf.Max(Math.Abs):F3}");
			});
			Try("CDN texture import (NATIVE_PLAN 1.3)", () =>   // assets/cdn: imported pixels == the downloaded PNG
			{
				string sha = null;
				using (var da = G.DirAccess.Open("res://assets/cdn"))
					if (da != null) foreach (var d in da.GetDirectories()) { sha = d; break; }
				if (sha == null) { I("CDN texture import", "no res://assets/cdn (run _tools/import_cdn_textures.py)"); return; }
				string res = null;
				using (var db = G.DirAccess.Open("res://assets/cdn/" + sha))
					if (db != null) foreach (var f in db.GetFiles()) if (f.EndsWith(".png")) { res = f; break; }
				if (res == null) { I("CDN texture import", "no PNG in " + sha); return; }
				res = "res://assets/cdn/" + sha + "/" + res;
				var imported = G.GD.Load<G.Texture2D>(res).GetImage();
				var src = G.Image.LoadFromFile(G.ProjectSettings.GlobalizePath(res));
				if (imported.IsCompressed()) imported.Decompress();
				if (src.IsCompressed()) src.Decompress();
				imported.Convert(G.Image.Format.Rgba8); src.Convert(G.Image.Format.Rgba8);
				bool same = imported.GetWidth() == src.GetWidth() && imported.GetHeight() == src.GetHeight()
					&& imported.GetData().SequenceEqual(src.GetData());
				R(same, "CDN texture import", $"{sha}/{System.IO.Path.GetFileName(res)}: imported {imported.GetWidth()}x{imported.GetHeight()} == source pixels {same}");
			});
			Try("terrain alphamap import (NATIVE_PLAN 1.5)", () =>
			{
				var td = Object.FindObjectsOfType<Terrain>().Select(t => t.terrainData).FirstOrDefault(x => x != null && x.m_Alphamaps.Length > 0);
				if (td == null) { I("terrain alphamap import", "no Terrain with an alphamap in the scene"); return; }
				var a = td.m_Alphamaps[0];
				R(a != null && a.m_PreFlipped && a.GodotTexture != null, "terrain alphamap import",
					$"{td.name}: from imported PNG={a?.m_PreFlipped} {a?.width}x{a?.height}");
			});
			Try("baked data (NATIVE_PLAN 1.2)", () =>
			{
				var rel = UnityLoader.LastSceneJson;
				if (string.IsNullOrEmpty(rel) || !G.FileAccess.FileExists("res://data/unity_bin/" + rel + ".jb")) { I("baked data", "no baked copy of the loaded scene (" + rel + ")"); return; }
				var (nodes, bad, first) = UnityLoader.CompareBaked(rel);
				R(bad == 0 && nodes > 0, "baked data", $"{rel}: {nodes} nodes compared, {bad} mismatches" + (first != null ? "; first " + first : ""));
			});
			s_StartFrame = frame; s_CheckFrame = frame + 5; s_CheckAt = CW.Port.GameTime.realtimeSinceStartup + 6f;   // llvmpipe renders ~1-2 fps
		}

		internal static void Tick(int frame)
		{
			if (s_CheckFrame < 0 || frame < s_CheckFrame || CW.Port.GameTime.realtimeSinceStartup < s_CheckAt) return;
			int nf = frame - s_StartFrame;
			s_CheckFrame = -1;
			Try("Render callbacks", () =>
			{
				var p = s_CamProbe; R(p != null && p.preCull > 0 && p.preRender > 0 && p.postRender > 0, "Render callbacks", p == null ? "no probe" : $"over {nf} frames OnPreCull={p.preCull} OnPreRender={p.preRender} OnPostRender={p.postRender}");
				if (p) Object.Destroy(p);
			});
			Try("Rigidbody", () =>
			{
				if (s_Fall == null) { R(false, "Rigidbody", "no cube"); return; }
				float y = s_Fall.transform.position.y; var v = s_Fall.rigidbody.velocity;
				R(y < s_FallY0 - 0.5f, "Rigidbody", $"cube y {s_FallY0:F2} -> {y:F2} after {nf} frames, velocity {v}");
				Object.Destroy(s_Fall);
			});
			Try("CaptureScreenshot", () =>
			{
				bool ex = s_Shot != null && System.IO.File.Exists(s_Shot); long len = ex ? new System.IO.FileInfo(s_Shot).Length : 0;
				R(ex && len > 1000, "CaptureScreenshot", $"{s_Shot} exists={ex} bytes={len}");
			});
			Try("Animation playAutomatically", () =>
			{
				if (s_AutoAnims.Count == 0) { I("Animation playAutomatically", "nothing playing automatically in this map"); return; }
				var adv = s_AutoAnims.Where(x => x.a && x.a[x.a.clip.name] is AnimationState st && Mathf.Abs(st.time - x.t) > 1e-4f).Count();
				R(adv > 0, "Animation playAutomatically", $"{adv}/{s_AutoAnims.Count} auto-playing clips advanced over {nf} frames; e.g. '{s_AutoAnims[0].a.gameObject.name}' t {s_AutoAnims[0].t:F2} -> {s_AutoAnims[0].a[s_AutoAnims[0].a.clip.name]?.time:F2}");
			});
			G.GD.Print("[selftest] done");
		}
	}
}
