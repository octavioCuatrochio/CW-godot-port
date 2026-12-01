using System;
using System.Collections.Generic;

namespace CW.Port.Bundles
{
	/// A Unity mesh decoded to plain arrays, in Unity space (as stored: left-handed, v up from the bottom).
	internal sealed class MeshData
	{
		public string Name;
		public int VertexCount;
		public float[] Pos, Normal, Tangent, Uv0, Uv1;   // 3/3/4/2/2 per vertex; null when absent
		public byte[] Color;                              // RGBA per vertex
		public readonly List<int[]> SubMeshes = new();    // triangle lists (strips converted), Unity winding
		public readonly List<(int first, int count)> SubMeshRange = new();
		public float[] Weights; public int[] Bones;       // 4 per vertex
		public float[] BindPoses;                         // 16 per bone, row-major e00..e33
		public uint[] CompressedTriangles;
	}

	/// Mesh (class 43) for Unity 3.5 (4 fixed streams, channel mask) and 4.1 (channel table), raw or compressed.
	internal static class MeshReader
	{
		// Unity 3.5/4 channel order and the byte size of each channel when stored as float (colour = 4 bytes)
		static readonly int[] s_ChanDim = { 3, 3, 4, 2, 2, 4 };   // vertex, normal, color, uv0, uv1, tangent

		public static MeshData Read(Node m)
		{
			var d = new MeshData { Name = m.S("m_Name") };
			var vd = m.N("m_VertexData");
			d.VertexCount = (int)vd.L("m_VertexCount");
			int compression = (int)m.L("m_MeshCompression");
			if (compression == 0 && d.VertexCount > 0) ReadRaw(vd, d);
			else ReadCompressed(m.N("m_CompressedMesh"), d);
			ReadSkin(m, d);
			ReadIndices(m, d, compression);
			return d;
		}

		static void ReadRaw(Node vd, MeshData d)
		{
			var data = vd["m_DataSize"] as byte[] ?? Array.Empty<byte>();
			int vc = d.VertexCount;
			var chans = new (int stream, int offset, int format, int dim)[6];
			var streams = new List<(uint mask, int offset, int stride)>();
			if (vd.A("m_Channels") is { } chList)
			{
				// Unity 4: explicit channels; streams follow each other, each 16-byte aligned
				for (int i = 0; i < 6 && i < chList.Count; i++) { var c = (Node)chList[i]; chans[i] = ((int)c.L("stream"), (int)c.L("offset"), (int)c.L("format"), (int)c.L("dimension")); }
				foreach (Node s in vd.A("m_Streams")) streams.Add(((uint)s.L("channelMask"), (int)s.L("offset"), (int)s.L("stride")));
			}
			else
			{
				// Unity 3.5: m_Streams[0..3]; channels packed in channel order inside the stream that holds them
				for (int si = 0; si < 4; si++)
				{
					var s = vd.N($"m_Streams[{si}]"); if (s == null) continue;
					uint mask = (uint)s.L("channelMask"); int off = 0;
					streams.Add((mask, (int)s.L("offset"), (int)s.L("stride")));
					for (int c = 0; c < 6; c++)
					{
						if ((mask & (1u << c)) == 0) continue;
						int fmt = c == 2 ? 2 : 0, dim = s_ChanDim[c];
						chans[c] = (si, off, fmt, dim);
						off += c == 2 ? 4 : dim * 4;
					}
				}
			}
			float[] Read(int c, int outDim)
			{
				var (si, off, fmt, dim) = chans[c];
				if (dim == 0 || si >= streams.Count || (streams[si].mask & (1u << c)) == 0) return null;
				var (_, sOff, stride) = streams[si];
				var r = new float[vc * outDim];
				for (int v = 0; v < vc; v++)
				{
					int p = sOff + v * stride + off;
					for (int k = 0; k < Math.Min(dim, outDim); k++)
						r[v * outDim + k] = fmt == 0 ? BitConverter.ToSingle(data, p + k * 4) : fmt == 1 ? (float)BitConverter.ToHalf(data, p + k * 2) : data[p + k] / 255f;
				}
				return r;
			}
			d.Pos = Read(0, 3); d.Normal = Read(1, 3); d.Uv0 = Read(3, 2); d.Uv1 = Read(4, 2); d.Tangent = Read(5, 4);
			var col = Read(2, 4);
			if (col != null) { d.Color = new byte[vc * 4]; for (int i = 0; i < col.Length; i++) d.Color[i] = (byte)Math.Round(col[i] * 255f); }
		}

