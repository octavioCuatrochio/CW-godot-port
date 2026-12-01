using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CW.Port.Bundles
{
	/// Parsed objects -> the JSON UnityLoader reads (the form _tools/unity_to_json.py made from AssetRipper's YAML):
	/// {"objects": {"<fileID>": {"class": n, "type": "...", "data": {...}}}}. fileIDs are the objects' path IDs; references
	/// inside the same output file are {"fileID": id}, others {"fileID": id, "guid": g, "type": 2}. Guids are made by
	/// the converter (Guid.For), so its guid_index matches its own files.
	internal static class JsonExporter
	{
		/// AssetRipper's names for the class IDs (the type tree root of Unity 3.5 calls MeshRenderer "Renderer", ...);
		/// derived from the dev pipeline's JSON
		static readonly Dictionary<int, string> s_ClassNames = new()
		{
			[1] = "GameObject", [4] = "Transform", [20] = "Camera", [21] = "Material", [23] = "MeshRenderer", [28] = "Texture2D", [29] = "Scene", [33] = "MeshFilter", [54] = "Rigidbody", [64] = "MeshCollider", [65] = "BoxCollider", [81] = "AudioListener", [82] = "AudioSource", [84] = "RenderTexture", [90] = "Avatar", [92] = "GUILayer", [95] = "Animator", [104] = "RenderSettings", [108] = "Light", [111] = "Animation", [114] = "MonoBehaviour", [119] = "Projector", [124] = "FlareLayer", [127] = "HaloManager", [128] = "Font", [134] = "PhysicMaterial", [135] = "SphereCollider", [136] = "CapsuleCollider", [137] = "SkinnedMeshRenderer", [143] = "CharacterController", [144] = "CharacterJoint", [148] = "NetworkView", [154] = "TerrainCollider", [156] = "TerrainData", [157] = "LightmapSettings", [167] = "AudioReverbZone", [182] = "WindZone", [184] = "SubstanceArchive", [185] = "ProceduralMaterial", [186] = "ProceduralTexture", [196] = "NavMeshSettings", [198] = "ParticleSystem", [199] = "ParticleSystemRenderer", [205] = "LODGroup", [220] = "LightProbeGroup", [1001] = "Prefab",
		};
		/// Unity's built-in tags; custom tags are 20000 + their index in the project's tag list
		static readonly Dictionary<long, string> s_BuiltinTags = new() { [0] = "Untagged", [1] = "Respawn", [2] = "Finish", [3] = "EditorOnly", [5] = "MainCamera", [6] = "Player", [7] = "GameController" };
		/// the project's custom tags (TagManager), set by the caller
		public static List<string> CustomTags = new();
		static string TagName(long t) => s_BuiltinTags.TryGetValue(t, out var n) ? n : t >= 20000 && t - 20000 < CustomTags.Count ? CustomTags[(int)(t - 20000)] : "Untagged";

		public const string BuiltinGuid = "0000000000000000e000000000000000", BuiltinExtraGuid = "0000000000000000f000000000000000";

		/// a stable guid for an object of a SerializedFile (file names are unique: CAB-<hash>, BuildPlayer-<map>...)
		public static string GuidFor(string fileName, long pathId)
		{
			var h = MD5.HashData(Encoding.UTF8.GetBytes(fileName.ToLowerInvariant() + "/" + pathId));
			return Convert.ToHexString(h).ToLowerInvariant();
		}

		/// (lower-case file name, path id) of every object inside an exported prefab -> that prefab's guid (LevelExporter.RegisterPrefabs)
		public static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, long), string> PrefabMembers = new();

		/// Resolve a PPtr: (guid or null when inside `sameFile`, fileID)
		public static (string guid, long fid) Resolve(SerializedFile f, Node pptr, Func<string, long, bool> inSameOutput)
		{
			long fileIdx = pptr.L("m_FileID"), pid = pptr.L("m_PathID");
			if (pid == 0) return (null, 0);
			string file = fileIdx == 0 ? f.Name : fileIdx - 1 < f.Externals.Count ? f.Externals[(int)fileIdx - 1].Path : null;
			if (file == null) return (null, 0);
			string fl = file.ToLowerInvariant();
			if (fl.EndsWith("unity default resources")) return (BuiltinGuid, pid);
			if (fl.EndsWith("unity builtin extra")) return (BuiltinExtraGuid, pid);
			string name = Path.GetFileName(file);
			if (inSameOutput(name, pid)) return (null, pid);
			if (PrefabMembers.TryGetValue((name.ToLowerInvariant(), pid), out var pg)) return (pg, pid);
			return (GuidFor(name, pid), pid);
		}

		public static void WriteObject(Utf8JsonWriter w, SerializedFile f, SerializedFile.ObjectInfo o, Node n, Func<string, long, bool> inSameOutput)
		{
			w.WritePropertyName(o.PathID.ToString());
			w.WriteStartObject();
			w.WriteNumber("class", o.ClassID);
			w.WriteString("type", s_ClassNames.TryGetValue(o.ClassID, out var cn) ? cn : n.Type);
			w.WritePropertyName("data");
			WriteNode(w, f, n, inSameOutput);
			w.WriteEndObject();
		}

		static void WriteNode(Utf8JsonWriter w, SerializedFile f, Node n, Func<string, long, bool> same)
		{
			w.WriteStartObject();
			foreach (var (k, v) in n.Fields)
			{
				w.WritePropertyName(k == "m_Tag" && n.Type == "GameObject" ? "m_TagString" : k);
				if (k == "m_Component" && v is List<object> comps) { WriteComponents(w, f, comps, same); continue; }
				if (k == "m_Tag" && n.Type == "GameObject") { w.WriteStringValue(TagName(n.L("m_Tag"))); continue; }
				if (k == "m_SubsetIndices" && v is PrimArray sp) { if (sp.Count == 0) w.WriteNullValue(); else w.WriteStringValue(Convert.ToHexString(sp.Raw).ToLowerInvariant()); continue; }
				WriteValue(w, f, v, same);
			}
			w.WriteEndObject();
		}

		static void WriteComponents(Utf8JsonWriter w, SerializedFile f, List<object> comps, Func<string, long, bool> same)
		{
			w.WriteStartArray();
			foreach (Node pair in comps)
			{
				w.WriteStartObject();
				w.WritePropertyName(pair.L("first").ToString());
				WriteValue(w, f, pair["second"], same);
				w.WriteEndObject();
			}
			w.WriteEndArray();
		}

		static void WriteValue(Utf8JsonWriter w, SerializedFile f, object v, Func<string, long, bool> same)
		{
			switch (v)
			{
				case null: w.WriteNullValue(); break;
				case bool b: w.WriteNumberValue(b ? 1 : 0); break;
				case long l: w.WriteNumberValue(l); break;
				case ulong u: w.WriteNumberValue(u); break;
				case double d:
				{
					float fl = (float)d;
					if (float.IsNaN(fl) || float.IsInfinity(fl)) w.WriteStringValue(fl.ToString(System.Globalization.CultureInfo.InvariantCulture));
					else w.WriteRawValue(fl.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
					break;
				}
				case string s: if (s.Length == 0) w.WriteNullValue(); else w.WriteStringValue(s); break;   // YAML writes "" as null
				case byte[] bytes: w.WriteStringValue(Convert.ToHexString(bytes).ToLowerInvariant()); break;
				case PrimArray pa when pa.ElemType is "float" or "double":
				{
					// float arrays stay lists (AssetRipper writes integer arrays as hex, floats as sequences)
					w.WriteStartArray();
					for (int i = 0; i < pa.Count; i++)
					{
						float fv = pa.ElemSize == 4 ? BitConverter.ToSingle(pa.Raw, i * 4) : (float)BitConverter.ToDouble(pa.Raw, i * 8);
						w.WriteRawValue(fv.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
					}
					w.WriteEndArray(); break;
				}
				case PrimArray pa: w.WriteStringValue(Convert.ToHexString(pa.Raw).ToLowerInvariant()); break;
				case MapList map:
				{
					// AssetRipper's YAML writes a map as repeated `data:` keys; unity_to_json keeps one -> object, several -> list
					w.WriteStartObject();
					if (map.Count == 0) { w.WriteEndObject(); break; }
					w.WritePropertyName("data");
					if (map.Count == 1) WriteValue(w, f, map[0], same);
					else { w.WriteStartArray(); foreach (var e in map) WriteValue(w, f, e, same); w.WriteEndArray(); }
					w.WriteEndObject();
					break;
				}
				case List<object> list: w.WriteStartArray(); foreach (var e in list) WriteValue(w, f, e, same); w.WriteEndArray(); break;
				case Node n when n.Type.StartsWith("PPtr<"):
				{
					var (g, fid) = Resolve(f, n, same);
					w.WriteStartObject(); w.WriteNumber("fileID", fid);
					if (g != null) { w.WriteString("guid", g); w.WriteNumber("type", g == BuiltinGuid || g == BuiltinExtraGuid ? 0 : 2); }
					w.WriteEndObject();
					break;
				}
				case Node n: WriteNode(w, f, n, same); break;
				default: w.WriteStringValue(v.ToString()); break;
			}
		}
	}
}
