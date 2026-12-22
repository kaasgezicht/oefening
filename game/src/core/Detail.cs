using Godot;
using System;
using System.Collections.Generic;
using System.IO;

namespace Trein;

// Coarser levels made from a model itself: Godot draws the coarsest one whose error stays below a pixel at that distance, in the picture and in the
// shadow maps, so nobody sees the difference (a locomotive a kilometre away was 25 000 triangles, the trees of a wood 62 000 each). Making
// them takes 1–3 ms per 1000 triangles, so they are kept in user://levels after the first time. (The Blender models get theirs from Godot's import.)
public static class Detail
{
	const int Version = 2; const string Dir = "user://levels/";
	public static int Made, Read_;   // worked out here; read from disk (this run)
	/// adds a surface with coarser levels. keep: the name under which they are kept (null: not kept, for what the player builds). Any thread: it works
	/// on the arrays alone (reading a finished mesh back would wait for the renderer, and the main thread may be waiting for us)
	public static void AddSurface(ArrayMesh to, Godot.Collections.Array arr, Vector3[] v, int[] idx, Mesh.ArrayFormat fmt, string keep)
	{
		Godot.Collections.Dictionary d = null;
		try
		{
			ulong key = 14695981039346656037; string file = null; (float size, int[] idx)[] lods = null; void Mix(ulong q) { key = (key ^ q) * 1099511628211; }
			if (keep != null)
			{
				Mix(Version); Mix((ulong)v.Length); foreach (var p in v) { Mix((ulong)BitConverter.SingleToInt32Bits(p.X) << 32 | (uint)BitConverter.SingleToInt32Bits(p.Y)); Mix((uint)BitConverter.SingleToInt32Bits(p.Z)); } foreach (int i in idx) Mix((uint)i);
				file = ProjectSettings.GlobalizePath(Dir + WebModels.FileOf(keep) + ".lv"); lods = Load(file, key);
			}
			if (lods == null)
			{
				using var im = new ImporterMesh(); im.AddSurface(Mesh.PrimitiveType.Triangles, arr, null, null, null, "", (ulong)fmt); im.GenerateLods(60, 25, new Godot.Collections.Array());
				lods = new (float, int[])[im.GetSurfaceLodCount(0)]; for (int l = 0; l < lods.Length; l++) lods[l] = (im.GetSurfaceLodSize(0, l), im.GetSurfaceLodIndices(0, l));
				if (file != null) Save(file, key, lods); System.Threading.Interlocked.Increment(ref Made);
			}
			else System.Threading.Interlocked.Increment(ref Read_);
			d = new(); foreach (var (size, q) in lods) if (q.Length > 0) d[size] = q;
		}
		catch (Exception e) { Log.Warn($"levels of {keep ?? "a structure"}: {e.Message}"); d = null; }
		to.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, d, fmt);
	}
	/// how many metres off a level may be per metre of distance: one drawn pixel (Settings.Apply; 858 pixels to a metre at 1 m on the Deck)
	public static float PixelOff = 1f / 858;
	/// follows the window's height and the resolution (every frame)
	public static void Fit(Viewport vp) => PixelOff = vp.MeshLodThreshold * 2 * MathF.Tan(25 * MathF.PI / 180) / Math.Max(1, vp.GetVisibleRect().Size.Y);
	/// a crowd all over the map (animals, people, boats): Godot would pick one level for all of them together, so always the whole model
	public static T Whole<T>(T n) where T : GeometryInstance3D { n.LodBias = 1e6f; return n; }

	/// the distance Godot takes for a thing's level: to the corner of its box that is farthest ahead (0 inside it), not to its near side
	public static float Reach(Aabb b, Vector3 cam, Vector3 look) => b.HasPoint(cam) ? 0 : (b.GetSupport(look) - cam).Length();
	// ---- near things. Godot measures to the FAR corner of a thing's box: beside a viaduct of 128 m, in a cab, or among a group of plants of 64 m it took a
	// level meant for that corner. What is followed here gets a bias (how much closer its near side is), worked out again when the camera or the thing moved
	class Item { public GeometryInstance3D N; public Aabb Box; public bool Moves; public Vector3 C, H; public float R, Off, Part = 1, Bias = 1; public bool Placed; }
	static readonly List<Item> items = new(); static int at; static Vector3 last = new(1e9f, 0, 0); static bool fresh;
	public static int Followed => items.Count;
	/// box: in the node's own space (a MultiMesh of one: with its place in it); moves: it does not stay where it is put;
	/// off: a shadow, which may be off by this many metres (three pixels further away); part: how much of a drawn pixel the picture may be off
	public static T Follow<T>(T n, Aabb box, bool moves = false, float off = 0, float part = 1) where T : GeometryInstance3D { if (n != null) { items.Add(new Item { N = n, Box = box, Moves = moves, Off = off, Part = part }); fresh = true; } return n; }
	/// the bias that makes `near` count instead of the far corner of a box with this centre and half diagonal
	public static float BiasOf(Vector3 centre, float r, float near, Vector3 cam) => MathF.Max(1, ((centre - cam).Length() + r) / MathF.Max(near, 0.5f));
	/// each frame, with the camera's place in the world; all at once after a jump, else an eighth of them (what is within 8 m counts as near)
	public static void Step(Vector3 cam)
	{
		bool jump = fresh || last.DistanceSquaredTo(cam) > 16; int n = jump ? items.Count : Math.Min(items.Count, items.Count / 8 + 1); if (jump) { last = cam; fresh = false; at = 0; }
		for (int k = 0; k < n && items.Count > 0; k++)
		{
			if (at >= items.Count) at = 0; var q = items[at];
			if (!GodotObject.IsInstanceValid(q.N)) { items[at] = items[^1]; items.RemoveAt(items.Count - 1); continue; }
			at++; if (q.Moves || !q.Placed) { if (!q.N.IsInsideTree()) { fresh |= !q.Moves; continue; } var b = q.N.GlobalTransform * q.Box; q.C = b.GetCenter() + Origin.Shift; q.H = b.Size / 2; q.R = q.H.Length(); q.Placed = true; }
			float d = (q.C - cam).Length(), near = ((q.C - cam).Abs() - q.H).Max(Vector3.Zero).Length() - (q.Moves ? 12 : 8);
			float bias = q.Off > 0 ? (d + q.R) * PixelOff / MathF.Max(q.Off, 3 * PixelOff * near) : d > q.R * 12 + 60 ? 1.2f : BiasOf(q.C, q.R, near, cam); if (q.Off <= 0) bias /= q.Part;
			if (bias > q.Bias || bias < q.Bias * 0.85f) { q.Bias = bias; q.N.LodBias = bias; }
		}
	}
	static (float size, int[] idx)[] Load(string file, ulong key)
	{
		if (!File.Exists(file)) return null;
		try
		{
			using var r = new BinaryReader(new MemoryStream(File.ReadAllBytes(file))); if (r.ReadUInt64() != key) return null; var o = new (float, int[])[r.ReadInt32()];
			for (int l = 0; l < o.Length; l++) { float size = r.ReadSingle(); var idx = new int[r.ReadInt32()]; r.BaseStream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(idx.AsSpan())); o[l] = (size, idx); }
			return o;
		}
		catch (Exception) { return null; }   // cut short or from another version: made again
	}
	static void Save(string file, ulong key, (float size, int[] idx)[] lods)
	{
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(file)); string tmp = file + "." + System.Environment.CurrentManagedThreadId + ".tmp";
			using (var w = new BinaryWriter(File.Create(tmp))) { w.Write(key); w.Write(lods.Length); foreach (var (size, idx) in lods) { w.Write(size); w.Write(idx.Length); w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(idx.AsSpan())); } }
			File.Move(tmp, file, true);   // (whole or not at all)
		}
		catch (Exception e) { Log.Warn("levels not kept: " + e.Message); }
	}
}
