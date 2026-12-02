using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CW.Port.Bundles
{
	/// Type trees for the original client's stripped player files (mainData, sharedassets0.assets, unity default resources:
	/// no type trees in the files themselves). launcherAssets/client_types.json, made by _tools/make_client_types.py from
	/// AssetRipper's TypeTreeDumps (Unity's release trees per class) plus the layouts of the game scripts stored in mainData.
	internal static class ClientTypes
	{
		const string FilePath = CW.Port.Launcher.AssetsDir + "client_types.json";
		static Dictionary<string, Dictionary<int, TypeNode>> s_Versions;
		static Dictionary<string, List<TypeNode>> s_Scripts;

		static void Load()
		{
			if (s_Versions != null) return;
			var o = JsonNode.Parse(Godot.FileAccess.GetFileAsString(FilePath))!.AsObject();
			s_Versions = o["versions"]!.AsObject().ToDictionary(v => v.Key, v => v.Value!.AsObject().ToDictionary(c => int.Parse(c.Key), c => Node(c.Value!.AsArray())));
			s_Scripts = o["scripts"]!.AsObject().ToDictionary(s => s.Key, s => s.Value!.AsArray().Select(n => Node(n!.AsArray())).ToList());
		}

		/// [type, name, byteSize, index, isArray, version, metaFlag, [children]]
		static TypeNode Node(JsonArray a)
		{
			var n = new TypeNode { Type = (string)a[0]!, Name = (string)a[1]!, Size = (int)a[2]!, Index = (int)a[3]!, IsArray = (int)a[4]! != 0, Version = (int)a[5]!, MetaFlag = (int)a[6]! };
			foreach (var c in a[7]!.AsArray()) n.Children.Add(Node(c!.AsArray()));
			return n;
		}

		/// gives a stripped file the release trees of its Unity version (4.1.5 dumps for 4.1.5f1, 4.1.0 for 4.1.0b3)
		internal static void Apply(SerializedFile f)
		{
			if (f.Types.Count > 0) return;
			Load();
			string v = s_Versions.Keys.FirstOrDefault(k => f.UnityVersion.StartsWith(k + "f") || f.UnityVersion.StartsWith(k + "b") || f.UnityVersion.StartsWith(k + "p"))
				?? throw new InvalidDataException($"{f.Name}: no type trees for Unity {f.UnityVersion}");
			foreach (var o in f.Objects)
				if (s_Versions[v].TryGetValue(o.ClassID, out var t)) f.Types[o.TypeID] = t;
		}

		/// MonoBehaviours of a stripped file: the base tree plus the fields of their script (by class name, from `scriptOf`:
		/// the MonoScript a PPtr names). Scripts without a known layout keep the base tree (and fail the size check if they
		/// have fields).
		internal static void ApplyScripts(SerializedFile f, Func<long, long, string> scriptOf)
		{
			Load();
			foreach (var o in f.Objects.Where(o => o.ClassID == 114))
			{
				if (f.TypeOf(o) is not { } baseTree) continue;
				// MonoBehaviour: m_GameObject (PPtr, 8), m_Enabled (UInt8, aligned to 4), m_Script (PPtr, 8)
				var r = f.ObjectReader(o); r.Pos += 12;
				long fileId = r.I32(), pathId = r.I32();
				string cls = scriptOf(fileId, pathId);
				if (cls == null || !s_Scripts.TryGetValue(cls, out var fields) || fields.Count == 0) continue;
				var t = new TypeNode { Type = baseTree.Type, Name = baseTree.Name, Size = baseTree.Size, Index = baseTree.Index, IsArray = baseTree.IsArray, Version = baseTree.Version, MetaFlag = baseTree.MetaFlag };
				t.Children.AddRange(baseTree.Children); t.Children.AddRange(fields);
				f.ObjectTypes[o.PathID] = t;
			}
		}
	}

	/// The client's own data, from the installer's files (ConvertRun.ExtractClientFiles), -> what the dev build shipped in
	/// res://data and the converter otherwise lacks:
	///   data/project_settings.json                        tags, layers, time, physics, input axes, quality (ProjectSettingsData)
	///   data/unity/maps/splash/Scenes/buildplayer-splash.unity.json   the first scene (level 0: SplashController, camera)
	///   data/unity/builtin_shaders.json, builtin_gameskin.json + builtin_gameskin/<pathID>.png   from unity default resources
	/// mainData holds the global managers and the objects of level 0; sharedassets0.assets its assets (scripts, fonts,
	/// the spinner texture), exported like a level bundle (LevelExporter).
	internal static class ClientExport
	{
		internal const string SettingsPath = "data/project_settings.json";
		internal const string SplashPath = "data/unity/maps/splash/Scenes/buildplayer-splash.unity.json";
		/// res://<rel> when the build ships it, else the converter's copy (<converted root>/<rel>), else null: a file path
		/// Godot.FileAccess opens either way
		internal static string Resolve(string rel)
		{
			if (Godot.FileAccess.FileExists("res://" + rel)) return "res://" + rel;
			string root = ConvertedMarker.Root;
			string p = root == null ? null : Path.Combine(root, rel);
			return p != null && File.Exists(p) ? p : null;
		}
		/// both outputs exist under `root`
		internal static bool Done(string root) => File.Exists(Path.Combine(root, SettingsPath)) && File.Exists(Path.Combine(root, SplashPath)) && File.Exists(Path.Combine(root, GameSkinPath));

		internal static void Run(LevelExporter ex, string root, string clientDataDir)
		{
			var main = SerializedFile.Read("mainData", File.ReadAllBytes(Path.Combine(clientDataDir, "mainData")));
			var shared = SerializedFile.Read("sharedassets0.assets", File.ReadAllBytes(Path.Combine(clientDataDir, "sharedassets0.assets")));
			ClientTypes.Apply(main); ClientTypes.Apply(shared);
			// the scripts of mainData's MonoBehaviours are MonoScripts of sharedassets0 (external 2) or of mainData itself
			var scripts = shared.Objects.Where(o => o.ClassID == 115).ToDictionary(o => o.PathID, o => TypeTreeReader.Read(shared, o).S("m_ClassName"));
			ClientTypes.ApplyScripts(main, (fileId, pathId) =>
			{
				string file = fileId == 0 ? main.Name : fileId - 1 < main.Externals.Count ? Path.GetFileName(main.Externals[(int)fileId - 1].Path) : null;
				return string.Equals(file, shared.Name, StringComparison.OrdinalIgnoreCase) && scripts.TryGetValue(pathId, out var c) ? c : null;
			});
			var settings = ProjectSettings(main);
			Directory.CreateDirectory(Path.Combine(root, "data"));
			string sp = Path.Combine(root, SettingsPath);
			File.WriteAllText(sp + ".tmp", settings.ToJsonString(new JsonSerializerOptions { WriteIndented = true })); File.Move(sp + ".tmp", sp, true);
			JsonExporter.CustomTags = settings["tags"]!.AsArray().Select(x => (string)x!).ToList();
			ex.ExportLevel("splash", new List<SerializedFile> { main, shared }, main);
			Builtins(root, Path.Combine(clientDataDir, "Resources", "unity default resources"));
			CW.Port.Log.Info($"[convert] client data: {SettingsPath}, splash scene, built-in shaders and skin -> {root}");
		}

		internal const string BuiltinShadersPath = "data/unity/builtin_shaders.json", GameSkinPath = "data/unity/builtin_gameskin.json", GameSkinTexDir = "data/unity/builtin_gameskin";
		static readonly System.Text.RegularExpressions.Regex s_ShaderName = new("Shader\\s+\"([^\"]+)\"");

		/// `unity default resources` (Unity's built-in assets) -> the shader names by path ID (UnityLoader.BuiltinShaderName)
		/// and the built-in GameSkin with its background textures (BuiltinSkin), as _tools/extract_builtin_gameskin.py wrote them
		static void Builtins(string root, string file)
		{
			var f = SerializedFile.Read("unity default resources", File.ReadAllBytes(file));
			ClientTypes.Apply(f);
			var shaders = new JsonObject();
			foreach (var o in f.Objects.Where(o => o.ClassID == 48))
			{
				var n = TypeTreeReader.Read(f, o);
				var m = s_ShaderName.Match(n.S("m_Script") ?? "");
				shaders[o.PathID.ToString()] = new JsonObject { ["name"] = m.Success ? m.Groups[1].Value : n.S("m_Name") };
			}
			Directory.CreateDirectory(Path.Combine(root, "data/unity"));
			File.WriteAllText(Path.Combine(root, BuiltinShadersPath), shaders.ToJsonString());

			var scripts = f.Objects.Where(o => o.ClassID == 115).ToDictionary(o => o.PathID, o => TypeTreeReader.Read(f, o).S("m_ClassName"));
			ClientTypes.ApplyScripts(f, (fileId, pathId) => fileId == 0 && scripts.TryGetValue(pathId, out var c) ? c : null);
			var skinObj = f.Objects.Where(o => o.ClassID == 114).Select(o => TypeTreeReader.Read(f, o)).FirstOrDefault(n => n.S("m_Name") == "GameSkin")
				?? throw new InvalidDataException("unity default resources: no GameSkin");
			var skin = new JsonObject { ["font"] = Pid(skinObj.N("m_Font")) };
			var backgrounds = new HashSet<long>();
			JsonObject Style(Node st)
			{
				var o = new JsonObject { ["name"] = st.S("m_Name") ?? "" };
				foreach (var k in new[] { "normal", "hover", "active", "focused", "onNormal", "onHover", "onActive", "onFocused" })
				{
					var ss = st.N("m_" + char.ToUpperInvariant(k[0]) + k[1..]); var c = ss.N("m_TextColor");
					long bg = ss.N("m_Background").L("m_PathID"); if (bg != 0) backgrounds.Add(bg);
					o[k] = new JsonObject { ["background"] = bg != 0 ? bg : null, ["textColor"] = new JsonArray(Num(c["r"]), Num(c["g"]), Num(c["b"]), Num(c["a"])) };
				}
				foreach (var k in new[] { "border", "margin", "padding", "overflow" })
				{
					var r = st.N("m_" + char.ToUpperInvariant(k[0]) + k[1..]);
					o[k] = new JsonArray(r.L("m_Left"), r.L("m_Right"), r.L("m_Top"), r.L("m_Bottom"));
				}
				o["font"] = Pid(st.N("m_Font"));
				o["fontSize"] = st.L("m_FontSize"); o["fontStyle"] = st.L("m_FontStyle"); o["alignment"] = st.L("m_Alignment");
				o["wordWrap"] = st.L("m_WordWrap") != 0; o["richText"] = st.L("m_RichText") != 0;
				o["clipping"] = st.L("m_TextClipping"); o["imagePosition"] = st.L("m_ImagePosition");
				var co = st.N("m_ContentOffset"); o["contentOffset"] = new JsonArray(Num(co["x"]), Num(co["y"]));
				o["fixedWidth"] = Num(st["m_FixedWidth"]); o["fixedHeight"] = Num(st["m_FixedHeight"]);
				o["stretchWidth"] = st.L("m_StretchWidth") != 0; o["stretchHeight"] = st.L("m_StretchHeight") != 0;
				return o;
			}
			// GUISkin fields m_box ... m_ScrollView -> the UiSkin property names (box ... scrollView)
			foreach (var (k, v) in skinObj.Fields)
				if (v is Node st && st.Type == "GUIStyle") skin[char.ToLowerInvariant(k[2]) + k[3..]] = Style(st);
			skin["customStyles"] = new JsonArray(skinObj.A("m_CustomStyles").Cast<Node>().Select(n => (JsonNode)Style(n)).ToArray());
			string texDir = Path.Combine(root, GameSkinTexDir);
			Directory.CreateDirectory(texDir);
			foreach (var pid in backgrounds)
			{
				var t = TextureDecoder.Read(TypeTreeReader.Read(f, f.Objects.First(o => o.PathID == pid)));
				if (t.Rgba != null) PngWriter.Save(Path.Combine(texDir, pid + ".png"), t.Width, t.Height, t.Rgba);
				else CW.Port.Log.Warning($"[convert] built-in skin texture {pid} ({t.Name}): format {t.Format} not decoded");
			}
			File.WriteAllText(Path.Combine(root, GameSkinPath), skin.ToJsonString());
		}
		static JsonNode Pid(Node pptr) => pptr == null || pptr.L("m_PathID") == 0 ? null : pptr.L("m_PathID");

		static Node Obj(SerializedFile f, int cls) => f.Objects.FirstOrDefault(o => o.ClassID == cls) is { } o ? TypeTreeReader.Read(f, o) : throw new InvalidDataException($"{f.Name}: no object of class {cls}");
		static string Str(object v) => v switch
		{
			null => "",
			string s => s,
			bool b => b ? "1" : "0",
			double d => ((float)d).ToString("R", CultureInfo.InvariantCulture),
			_ => Convert.ToString(v, CultureInfo.InvariantCulture),
		};
		static JsonNode Num(object v) => v switch { double d => JsonValue.Create(double.Parse(((float)d).ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture)), long l => l, bool b => b ? 1 : 0, _ => 0 };

		/// the same shape _tools/export_project_settings.py wrote from the Unity project's ProjectSettings/*.asset
		static JsonObject ProjectSettings(SerializedFile main)
		{
			var tm = Obj(main, 78);   // TagManager
			var layers = new JsonArray();
			for (int i = 0; i < 32; i++) layers.Add(tm.S((i < 8 ? "Builtin Layer " : "User Layer ") + i) ?? "");
			var tags = new JsonArray(tm.A("tags").Cast<string>().Where(t => !string.IsNullOrEmpty(t)).Select(t => (JsonNode)t).ToArray());

			var time = Obj(main, 5);   // TimeManager
			var ph = Obj(main, 55);    // PhysicsManager
			var g = ph.N("m_Gravity");
			var matrix = ph["m_LayerCollisionMatrix"] switch
			{
				PrimArray pa => Enumerable.Range(0, pa.Count).Select(i => (long)BitConverter.ToUInt32(pa.Raw, i * 4)).ToList(),
				List<object> l => l.Select(x => Convert.ToInt64(x)).ToList(),
				_ => throw new InvalidDataException("PhysicsManager: no m_LayerCollisionMatrix"),
			};

			var input = new JsonArray();
			foreach (Node a in Obj(main, 13).A("m_Axes"))   // InputManager
			{
				var o = new JsonObject();
				foreach (var (k, v) in a.Fields) o[k] = Str(v);
				input.Add(o);
			}

			var qs = Obj(main, 47);    // QualitySettings
			var levels = new JsonArray();
			foreach (Node q in qs.A("m_QualitySettings"))
			{
				var o = new JsonObject();
				foreach (var (k, v) in q.Fields)
				{
					if (k == "excludedTargetPlatforms") continue;
					o[k] = v is string s ? s : Num(v);
				}
				levels.Add(o);
			}

			return new JsonObject
			{
				["quality"] = new JsonObject { ["current"] = qs.L("m_CurrentQuality"), ["levels"] = levels },
				["tags"] = tags,
				["layers"] = layers,
				["time"] = new JsonObject { ["fixedDeltaTime"] = Num(time["Fixed Timestep"]), ["maximumDeltaTime"] = Num(time["Maximum Allowed Timestep"]) },
				["physics"] = new JsonObject
				{
					["gravity"] = new JsonArray(Num(g["x"]), Num(g["y"]), Num(g["z"])),
					["bounceThreshold"] = Num(ph["m_BounceThreshold"]), ["sleepVelocity"] = Num(ph["m_SleepVelocity"]),
					["maxAngularVelocity"] = Num(ph["m_MaxAngularVelocity"]), ["solverIterationCount"] = Num(ph["m_SolverIterationCount"]),
					["raycastsHitTriggers"] = Num(ph["m_RaycastsHitTriggers"]),
					["layerCollisionMatrix"] = new JsonArray(matrix.Select(x => (JsonNode)x).ToArray()),
				},
				["input"] = input,
			};
		}
	}
}