		// PackedBitVector: m_NumItems values of m_BitSize bits, little-endian bit order; floats map q / (2^bits - 1) onto [start, start + range]
		static uint[] UnpackInts(Node pv)
		{
			int n = (int)pv.L("m_NumItems"), bits = (int)pv.L("m_BitSize");
			var data = pv["m_Data"] as byte[] ?? Array.Empty<byte>();
			var r = new uint[n];
			if (bits == 0) return r;
			long bitPos = 0;
			for (int i = 0; i < n; i++)
			{
				uint v = 0;
				for (int b = 0; b < bits; b++, bitPos++)
					if ((data[bitPos >> 3] >> (int)(bitPos & 7) & 1) != 0) v |= 1u << b;
				r[i] = v;
			}
			return r;
		}
		static float[] UnpackFloats(Node pv)
		{
			var q = UnpackInts(pv); int bits = (int)pv.L("m_BitSize");
			float range = pv.F("m_Range"), start = pv.F("m_Start");
			var r = new float[q.Length];
			double max = bits == 0 ? 1 : (1L << bits) - 1;
			for (int i = 0; i < q.Length; i++) r[i] = start + range * (float)(q[i] / max);
			return r;
		}

		static void ReadCompressed(Node cm, MeshData d)
		{
			if (cm == null) return;
			var v = UnpackFloats(cm.N("m_Vertices"));
			int vc = v.Length / 3; d.VertexCount = vc;
			if (vc > 0) d.Pos = v;
			var uv = UnpackFloats(cm.N("m_UV"));
			if (uv.Length >= vc * 2 && vc > 0)
			{
				d.Uv0 = uv[..(vc * 2)];
				if (uv.Length >= vc * 4) d.Uv1 = uv[(vc * 2)..(vc * 4)];
			}
			// normals: x, y packed; z from the unit length with a sign bit per vertex
			var n = UnpackFloats(cm.N("m_Normals")); var ns = UnpackInts(cm.N("m_NormalSigns"));
			if (n.Length >= vc * 2 && vc > 0)
			{
				d.Normal = new float[vc * 3];
				for (int i = 0; i < vc; i++)
				{
					float x = n[i * 2], y = n[i * 2 + 1], zz = 1f - x * x - y * y, z = zz > 0 ? MathF.Sqrt(zz) : 0f;
					if (i < ns.Length && ns[i] == 0) z = -z;
					d.Normal[i * 3] = x; d.Normal[i * 3 + 1] = y; d.Normal[i * 3 + 2] = z;
				}
			}
			var t = UnpackFloats(cm.N("m_Tangents")); var ts = UnpackInts(cm.N("m_TangentSigns"));
			if (t.Length >= vc * 2 && vc > 0)
			{
				d.Tangent = new float[vc * 4];
				for (int i = 0; i < vc; i++)
				{
					float x = t[i * 2], y = t[i * 2 + 1], zz = 1f - x * x - y * y, z = zz > 0 ? MathF.Sqrt(zz) : 0f;
					if (i * 2 < ts.Length && ts[i * 2] == 0) z = -z;
					float w = i * 2 + 1 < ts.Length && ts[i * 2 + 1] == 0 ? -1f : 1f;
					d.Tangent[i * 4] = x; d.Tangent[i * 4 + 1] = y; d.Tangent[i * 4 + 2] = z; d.Tangent[i * 4 + 3] = w;
				}
			}
			var col = UnpackInts(cm.N("m_Colors"));
			if (col.Length >= vc && vc > 0)
			{
				d.Color = new byte[vc * 4];
				for (int i = 0; i < vc; i++) { uint c = col[i]; d.Color[i * 4] = (byte)c; d.Color[i * 4 + 1] = (byte)(c >> 8); d.Color[i * 4 + 2] = (byte)(c >> 16); d.Color[i * 4 + 3] = (byte)(c >> 24); }
			}
			// compressed weights / bone indices: decoded in ReadSkin when m_Skin is empty
			var w8 = cm.N("m_Weights"); var bi = cm.N("m_BoneIndices");
			if (w8 != null && w8.L("m_NumItems") > 0) DecodeCompressedWeights(UnpackInts(w8), UnpackInts(bi), vc, d);
			d.CompressedTriangles = UnpackInts(cm.N("m_Triangles"));
		}

