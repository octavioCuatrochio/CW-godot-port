using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace CW.Port.Bundles
{
	/// Reader for the original game's installer, CWClient_Install.exe on the CDN (Inno Setup, setup data 6.1.0 unicode),
	/// so the launcher can take the client's own data files (mainData, sharedassets0.assets, unity default resources) out
	/// of it without running it. Only what this installer uses is supported: setup data 6.0.x/6.1.x unicode, one slice
	/// (data inside the exe), LZMA1 or stored chunks, no encryption, no x86 call filter on the requested files. Anything
	/// else throws. Every extracted file is checked against the SHA-1 the installer stores for it.
	///
	/// Layout (read from the format as innoextract 1.9 documents it; no code taken):
	///   loader table (found by its magic, CRC32-checked): header offset, data offset
	///   at the header offset: 64-byte version id, then two blocks (CRC32 header: stored size, compressed flag; payload in
	///   4096-byte pieces each with a CRC32; LZMA1 = 5 property bytes + raw stream):
	///     block 1: setup header, languages, messages, permissions, types, components, tasks, directories, files, ...
	///     block 2: data entries (where each file's bytes are)
	///   at the data offset + a data entry's chunk offset: "zlb\x1a" + the compressed chunk (solid: files back to back)
	internal sealed class InnoSetup
	{
		public sealed class FileEntry { public string Source, Destination; public uint Location; }
		public sealed class DataEntry
		{
			public uint FirstSlice, LastSlice, ChunkOffset; public ulong FileOffset, FileSize, ChunkSize; public byte[] Sha1; public uint Flags;
			public bool CallFilter => (Flags & (1u << 4)) != 0;
			public bool Encrypted => (Flags & (1u << 6)) != 0;
			public bool Compressed => (Flags & (1u << 7)) != 0;
		}

		public string Version;
		public int Compression;   // 0 stored, 1 zlib, 2 bzip2, 3 lzma1, 4 lzma2
		public readonly List<FileEntry> Files = new();
		public readonly List<DataEntry> Data = new();
		readonly byte[] m_Exe; uint m_DataOffset;

		InnoSetup(byte[] exe) { m_Exe = exe; }

		static readonly byte[] s_LoaderMagic = { (byte)'r', (byte)'D', (byte)'l', (byte)'P', (byte)'t', (byte)'S', 0xcd, 0xe6, 0xd7, (byte)'{', 0x0b, (byte)'*' };

		public static InnoSetup Read(byte[] exe)
		{
			var s = new InnoSetup(exe);
			// ---- loader table (Inno 5.1.5+): magic, revision, total size, exe offset/size/crc, header offset, data offset, crc
			int t = -1;
			for (int at = exe.AsSpan().IndexOf(s_LoaderMagic); at >= 0; )
			{
				if (at + 44 <= exe.Length && Crc32(exe.AsSpan(at, 40)) == BitConverter.ToUInt32(exe, at + 40)) { t = at; break; }
				int next = exe.AsSpan(at + 1).IndexOf(s_LoaderMagic);
				at = next < 0 ? -1 : at + 1 + next;
			}
			if (t < 0) throw new InvalidDataException("Inno: no setup loader table");
			uint headerOffset = BitConverter.ToUInt32(exe, t + 32);
			s.m_DataOffset = BitConverter.ToUInt32(exe, t + 36);

			// ---- version id
			s.Version = Encoding.ASCII.GetString(exe, (int)headerOffset, 64).TrimEnd('\0');
			if (!(s.Version.StartsWith("Inno Setup Setup Data (6.0.") || s.Version.StartsWith("Inno Setup Setup Data (6.1.")) || !s.Version.EndsWith("(u)"))
				throw new NotSupportedException("Inno: unsupported setup data version '" + s.Version + "' (6.0.x/6.1.x unicode only)");
			int pos = (int)headerOffset + 64;
			var h = new Cursor(ReadBlock(exe, ref pos));
			var d = new Cursor(ReadBlock(exe, ref pos));

			// ---- setup header (6.0/6.1 unicode): 34 strings, 16 counts, 103 bytes of fixed fields and flags
			for (int i = 0; i < 34; i++) h.SkipString();
			int languages = h.Int(), messages = h.Int(), permissions = h.Int(), types = h.Int(), components = h.Int(), tasks = h.Int();
			int directories = h.Int(), files = h.Int(), dataEntries = h.Int();
			for (int i = 0; i < 7; i++) h.Int();   // icons, ini, registry, install/uninstall delete, run, uninstall run
			var fixedPart = h.Bytes(103);
			s.Compression = fixedPart[84];
			bool encryption = (fixedPart[97 + 36 / 8] & (1 << (36 % 8))) != 0;   // option flag 37 of 48: EncryptionUsed
			if (encryption) throw new NotSupportedException("Inno: encrypted setup");

			// ---- entries before the files (strings + fixed bytes per entry, 6.0/6.1 unicode)
			for (int i = 0; i < languages; i++) { h.SkipStrings(10); h.Skip(21); }
			for (int i = 0; i < messages; i++) { h.SkipStrings(2); h.Skip(4); }
			for (int i = 0; i < permissions; i++) h.SkipStrings(1);
			for (int i = 0; i < types; i++) { h.SkipStrings(4); h.Skip(30); }
			for (int i = 0; i < components; i++) { h.SkipStrings(5); h.Skip(42); }
			for (int i = 0; i < tasks; i++) { h.SkipStrings(6); h.Skip(26); }
			for (int i = 0; i < directories; i++) { h.SkipStrings(7); h.Skip(27); }
			// file: source, destination, font name, assembly name, 6 condition strings, windows versions (20), location, ...
			for (int i = 0; i < files; i++)
			{
				var f = new FileEntry { Source = h.String(), Destination = h.String() };
				h.SkipStrings(8); h.Skip(20);
				f.Location = (uint)h.Int();
				h.Skip(4 + 8 + 2 + 4 + 1);   // attributes, external size, permission, 32 option flags, file type
				s.Files.Add(f);
			}

			// ---- data entries: 74 bytes each, nothing else in the block (a layout check)
			if (d.Length != dataEntries * 74) throw new InvalidDataException($"Inno: data block {d.Length} bytes for {dataEntries} entries (layout mismatch)");
			for (int i = 0; i < dataEntries; i++)
			{
				var e = new DataEntry { FirstSlice = (uint)d.Int(), LastSlice = (uint)d.Int(), ChunkOffset = (uint)d.Int(), FileOffset = d.ULong(), FileSize = d.ULong(), ChunkSize = d.ULong() };
				e.Sha1 = d.Bytes(20); d.Skip(8 + 4 + 4);   // timestamp, file version
				var fl = d.Bytes(2); e.Flags = (uint)(fl[0] | fl[1] << 8);
				s.Data.Add(e);
			}
			foreach (var f in s.Files)
				if (f.Location != uint.MaxValue && f.Location >= s.Data.Count) throw new InvalidDataException($"Inno: file '{f.Destination}' points at data entry {f.Location} of {s.Data.Count} (layout mismatch)");
			return s;
		}

		/// the file installed at `destination` ("{app}\CWClient_Data\mainData", compared case-insensitively, '/' or '\')
		public FileEntry Find(string destination)
		{
			string n = destination.Replace('/', '\\');
			return Files.FirstOrDefault(f => string.Equals(f.Destination.Replace('/', '\\'), n, StringComparison.OrdinalIgnoreCase));
		}

		/// the bytes of these files (destination -> bytes); each chunk is decompressed once, only as far as needed
		public Dictionary<string, byte[]> Extract(IEnumerable<string> destinations)
		{
			var want = destinations.Select(x => (name: x, file: Find(x) ?? throw new FileNotFoundException("Inno: no file " + x + " in the setup"))).ToList();
			var result = new Dictionary<string, byte[]>();
			foreach (var g in want.GroupBy(w => Data[(int)w.file.Location].ChunkOffset))
			{
				var entries = g.Select(w => (w.name, e: Data[(int)w.file.Location])).ToList();
				var c = entries[0].e;
				if (entries.Any(x => x.e.FirstSlice != 0 || x.e.LastSlice != 0)) throw new NotSupportedException("Inno: multi-slice setups");
				if (entries.Any(x => x.e.Encrypted)) throw new NotSupportedException("Inno: encrypted chunk");
				if (entries.Any(x => x.e.CallFilter)) throw new NotSupportedException("Inno: x86 call filter on " + string.Join(", ", entries.Where(x => x.e.CallFilter).Select(x => x.name)));
				long at = (long)m_DataOffset + c.ChunkOffset;
				if (!(m_Exe[at] == 'z' && m_Exe[at + 1] == 'l' && m_Exe[at + 2] == 'b' && m_Exe[at + 3] == 0x1a)) throw new InvalidDataException("Inno: bad chunk magic");
				var raw = m_Exe.AsSpan((int)at + 4, (int)c.ChunkSize);
				long need = entries.Max(x => (long)(x.e.FileOffset + x.e.FileSize));
				byte[] chunk;
				if (!c.Compressed || Compression == 0) chunk = raw.ToArray();
				else if (Compression == 3) chunk = Lzma.DecodeUnsized(raw.Slice(0, 5), raw.Slice(5), need);
				else throw new NotSupportedException("Inno: chunk compression " + Compression + " (only LZMA1 and stored)");
				if (chunk.Length < need) throw new InvalidDataException($"Inno: chunk ended at {chunk.Length}, needed {need}");
				foreach (var (name, e) in entries)
				{
					var bytes = chunk.AsSpan((int)e.FileOffset, (int)e.FileSize).ToArray();
					if (!SHA1.HashData(bytes).AsSpan().SequenceEqual(e.Sha1)) throw new InvalidDataException("Inno: SHA-1 mismatch for " + name);
					result[name] = bytes;
				}
			}
			return result;
		}

		/// a header block: CRC32 of (stored size, compressed flag), then `stored size` bytes in 4096-byte pieces each led by
		/// its CRC32; compressed = LZMA1 (5 property bytes + raw stream) from setup 4.1.6 on
		static byte[] ReadBlock(byte[] exe, ref int pos)
		{
			uint crc = BitConverter.ToUInt32(exe, pos);
			if (Crc32(exe.AsSpan(pos + 4, 5)) != crc) throw new InvalidDataException("Inno: block header CRC mismatch");
			int stored = (int)BitConverter.ToUInt32(exe, pos + 4); bool compressed = exe[pos + 8] != 0;
			pos += 9;
			var payload = new MemoryStream(stored);
			int end = pos + stored;
			while (pos < end)
			{
				uint pc = BitConverter.ToUInt32(exe, pos);
				int n = Math.Min(4096, end - pos - 4);
				if (Crc32(exe.AsSpan(pos + 4, n)) != pc) throw new InvalidDataException("Inno: block piece CRC mismatch");
				payload.Write(exe, pos + 4, n);
				pos += 4 + n;
			}
			var p = payload.ToArray();
			return compressed ? Lzma.DecodeUnsized(p.AsSpan(0, 5), p.AsSpan(5)) : p;
		}

		static readonly uint[] s_Crc = Enumerable.Range(0, 256).Select(i => { uint c = (uint)i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; return c; }).ToArray();
		static uint Crc32(ReadOnlySpan<byte> b) { uint c = 0xFFFFFFFFu; foreach (var x in b) c = s_Crc[(c ^ x) & 0xFF] ^ (c >> 8); return ~c; }

		/// little-endian reader over a decoded block; strings are a u32 byte length + UTF-16LE (unicode setups)
		sealed class Cursor
		{
			readonly byte[] m_B; int m_P;
			public Cursor(byte[] b) { m_B = b; }
			public int Length => m_B.Length;
			void Need(int n) { if (m_P + n > m_B.Length) throw new InvalidDataException($"Inno: header ends at {m_B.Length}, needed {m_P + n} (layout mismatch)"); }
			public int Int() { Need(4); int v = BitConverter.ToInt32(m_B, m_P); m_P += 4; return v; }
			public ulong ULong() { Need(8); ulong v = BitConverter.ToUInt64(m_B, m_P); m_P += 8; return v; }
			public byte[] Bytes(int n) { Need(n); var r = m_B.AsSpan(m_P, n).ToArray(); m_P += n; return r; }
			public void Skip(int n) { Need(n); m_P += n; }
			public string String() { int n = Int(); if (n < 0) throw new InvalidDataException("Inno: negative string length"); Need(n); var s = Encoding.Unicode.GetString(m_B, m_P, n); m_P += n; return s; }
			public void SkipString() { int n = Int(); if (n < 0) throw new InvalidDataException("Inno: negative string length"); Skip(n); }
			public void SkipStrings(int k) { for (int i = 0; i < k; i++) SkipString(); }
		}
	}
}
