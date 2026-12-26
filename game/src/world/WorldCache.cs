using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Trein;

// The generated world kept on disk (user://cache/world-<key>.bin, compressed), so loading a saved game or Continue does not
// generate it again. The key is the world's settings plus this build of the code (any change to the generator makes old files
// unused). Only what the game reads after generation is kept; the newest few files stay.
public static class WorldCache
{
	const int Keep = 3;
	static string Dir => Godot.ProjectSettings.GlobalizePath("user://cache");

	public static string Key(WorldParams p)
	{
		var json = JsonSerializer.Serialize(p, new JsonSerializerOptions { IncludeFields = true }) + typeof(WorldCache).Assembly.ManifestModule.ModuleVersionId;
		return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(json)))[..16].ToLowerInvariant();
	}

	static string PathOf(string key) => System.IO.Path.Combine(Dir, $"world-{key}.bin");

	public static void Delete(WorldParams p) { try { File.Delete(PathOf(Key(p))); } catch { } try { Directory.Delete(LandDir(p), true); } catch { } }

	/// the folder with the regions of a big world (RegionSet), used just now; those of older worlds go
	static string LandDir(WorldParams p) => System.IO.Path.Combine(Dir, $"land-{Key(p)}");
	public static string UseLand(WorldParams p)
	{
		try { var d = Directory.CreateDirectory(LandDir(p)); d.LastWriteTimeUtc = DateTime.UtcNow; foreach (var old in new DirectoryInfo(Dir).GetDirectories("land-*").OrderByDescending(f => f.LastWriteTimeUtc).Skip(Keep)) old.Delete(true); return d.FullName; } catch (Exception e) { Log.Warn("land folder: " + e.Message); return null; }
	}

	public static Terrain Read(WorldParams p)
	{
		var path = PathOf(Key(p));
		if (!File.Exists(path)) return null;
		try
		{
			var sw = System.Diagnostics.Stopwatch.StartNew();
			using var fs = File.OpenRead(path); using var z = new GZipStream(fs, CompressionMode.Decompress); using var r = new BinaryReader(new BufferedStream(z, 1 << 20));
			if (r.ReadInt32() != 0x54524e32) return null;   // (…31: with the plants of the whole world; now they are made per tile)
			var T = new Terrain { N = r.ReadInt32(), W = r.ReadSingle(), cs = r.ReadSingle() };
			T.Sea = r.ReadBoolean() ? r.ReadSingle() : null;
			T.H = Floats(r); T.Mm = Floats(r); T.Water = Floats(r); T.Shore = Floats(r); T.Acc = Floats(r); T.Data = Bytes(r);
			if (p.landGen >= 1 && T.cs > 8.01f) { T.Lift = Floats(r); T.Open = WorldGen.OpenSea(T); var riv = Floats(r); if (riv != null) T.Rivers = new Rivers(T, Rivers.Unpack(riv), p); T.Land = new RegionSet(p, T); T.Cover = new LandCover(T, p); }
			T.MakeGrid(p.seed);
			int n = r.ReadInt32(); T.Streams = new(); for (int i = 0; i < n; i++) T.Streams.Add(Floats(r));
			n = r.ReadInt32(); T.Emitters = new(); for (int i = 0; i < n; i++) T.Emitters.Add(Floats(r));
			n = r.ReadInt32(); if (n >= 0) { T.Islands = new(); for (int i = 0; i < n; i++) { var d = Doubles(r); T.Islands.Add(new PeakIsland { x = d[0], z = d[1], R = d[2], c = d[3], s = d[4], ex = d[5], ez = d[6], px = d[7], pz = d[8], pd = d[9], H = d[10], along = d[11] }); } }
			n = r.ReadInt32(); if (n >= 0) { T.BigMtns = new(); for (int i = 0; i < n; i++) { var d = Doubles(r); T.BigMtns.Add(new BigMountain { x = d[0], z = d[1], c = d[2], s = d[3], R = d[4], Lr = d[5], H = d[6] }); } }
			n = r.ReadInt32(); for (int i = 0; i < n; i++) T.Stats[r.ReadString()] = r.ReadDouble();
			T.Stats["cache read ms"] = sw.Elapsed.TotalMilliseconds;
			File.SetLastWriteTimeUtc(path, DateTime.UtcNow);   // recently used: kept longer
			return T;
		}
		catch (Exception e) { Log.Warn("world cache: " + e.Message); try { File.Delete(path); } catch { } return null; }
	}

	/// writes the world as generated (call before any earthworks change H, or pass the generated heights)
	public static void Write(WorldParams p, Terrain T, float[] heights)
	{
		try
		{
			Directory.CreateDirectory(Dir);
			var path = PathOf(Key(p)); var tmp = path + ".tmp";
			using (var fs = File.Create(tmp)) using (var z = new GZipStream(fs, CompressionLevel.Fastest)) using (var w = new BinaryWriter(new BufferedStream(z, 1 << 20)))
			{
				w.Write(0x54524e32); w.Write(T.N); w.Write(T.W); w.Write(T.cs);
				w.Write(T.Sea.HasValue); if (T.Sea.HasValue) w.Write(T.Sea.Value);
				Floats(w, heights); Floats(w, T.Mm); Floats(w, T.Water); Floats(w, T.Shore); Floats(w, T.Acc); Bytes(w, T.Data); if (T.Land != null) { Floats(w, T.Lift); Floats(w, T.Rivers != null ? Rivers.Pack(T.Rivers.Segs) : null); }
				w.Write(T.Streams.Count); foreach (var s in T.Streams) Floats(w, s);
				w.Write(T.Emitters.Count); foreach (var s in T.Emitters) Floats(w, s);
				w.Write(T.Islands?.Count ?? -1); if (T.Islands != null) foreach (var q in T.Islands) Doubles(w, new[] { q.x, q.z, q.R, q.c, q.s, q.ex, q.ez, q.px, q.pz, q.pd, q.H, q.along });
				w.Write(T.BigMtns?.Count ?? -1); if (T.BigMtns != null) foreach (var q in T.BigMtns) Doubles(w, new[] { q.x, q.z, q.c, q.s, q.R, q.Lr, q.H });
				var st = T.Stats.Where(kv => !kv.Key.StartsWith("cache")).ToList(); w.Write(st.Count); foreach (var kv in st) { w.Write(kv.Key); w.Write(kv.Value); }
			}
			File.Move(tmp, path, true);
			// keep the newest few
			foreach (var old in new DirectoryInfo(Dir).GetFiles("world-*.bin").OrderByDescending(f => f.LastWriteTimeUtc).Skip(Keep)) old.Delete();
		}
		catch (Exception e) { Log.Warn("world cache write: " + e.Message); }
	}

	static void Floats(BinaryWriter w, float[] a)
	{
		if (a == null) { w.Write(-1); return; }
		w.Write(a.Length); w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan()));
	}
	static float[] Floats(BinaryReader r)
	{
		int n = r.ReadInt32(); if (n < 0) return null;
		var a = new float[n]; var b = System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan());
		int got = 0; while (got < b.Length) { int k = r.Read(b[got..]); if (k <= 0) throw new EndOfStreamException(); got += k; }
		return a;
	}
	static void Bytes(BinaryWriter w, byte[] a) { if (a == null) { w.Write(-1); return; } w.Write(a.Length); w.Write(a); }
	static byte[] Bytes(BinaryReader r) { int n = r.ReadInt32(); return n < 0 ? null : r.ReadBytes(n); }
	static void Doubles(BinaryWriter w, double[] a) { w.Write(a.Length); foreach (var v in a) w.Write(v); }
	static double[] Doubles(BinaryReader r) { int n = r.ReadInt32(); var a = new double[n]; for (int i = 0; i < n; i++) a[i] = r.ReadDouble(); return a; }
}
