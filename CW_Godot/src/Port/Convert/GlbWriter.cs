using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;

namespace CW.Port.Bundles
{
	/// MeshData -> .glb in the layout the port's mesh loader expects (SceneVisuals.LoadMeshInner): a root node with one
	/// "SubMesh_i" child per Unity submesh, each its own glTF mesh with the vertices that submesh uses (in first-use order).
	/// Space: x mirrored (positions, normals, tangent xyz), v flipped (1 - v), triangles wound the other way (the loader
	/// turns them back to Unity's order).
	internal static class GlbWriter
	{
		public static byte[] Write(MeshData m)
		{
			var bin = new MemoryStream();
			var accessors = new JsonArray(); var views = new JsonArray(); var meshes = new JsonArray(); var nodes = new JsonArray();
			var children = new JsonArray();
			nodes.Add(new JsonObject { ["name"] = m.Name, ["children"] = children });

			int AddView(byte[] data, int target)
			{
				while (bin.Length % 4 != 0) bin.WriteByte(0);
				long off = bin.Length; bin.Write(data);
				views.Add(new JsonObject { ["buffer"] = 0, ["byteOffset"] = off, ["byteLength"] = data.Length, ["target"] = target });
				return views.Count - 1;
			}
			int AddFloat(float[] v, int dim, string type, bool minmax)
			{
				var bytes = new byte[v.Length * 4]; Buffer.BlockCopy(v, 0, bytes, 0, bytes.Length);
				var a = new JsonObject { ["bufferView"] = AddView(bytes, 34962), ["componentType"] = 5126, ["count"] = v.Length / dim, ["type"] = type };
				if (minmax && v.Length > 0)
				{
					var mn = new JsonArray(); var mx = new JsonArray();
					for (int k = 0; k < dim; k++) { float lo = float.MaxValue, hi = float.MinValue; for (int i = k; i < v.Length; i += dim) { lo = Math.Min(lo, v[i]); hi = Math.Max(hi, v[i]); } mn.Add(lo); mx.Add(hi); }
					a["min"] = mn; a["max"] = mx;
				}
				accessors.Add(a); return accessors.Count - 1;
			}

			for (int si = 0; si < m.SubMeshes.Count; si++)
			{
				var tris = m.SubMeshes[si];
				var map = new Dictionary<int, int>(); var order = new List<int>();
				foreach (int i in tris) if (!map.ContainsKey(i)) { map[i] = order.Count; order.Add(i); }
				int n = order.Count;
				var attrs = new JsonObject();
				float[] Gather(float[] src, int dim, Action<float[], int> fix)
				{
					var r = new float[n * dim];
					for (int k = 0; k < n; k++) { Array.Copy(src, order[k] * dim, r, k * dim, dim); fix?.Invoke(r, k * dim); }
					return r;
				}
				if (m.Pos != null) attrs["POSITION"] = AddFloat(Gather(m.Pos, 3, (a, o) => a[o] = -a[o]), 3, "VEC3", true);
				if (m.Normal != null) attrs["NORMAL"] = AddFloat(Gather(m.Normal, 3, (a, o) => a[o] = -a[o]), 3, "VEC3", false);
				if (m.Tangent != null) attrs["TANGENT"] = AddFloat(Gather(m.Tangent, 4, (a, o) => { a[o] = -a[o]; a[o + 3] = -a[o + 3]; }), 4, "VEC4", false);
				if (m.Uv0 != null) attrs["TEXCOORD_0"] = AddFloat(Gather(m.Uv0, 2, (a, o) => a[o + 1] = 1f - a[o + 1]), 2, "VEC2", false);
				if (m.Uv1 != null) attrs["TEXCOORD_1"] = AddFloat(Gather(m.Uv1, 2, (a, o) => a[o + 1] = 1f - a[o + 1]), 2, "VEC2", false);
				if (m.Color != null)
				{
					var c = new byte[n * 4]; for (int k = 0; k < n; k++) Array.Copy(m.Color, order[k] * 4, c, k * 4, 4);
					accessors.Add(new JsonObject { ["bufferView"] = AddView(c, 34962), ["componentType"] = 5121, ["normalized"] = true, ["count"] = n, ["type"] = "VEC4" });
					attrs["COLOR_0"] = accessors.Count - 1;
				}
				if (m.Weights != null && m.Bones != null && m.Weights.Length >= m.VertexCount * 4)
				{
					attrs["WEIGHTS_0"] = AddFloat(Gather(m.Weights, 4, null), 4, "VEC4", false);
					var j = new byte[n * 8];
					for (int k = 0; k < n; k++) for (int q = 0; q < 4; q++) BitConverter.TryWriteBytes(new Span<byte>(j, k * 8 + q * 2, 2), (ushort)m.Bones[order[k] * 4 + q]);
					accessors.Add(new JsonObject { ["bufferView"] = AddView(j, 34962), ["componentType"] = 5123, ["count"] = n, ["type"] = "VEC4" });
					attrs["JOINTS_0"] = accessors.Count - 1;
				}
				// indices: reversed winding (a, c, b)
				var idx = new uint[tris.Length];
				for (int t = 0; t + 2 < tris.Length; t += 3) { idx[t] = (uint)map[tris[t]]; idx[t + 1] = (uint)map[tris[t + 2]]; idx[t + 2] = (uint)map[tris[t + 1]]; }
				var ib = new byte[idx.Length * 4]; Buffer.BlockCopy(idx, 0, ib, 0, ib.Length);
				accessors.Add(new JsonObject { ["bufferView"] = AddView(ib, 34963), ["componentType"] = 5125, ["count"] = idx.Length, ["type"] = "SCALAR" });
				int ia = accessors.Count - 1;
				meshes.Add(new JsonObject { ["name"] = $"{m.Name}_{si}", ["primitives"] = new JsonArray(new JsonObject { ["attributes"] = attrs, ["indices"] = ia }) });
				nodes.Add(new JsonObject { ["name"] = $"SubMesh_{si}", ["mesh"] = meshes.Count - 1 });
				children.Add(nodes.Count - 1);
			}
			while (bin.Length % 4 != 0) bin.WriteByte(0);
			var gltf = new JsonObject
			{
				["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "CW.Port.Bundles" },
				["scene"] = 0, ["scenes"] = new JsonArray(new JsonObject { ["nodes"] = new JsonArray(0) }),
				["nodes"] = nodes, ["meshes"] = meshes, ["accessors"] = accessors, ["bufferViews"] = views,
				["buffers"] = new JsonArray(new JsonObject { ["byteLength"] = bin.Length }),
			};
			var json = Encoding.UTF8.GetBytes(gltf.ToJsonString());
			int jsonLen = (json.Length + 3) & ~3;
			var o = new MemoryStream();
			void U32(uint v) => o.Write(BitConverter.GetBytes(v));
			U32(0x46546C67); U32(2); U32((uint)(12 + 8 + jsonLen + 8 + bin.Length));
			U32((uint)jsonLen); U32(0x4E4F534A); o.Write(json); for (int i = json.Length; i < jsonLen; i++) o.WriteByte(0x20);
			U32((uint)bin.Length); U32(0x004E4942); bin.Position = 0; bin.CopyTo(o);
			return o.ToArray();
		}
	}
}