		// Unity's compressed skin: per vertex, weights (5 bits, out of 31) until they sum to 31 or 3 were stored, the last is the
		// remainder; one bone index per stored weight (plus the remainder's)
		static void DecodeCompressedWeights(uint[] w, uint[] bones, int vc, MeshData d)
		{
			d.Weights = new float[vc * 4]; d.Bones = new int[vc * 4];
			int wi = 0, bi = 0;
			for (int v = 0; v < vc; v++)
			{
				int sum = 0, j = 0;
				for (; j < 3; j++)
				{
					if (wi >= w.Length) break;
					int q = (int)w[wi++]; sum += q;
					d.Weights[v * 4 + j] = q / 31f; d.Bones[v * 4 + j] = bi < bones.Length ? (int)bones[bi++] : 0;
					if (sum >= 31) { j++; goto next; }
				}
				if (j == 3) { d.Weights[v * 4 + 3] = (31 - sum) / 31f; d.Bones[v * 4 + 3] = bi < bones.Length ? (int)bones[bi++] : 0; }
				next:;
			}
		}

		static void ReadSkin(Node m, MeshData d)
		{
			if (m.A("m_Skin") is { Count: > 0 } skin)
			{
				int n = skin.Count; d.Weights = new float[n * 4]; d.Bones = new int[n * 4];
				for (int i = 0; i < n; i++)
				{
					var b = (Node)skin[i];
					for (int k = 0; k < 4; k++) { d.Weights[i * 4 + k] = b.F($"weight[{k}]"); d.Bones[i * 4 + k] = (int)b.L($"boneIndex[{k}]"); }
				}
			}
			if (m.A("m_BindPose") is { Count: > 0 } bp)
			{
				d.BindPoses = new float[bp.Count * 16];
				for (int i = 0; i < bp.Count; i++) { var mt = (Node)bp[i]; for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) d.BindPoses[i * 16 + r * 4 + c] = mt.F($"e{r}{c}"); }
			}
		}

		static void ReadIndices(Node m, MeshData d, int compression)
		{
			var ib = m["m_IndexBuffer"] as byte[];
			int[] all = null;
			if (ib != null && ib.Length > 0) { all = new int[ib.Length / 2]; for (int i = 0; i < all.Length; i++) all[i] = BitConverter.ToUInt16(ib, i * 2); }
			else if (d.CompressedTriangles is { Length: > 0 } ct) { all = new int[ct.Length]; for (int i = 0; i < ct.Length; i++) all[i] = (int)ct[i]; }
			if (all == null) return;
			bool compressedIdx = ib == null || ib.Length == 0;
			int running = 0;
			foreach (Node sm in m.A("m_SubMeshes"))
			{
				int first = compressedIdx ? running : (int)(sm.L("firstByte") / 2), count = (int)sm.L("indexCount");
				running += count;
				bool strip = sm["isTriStrip"] != null ? sm.L("isTriStrip") != 0 : sm.L("topology") == 1;
				var idx = new List<int>(count);
				if (!strip) for (int i = 0; i + 2 < count; i += 3) { idx.Add(all[first + i]); idx.Add(all[first + i + 1]); idx.Add(all[first + i + 2]); }
				else
					for (int i = 0; i + 2 < count; i++)
					{
						int a = all[first + i], b = all[first + i + 1], c = all[first + i + 2];
						if (a == b || b == c || a == c) continue;   // degenerate strip joints
						if ((i & 1) == 0) { idx.Add(a); idx.Add(b); idx.Add(c); } else { idx.Add(b); idx.Add(a); idx.Add(c); }
					}
				d.SubMeshes.Add(idx.ToArray());
				d.SubMeshRange.Add(((int)sm.L("firstVertex"), (int)sm.L("vertexCount")));
			}
		}
	}
}
