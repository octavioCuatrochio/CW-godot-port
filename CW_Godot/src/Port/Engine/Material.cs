using CW.Port;
using CW.UI;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CW.Port
{
	public sealed class Shader : Object
	{
		internal string m_Name;
		static readonly Dictionary<string, Shader> s_Found = new();
		/// Unity returns the same shader asset for the same name (reference comparisons and Shader.maximumLOD see one object).
		public static Shader Find(string name)
		{
			name ??= "";
			if (!s_Found.TryGetValue(name, out var s)) s_Found[name] = s = new Shader { m_Name = name, name = name };
			return s;
		}
		public bool isSupported => true;
		public int maximumLOD { get; set; }
		public static int globalMaximumLOD { get; set; }
		public int renderQueue => 2000;
		static readonly HashSet<string> s_Keywords = new();
		public static void EnableKeyword(string keyword) { if (keyword != null) s_Keywords.Add(keyword); }
		public static void DisableKeyword(string keyword) { if (keyword != null) s_Keywords.Remove(keyword); }
		public static bool IsKeywordEnabled(string keyword) => keyword != null && s_Keywords.Contains(keyword);
		public static void SetGlobalColor(string propertyName, Color color) { CW.Port.ShadowCache.GlobalSet(propertyName); Material.s_Globals[propertyName] = color; GeneratedShaders.OnGlobalChanged(propertyName, color); }
		public static void SetGlobalFloat(string propertyName, float value) { CW.Port.ShadowCache.GlobalSet(propertyName); Material.s_Globals[propertyName] = value; GeneratedShaders.OnGlobalChanged(propertyName, value); }
		public static void SetGlobalTexture(string propertyName, Texture tex) { CW.Port.ShadowCache.GlobalSet(propertyName); Material.s_Globals[propertyName] = tex; GeneratedShaders.OnGlobalChanged(propertyName, tex); }
		public static void SetGlobalVector(string propertyName, Vector4 vec) { CW.Port.ShadowCache.GlobalSet(propertyName); vec = CW.Port.UnitySpace.ShaderVector(propertyName, vec); Material.s_Globals[propertyName] = vec; GeneratedShaders.OnGlobalChanged(propertyName, vec); }
		public static void SetGlobalMatrix(string propertyName, Matrix4x4 mat) { CW.Port.ShadowCache.GlobalSet(propertyName); Material.s_Globals[propertyName] = CW.Port.UnitySpace.ShaderMatrix(propertyName, mat); }
	}

	/// Unity Material: named properties (as in the .mat asset) + optional Godot material it drives.
	public class Material : Object
	{
		internal static readonly Dictionary<string, object> s_Globals = new();
		/// Unity: Shader.SetGlobal* properties are seen by every material that does not set that property itself.
		internal static object Global(string name) => name != null && s_Globals.TryGetValue(name, out var v) ? v : null;
		internal readonly Dictionary<string, object> m_Props = new();
		internal readonly Dictionary<string, (Vector2 scale, Vector2 offset)> m_TexST = new Dictionary<string, (Vector2 scale, Vector2 offset)>();
		internal Godot.Material m_Godot;
		internal event Action Changed;
		Shader m_Shader;
		public Material(Shader shader) { m_Shader = shader; }
		internal int m_Version;   // bumped by every property/shader change (ShadowCache: a caster's look changed)
		public Material(Material source) { if (source == null) return; m_Shader = source.m_Shader; foreach (var kv in source.m_Props) m_Props[kv.Key] = kv.Value; foreach (var kv in source.m_TexST) m_TexST[kv.Key] = kv.Value; foreach (var k in source.m_Keywords) m_Keywords.Add(k); m_Godot = source.m_Godot?.Duplicate() as Godot.Material; name = source.name; renderQueue = source.renderQueue; m_CustomRenderQueue = source.m_CustomRenderQueue; }
		/// Unity compiles ShaderLab source at run time. The game's runtime sources (SunOnGlass, Thermal, GUIMaskTex) are generated
		/// ahead of time from their strings (_tools/runtime_shaders, arb2gd): the shader is found by the name in the source. A
		/// literal `constantColor (r,g,b,a)` (built from game values at run time) is the generated shader's _CWConstant property.
		public Material(string contents)
		{
			var nm = System.Text.RegularExpressions.Regex.Match(contents ?? "", "Shader\\s+\"([^\"]*)\"");
			string name = nm.Success ? nm.Groups[1].Value.Trim() : "";
			m_Shader = name.Length > 0 && GeneratedShaders.Has(name) ? Shader.Find(name) : Shader.Find("Custom");
			var cc = System.Text.RegularExpressions.Regex.Match(contents ?? "", @"constantColor\s*\(([^)]*)\)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
			if (cc.Success)
			{
				// the game concatenates floats with the process culture: a decimal-comma locale garbles the literal (as in the
				// original player); then the property keeps its default
				var parts = cc.Groups[1].Value.Split(',');
				var v = new float[4];
				bool ok = parts.Length == 4;
				for (int i = 0; ok && i < 4; i++) ok = float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
				if (ok) m_Props["_CWConstant"] = new Color(v[0], v[1], v[2], v[3]);
			}
		}
		public Shader shader { get => m_Shader; set { m_Shader = value; m_Version++; Changed?.Invoke(); } }
		public Color color { get => GetColor("_Color"); set => SetColor("_Color", value); }
		public Texture mainTexture { get => GetTexture("_MainTex"); set => SetTexture("_MainTex", value); }
		public Vector2 mainTextureOffset { get => GetTextureOffset("_MainTex"); set => SetTextureOffset("_MainTex", value); }
		public Vector2 mainTextureScale { get => GetTextureScale("_MainTex"); set => SetTextureScale("_MainTex", value); }
		public int renderQueue { get; set; } = 2000;
		internal int m_CustomRenderQueue = -1;   // serialized m_CustomRenderQueue: -1 = the shader's Queue tag
		public int passCount => Math.Max(1, ImageEffects.PassCount(m_Shader?.m_Name));
		internal static Material s_CurrentPass; internal static int s_CurrentPassIndex;
		public bool SetPass(int pass) { s_CurrentPass = this; s_CurrentPassIndex = pass; return true; }
		readonly HashSet<string> m_Keywords = new();
		public string[] shaderKeywords { get => m_Keywords.ToArray(); set { m_Keywords.Clear(); if (value != null) foreach (var k in value) m_Keywords.Add(k); } }
		public void EnableKeyword(string k) { if (k != null && m_Keywords.Add(k)) m_Version++; Changed?.Invoke(); }
		public void DisableKeyword(string k) { if (k != null && m_Keywords.Remove(k)) m_Version++; Changed?.Invoke(); }
		public bool HasProperty(string n) => m_Props.ContainsKey(n);
		public void SetColor(string n, Color c) { m_Props[n] = c; m_Version++; Changed?.Invoke(); }
		public Color GetColor(string n) => m_Props.TryGetValue(n, out var v) && v is Color c ? c : (n == "_Color" ? Color.white : Color.clear);
		public void SetVector(string n, Vector4 v) { m_Props[n] = CW.Port.UnitySpace.ShaderVector(n, v); m_Version++; Changed?.Invoke(); }
		public Vector4 GetVector(string n) => m_Props.TryGetValue(n, out var v) ? v switch { Vector4 x => x, Color c => (Vector4)c, _ => Vector4.zero } : Vector4.zero;
		public void SetFloat(string n, float f) { m_Props[n] = f; m_Version++; Changed?.Invoke(); }
		public float GetFloat(string n) => m_Props.TryGetValue(n, out var v) && v is float f ? f : 0f;
		public void SetInt(string n, int i) => SetFloat(n, i);
		public int GetInt(string n) => (int)GetFloat(n);
		public void SetTexture(string n, Texture t) { m_Props[n] = t; m_Version++; Changed?.Invoke(); }
		public Texture GetTexture(string n) => m_Props.TryGetValue(n, out var v) ? v as Texture : null;
		public void SetMatrix(string n, Matrix4x4 m) { m_Props[n] = CW.Port.UnitySpace.ShaderMatrix(n, m); m_Version++; Changed?.Invoke(); }
		public Matrix4x4 GetMatrix(string n) => m_Props.TryGetValue(n, out var v) && v is Matrix4x4 m ? m : Matrix4x4.identity;
		public void SetTextureOffset(string n, Vector2 o) { (Vector2 scale, Vector2 offset) st = m_TexST.TryGetValue(n, out var x) ? x : (Vector2.one, Vector2.zero); m_TexST[n] = (st.scale, o); m_Version++; Changed?.Invoke(); }
		public Vector2 GetTextureOffset(string n) => m_TexST.TryGetValue(n, out var x) ? x.offset : Vector2.zero;
		public void SetTextureScale(string n, Vector2 s) { (Vector2 scale, Vector2 offset) st = m_TexST.TryGetValue(n, out var x) ? x : (Vector2.one, Vector2.zero); m_TexST[n] = (s, st.offset); m_Version++; Changed?.Invoke(); }
		public Vector2 GetTextureScale(string n) => m_TexST.TryGetValue(n, out var x) ? x.scale : Vector2.one;
		public string GetTag(string tag, bool searchFallbacks, string defaultValue = "") => defaultValue;
		public void Lerp(Material start, Material end, float t) { }
	}

	public enum PhysicMaterialCombine { Average = 0, Minimum = 1, Multiply = 2, Maximum = 3 }
	public sealed class PhysicMaterial : Object
	{
		public PhysicMaterial() { }
		public PhysicMaterial(string name) { this.name = name; }
		public float dynamicFriction { get; set; } = 0.6f;
		public float staticFriction { get; set; } = 0.6f;
		public float bounciness { get; set; }
		public PhysicMaterialCombine frictionCombine { get; set; }
		public PhysicMaterialCombine bounceCombine { get; set; }
		/// Godot's PhysicsMaterial: one friction value (Unity has static + dynamic) and its own combine rules, so Unity's
		/// frictionCombine/bounceCombine cannot be expressed per material (documented in PROGRESS).
		internal Godot.PhysicsMaterial m_Godot;
	}

}
