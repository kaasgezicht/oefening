using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Many copies of the same models (trees, houses, props), drawn as MultiMeshes per square cell of the world, one per model and
// detail level. The detail level is chosen per copy by its distance to the camera (with a margin, so nothing flips back and
// forth at a border), a few times a second, only in cells near the camera; far cells show everything at the coarsest level.
// Add() collects; changed cells are rebuilt in Update(). (Instance colours are always on: without them the GL renderer reads
// the custom data as the vertex colour.)
public partial class Props : Node3D
{
	public const float Cell = 64f;
	class Group
	{
		public float Big = 1;   // the biggest plant against its model (Godot does not look at the size of each)
		public float[] Shade;   // the same for its shadows
		public float[] Bias;   // per level: how much nearer its nearest plant is than the far corner
		public Model M;
		public readonly List<Transform3D> T;
		public readonly List<Color> C;
		public byte[] Lod = Array.Empty<byte>();
		// a cell's lists go back when its tile is dropped and serve the next one (main thread)
		static readonly Stack<(List<Transform3D>, List<Color>)> free = new();
		public Group() { (T, C) = free.Count > 0 ? free.Pop() : (new(), new()); }
		public void Free() { T.Clear(); C.Clear(); if (free.Count < 6000) free.Push((T, C)); }
		public MultiMeshInstance3D[] Nodes;
		public bool Dirty = true;
		public string Name; public CellData Cell;
	}
	class CellData { public readonly Dictionary<string, Group> Groups = new(); public Vector3 Centre; public bool Near, Far, Close; public Region Reg; }
	// the coarsest level of all cells in a block of Block×Block cells is drawn together: one draw per model per block instead of
	// per cell (an 8 km world has 16 000 cells; that many separate draws brought phone GPU drivers down)
	public const int Block = 8;
	class Region { public readonly Dictionary<string, float> Bias = new(), Big = new(); public readonly Dictionary<string, MultiMeshInstance3D> Nodes = new(); public readonly List<CellData> Cells = new(); public readonly HashSet<string> Dirty = new(); public readonly HashSet<string> On = new(); public Vector3 Centre; public bool Far; }
	readonly Dictionary<(int, int), CellData> cells = new();
	readonly Dictionary<(int, int), Region> regions = new();
	static bool Within(Vector3 a, Vector3 b, float d) => a.DistanceSquaredTo(b) < d * d;
	public float DetailScale = 1f;   // quality setting: larger = finer models further away
	public float ViewDistance = 3500f;
	/// which plants throw a shadow (Settings → Speed): 0 none, 1 those within some 60 m, 2 all but the farthest
	int shadows = 2; public int Shadows { get => shadows; set { if (shadows == value) return; shadows = value; foreach (var c in cells.Values) foreach (var g in c.Groups.Values) ShowNodes(g, c); foreach (var r in regions.Values) foreach (var (name, nd) in r.Nodes) nd.CastShadow = FarShade(Models.Get(name)); } }
	bool Shades(CellData c) => shadows == 2 || shadows == 1 && c.Close;
	void ShowNodes(Group g, CellData c) { if (g.Nodes == null) return; int L = g.M.Lods.Length; for (int q = 0; q < g.Nodes.Length; q++) if (g.Nodes[q] != null) g.Nodes[q].Visible = !c.Far && (q < L || Shades(c)); }
	GeometryInstance3D.ShadowCastingSetting FarShade(Model m) => m.Lods.Length >= 3 || shadows < 2 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On;
	/// plants whose shadow is drawn now (self-test)
	public int Shaded => cells.Values.Sum(c => c.Groups.Values.Sum(g => g.Nodes == null ? 0 : g.Nodes.Skip(g.M.Lods.Length).Sum(n => n is { Visible: true } ? n.Multimesh.InstanceCount : 0)));
	public int Count { get; private set; }
	// a round over all cells while the camera moves; standing still, one more for exactly this place, then only cells that changed
	Vector3 lastCam = new(1e9f, 0, 0), roundCam = new(1e9f, 0, 0); (float, float) roundFor; readonly List<(int, int)> order = new(); int upI; readonly HashSet<(int, int)> touched = new(); bool regionsDirty = true, stands;
	public bool Resting => upI >= order.Count && touched.Count == 0 && !regionsDirty && stands && Within(roundCam, lastCam, 0.03f);   // nothing to do until the camera or the plants move

