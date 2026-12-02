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

		/// the resource at `path`, or null when the file isn't there
		internal static T Load<T>(string path) where T : G.Resource
			=> G.ResourceLoader.Exists(path) ? G.ResourceLoader.Load<T>(path) : null;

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

		/// loads the `cw_assets` of `root` and every node under it
		internal static void Apply(G.Node root)
		{
			if (root.HasMeta(s_Meta))
			{
				var d = root.GetMeta(s_Meta).AsGodotDictionary();
				foreach (var (key, value) in d)
				{
					string prop = key.AsString();
					if (value.VariantType == G.Variant.Type.Array || value.VariantType == G.Variant.Type.PackedStringArray)
					{
						var arr = new G.Collections.Array<G.Texture2D>();
						foreach (var p in value.AsStringArray()) arr.Add(Load<G.Texture2D>(p));
						root.Set(prop, arr);
					}
					else if (Load<G.Resource>(value.AsString()) is { } res) root.Set(prop, res);
				}
				root.RemoveMeta(s_Meta);
			}
			foreach (var c in root.GetChildren()) Apply(c);
		}
	}
}
