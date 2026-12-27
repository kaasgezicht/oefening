using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Trein;

// The parts behind the Update button (Updater.cs): a build cut into parts, each with its fingerprint (SHA-256). CI packs a build into one file of
// squeezed parts and a list (--pack-update); the game cuts its own files the same way, fetches only the parts it has not got, puts the new files
// together beside the old ones, and swaps them when it closes. The old files stay until the new game has run for a while, so it can go back.
public static class FilePack
{
	public class Part { public string H { get; set; } public int N { get; set; } public long O { get; set; } public int Z { get; set; } }   // fingerprint, length, place and length in the pack (Z == N: not squeezed)
	public class Entry { public string P { get; set; } public long N { get; set; } public bool X { get; set; } public List<int> C { get; set; } = new(); }   // path, length, may be started, its parts
	public class Listing { public int Build { get; set; } public string Pack { get; set; } public List<Entry> Files { get; set; } = new(); public List<Part> Parts { get; set; } = new(); }
	/// what is on the disk: where each part can be read, and of each file its parts in order
	public class Local { public Dictionary<string, (string file, long off, int len)> Has = new(); public Dictionary<string, List<string>> Files = new(); }
	public class State { public int Build { get; set; } public string Phase { get; set; } public int Tries { get; set; } public List<string> Files { get; set; } = new(); }

	public const int Max = 1 << 20; public const string Dir = ".update";

	public static string Hash(ReadOnlySpan<byte> b) { using var h = new Godot.HashingContext(); h.Start(Godot.HashingContext.HashType.Sha256); h.Update(b.ToArray()); return Convert.ToHexString(h.Finish()).ToLowerInvariant(); }   // (Godot's: .NET's own needs OpenSSL on the machine)

	/// where a file is cut: a Godot pack at the start of every file in it, so that one changed model does not shift all that follows; anything else every 128 kB (on the Mac each library ends in a signature that is new every time)
	public static List<(long off, int len)> Cut(Stream f)
	{
		long size = f.Length; var at = new SortedSet<long> { 0 }; try { foreach (long o in PackStarts(f)) if (o > 0 && o < size) at.Add(o); } catch (Exception) { at = new SortedSet<long> { 0 }; }
		var o2 = new List<(long, int)>(); var L = at.ToList(); L.Add(size); int step = at.Count > 1 ? Max : Max / 8; for (int i = 0; i + 1 < L.Count; i++) for (long a = L[i]; a < L[i + 1]; a += step) o2.Add((a, (int)Math.Min(step, L[i + 1] - a))); return o2;
	}
	static IEnumerable<long> PackStarts(Stream f)
	{
		var o = new List<long>(); f.Position = 0; var r = new BinaryReader(f, System.Text.Encoding.UTF8, true); if (f.Length < 112 || r.ReadUInt32() != 0x43504447) return o;   // "GDPC"
		uint v = r.ReadUInt32(); if (v < 3) return o; f.Position = 20; uint flags = r.ReadUInt32(); long origin = r.ReadInt64(), dir = r.ReadInt64(); o.Add(origin); o.Add(dir); f.Position = dir; int n = r.ReadInt32(); if (n < 0 || n > 1_000_000) return new List<long>();
		for (int i = 0; i < n; i++) { int name = r.ReadInt32(); f.Position += name; o.Add(r.ReadInt64() + ((flags & 2) != 0 ? origin : 0)); f.Position += 28; } return o;   // (after the place: 8 bytes length, 16 MD5, 4 flags)
	}
	static byte[] Read(Stream f, long off, int len) { var b = new byte[len]; f.Position = off; f.ReadExactly(b); return b; }

	/// all files below a folder, with / between the names
	public static List<string> FilesIn(string root) => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Select(p => Path.GetRelativePath(root, p).Replace('\\', '/')).Where(p => !p.StartsWith(Dir + "/")).OrderBy(p => p, StringComparer.Ordinal).ToList();
	/// a name from a list may only point below the game's own folder
	public static bool Safe(string p) => !string.IsNullOrEmpty(p) && !Path.IsPathRooted(p) && !p.Contains('\\') && !p.Contains(':') && p.Split('/').All(q => q != "" && q != "." && q != "..") && p.Split('/')[0] != Dir;