	static (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Z / Cell));

	/// trees and bushes marked broad-leaved (w = 1: autumn colours, bare in winter)
	public int CountDeciduous() { int n = 0; foreach (var cd in cells.Values) foreach (var g in cd.Groups.Values) foreach (var c in g.C) if (c.A > 0.5f) n++; return n; }
	public void Add(string model, Transform3D t, float random = 0, float sway = 0, float tint = 0)
	{
		var k = Key(t.Origin);
		if (!cells.TryGetValue(k, out var c))
		{
			cells[k] = c = new CellData { Centre = new Vector3((k.Item1 + 0.5f) * Cell, t.Origin.Y, (k.Item2 + 0.5f) * Cell) };
			var rk = (Mathf.FloorToInt(k.Item1 / (float)Block), Mathf.FloorToInt(k.Item2 / (float)Block));
			if (!regions.TryGetValue(rk, out var r)) regions[rk] = r = new Region { Centre = new Vector3((rk.Item1 + 0.5f) * Block * Cell, 0, (rk.Item2 + 0.5f) * Block * Cell) };
			c.Reg = r; r.Cells.Add(c);
		}
		if (!c.Groups.TryGetValue(model, out var g)) { c.Groups[model] = g = new Group { M = Models.Get(model), Name = model, Cell = c }; if (g.M == null) { c.Groups.Remove(model); return; } }
		float dec = model is "tree_oak" or "tree_birch" or "bush" ? 1 : 0;   // w: loses its leaves in winter, colours in autumn (model.gdshader)
		g.T.Add(t); g.C.Add(new Color(random, sway, tint, dec)); g.Dirty = true; touched.Add(k); Count++;
	}

	public void RemoveNear(Vector3 centre, float radius, string model = null)
	{
		foreach (var (ck, c) in cells)
			foreach (var (name, g) in c.Groups)
			{
				if (model != null && name != model) continue;
				for (int i = g.T.Count - 1; i >= 0; i--)
					if (g.T[i].Origin.DistanceTo(centre) < radius) { g.T.RemoveAt(i); g.C.RemoveAt(i); g.Dirty = true; touched.Add(ck); Count--; }
			}
	}

	/// removes the copies inside a world rectangle (x, z) for which pred(position) is true (e.g. trees where track was laid)
	/// the props standing within r of (x, z) (trees, bushes, rocks)
	public int CountNear(float x, float z, float r)
	{
		int n = 0; for (int j = Mathf.FloorToInt((z - r) / Cell); j <= Mathf.FloorToInt((z + r) / Cell); j++) for (int i = Mathf.FloorToInt((x - r) / Cell); i <= Mathf.FloorToInt((x + r) / Cell); i++)
			{ if (!cells.TryGetValue((i, j), out var c)) continue; foreach (var g in c.Groups.Values) foreach (var t in g.T) { float dx = t.Origin.X - x, dz = t.Origin.Z - z; if (dx * dx + dz * dz < r * r) n++; } }
		return n;
	}
	// ---- streaming: the plants come per 256 m tile from Source (made on the job workers) as the camera comes near, and far tiles are
	// dropped again, so only the land in view is held. Cleared tells the source that a rectangle was cleared (it forgets those tiles).
	public const float TileSize = 256;
	public Func<int, int, List<Plant>> Source;
	/// one plant of a tile; K: its model in Kinds (numbers only: the garbage collector never has to look inside the lists)
	public struct Plant { public Transform3D T; public float Rnd, Sway, Tint; public byte K; }
	public string[] Kinds = Array.Empty<string>();
	// the tiles' lists are used again: made anew they were most of the game's garbage, and the collector stopped everything for 20–60 ms at a time
	static readonly System.Collections.Concurrent.ConcurrentBag<List<Plant>> spare = new(); static int lists;
	public static int ListsMade => lists;
	public static List<Plant> Rent() { if (spare.TryTake(out var l)) return l; System.Threading.Interlocked.Increment(ref lists); return new List<Plant>(2048); }
	static void GiveBack(List<Plant> l) { l.Clear(); if (spare.Count < 96) spare.Add(l); }
	public event Action<Rect2> Cleared;
	readonly HashSet<(int, int)> loaded = new(), pending = new(); int rulesVer; Vector2 lastStream = new(1e9f, 0); float lastView; bool asked;   // every tile in view has been asked for (when the last few all came in one frame it stopped there: bare patches until the camera moved)
	public int Tiles => loaded.Count;
	public int Pending => pending.Count;
	public int Visited { get; private set; }   // cells looked at so far (their detail levels)
	void Fill((int, int) k, List<Plant> list) { loaded.Add(k); foreach (var q in list) Add(Kinds[q.K], q.T, q.Rnd, q.Sway, q.Tint); GiveBack(list); }
	// tiles from the workers are added a slice a frame (a tile is thousands of plants: one at once took several ms)
	readonly Queue<((int, int) k, List<Plant> list)> filling = new(); int fillI;
	public double FillMs = 1.5;
	void FillSome(double budgetMs)
	{
		var sw = System.Diagnostics.Stopwatch.StartNew();
		while (filling.Count > 0 && sw.Elapsed.TotalMilliseconds < budgetMs)
		{
			var (k, list) = filling.Peek(); if (fillI == 0) loaded.Add(k);
			int end = Math.Min(list.Count, fillI + 256); for (; fillI < end; fillI++) { var q = list[fillI]; Add(Kinds[q.K], q.T, q.Rnd, q.Sway, q.Tint); }
			if (fillI >= list.Count) { filling.Dequeue(); fillI = 0; pending.Remove(k); GiveBack(list); }
		}
	}
	readonly List<((int, int) k, float d)> view = new();
	/// the tiles within R, nearest first (the list is used again by the next call)
	List<((int, int) k, float d)> InView(Vector3 cam, float R)
	{
		var l = view; l.Clear();
		for (int tj = (int)MathF.Floor((cam.Z - R) / TileSize); tj <= (int)MathF.Floor((cam.Z + R) / TileSize); tj++)
			for (int ti = (int)MathF.Floor((cam.X - R) / TileSize); ti <= (int)MathF.Floor((cam.X + R) / TileSize); ti++)
			{
				float dx = Math.Max(0, Math.Max(ti * TileSize - cam.X, cam.X - (ti + 1) * TileSize)), dz = Math.Max(0, Math.Max(tj * TileSize - cam.Z, cam.Z - (tj + 1) * TileSize));
				float d = MathF.Sqrt(dx * dx + dz * dz); if (d < R) l.Add(((ti, tj), d));
			}
		l.Sort((a, b) => a.d.CompareTo(b.d)); return l;
	}
	/// the tiles in view at once (while the world is made: all workers, waits)
	public void Prefill(Vector3 cam)
	{
		if (Source == null) return; var want = InView(cam, ViewDistance + TileSize).Select(q => q.k).Where(k => !loaded.Contains(k)).ToList();
		var res = new List<Plant>[want.Count];
		string err = null; Jobs.For(want.Count, i => { try { res[i] = Source(want[i].Item1, want[i].Item2); } catch (Exception e) { res[i] = null; err ??= e.GetType().Name + ": " + e.Message + " " + e.StackTrace?.Split('\n').FirstOrDefault(); } });
		if (err != null) Log.Warn($"props: {res.Count(r => r == null)} of {want.Count} tiles failed: {err}");
		for (int i = 0; i < want.Count; i++) if (res[i] != null) Fill(want[i], res[i]);
		lastStream = new Vector2(cam.X, cam.Z);
	}
	void Stream(Vector3 cam)
	{
		if (Source == null) return; var c2 = new Vector2(cam.X, cam.Z); float R = ViewDistance + TileSize, R2 = R + 2 * TileSize;
		bool Off((int, int) k) => MathF.Abs((k.Item1 + 0.5f) * TileSize - cam.X) > R2 || MathF.Abs((k.Item2 + 0.5f) * TileSize - cam.Z) > R2;
		for (int n = 0; n < 4 && drop.Count > 0; n++) { var k = drop.Dequeue(); if (loaded.Contains(k) && Off(k)) Unload(k); }   // a few a frame: after a jump a hundred go at once
		if (c2.DistanceTo(lastStream) < 24 && pending.Count == 0 && asked && ViewDistance == lastView) return; lastStream = c2; lastView = ViewDistance; asked = true;
		int cap = 12;   // tiles made at once; more while tiles close by are missing (the camera jumped)
		foreach (var (k, _) in InView(cam, R))
		{
			if (!loaded.Contains(k) && !pending.Contains(k) && MathF.Abs((k.Item1 + 0.5f) * TileSize - cam.X) < 700 && MathF.Abs((k.Item2 + 0.5f) * TileSize - cam.Z) < 700) cap = 48;
			if (pending.Count >= cap) { asked = false; break; } if (loaded.Contains(k) || pending.Contains(k)) continue;
			pending.Add(k); int ver = rulesVer;
			Jobs.Run(() => { try { return Source(k.Item1, k.Item2); } catch (Exception e) { Failed(k, e); return null; } }, list =>
			{
				if (list == null || ver != rulesVer) { if (list != null) GiveBack(list); pending.Remove(k); lastStream = new(1e9f, 0); return; }   // failed or the rules changed meanwhile: again
				if (loaded.Contains(k)) { GiveBack(list); pending.Remove(k); return; } filling.Enqueue((k, list));   // still pending until it is all in
			});
		}
		// tiles well out of view go
		if (drop.Count == 0) foreach (var k in loaded) if (Off(k)) drop.Enqueue(k);
	}
	/// how near the camera a tile of plants is still missing (m; far: none within the view distance)
	public float Missing(Vector3 cam)
	{
		float best = 1e9f; int n = (int)MathF.Ceiling(ViewDistance / TileSize), ci = (int)MathF.Floor(cam.X / TileSize), cj = (int)MathF.Floor(cam.Z / TileSize);
		for (int j = cj - n; j <= cj + n; j++) for (int i = ci - n; i <= ci + n; i++)
		{
			if (loaded.Contains((i, j)) && !pending.Contains((i, j))) continue;
			float dx = Math.Max(0, Math.Max(i * TileSize - cam.X, cam.X - (i + 1) * TileSize)), dz = Math.Max(0, Math.Max(j * TileSize - cam.Z, cam.Z - (j + 1) * TileSize)), d = MathF.Sqrt(dx * dx + dz * dz); if (d < ViewDistance && d < best) best = d;
		}
		return best;
	}
	static int fails;
	static void Failed((int, int) k, Exception e) { if (System.Threading.Interlocked.Increment(ref fails) <= 20) Log.Warn($"plants of tile {k} failed, again: {e.GetType().Name} {e.Message} {e.StackTrace?.Split('\n').FirstOrDefault()?.Trim()}"); }
	readonly Queue<(int, int)> drop = new();
	void Unload((int, int) k)
	{
		if (filling.Count > 0 && filling.Peek().k == k) return;   // still being filled: next time
		loaded.Remove(k); int n = (int)(TileSize / Cell);
		for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
			{
				var ck = (k.Item1 * n + i, k.Item2 * n + j); if (!cells.TryGetValue(ck, out var c)) continue;
				foreach (var g in c.Groups.Values) { Count -= g.T.Count; if (g.Nodes != null) foreach (var nd in g.Nodes) nd?.QueueFree(); c.Reg.Dirty.Add(g.Name); regionsDirty = true; g.Free(); }
				c.Reg.Cells.Remove(c); cells.Remove(ck);
				if (c.Reg.Cells.Count == 0) { foreach (var nd in c.Reg.Nodes.Values) nd.QueueFree(); var rk = regions.FirstOrDefault(q => q.Value == c.Reg).Key; regions.Remove(rk); }
			}
	}

	public int RemoveWhere(Rect2 area, Func<Vector3, bool> pred, Func<string, bool> kinds = null)
	{
		rulesVer++; Cleared?.Invoke(area);
		int n = 0;
		int i0 = Mathf.FloorToInt(area.Position.X / Cell), i1 = Mathf.FloorToInt(area.End.X / Cell), j0 = Mathf.FloorToInt(area.Position.Y / Cell), j1 = Mathf.FloorToInt(area.End.Y / Cell);
		for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
			{
				if (!cells.TryGetValue((i, j), out var c)) continue;
				foreach (var g in c.Groups.Values.Where(q => kinds == null || kinds(q.Name)))
					for (int k = g.T.Count - 1; k >= 0; k--)
						if (pred(g.T[k].Origin)) { g.T.RemoveAt(k); g.C.RemoveAt(k); g.Dirty = true; touched.Add((i, j)); Count--; n++; }
			}
		// tiles made before this but not put down yet (their trees came back: one stood in a new barn)
		int f = 0;
		foreach (var (_, list) in filling)
			for (int k = list.Count - 1, from = f++ == 0 ? fillI : 0; k >= from; k--)
			{
				var p = list[k].T.Origin; int i = Mathf.FloorToInt(p.X / Cell), j = Mathf.FloorToInt(p.Z / Cell);
				if (i >= i0 && i <= i1 && j >= j0 && j <= j1 && (kinds == null || kinds(Kinds[list[k].K])) && pred(p)) { list.RemoveAt(k); n++; }
			}
		return n;
	}
	/// the plants standing in a rectangle, and one in the middle of a tile that waits to be put down (for the self-test)
	public int CountIn(Rect2 a) => cells.Values.Sum(c => c.Groups.Values.Sum(g => g.T.Count(t => a.HasPoint(new Vector2(t.Origin.X, t.Origin.Z)))));
	public Vector3? Waiting { get { foreach (var (k, l) in filling) foreach (var p in l) { var o = p.T.Origin; if (MathF.Abs(o.X - (k.Item1 + 0.5f) * TileSize) < 90 && MathF.Abs(o.Z - (k.Item2 + 0.5f) * TileSize) < 90) return o; } return null; } }

	/// where each detail level ends, for a model of this radius
	float End(Model m, int lod) => (lod == 0 ? m.Radius * 5f + 10f : lod == 1 ? m.Radius * 13f + 20f : m.Radius * 38f + 40f) * DetailScale;   // about where a level is 120, 50 and 20 pixels tall

	public void Update(Vector3 cam, double dt, bool force = false)
	{
		FillSome(FillMs); Stream(cam);
		// the cells' detail levels, a slice a frame (at most ~2 ms; the whole round when forced): with 200 000 plants in view a full
		// pass took 15–45 ms on the main thread
		var sw = System.Diagnostics.Stopwatch.StartNew();
		bool still = stands = Within(cam, lastCam, 2e-4f); lastCam = cam; var with = (DetailScale, ViewDistance);   // (the camera eases to its height for seconds: only when that is done)
		if (force || upI >= order.Count)
		{
			order.Clear(); upI = 0;
			if (force || with != roundFor || roundCam.DistanceSquaredTo(cam) > 4 || (still && !Within(roundCam, cam, 0.03f))) { order.AddRange(cells.Keys); touched.Clear(); roundCam = cam; roundFor = with; }
			else if (touched.Count > 0) { order.AddRange(touched); touched.Clear(); }
			else if (still && !regionsDirty) return;
		}
		while (upI < order.Count && (force || sw.Elapsed.TotalMilliseconds < 2))
		{
			if (!cells.TryGetValue(order[upI++], out var c)) continue; Visited++;
			float d = new Vector2(c.Centre.X - cam.X, c.Centre.Z - cam.Z).Length();
			bool near = d < 900f * DetailScale + Cell, far = d > ViewDistance + Cell;
			foreach (var g in c.Groups.Values)
			{
				int n = g.T.Count;
				if (g.Lod.Length != n) { g.Lod = new byte[n]; Array.Fill(g.Lod, (byte)(g.M.Lods.Length - 1)); g.Dirty = true; }
				if (near || c.Near != near)
				{
					int last = g.M.Lods.Length - 1; Span<float> dn = stackalloc float[last + 1]; dn.Fill(1e9f);
					for (int i = 0; i < n; i++)
					{
						float di = g.T[i].Origin.DistanceTo(cam);
						int cur = g.Lod[i], want = last;
						for (int l = 0; l < last; l++) if (di < End(g.M, l)) { want = l; break; }
						if (want != cur)
						{
							// a margin of 8 %: switch to coarser only once clearly past the border
							if (want > cur && di < End(g.M, cur) * 1.08f) want = cur; else { g.Lod[i] = (byte)want; g.Dirty = true; }
						}
						if (di < dn[want]) dn[want] = di;
					}
					Lean(g, c.Centre, cam, dn);
				}
				if (g.Dirty) { Rebuild(g); if (g.Bias != null) for (int l = 0; l < g.Nodes.Length; l++) if (g.Nodes[l] is { } nb && l % g.M.Lods.Length < g.Bias.Length) nb.LodBias = l < g.M.Lods.Length ? g.Bias[l] : g.Shade[l - g.M.Lods.Length]; }
			}
			bool close = d < 60 * DetailScale + Cell * 0.5f; if (c.Far != far || c.Close != close) { c.Far = far; c.Close = close; foreach (var g in c.Groups.Values) ShowNodes(g, c); }
			c.Near = near;
		}
		float rh = Block * Cell * 0.71f; regionsDirty = false;
		foreach (var r in regions.Values)
		{
			while (r.Dirty.Count > 0) { if (!force && sw.Elapsed.TotalMilliseconds >= 3) { regionsDirty = true; break; } var name = r.Dirty.First(); r.Dirty.Remove(name); RebuildRegion(r, name); }
			float d = new Vector2(r.Centre.X - cam.X, r.Centre.Z - cam.Z).Length();
			r.Far = d > ViewDistance + rh;
			foreach (var (name, nd) in r.Nodes)
			{
				// small things (rocks, bushes) end long before the trees: past a few hundred metres they are below a pixel
				bool show = !r.Far && d < SmallEnd(name) + rh;
				if (show ? r.On.Add(name) : r.On.Remove(name)) nd.Visible = show;   // (asking the node itself costs a call into the engine each)
				if (show) { var m = Models.Get(name); float b = r.Big.GetValueOrDefault(name, 1) * (d + rh) / MathF.Max(MathF.Max(d - rh, m.Lods.Length < 2 ? 1 : End(m, m.Lods.Length - 2) - m.Radius), 1), was = r.Bias.GetValueOrDefault(name); if (b > was || b < was * 0.85f) nd.LodBias = r.Bias[name] = b * 1.05f; }
			}
		}
	}

	/// the automatic levels (Detail) go by the plant that is nearest, not by the far corner of the group
	void Lean(Group g, Vector3 centre, Vector3 cam, Span<float> dn)
	{
		int L = dn.Length; g.Bias ??= new float[L]; g.Shade ??= new float[L]; float far = (new Vector3(centre.X, g.T.Count > 0 ? g.T[0].Origin.Y : 0, centre.Z) - cam).Length() + Cell * 0.8f;
		for (int l = 0; l < L - 1; l++)
		{
			if (dn[l] > 1e8f) continue; float near = MathF.Max(dn[l] - g.M.Radius - 2, 0.5f), b = g.Big * MathF.Max(1, far / near);
			if (b > g.Bias[l] || b < g.Bias[l] * 0.85f) { g.Bias[l] = b * 1.05f; if (g.Nodes?[l] is { } nd) nd.LodBias = g.Bias[l]; }
			// a shadow may be off by ShadeOff m, further away by four pixels
			b = g.Big * far * Detail.PixelOff / MathF.Max(ShadeOff, ShadePx * Detail.PixelOff * near); if (b > g.Shade[l] || b < g.Shade[l] * 0.85f) { g.Shade[l] = b * 1.05f; if (g.Nodes?[l + L] is { } ns) ns.LodBias = g.Shade[l]; }
		}
	}
	const float ShadeOff = 0.06f, ShadePx = 4;

	/// one number for what is drawn now: every plant's detail level and which blocks show (self-test: is there anything left to do?)
	public ulong Digest()
	{
		ulong h = 0; foreach (var (k, c) in cells) foreach (var g in c.Groups.Values) { ulong q = 14695981039346656037; foreach (byte b in g.Lod) q = (q ^ b) * 1099511628211; q = (q ^ (ulong)(k.Item1 * 7919 + k.Item2) ^ (ulong)g.Name.Length << 40 ^ (g.Dirty ? 1UL << 50 : 0)) * 1099511628211; h += q; }
		foreach (var (k, r) in regions) foreach (var s in r.On) h += (ulong)(k.Item1 * 104729 + k.Item2 * 1299709 + s[0] * 31 + s.Length) * 11400714819323198485; return h;
	}

	/// triangles drawn per model and level (visible nodes), for the log
	public string Breakdown()
	{
		var tot = new SortedDictionary<string, long>();
		void Count(string key, MultiMeshInstance3D nd)
		{
			if (nd == null || !nd.Visible || nd.Multimesh.InstanceCount == 0) return;
			long t = (long)nd.Multimesh.Mesh.GetFaces().Length / 3 * nd.Multimesh.InstanceCount;
			tot[key] = tot.GetValueOrDefault(key) + t;
		}
		foreach (var c in cells.Values) foreach (var (name, g) in c.Groups) if (g.Nodes != null) for (int l = 0; l < g.Nodes.Length; l++) Count($"{name}{l}", g.Nodes[l]);
		foreach (var r in regions.Values) foreach (var (name, nd) in r.Nodes) Count($"{name}F", nd);
		return string.Join(", ", tot.Select(kv => $"{kv.Key} {kv.Value / 1000}k"));
	}

	readonly Dictionary<string, float> smallEnd = new();
	float SmallEnd(string name)
	{
		if (!smallEnd.TryGetValue(name, out var e)) { var m = Models.Get(name); smallEnd[name] = e = m == null || m.Radius >= 3f ? float.MaxValue : m.Radius * 200f; }
		return e == float.MaxValue ? e : e * DetailScale;
	}

	/// the coarsest level of one model over a whole block
	static void SizeLod(Group g) { int n = g.T.Count; if (g.Lod.Length == n) return; var o = g.Lod; g.Lod = new byte[n]; int last = (byte)(g.M.Lods.Length - 1); for (int i = 0; i < n; i++) g.Lod[i] = i < o.Length ? o[i] : (byte)last; g.Dirty = true; }   // plants added before the cell's slice came round
	/// the box round plants whose feet stand between lo and hi (Godot need not work it out from the buffer each time)
	static Aabb Round(Vector3 lo, Vector3 hi, Model m, float big)
	{
		var b = m.Box; float r = MathF.Max(MathF.Max(MathF.Abs(b.Position.X), b.End.X), MathF.Max(MathF.Abs(b.Position.Z), b.End.Z)) * big * 1.1f + 0.3f;   // (they sway)
		lo += new Vector3(-r, MathF.Min(0, b.Position.Y) * big - 0.5f, -r); return new Aabb(lo, hi + new Vector3(r, b.End.Y * big + 0.5f, r) - lo);
	}
	void RebuildRegion(Region r, string name)
	{
		int n = 0, last = 0; Model m = null;
		foreach (var c in r.Cells)
			if (c.Groups.TryGetValue(name, out var g)) { SizeLod(g); m = g.M; last = g.M.Lods.Length - 1; r.Big[name] = MathF.Max(r.Big.GetValueOrDefault(name), g.Big); for (int i = 0; i < g.T.Count; i++) if (g.Lod[i] == last) n++; }
		r.Nodes.TryGetValue(name, out var node);
		if (n == 0) { if (node != null) node.Multimesh.InstanceCount = 0; return; }
		if (node == null)
		{
			node = r.Nodes[name] = new MultiMeshInstance3D
			{
				Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, Mesh = m.Lods[last] },
				CastShadow = FarShade(m), Visible = false,
			};
			AddChild(node);
		}
		var buf = Scratch(n * 20); int o = 0; Vector3 lo = new(1e9f, 1e9f, 1e9f), hi = -lo;
		foreach (var c in r.Cells)
			if (c.Groups.TryGetValue(name, out var g))
				for (int i = 0; i < g.T.Count; i++) if (g.Lod[i] == last) { Put(buf, ref o, g.T[i], g.C[i]); lo = lo.Min(g.T[i].Origin); hi = hi.Max(g.T[i].Origin); }
		node.CustomAabb = Round(lo, hi, m, r.Big[name]); node.Multimesh.InstanceCount = n; RenderingServer.MultimeshSetBuffer(node.Multimesh.GetRid(), buf.AsSpan(0, n * 20));
	}

	static float[] scratch = new float[1 << 16];   // what goes to the renderer is written here first, always the same array
	static float[] Scratch(int n) { if (scratch.Length < n) scratch = new float[Math.Max(n, scratch.Length * 2)]; return scratch; }
	static void Put(float[] buf, ref int o, Transform3D t, Color c)
	{
		var b = t.Basis;
		buf[o++] = b.X.X; buf[o++] = b.Y.X; buf[o++] = b.Z.X; buf[o++] = t.Origin.X;
		buf[o++] = b.X.Y; buf[o++] = b.Y.Y; buf[o++] = b.Z.Y; buf[o++] = t.Origin.Y;
		buf[o++] = b.X.Z; buf[o++] = b.Y.Z; buf[o++] = b.Z.Z; buf[o++] = t.Origin.Z;
		buf[o++] = 1; buf[o++] = 1; buf[o++] = 1; buf[o++] = 1;   // instance colour (multiplies the vertex colour)
		buf[o++] = c.R; buf[o++] = c.G; buf[o++] = c.B; buf[o++] = c.A;
	}

	void Rebuild(Group g)
	{
		SizeLod(g); g.Dirty = false;
		int L = g.M.Lods.Length;
		g.Nodes ??= new MultiMeshInstance3D[L * 2];   // per level the picture, then per level its shadow
		Span<int> counts = stackalloc int[L];
		float big = 0; for (int i = 0; i < g.T.Count; i++) { counts[g.Lod[i]]++; var bs = g.T[i].Basis; big = MathF.Max(big, MathF.Max(bs.Column0.LengthSquared(), bs.Column1.LengthSquared())); } g.Big = MathF.Sqrt(big);
		g.Cell.Reg.Dirty.Add(g.Name); regionsDirty = true;   // the coarsest level lives in the block
		for (int l = 0; l < L - 1; l++)
		{
			if (counts[l] == 0) { foreach (int q in stackalloc[] { l, l + L }) if (g.Nodes[q] != null) g.Nodes[q].Multimesh.InstanceCount = 0; continue; }
			var buf = Scratch(counts[l] * 20); int o = 0; Vector3 lo = new(1e9f, 1e9f, 1e9f), hi = -lo;
			for (int i = 0; i < g.T.Count; i++)
			{
				if (g.Lod[i] != l) continue;
				Put(buf, ref o, g.T[i], g.C[i]); lo = lo.Min(g.T[i].Origin); hi = hi.Max(g.T[i].Origin);
			}
			var box = Round(lo, hi, g.M, g.Big);
			// the shadow: the same model, drawn at an automatic level that is off by some centimetres, less than a point of the shadow map (Lean).
			// (From the model one level coarser a bush shaded itself in other places than before: seen from 40 m)
			foreach (int q in stackalloc[] { l, l + L })
			{
				if (g.Nodes[q] == null)
				{
					g.Nodes[q] = new MultiMeshInstance3D
					{
						Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, Mesh = g.M.Lods[l] },
						CastShadow = q < L ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.ShadowsOnly,
						Visible = q < L || Shades(g.Cell),
					};
					AddChild(g.Nodes[q]);
				}
				g.Nodes[q].CustomAabb = box; g.Nodes[q].Multimesh.InstanceCount = counts[l]; RenderingServer.MultimeshSetBuffer(g.Nodes[q].Multimesh.GetRid(), buf.AsSpan(0, counts[l] * 20));
			}
		}
	}
}
