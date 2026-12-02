using CW.Port;
using CW.UI;
using System;
using System.Linq;
using System.Text.Json;
using G = Godot;

namespace CW.Port
{
	/// RenderSettings (class 104) of a Unity scene -> Godot WorldEnvironment (fog/ambient), Unity values unchanged.
	internal static class SceneEnvironment
	{
		static G.WorldEnvironment s_Env;
		internal static void Apply(JVal d, Func<JVal, Type, Object> resolve)
		{
			if (s_Env == null || !G.GodotObject.IsInstanceValid(s_Env))
			{
				s_Env = new G.WorldEnvironment { Name = "UnityRenderSettings", Environment = new G.Environment() };
				UnityRuntime.WorldRoot.AddChild(s_Env);
			}
			var e = s_Env.Environment; RenderSettings.Env = e;
			float F(JVal x, string k) => x.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.Number ? (float)v.GetDouble() : 0f;
			Color C(string k) { var c = d.GetProperty(k); return new Color(F(c, "r"), F(c, "g"), F(c, "b"), F(c, "a")); }
			e.BackgroundMode = G.Environment.BGMode.Color;
			e.AmbientLightSource = G.Environment.AmbientSource.Color;
			e.TonemapMode = G.Environment.ToneMapper.Linear;
			// Unity values as-is; RenderSettings pushes them to the ported shaders (fog is computed there, Godot fog off)
			RenderSettings.fogMode = (FogMode)(int)F(d, "m_FogMode");
			RenderSettings.fogStartDistance = F(d, "m_LinearFogStart"); RenderSettings.fogEndDistance = F(d, "m_LinearFogEnd");
			RenderSettings.fogColor = C("m_FogColor"); RenderSettings.fogDensity = F(d, "m_FogDensity");
			RenderSettings.ambientLight = C("m_AmbientLight");
			RenderSettings.fog = F(d, "m_Fog") != 0;
			if (CW.CWBoot.DebugMode) CW.Port.Log.Info($"[RenderSettings] fog={RenderSettings.fog} mode={RenderSettings.fogMode} density={RenderSettings.fogDensity} ambient={RenderSettings.ambientLight}");
			RenderSettings.skybox = d.TryGetProperty("m_SkyboxMaterial", out var sk) ? resolve(sk, typeof(Material)) as Material : null;
		}
	}

	/// Unity levels: the converted scenes. LoadLevel destroys non-DontDestroyOnLoad objects (unless additive).
	internal static class LevelLoader
	{
		/// data/unity/web/<bundle sha1>/Scenes/buildplayer-<name>.unity.json (converted from a CDN bundle, e.g. server_add)
		static string WebScene(string name)
		{
			foreach (var top in new[] { "web", "maps" })   // web/<sha1>/ (runtime CDN bundles), maps/<map>/ (import_map.py)
			{
				using var d = G.DirAccess.Open("res://data/unity/" + top);
				if (d == null) continue;
				foreach (var sub in d.GetDirectories())
				{
					string j = $"{top}/{sub}/Scenes/buildplayer-{name}.unity.json";
					if (G.FileAccess.FileExists("res://data/unity/" + j)) return j;
				}
			}
			return null;
		}
		internal static void Init()
		{
			SceneManagerShim.Levels.Clear();
			SceneManagerShim.Levels.Add("splash"); // EditorBuildSettings: Assets/Levels/splash.unity (index 0)
			SceneManagerShim.Load = (name, additive) =>
			{
				string json = name switch { "splash" => "Levels/splash.unity.json", _ => $"Scenes/buildplayer-{name}.unity.json" };
				// a level the in-game converter wrote (HISTORY.md (CONVERTER)) wins over the shipped data
				// used when asked for (CW_CONVERTED_ROOT), when every bundle is converted (UnityLoader.UseConverted), or when the
				// build has no copy of its own (a build without data/unity: the splash scene comes from the client's mainData)
				bool shipped = G.FileAccess.FileExists("res://data/unity/" + json) || WebScene(name) != null;
				string conv = UnityLoader.ConvertedRoot == null || (!UnityLoader.UseConverted && shipped) ? null : $"data/unity/maps/{name}/Scenes/buildplayer-{name}.unity.json";
				if (conv != null && System.IO.File.Exists(System.IO.Path.Combine(UnityLoader.ConvertedRoot, conv)))
				{
					CW.Port.App.isLoadingLevel = true;
					if (!additive)
						foreach (var go in Object.FindObjectsOfType<GameObject>().Where(g => g.transform.parent == null && !g.m_DontDestroy).ToArray()) go.DestroyNow();
					UnityLoader.LoadingAdditive = additive;
					try { UnityLoader.LoadFile(UnityLoader.ConvertedScheme + conv, asPrefab: false); } finally { UnityLoader.LoadingAdditive = false; }
					if (!additive) { CW.Port.App.loadedLevelName = name; CW.Port.App.loadedLevel = SceneManagerShim.Levels.IndexOf(name); CW.Port.GameTime.LevelLoaded(); }
					CW.Port.App.isLoadingLevel = false;
					UnityRuntime.BroadcastAll("OnLevelWasLoaded", CW.Port.App.loadedLevel);
					CW.Port.Log.Info($"[converted] level {name} from {UnityLoader.ConvertedRoot}");
					return new AsyncOperation();
				}
				if (!G.FileAccess.FileExists("res://data/unity/" + json)) json = WebScene(name) ?? json;   // scene from a downloaded bundle
				if (!G.FileAccess.FileExists("res://data/unity/" + json)) {
					// Unity 4's text, as in the original's output_log.txt (training_add: 404 on the CDN, the game carries on)
					CW.Port.Log.Error($"Level '{name}' (-1) couldn't be loaded because it has not been added to the build settings.\nTo add a level to the build settings use the menu File->Build Settings...");
					return new AsyncOperation();
				}
				CW.Port.App.isLoadingLevel = true;
				if (!additive)
					foreach (var go in Object.FindObjectsOfType<GameObject>().Where(g => g.transform.parent == null && !g.m_DontDestroy).ToArray()) go.DestroyNow();
				UnityLoader.LoadingAdditive = additive;
				try { UnityLoader.LoadFile(json, asPrefab: false); } finally { UnityLoader.LoadingAdditive = false; }
				if (!additive) { CW.Port.App.loadedLevelName = name; CW.Port.App.loadedLevel = SceneManagerShim.Levels.IndexOf(name); CW.Port.GameTime.LevelLoaded(); }
				CW.Port.App.isLoadingLevel = false;
				UnityRuntime.BroadcastAll("OnLevelWasLoaded", CW.Port.App.loadedLevel);
				return new AsyncOperation();
			};
		}
	}
}