	// ---- on the build machine

	public static Listing Pack(string root, string outDir, string name, int build)
	{
		var L = new Listing { Build = build, Pack = $"{name}-{build}.bin" }; var no = new Dictionary<string, int>(); Directory.CreateDirectory(outDir); using var o = File.Create(Path.Combine(outDir, L.Pack));
		foreach (var p in FilesIn(root))
		{
			var full = Path.Combine(root, p); using var f = File.OpenRead(full); var e = new Entry { P = p, N = f.Length, X = !OperatingSystem.IsWindows() && (File.GetUnixFileMode(full) & UnixFileMode.UserExecute) != 0 }; L.Files.Add(e); if (f.Length == 0) continue;
			var cuts = Cut(f); foreach (var batch in cuts.Chunk(64))
			{
				var raw = batch.Select(c => Read(f, c.off, c.len)).ToArray(); var done = new (string h, byte[] z)[raw.Length]; System.Threading.Tasks.Parallel.For(0, raw.Length, i => done[i] = (Hash(raw[i]), Squeeze(raw[i])));
				for (int i = 0; i < raw.Length; i++) { if (!no.TryGetValue(done[i].h, out int k)) { no[done[i].h] = k = L.Parts.Count; L.Parts.Add(new Part { H = done[i].h, N = raw[i].Length, O = o.Position, Z = done[i].z.Length }); o.Write(done[i].z); } e.C.Add(k); }
			}
		}
		File.WriteAllText(Path.Combine(outDir, name + ".json"), JsonSerializer.Serialize(L)); return L;
	}
	static byte[] Squeeze(byte[] b) { var z = new byte[BrotliEncoder.GetMaxCompressedLength(b.Length)]; return BrotliEncoder.TryCompress(b, z, out int n, 9, 22) && n < b.Length ? z[..n] : b; }
	/// a part as it was, or null when it is not what the list says
	public static byte[] Unpack(ReadOnlySpan<byte> z, Part p) { byte[] b; if (z.Length == p.N) b = z.ToArray(); else { b = new byte[p.N]; if (!BrotliDecoder.TryDecompress(z, b, out int n) || n != p.N) return null; } return Hash(b) == p.H ? b : null; }

	// ---- in the game

	public static Listing Parse(byte[] json) { var L = JsonSerializer.Deserialize<Listing>(json); if (L == null || L.Files.Count == 0 || L.Files.Any(e => !Safe(e.P) || e.C.Any(c => c < 0 || c >= L.Parts.Count) || e.C.Sum(c => (long)L.Parts[c].N) != e.N) || L.Parts.Any(p => p.N <= 0 || p.N > Max || p.Z <= 0 || p.Z > p.N || p.O < 0) || L.Pack.Contains('/')) throw new InvalidDataException("the list of the update is not right"); return L; }

	/// reads the files of the list that are here, and what they are made of
	public static Local Look(string root, Listing L)
	{
		var o = new Local(); foreach (var e in L.Files)
		{
			var full = Path.Combine(root, e.P); if (!File.Exists(full)) continue; List<(long off, int len)> cuts; using (var f = File.OpenRead(full)) cuts = Cut(f);
			if (new FileInfo(full).Length == 0) cuts.Clear(); var h = new string[cuts.Count]; var part = cuts.Select((c, i) => (c, i)).Chunk(Math.Max(1, cuts.Count / 3 + 1)).ToArray();   // (three at a time: the game goes on meanwhile)
			System.Threading.Tasks.Parallel.For(0, part.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, k => { using var f = File.OpenRead(full); foreach (var (c, i) in part[k]) h[i] = Hash(Read(f, c.off, c.len)); });
			for (int i = 0; i < cuts.Count; i++) o.Has.TryAdd(h[i], (full, cuts[i].off, cuts[i].len)); o.Files[e.P] = h.ToList();
		}
		return o;
	}
	/// the files that are not as the list says
	public static List<Entry> Changed(Listing L, Local have) => L.Files.Where(e => !have.Files.TryGetValue(e.P, out var h) || !h.SequenceEqual(e.C.Select(c => L.Parts[c].H))).ToList();
	/// the parts to fetch, as pieces of the pack to ask for at once (small gaps are fetched along)
	public static List<(long from, long to, List<Part> parts)> Missing(Listing L, Local have, int most = 8 << 20)
	{
		var o = new List<(long from, long to, List<Part> parts)>(); foreach (var p in Changed(L, have).SelectMany(e => e.C).Distinct().Select(c => L.Parts[c]).Where(p => !have.Has.ContainsKey(p.H)).OrderBy(p => p.O))
			if (o.Count > 0 && p.O - o[^1].to < 65536 && p.O + p.Z - o[^1].from <= most) { var q = o[^1]; q.parts.Add(p); o[^1] = (q.from, p.O + p.Z, q.parts); } else o.Add((p.O, p.O + p.Z, new List<Part> { p }));
		return o;
	}

