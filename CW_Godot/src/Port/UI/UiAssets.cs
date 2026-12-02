using System.Linq;
using G = Godot;

namespace CW.UI
{
	/// The game's own pictures and fonts under res://assets/ are made from the original client by _tools and are not in
	/// git. So that the project (and its export) builds without them, the ui scenes don't reference them as resources:
	/// a node lists them as paths in its metadata `cw_assets` ({property: path} or {property: [paths]} for an
	/// Array[Texture2D]), and Apply loads them when UiRoot instantiates the scene, before the node enters the tree. A
	/// missing file leaves the property unset (an array keeps a null at its index), without an error.
	internal static class UiAssets
	{
		const string Meta = "cw_assets";
		static readonly G.StringName s_Meta = Meta;

		/// the resource at `path`; a picture or font of res://assets that isn't there comes from the launcher's converted
		/// data (Converted); null when neither has it
		internal static T Load<T>(string path) where T : G.Resource
			=> G.ResourceLoader.Exists(path) ? G.ResourceLoader.Load<T>(path) : Converted(path) as T;

		// ---- converted fallback: res://assets/{textures,fonts}/<name>[_<n>].<ext> -> the converted asset of that Unity name
		static System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<(string area, string kind, string res)>> s_ByName;
		static readonly System.Collections.Generic.Dictionary<string, G.Resource> s_Loaded = new();

		/// a texture or font of the game's own GUI from the converted levels (the build scene holds them; splash the
		/// loading fonts), by the name AssetRipper's export gave the file (Unity name, "_<n>" for a repeated name)
		static G.Resource Converted(string path)
		{
			if (s_Loaded.TryGetValue(path, out var cached)) return cached;
			G.Resource r = null;
			try { r = FindConverted(path); } catch (System.Exception e) { CW.Port.Log.Warning($"[ui] {path}: {e.Message}"); }
			if (r != null) s_Loaded[path] = r;   // not found is not kept: the launcher may convert the data later (Retry)
			return r;
		}

		static G.Resource FindConverted(string path)
		{
			bool font = path.StartsWith("res://assets/fonts/");
			if (!font && !path.StartsWith("res://assets/textures/")) return null;
			string root = CW.Port.Bundles.ConvertedMarker.Root;
			string index = root == null ? null : System.IO.Path.Combine(root, "data/unity/guid_index.json");
			if (index == null || !System.IO.File.Exists(index)) return null;
			if (s_ByName == null)
			{
				s_ByName = new();
				using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(index));
				foreach (var e in doc.RootElement.EnumerateObject())
				{
					var v = e.Value;
					if (!v.TryGetProperty("kind", out var k) || !v.TryGetProperty("res", out var rs) || !v.TryGetProperty("path", out var pp)) continue;
					string kind = k.GetString(); if (kind != "texture" && kind != "font") continue;
					string p = pp.GetString(); int slash = p.LastIndexOf('/');
					string name = p[(slash + 1)..], area = slash > 0 ? p[..slash] : "";
					if (!s_ByName.TryGetValue(name, out var l)) s_ByName[name] = l = new();
					l.Add((area, kind, rs.GetString()));
				}
				foreach (var l in s_ByName.Values) l.Sort((a, b) => string.CompareOrdinal(a.res, b.res));   // stable pick among repeated names
			}
			string file = System.IO.Path.GetFileNameWithoutExtension(path);
			int nth = 0;
			var m = System.Text.RegularExpressions.Regex.Match(file, "^(.+)_(\\d+)$");
			string want = font ? "font" : "texture";
			if (!s_ByName.ContainsKey(file) && m.Success && s_ByName.ContainsKey(m.Groups[1].Value)) { file = m.Groups[1].Value; nth = int.Parse(m.Groups[2].Value); }
			if (!s_ByName.TryGetValue(file, out var all)) return null;
			var cands = all.Where(c => c.kind == want).ToList();
			var pick = cands.Where(c => c.area == "maps/build").ToList();
			if (pick.Count == 0) pick = cands.Where(c => c.area == "maps/splash").ToList();
			if (pick.Count == 0) pick = cands;
			if (pick.Count == 0) return null;
			string abs = System.IO.Path.Combine(root, pick[System.Math.Min(nth, pick.Count - 1)].res.Substring(CW.Port.Bundles.LevelExporter.Scheme.Length));
			if (!System.IO.File.Exists(abs)) return null;
			if (font) { var ff = new G.FontFile(); return ff.LoadDynamicFont(abs) == G.Error.Ok ? ff : null; }
			var img = G.Image.LoadFromFile(abs);
			return img == null || img.IsEmpty() ? null : G.ImageTexture.CreateFromImage(img);
		}

		/// the first of `paths` that exists, else Godot's fallback font
		internal static G.Font Font(params string[] paths)
		{
			foreach (var p in paths) if (Load<G.Font>(p) is { } f) return f;
			return G.ThemeDB.FallbackFont;
		}

		static G.Theme s_Theme;   // kept loaded: the font set below lives only on this instance

		/// ui/cw_theme.tres's label font (the GUIskin font DNC57), set here instead of in the file (res://assets)
		internal static void ApplyTheme()
		{
			s_Theme ??= G.ResourceLoader.Load<G.Theme>("res://ui/cw_theme.tres");
			s_Theme.SetFont("font", "Label", UiText.DNC57);
		}

		/// nodes with assets not found yet (first start: the UI is made at boot, before the launcher converted the data)
		static readonly System.Collections.Generic.List<G.Node> s_Pending = new();

		/// loads the `cw_assets` of `root` and every node under it
		internal static void Apply(G.Node root)
		{
			ApplyOwn(root);
			foreach (var c in root.GetChildren()) Apply(c);
		}

		static void ApplyOwn(G.Node node)
		{
			if (!node.HasMeta(s_Meta)) return;
			var d = node.GetMeta(s_Meta).AsGodotDictionary();
			bool missing = false;
			foreach (var (key, value) in d)
			{
				string prop = key.AsString();
				if (value.VariantType == G.Variant.Type.Array || value.VariantType == G.Variant.Type.PackedStringArray)
				{
					var arr = new G.Collections.Array<G.Texture2D>();
					foreach (var p in value.AsStringArray()) { var t = Load<G.Texture2D>(p); missing |= t == null; arr.Add(t); }
					node.Set(prop, arr);
				}
				else if (Load<G.Resource>(value.AsString()) is { } res) node.Set(prop, res);
				else missing = true;
			}
			if (!missing) { node.RemoveMeta(s_Meta); s_Pending.Remove(node); }
			else if (!s_Pending.Contains(node)) s_Pending.Add(node);
		}

		/// loads what was missing at boot again (CWBoot, when the launcher boots the game: the data is converted by then)
		internal static void Retry()
		{
			s_ByName = null;
			foreach (var n in s_Pending.ToArray())
				if (G.GodotObject.IsInstanceValid(n)) ApplyOwn(n); else s_Pending.Remove(n);
			UiText.Reload();
		}
	}
}