	/// the new files, put together in .update/new
	public static State Build(string root, Listing L, Local have)
	{
		var to = Path.Combine(root, Dir, "new"); if (Directory.Exists(to)) Directory.Delete(to, true); var S = new State { Build = L.Build, Phase = "ready" }; var open = new Dictionary<string, FileStream>();
		try
		{
			foreach (var e in Changed(L, have))
			{
				var full = Path.Combine(to, e.P); Directory.CreateDirectory(Path.GetDirectoryName(full)); using (var f = File.Create(full)) foreach (int c in e.C)
				{
					var p = L.Parts[c]; if (!have.Has.TryGetValue(p.H, out var at)) throw new InvalidDataException("a part is missing"); if (!open.TryGetValue(at.file, out var s)) open[at.file] = s = File.OpenRead(at.file); var b = Read(s, at.off, at.len); if (Hash(b) != p.H) throw new InvalidDataException("a part changed on the disk"); f.Write(b);
				}
				if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(full, (UnixFileMode)(e.X ? 0b111_101_101 : 0b110_100_100)); S.Files.Add(e.P);
			}
		}
		finally { foreach (var s in open.Values) s.Dispose(); }
		Write(root, S); return S;
	}
	static string StateFile(string root) => Path.Combine(root, Dir, "state.json");
	public static void Write(string root, State s) { Directory.CreateDirectory(Path.Combine(root, Dir)); var f = StateFile(root); File.WriteAllText(f + ".tmp", JsonSerializer.Serialize(s)); File.Move(f + ".tmp", f, true); }
	public static State ReadState(string root) { try { return File.Exists(StateFile(root)) ? JsonSerializer.Deserialize<State>(File.ReadAllText(StateFile(root))) : null; } catch (Exception) { return null; } }

	/// the new files in the place of the old ones (kept in .update/old); all of them or none
	public static void Swap(string root, State s)
	{
		string N(string p) => Path.Combine(root, Dir, "new", p); string O(string p) => Path.Combine(root, Dir, "old", p); string R(string p) => Path.Combine(root, p); if (s.Files.Any(p => !Safe(p) || !File.Exists(N(p)))) throw new InvalidDataException("the new files are not complete");
		if (Directory.Exists(Path.Combine(root, Dir, "old"))) Directory.Delete(Path.Combine(root, Dir, "old"), true); s.Phase = "swapping"; Write(root, s);
		try { foreach (var p in s.Files) { if (File.Exists(R(p))) { Directory.CreateDirectory(Path.GetDirectoryName(O(p))); File.Move(R(p), O(p)); } Directory.CreateDirectory(Path.GetDirectoryName(R(p))); File.Move(N(p), R(p)); } }
		catch (Exception) { Restore(root, s); throw; }
		s.Phase = "trying"; s.Tries = 0; Write(root, s);
	}
	/// back to the files from before the swap (also when that was cut short)
	public static void Restore(string root, State s)
	{
		foreach (var p in s.Files.Where(Safe)) { string old = Path.Combine(root, Dir, "old", p), now = Path.Combine(root, p), nw = Path.Combine(root, Dir, "new", p); if (File.Exists(old)) File.Move(old, now, true); else if (!File.Exists(nw) && File.Exists(now)) File.Delete(now); }   // (no old one and not waiting any more: it came with the update)
		Clear(root);
	}
	public static void Clear(string root) { var d = Path.Combine(root, Dir); if (Directory.Exists(d)) Directory.Delete(d, true); }
}
