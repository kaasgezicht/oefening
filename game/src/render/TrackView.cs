using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Draws the track (the web version's buildTrackMesh, js/track.js): ballast bed with shoulders, timber sleepers (bevelled), flat-bottom
// rails with a real profile (foot, web, rounded head), the tunnel lining, and a masonry viaduct where a piece runs on a bridge.
// Each piece has two meshes built on worker threads: near (everything) and far (ballast and two rail strips), switched by distance.
// Material per vertex: COLOR.rgb base colour (as on screen), COLOR.a material (0 ballast, 0.25 sleeper, 0.5 rail, 0.75 masonry, 1 lining).
public partial class TrackView : Node3D
{
	TrackNet net;
	ShaderMaterial mat;
	readonly Dictionary<int, (MeshInstance3D near, MeshInstance3D far, Node3D st, int ver)> shown = new();
	readonly Dictionary<int, int> versions = new();
	public float NearEnd = 450f;
	public int Shown => shown.Count;
	public string ShownIds => string.Join(",", shown.Keys);

	public void Init(TrackNet n)
	{
		net = n; mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/track.gdshader") };
		net.Changed += Sync; Sync();
	}

	public static int Hash(Seg s) => HashCode.Combine(s.X0, s.Z0, s.H0, s.K, s.L, s.Y0, s.Y1, s.Prof == null ? 0 : s.Prof.Sum()) ^ (s.Spans?.Count ?? 0) * 7919 ^ (s.Pend ? 1 : 0) ^ (s.Spans == null ? 0 : s.Spans.Sum(x => x.Style * 31 + (int)x.Type + (int)(x.H * 8) * 131 + (int)(x.W * 8) * 1031) + (int)(s.Spans.Sum(x => x.T0 * 3 + x.T1) * 16));

	/// the other lines round a bridge: when one comes or goes its piers are placed again (none stands on track)
	int Below(Seg s)
	{
		if (s.Spans?.Any(q => q.Type == 'b') != true) return 0; int h = 0; var a = TrackGeo.Point(s, s.L / 2);
		foreach (var o in net.Segs) { if (o == s || o.A == s.A || o.A == s.B || o.B == s.A || o.B == s.B) continue; var b = TrackGeo.Point(o, o.L / 2); float r = (s.L + o.L) / 2 + 12; if ((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z) < r * r) h ^= HashCode.Combine(o.Id, o.Y0, o.Y1, o.L); }
		return h;
	}
	/// where the corners of the bridges and portals of a piece lie, added up: as shown, and as they should be now (self-test)
	static double Corners(IEnumerable<Mesh> m) => Math.Round(m.Sum(q => ((Vector3[])((ArrayMesh)q).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex]).Sum(v => (double)v.X + v.Y * 3 + v.Z * 7)), 0);
	public double ShownStructs(int id) => shown.TryGetValue(id, out var v) && v.st != null ? Corners(v.st.GetChildren().OfType<MeshInstance3D>().Where(m => m.VisibilityRangeBegin == 0).Select(m => m.Mesh)) : 0;
	public static double StructCorners(Seg s, TrackNet net) => Corners(BuildStructs(s, net, net.Segs.ToArray(), false));

	/// makes the drawn pieces match the track: new or changed pieces are built (in the background), removed ones go
	public void Sync()
	{
		var live = new HashSet<int>(); Seg[] snap = null;
		foreach (var s in net.Segs)
		{
			live.Add(s.Id); var tu = Turns(s, net); var zs = Zones(s, net); int h = Hash(s);
			foreach (var u in tu) h = HashCode.Combine(h, u.End, u.Other.Id, u.Div, u.Inner);
			var xs = Crosses(s, net); foreach (var x in xs) h = HashCode.Combine(h, x.Other.Id, x.T, x.Under);
			foreach (var z in zs) h = HashCode.Combine(h, z.Other.Id, z.End, z.Lz);
			if (net.Leans.TryGetValue(s.Id, out var lean)) foreach (float x in lean) h = HashCode.Combine(h, MathF.Round(x * 2000));
			h ^= Below(s) ^ net.GroundHash(s); if (versions.TryGetValue(s.Id, out var v) && v == h) continue;
			versions[s.Id] = h;
			var seg = s; var T = TrackGeo.T; var all = net; snap ??= net.Segs.ToArray(); var snapL = snap;
			Jobs.Run(() => (Build(seg, true, all, tu, zs, xs), Build(seg, false, all, tu, zs, xs), BuildStructs(seg, all, snapL, false), BuildStructs(seg, all, snapL, true)), r =>
			{
				if (!versions.TryGetValue(seg.Id, out var cur) || cur != h) return;   // changed again meanwhile
				if (shown.TryGetValue(seg.Id, out var old)) { old.near.QueueFree(); old.far.QueueFree(); old.st?.QueueFree(); }
				var near = new MeshInstance3D { Mesh = r.Item1, MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = NearEnd, VisibilityRangeEndMargin = 20, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled };
				var far = new MeshInstance3D { Mesh = r.Item2, MaterialOverride = mat, VisibilityRangeBegin = NearEnd, VisibilityRangeBeginMargin = 20, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
				// viaducts and portals cast shadows; in pieces, and a simpler one from StFar on (all of them together were a sixth of the picture's triangles from a mountain)
				Node3D st = null; if (r.Item3 != null) { st = new Node3D(); foreach (var (l, isFar) in new[] { (r.Item3, false), (r.Item4, true) }) foreach (var q in l) st.AddChild(new MeshInstance3D { Mesh = q, MaterialOverride = mat, VisibilityRangeBegin = isFar ? StFar : 0, VisibilityRangeEnd = isFar ? 0 : StFar }); }
				AddChild(near); AddChild(far); if (st != null) AddChild(st); shown[seg.Id] = (near, far, st, h);
			}, meshes: true);
		}
		foreach (var id in new List<int>(versions.Keys)) if (!live.Contains(id)) { versions.Remove(id); if (shown.Remove(id, out var o)) { o.near.QueueFree(); o.far.QueueFree(); o.st?.QueueFree(); } }   // (one still being made too: it must not come after all)
	}

	class Buf
	{
		public List<Vector3> V = new(), N = new(); public List<Color> C = new(); public List<Vector2> UV = new(); public List<int> I = new();
		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col, Vector2 uva, Vector2 uvc)
		{
			int o = V.Count; V.Add(a); V.Add(b); V.Add(c); V.Add(d);
			for (int k = 0; k < 4; k++) { N.Add(n); C.Add(col); }
			UV.Add(uva); UV.Add(new Vector2(uvc.X, uva.Y)); UV.Add(uvc); UV.Add(new Vector2(uva.X, uvc.Y));
			I.Add(o); I.Add(o + 2); I.Add(o + 1); I.Add(o); I.Add(o + 3); I.Add(o + 2);
		}
		/// a quad with its own UV per corner
		public void Quad4(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
		{
			int o = V.Count; V.Add(a); V.Add(b); V.Add(c); V.Add(d);
			for (int k = 0; k < 4; k++) { N.Add(n); C.Add(col); }
			UV.Add(ua); UV.Add(ub); UV.Add(uc); UV.Add(ud);
			I.Add(o); I.Add(o + 2); I.Add(o + 1); I.Add(o); I.Add(o + 3); I.Add(o + 2);
		}
		/// a strip between two cross-sections with per-vertex normals (smooth shading round a profile)
		public void Strip(Vector3[] a, Vector3[] b, Vector3[] na, Vector3[] nb, Color col, float ta, float tb)
		{
			int o = V.Count;
			for (int k = 0; k < a.Length; k++) { V.Add(a[k]); N.Add(na[k]); C.Add(col); UV.Add(new Vector2(k, ta)); }
			for (int k = 0; k < b.Length; k++) { V.Add(b[k]); N.Add(nb[k]); C.Add(col); UV.Add(new Vector2(k, tb)); }
			int m = a.Length;
			for (int k = 0; k < m - 1; k++) { I.Add(o + k); I.Add(o + m + k + 1); I.Add(o + k + 1); I.Add(o + k); I.Add(o + m + k); I.Add(o + m + k + 1); }
		}
		/// in pieces of about `size` metres (a viaduct of a kilometre was drawn from end to end)
		public List<ArrayMesh> Pieces(float size)
		{
			var by = new SortedDictionary<(int, int), Buf>(); var map = new Dictionary<((int, int), int), int>();
			for (int t = 0; t + 2 < I.Count; t += 3)
			{
				var c = (V[I[t]] + V[I[t + 1]] + V[I[t + 2]]) / 3; var k = ((int)MathF.Floor(c.X / size), (int)MathF.Floor(c.Z / size)); if (!by.TryGetValue(k, out var b)) by[k] = b = new Buf();
				for (int q = 0; q < 3; q++) { int o = I[t + q]; if (!map.TryGetValue((k, o), out int n)) { map[(k, o)] = n = b.V.Count; b.V.Add(V[o]); b.N.Add(N[o]); b.C.Add(C[o]); b.UV.Add(UV[o]); } b.I.Add(n); }
			}
			return by.Values.Select(b => b.Mesh()).ToList();
		}
		public ArrayMesh Mesh()
		{
			var arr = new Godot.Collections.Array(); arr.Resize((int)Godot.Mesh.ArrayType.Max);
			arr[(int)Godot.Mesh.ArrayType.Vertex] = V.ToArray(); arr[(int)Godot.Mesh.ArrayType.Normal] = N.ToArray();
			arr[(int)Godot.Mesh.ArrayType.Color] = C.ToArray(); arr[(int)Godot.Mesh.ArrayType.TexUV] = UV.ToArray(); arr[(int)Godot.Mesh.ArrayType.Index] = I.ToArray();
			var m = new ArrayMesh(); if (V.Count > 0) m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr); return m;
		}
	}

	struct Q { public float t, x, z, h, y, lean; }
	static Q At(Seg s, float t) { var p = TrackGeo.Point(s, t); return new Q { t = t, x = p.x, z = p.z, h = p.h, y = TrackGeo.Y(s, t) }; }
	static Vector3 Wp(Q q, float la, float dy) => new(q.x - MathF.Sin(q.h) * la, q.y + dy, q.z + MathF.Cos(q.h) * la);
	/// a point on the rails or sleepers, which lean with the track; ballast: it is raised under the outer rail and runs out to its foot
	static Vector3 Wl(Q q, float la, float dy) => Wp(q, la + q.lean * dy, dy + TrackNet.LeanUp(q.lean, la));
	static Vector3 Wb(Q q, float la, float dy) => Wp(q, la, dy + Math.Max(0, TrackNet.LeanUp(q.lean, la)) * Math.Clamp((2.7f - MathF.Abs(la)) / 0.7f, 0, 1));
	static Vector3 Lat(Q q, float e) => new(-MathF.Sin(q.h) * e, 0, MathF.Cos(q.h) * e);
	static Color Col(float r, float g, float b, float m) => new(r, g, b, m);

	// cross-sections (lateral offset, height below the rail top)
	static readonly Vector2[] Ballast = { new(-2.7f, -0.8f), new(-2.0f, -0.42f), new(-1.75f, -0.36f), new(1.75f, -0.36f), new(2.0f, -0.42f), new(2.7f, -0.8f) };
	// the formation's earth shoulders below the ballast, reaching down into the ground (hides the coarse terrain grid)
	static readonly Vector2[] SkirtL = { new(-4.2f, -2.9f), new(-2.7f, -0.8f) }, SkirtR = { new(2.7f, -0.8f), new(4.2f, -2.9f) };
	static readonly Vector2[] Rail =   // flat-bottom rail, left to right round the top
	{
		new(-0.068f, -0.172f), new(-0.068f, -0.160f), new(-0.012f, -0.140f), new(-0.009f, -0.050f), new(-0.034f, -0.038f), new(-0.036f, -0.012f),
		new(-0.026f, -0.001f), new(0f, 0.002f), new(0.026f, -0.001f), new(0.036f, -0.012f), new(0.034f, -0.038f), new(0.009f, -0.050f),
		new(0.012f, -0.140f), new(0.068f, -0.160f), new(0.068f, -0.172f),
	};

	// ---- turnouts: a branch piece leaving a junction. Its inner rail's first BladeL metres are the switch blade (drawn by SignalView,
	// open or closed with the points); under the turnout the through piece carries long timbers reaching under the diverging track,
	// and the diverging piece has no sleepers of its own there.
	public const float BladeL = 6f, BladeOpen = 0.12f;
	public sealed class Turn { public int End; public Seg Other; public bool Div; public int Inner; public float Lz; }
	public static float FromNode(Seg s, int end, float t) => end == 0 ? t : s.L - t;
	public static float AtD(Seg s, int end, float d) => end == 0 ? d : s.L - d;

	/// the turnouts a piece starts or ends in (main thread: reads the junctions)
	public static List<Turn> Turns(Seg s, TrackNet net)
	{
		var r = new List<Turn>();
		for (int end = 0; end < 2; end++)
		{
			int nid = end == 0 ? s.A : s.B; var J = net.Junction(nid); if (J == null || J.Trunk == s) continue;
			var other = J.Branches[0] == s ? J.Branches[1] : J.Branches[0];
			float trunkBack = TrackGeo.WrapPi(TrackNet.LeaveDir(J.Trunk, nid) + MathF.PI);
			// how far a branch has moved off the trunk's straight line 8 m on (both usually leave the node in the same direction)
			var nd = net.Node(nid); float tx = MathF.Cos(trunkBack), tz = MathF.Sin(trunkBack);
			float dev(Seg b) { float d8 = Math.Min(8, b.L); var p8 = TrackGeo.Point(b, b.A == nid ? d8 : b.L - d8); return MathF.Abs((p8.x - nd.X) * tz - (p8.z - nd.Z) * tx); }
			int oend = other.A == nid ? 0 : 1;
			float dd = Math.Min(8, Math.Min(s.L, other.L));
			var q = At(s, AtD(s, end, dd)); var po = TrackGeo.Point(other, AtD(other, oend, dd));
			var lat = Lat(q, 1); int inner = lat.X * (po.x - q.x) + lat.Z * (po.z - q.z) >= 0 ? 1 : -1;
			float lz = 0; for (float d = 0; d <= Math.Min(s.L, 30); d += 0.5f) { var p = TrackGeo.Point(s, AtD(s, end, d)); lz = d; if (TrackGeo.Nearest(other, p.x, p.z).d > 2.8f) break; }
			r.Add(new Turn { End = end, Other = other, Div = dev(s) > dev(other), Inner = inner, Lz = lz });
		}
		return r;
	}

	/// the long-timber areas of the turnouts near a piece (the through pieces, their node end and Lz), for pieces other than those
	public static List<Turn> Zones(Seg s, TrackNet net)
	{
		var r = new List<Turn>(); var na = net.Node(s.A); var nb = net.Node(s.B);
		foreach (var n in net.Junctions())
		{
			bool close = (na != null && (na.X - n.X) * (na.X - n.X) + (na.Z - n.Z) * (na.Z - n.Z) < 1600) || (nb != null && (nb.X - n.X) * (nb.X - n.X) + (nb.Z - n.Z) * (nb.Z - n.Z) < 1600);
			if (!close) continue;
			foreach (var b in net.Junction(n.Id).Branches)
			{
				if (b == s) continue; int end = b.A == n.Id ? 0 : 1;
				var u = Turns(b, net).Find(x => x.End == end); if (u != null && !u.Div) r.Add(new Turn { End = end, Other = b, Lz = u.Lz });
			}
		}
		return r;
	}

	/// a place where this piece crosses another at its height. Under: the other's timbers carry it. Cut: the gaps in its rails, by side
	public sealed class Cross { public Seg Other; public float T, Sin, Bed; public bool Under; public List<(int side, float t, float r)> Cut = new(); }
	public static List<Cross> Crosses(Seg s, TrackNet net)
	{
		var r = new List<Cross>();
		foreach (var d in net.DiamondsOn(s.Id))
		{
			var o = d.Other(s); float t = d.T(s), sin = MathF.Sin(d.Angle), g = TrackGeo.Gauge / 2 + 0.036f; var x = new Cross { Other = o, T = t, Sin = sin, Bed = 2.9f / sin + 1, Under = s == d.B };
			// where the middle of each of its rails comes over the middle of each of the other's
			foreach (int side in new[] { -1, 1 })
			{
				(float side, float d) At(float u) { var q = TrackGeo.Point(s, u); float px = q.x - MathF.Sin(q.h) * side * g, pz = q.z + MathF.Cos(q.h) * side * g; var (w, e) = TrackGeo.Nearest(o, px, pz); var p = TrackGeo.Point(o, w); return ((px - p.x) * -MathF.Sin(p.h) + (pz - p.z) * MathF.Cos(p.h), e); }
				foreach (float lat in new[] { -g, g }) { float a = t - x.Bed, b = t + x.Bed; if (At(a).side < lat == At(b).side < lat) continue; bool low = At(a).side < lat; for (int k = 0; k < 16; k++) { float m = (a + b) / 2; if (At(m).side < lat == low) a = m; else b = m; } x.Cut.Add((side, (a + b) / 2, (x.Under ? 0.045f : 0.02f) / sin)); }
			}
			r.Add(x);
		}
		return r;
	}
	/// what is left of a rail between two places once the gaps are out (the rail that lies under the other's carries on up to it)
	static List<(float, float)> Uncut(List<Cross> xs, int side, float t0, float t1, float off = 0)
	{
		var l = new List<(float a, float b)> { (t0, t1) };
		foreach (var x in xs) foreach (var c in x.Cut) if (c.side == side && (x.Under || off != 0)) { float r = c.r + MathF.Abs(off) * 0.9f / x.Sin; l = l.SelectMany(q => new[] { (q.a, Math.Min(q.b, c.t - r)), (Math.Max(q.a, c.t + r), q.b) }).Where(q => q.Item2 - q.Item1 > 0.01f).ToList(); }
		return l;
	}

	static ArrayMesh Build(Seg s, bool near, TrackNet net, List<Turn> tu = null, List<Turn> zones = null, List<Cross> xs = null)
	{
		var B = new Buf(); tu ??= new(); xs ??= new(); List<(float t0, float t1, int side, float d0, float d1)> walls = null; net?.Walls.TryGetValue(s.Id, out walls); var lean = net?.Leans.GetValueOrDefault(s.Id); Q Lies(float t) { var q = At(s, t); q.lean = TrackNet.LeanAt(lean, s.L, t); return q; }
		float step = Math.Min(near ? 1.5f : 6f, MathF.Abs(s.K) > 1e-7f ? (near ? 0.05f : 0.12f) / MathF.Abs(s.K) : 6f);
		int cnt = Math.Max(1, (int)MathF.Ceiling(s.L / step));
		var st = new Q[cnt + 1]; for (int i = 0; i <= cnt; i++) st[i] = Lies(s.L * i / cnt);
		var ballastC = Col(0.66f, 0.62f, 0.56f, 0f); var railC = Col(0.42f, 0.33f, 0.27f, 0.5f); var sleeperC = Col(0.40f, 0.30f, 0.22f, 0.25f);
		var lineC = Col(0.62f, 0.58f, 0.52f, 1f); var earthC = Col(0.50f, 0.42f, 0.31f, 0.06f);
		// lateral normals of a cross-section, smooth: from the neighbouring points
		Vector3[] Normals(Q q, Vector2[] prof, float off)
		{
			var n = new Vector3[prof.Length];
			for (int k = 0; k < prof.Length; k++)
			{
				var a = prof[Math.Max(0, k - 1)]; var b = prof[Math.Min(prof.Length - 1, k + 1)];
				float dl = b.X - a.X, dy = b.Y - a.Y, l = MathF.Sqrt(dl * dl + dy * dy);
				float nl = -dy / l, ny = dl / l;   // (lateral, up), rotated left of the direction of travel
				n[k] = (Lat(q, nl) + new Vector3(0, ny, 0)).Normalized();
			}
			return n;
		}
		Vector3[] Section(Q q, Vector2[] prof, float off) { var p = new Vector3[prof.Length]; for (int k = 0; k < prof.Length; k++) p[k] = Wp(q, off + prof[k].X, prof[k].Y); return p; }
		Vector3[] Rails(Q q, float off) { var p = new Vector3[Rail.Length]; for (int k = 0; k < p.Length; k++) p[k] = Wl(q, off + Rail[k].X, Rail[k].Y); return p; }
		Vector3[] Bed(Q q, Vector2[] prof) { var p = new Vector3[prof.Length]; for (int k = 0; k < p.Length; k++) p[k] = Wb(q, prof[k].X, prof[k].Y); return p; }
		for (int i = 0; i < cnt; i++)
		{
			var a = st[i]; var b = st[i + 1]; var sp = TrackGeo.SpanAt(s.Spans, (a.t + b.t) / 2); bool inT = sp != null && sp.Type == 't', onB = sp != null && sp.Type == 'b';
			// ballast (on a bridge: only the top between the parapets)
			var bp = onB ? new[] { new Vector2(-2.3f, -0.36f), new Vector2(2.3f, -0.36f) } : Ballast;
			Vector3[] Low(Q q) { var p = Bed(q, bp); foreach (var x in xs) if (x.Under) for (int k = 0; k < p.Length; k++) p[k].Y -= 0.03f * Math.Clamp((x.Bed + 2 - MathF.Abs(q.t - x.T)) / 2, 0, 1); return p; }   // (one of the two beds a little lower: else they flicker)
			B.Strip(Low(a), Low(b), Normals(a, bp, 0), Normals(b, bp, 0), ballastC, a.t * 0.5f, b.t * 0.5f);
			if (!onB && !inT) foreach (var sk in new[] { SkirtL, SkirtR }) if (walls == null || !walls.Exists(w => w.side == (sk == SkirtL ? -1 : 1) && (a.t + b.t) / 2 > w.t0 && (a.t + b.t) / 2 < w.t1))
					B.Strip(Section(a, sk, 0), Section(b, sk, 0), Normals(a, sk, 0), Normals(b, sk, 0), earthC, a.t * 0.5f, b.t * 0.5f);
			// rails
			foreach (int side in new[] { -1, 1 })
			{
				float c = side * (TrackGeo.Gauge / 2 + 0.036f);
				if (tu.Exists(u => u.Inner == side && FromNode(s, u.End, (a.t + b.t) / 2) < BladeL)) continue;   // the switch blade: SignalView
				if (near && xs.Count > 0 && xs.Exists(x => b.t > x.T - x.Bed && a.t < x.T + x.Bed)) { foreach (var (t0, t1) in Uncut(xs, side, a.t, b.t)) { var (qa, qb) = (Lies(t0), Lies(t1)); B.Strip(Rails(qa, c), Rails(qb, c), Normals(qa, Rail, c), Normals(qb, Rail, c), railC, t0, t1); } }
				else if (near) B.Strip(Rails(a, c), Rails(b, c), Normals(a, Rail, c), Normals(b, Rail, c), railC, a.t, b.t);
				else B.Quad(Wl(a, c - 0.05f, 0), Wl(b, c - 0.05f, 0), Wl(b, c + 0.05f, 0), Wl(a, c + 0.05f, 0), Vector3.Up, railC, new Vector2(0, a.t), new Vector2(1, b.t));
			}
			if (inT && near)
			{
				B.Quad4(Wp(a, -3.25f, -0.82f), Wp(a, 3.25f, -0.82f), Wp(b, 3.25f, -0.82f), Wp(b, -3.25f, -0.82f), Vector3.Up, earthC, new Vector2(0, a.t), new Vector2(6.5f, a.t), new Vector2(6.5f, b.t), new Vector2(0, b.t));
				// the tunnel tube: a horseshoe lining facing inwards, walls down to the floor, the floor beside the ballast
				const int seg = 16;
				for (int k = 0; k < seg; k++)
				{
					float a0 = -0.25f + (Mathf.Pi + 0.5f) * k / seg, a1 = -0.25f + (Mathf.Pi + 0.5f) * (k + 1) / seg, am = (a0 + a1) / 2;
					Vector3 P(Q q, float an) => Wp(q, MathF.Cos(an) * TrackGeo.TunR, TrackGeo.TunCy + MathF.Sin(an) * TrackGeo.TunR);
					var nm = new Vector3(MathF.Sin(a.h) * MathF.Cos(am), -MathF.Sin(am), -MathF.Cos(a.h) * MathF.Cos(am));
					B.Quad(P(a, a1), P(a, a0), P(b, a0), P(b, a1), nm, lineC, new Vector2(k / (float)seg * 6, a.t * 0.3f), new Vector2((k + 1) / (float)seg * 6, b.t * 0.3f));
				}
				foreach (int e in new[] { -1, 1 })
				{
					float x = e * MathF.Cos(-0.25f) * TrackGeo.TunR, yt = TrackGeo.TunCy + MathF.Sin(-0.25f) * TrackGeo.TunR;
					if (e < 0) B.Quad(Wp(a, x, yt), Wp(a, x, -1.45f), Wp(b, x, -1.45f), Wp(b, x, yt), Lat(a, -e), lineC, new Vector2(0, a.t * 0.3f), new Vector2(1, b.t * 0.3f));
					else B.Quad(Wp(b, x, yt), Wp(b, x, -1.45f), Wp(a, x, -1.45f), Wp(a, x, yt), Lat(a, -e), lineC, new Vector2(0, a.t * 0.3f), new Vector2(1, b.t * 0.3f));
				}
			}
		}
		// check rails: a short rail beside each running rail where the other line crosses, so that the wheels find their way over the gaps
		if (near) foreach (var x in xs) foreach (int side in new[] { -1, 1 })
				{
					float c = side * (TrackGeo.Gauge / 2 - 0.10f), len = MathF.Min(x.Bed, 0.9f / x.Sin + 1.6f); var cut = Uncut(xs, side, Math.Max(0, x.T - len), Math.Min(s.L, x.T + len), -0.136f);
					foreach (var (t0, t1) in cut) for (float t = t0; t < t1 - 0.01f; t += 1.5f) { var (qa, qb) = (Lies(t), Lies(Math.Min(t1, t + 1.5f))); B.Strip(Rails(qa, c), Rails(qb, c), Normals(qa, Rail, c), Normals(qb, Rail, c), railC, t, t + 1.5f); }
				}
		if (near)
		{
			// sleepers every 0.62 m: bevelled timber blocks
			for (float t = 0.31f; t < s.L; t += 0.62f)
			{
				var q = Lies(t); float fx = MathF.Cos(q.h), fz = MathF.Sin(q.h);
				Vector3 A(float la, float dy, float f) { var w = Wl(q, la, dy); return new Vector3(w.X + fx * f, w.Y, w.Z + fz * f); }
				const float top = -0.17f, bot = -0.36f, hl = 1.3f, hw = 0.12f, bv = 0.025f;
				float hm = hl, hp = hl; bool skip = false;   // half-lengths to the − and + side (turnout timbers are longer)
				foreach (var u in tu)
				{
					float d = FromNode(s, u.End, t); if (d >= u.Lz) continue;
					if (u.Div) continue;
					float ext = Math.Min(3.2f, TrackGeo.Nearest(u.Other, q.x, q.z).d); if (u.Inner > 0) hp = hl + ext; else hm = hl + ext;
				}
				if (zones != null) foreach (var z in zones)
					{
						var (zt, zd) = TrackGeo.Nearest(z.Other, q.x, q.z); float dn = FromNode(z.Other, z.End, zt);
						if (dn > -0.3f && dn < z.Lz && zd < 3.4f) { skip = true; break; }   // under a turnout's long timbers
					}
				var lat0 = Lat(q, 1); foreach (var x in xs) { var (w, d) = TrackGeo.Nearest(x.Other, q.x, q.z); if (MathF.Abs(t - x.T) > x.Bed + 3) continue; if (x.Under) skip |= d < 2.75f; else if (x.Sin > 0.6f) { if (d < 1.7f) hm = hp = MathF.Max(hm, 2.6f); } else if (d < 2.75f) { var o = TrackGeo.Point(x.Other, w); if (lat0.X * (o.x - q.x) + lat0.Z * (o.z - q.z) > 0) hp = MathF.Max(hp, d + 1.4f); else hm = MathF.Max(hm, d + 1.4f); } }
				if (skip) continue;
				var fwd = new Vector3(fx, 0, fz); var lat = Lat(q, 1);
				B.Quad(A(-hm + bv, top, -hw + bv), A(-hm + bv, top, hw - bv), A(hp - bv, top, hw - bv), A(hp - bv, top, -hw + bv), Vector3.Up, sleeperC, new Vector2(0, 0), new Vector2(1, 0.2f));
				foreach (int f in new[] { -1, 1 })
				{
					var nb = (fwd * f + Vector3.Up).Normalized(); var ns = fwd * f;
					if (f > 0)
					{
						B.Quad(A(-hm + bv, top, hw - bv), A(-hm, top - bv, hw), A(hp, top - bv, hw), A(hp - bv, top, hw - bv), nb, sleeperC, Vector2.Zero, new Vector2(1, 0.05f));
						B.Quad(A(-hm, top - bv, hw), A(-hm, bot, hw), A(hp, bot, hw), A(hp, top - bv, hw), ns, sleeperC, Vector2.Zero, new Vector2(1, 0.1f));
					}
					else
					{
						B.Quad(A(hp - bv, top, -hw + bv), A(hp, top - bv, -hw), A(-hm, top - bv, -hw), A(-hm + bv, top, -hw + bv), nb, sleeperC, Vector2.Zero, new Vector2(1, 0.05f));
						B.Quad(A(hp, top - bv, -hw), A(hp, bot, -hw), A(-hm, bot, -hw), A(-hm, top - bv, -hw), ns, sleeperC, Vector2.Zero, new Vector2(1, 0.1f));
					}
					// ends
					var ne = lat * -f;
					float la = f > 0 ? -hm : hp;
					B.Quad(A(la, top - bv, -hw), A(la, top - bv, hw), A(la, bot, hw), A(la, bot, -hw), (lat * (f > 0 ? 1 : -1)).Normalized(), sleeperC, Vector2.Zero, new Vector2(0.2f, 0.1f));
				}
			}
		}
		return B.Mesh();
	}

	/// the structures of a piece (viaducts, tunnel portals): their own mesh, so they can cast shadows while the bed does not
	/// triangles of a piece's bridges and portals, near or far (self-test)
	public static int StructTris(Seg s, TrackNet net, bool far) => BuildStructs(s, net, net.Segs.ToArray(), far)?.Sum(m => m.SurfaceGetArrayIndexLen(0) / 3) ?? 0;
	static List<ArrayMesh> BuildStructs(Seg s, TrackNet net, Seg[] all, bool far)
	{
		var B = new Buf();
		if (s.Spans != null) foreach (var sp in s.Spans)
			{
				if (sp.Type == 'b') Bridge(B, s, sp, all, far);
				if (sp.Type == 't')
				{
					// a portal where the tube meets daylight (not where the tunnel runs on into the next piece)
					foreach (var p in net.Portals) if (p.Seg == s.Id && p.T >= sp.T0 - 0.01f && p.T <= sp.T1 + 0.01f && MathF.Abs(p.T - (p.Out > 0 ? sp.T1 : sp.T0)) < 0.02f) Portal(B, s, p, !far);
				}
			}
		if (net.Walls.TryGetValue(s.Id, out var ws)) foreach (var w in ws) Wall(B, s, w.t0, w.t1, w.side, w.d0, w.d1);
		return B.V.Count > 0 ? B.Pieces(128) : null;
	}

	/// a tunnel portal: a stone face across the track with the horseshoe opening, a ring of lighter voussoirs round it,
	/// a coping on top and short returns into the hill. out = +1 if daylight lies ahead along the piece, -1 behind.
	static void Portal(Buf B, Seg s, Portal pt, bool near)
	{
		float t = pt.T; int out_ = pt.Out; var earthC = Col(0.50f, 0.42f, 0.31f, 0.06f);
		var q = At(s, t); var fwd = new Vector3(MathF.Cos(q.h), 0, MathF.Sin(q.h)) * out_;
		var stone = Col(0.66f, 0.60f, 0.52f, 0.75f); var ring = Col(0.80f, 0.74f, 0.64f, 0.75f); var cap = Col(0.58f, 0.54f, 0.48f, 0.75f);
		float R = TrackGeo.TunR, cy = TrackGeo.TunCy, yb = -1.45f, W = Trein.Portal.Half, top = Trein.Portal.Top;
		Vector3 P(float la, float y, float f = 0) => Wp(q, la * out_, y) + fwd * f;   // looking from outside, la grows to the right
		// the opening's outline (right wall foot → round the arch → left wall foot) and the voussoir ring outside it
		int n = near ? 18 : 8; var inner = new List<Vector2>(); var mid = new List<Vector2>();
		float a0 = -0.25f, xr = MathF.Cos(a0) * R, yt = cy + MathF.Sin(a0) * R;
		inner.Add(new(xr, yb)); mid.Add(new(xr + 0.55f, yb));
		for (int k = 0; k <= n; k++)
		{
			float an = a0 + (Mathf.Pi - 2 * a0) * k / n;
			inner.Add(new(MathF.Cos(an) * R, cy + MathF.Sin(an) * R)); mid.Add(new(MathF.Cos(an) * (R + 0.6f), cy + MathF.Sin(an) * (R + 0.6f)));
		}
		inner.Add(new(-xr, yb)); mid.Add(new(-xr - 0.55f, yb));
		// the outer rectangle: each ring point pushed out from the arch centre to the face's edge, corners added where it turns
		var outer = new List<Vector2>(); var mid2 = new List<Vector2>();
		Vector2 Hit(Vector2 p)
		{
			var d = p - new Vector2(0, cy); float k = d.X != 0 ? (d.X > 0 ? pt.WR : pt.WL) / MathF.Abs(d.X) : 1e9f;
			if (d.Y > 0) k = Math.Min(k, (top - cy) / d.Y); else if (d.Y < 0) k = Math.Min(k, (cy - yb) / -d.Y);
			var h = new Vector2(0, cy) + d * k; return new(Math.Clamp(h.X, -pt.WL, pt.WR), Math.Clamp(h.Y, yb, top));
		}
		for (int k = 0; k < mid.Count; k++)
		{
			var h = k == 0 ? new Vector2(pt.WR, yb) : k == mid.Count - 1 ? new Vector2(-pt.WL, yb) : Hit(mid[k]);
			if (outer.Count > 0)
			{
				var pv = outer[^1];
				if (pv.X >= pt.WR - 1e-3f && h.Y >= top - 1e-3f && pv.Y < top - 1e-3f) { outer.Add(new(pt.WR, top)); mid2.Add(mid[k - 1]); }
				if (pv.Y >= top - 1e-3f && h.X <= -pt.WL + 1e-3f && pv.X > -pt.WL + 1e-3f) { outer.Add(new(-pt.WL, top)); mid2.Add(mid[k - 1]); }
			}
			outer.Add(h); mid2.Add(mid[k]);
		}
		Vector2 U(Vector2 p) => new(p.X, 0);
		for (int k = 0; k + 1 < inner.Count; k++)
			B.Quad4(P(inner[k].X, inner[k].Y), P(mid[k].X, mid[k].Y), P(mid[k + 1].X, mid[k + 1].Y), P(inner[k + 1].X, inner[k + 1].Y), fwd, ring,
				U(inner[k]), U(mid[k]), U(mid[k + 1]), U(inner[k + 1]));
		for (int k = 0; k + 1 < outer.Count; k++)
			B.Quad4(P(mid2[k].X, mid2[k].Y), P(outer[k].X, outer[k].Y), P(outer[k + 1].X, outer[k + 1].Y), P(mid2[k + 1].X, mid2[k + 1].Y), fwd, stone,
				U(mid2[k]), U(outer[k]), U(outer[k + 1]), U(mid2[k + 1]));
		// the arch's reveal: the lining's thickness seen in the opening
		for (int k = 0; k + 1 < inner.Count; k++)
		{
			var a = inner[k]; var b = inner[k + 1]; var nrm = -(new Vector2(a.X + b.X, a.Y + b.Y) / 2 - new Vector2(0, cy)).Normalized();
			var nw = Lat(q, nrm.X * out_) + new Vector3(0, nrm.Y, 0);
			B.Quad4(P(a.X, a.Y), P(b.X, b.Y), P(b.X, b.Y, -0.7f), P(a.X, a.Y, -0.7f), nw, ring, new(a.X, 0), new(b.X, 0), new(b.X, 0.7f), new(a.X, 0.7f));
		}
		// the block behind the face: sides, a roof as far back as the ground is left out (earth, with a stone coping in front)
		float bk = -pt.Back - 0.4f, wl = -pt.WL, wr = pt.WR, c0 = top, c1 = Trein.Portal.Cap, cf = 0.2f, cl = wl - 0.25f, cr = wr + 0.25f;
		foreach (int e in new[] { -1, 1 }) { float x = e < 0 ? wl : wr; B.Quad4(P(x, yb), P(x, top), P(x, top, -1.2f), P(x, yb, -1.2f), Lat(q, e * out_), stone, new(0, 0), new(0, 0), new(1.2f, 0), new(1.2f, 0)); B.Quad4(P(x, yb, -1.2f), P(x, pt.Roof, -1.2f), P(x, pt.Roof, bk), P(x, yb, bk), Lat(q, e * out_), stone, new(1.2f, 0), new(1.2f, 0), new(-bk, 0), new(-bk, 0)); }
		float rf = pt.Roof, cn = Trein.Portal.Crown + 0.05f; B.Quad4(P(wl, rf, -1.4f), P(wr, rf, -1.4f), P(wr, rf, bk), P(wl, rf, bk), Vector3.Up, earthC, new(wl, 0), new(wr, 0), new(wr, -bk), new(wl, -bk));
		B.Quad4(P(wl, cn, bk), P(wr, cn, bk), P(wr, rf, bk), P(wl, rf, bk), -fwd, stone, new(wl, 0), new(wr, 0), new(wr, 0), new(wl, 0));
		B.Quad4(P(cl, c0, cf), P(cr, c0, cf), P(cr, c1, cf), P(cl, c1, cf), fwd, cap, new(cl, 0), new(cr, 0), new(cr, 0), new(cl, 0));
		B.Quad4(P(cl, c1, cf), P(cr, c1, cf), P(cr, c1, -1.4f), P(cl, c1, -1.4f), Vector3.Up, cap, new(cl, 0), new(cr, 0), new(cr, 1.6f), new(cl, 1.6f));
		B.Quad4(P(cl, c0, -1.4f), P(cr, c0, -1.4f), P(cr, c0, cf), P(cl, c0, cf), Vector3.Down, cap, new(cl, 0), new(cr, 0), new(cr, 1.6f), new(cl, 1.6f));
		foreach (int e in new[] { -1, 1 }) { float x = e < 0 ? cl : cr; B.Quad4(P(x, c0, cf), P(x, c1, cf), P(x, c1, -1.4f), P(x, c0, -1.4f), Lat(q, e * out_), cap, new(0, 0), new(0, 0), new(1.6f, 0), new(1.6f, 0)); }
		// from afar the lining is not drawn: the opening is just dark
		if (!near) B.Quad4(P(-xr, yb, -0.7f), P(xr, yb, -0.7f), P(xr, cy + R, -0.7f), P(-xr, cy + R, -0.7f), fwd, Col(0.03f, 0.03f, 0.03f, 0.75f), new(-xr, 0), new(xr, 0), new(xr, 0), new(-xr, 0));
		// in front: a floor as far as the ground is left out, and on both sides a wing wall that follows the slope beside it down
		float F = pt.Front, fl = Trein.Portal.Floor; if (F < 0.5f) return;
		B.Quad4(P(wl, fl, -2), P(wr, fl, -2), P(wr, fl, F + 0.3f), P(wl, fl, F + 0.3f), Vector3.Up, earthC, new(wl, 0), new(wr, 0), new(wr, F), new(wl, F));
		foreach (int e in new[] { -1, 1 })
		{
			var h = e < 0 ? pt.HL : pt.HR; float x = e < 0 ? wl : wr, xo = x + e * 0.5f; var inw = Lat(q, -e * out_); var hs = new float[5]; for (int k = 0; k < 5; k++) hs[k] = h[k] < fl + 0.25f ? fl - 0.3f : Math.Min(h[k] + 0.35f, k == 0 ? top : c1 + 3); if (hs.Max() < fl + 0.3f) continue;
			for (int k = 0; k < 4; k++)
			{
				float f0 = F * k / 4, f1 = F * (k + 1) / 4, a = hs[k], b = hs[k + 1]; if (a < fl && b < fl) continue;
				B.Quad4(P(x, yb, f0), P(x, yb, f1), P(x, b, f1), P(x, a, f0), inw, stone, new(f0, 0), new(f1, 0), new(f1, 0), new(f0, 0));
				B.Quad4(P(x, a, f0), P(x, b, f1), P(xo, b, f1), P(xo, a, f0), Vector3.Up, cap, new(f0, 0), new(f1, 0), new(f1, 0.5f), new(f0, 0.5f));
				B.Quad4(P(xo, yb, f1), P(xo, yb, f0), P(xo, a, f0), P(xo, b, f1), -inw, stone, new(f1, 0), new(f0, 0), new(f0, 0), new(f1, 0));
			}
			if (hs[4] > fl) B.Quad4(P(x, yb, F), P(xo, yb, F), P(xo, hs[4], F), P(x, hs[4], F), fwd, stone, new(0, 0), new(0.5f, 0), new(0.5f, 0), new(0, 0));
		}
	}

	/// a retaining wall along one side of a line that stands above another one beside it
	static void Wall(Buf B, Seg s, float t0, float t1, int side, float d0, float d1)
	{
		var a = At(s, t0); var b = At(s, t1); var stone = Col(0.66f, 0.60f, 0.52f, 0.75f); var cap = Col(0.58f, 0.54f, 0.48f, 0.75f); float o = side * 2.75f, w = side * 3.15f, y = -0.62f;
		B.Quad4(Wp(a, w, -d0 - 0.7f), Wp(b, w, -d1 - 0.7f), Wp(b, w, y), Wp(a, w, y), Lat(a, side), stone, new(t0, 0), new(t1, 0), new(t1, 0), new(t0, 0));
		B.Quad4(Wp(a, o, y), Wp(a, w, y), Wp(b, w, y), Wp(b, o, y), Vector3.Up, cap, new(t0, 0), new(t0, 0.4f), new(t1, 0.4f), new(t1, 0));
		B.Quad4(Wp(b, o, y - 0.4f), Wp(b, o, y), Wp(a, o, y), Wp(a, o, y - 0.4f), Lat(a, -side), cap, new(t1, 0), new(t1, 0.4f), new(t0, 0.4f), new(t0, 0));
	}

	// ---- bridges: six styles as in the web version (Span.Style): 0 stone arch viaduct, 1 brick arch viaduct, 2 steel through truss,
	// 3 steel deck plate girders, 4 concrete box girder, 5 timber trestle. Material codes (COLOR.a): .68 steel, .75 stone, .82 brick,
	// .88 concrete, .94 timber.
	public static readonly string[] BridgeNames = { "Stone arch", "Brick arch", "Steel truss", "Plate girder", "Concrete", "Timber trestle" };
	static readonly Color StoneC = Col(0.70f, 0.64f, 0.55f, 0.75f), StoneCapC = Col(0.80f, 0.76f, 0.68f, 0.75f), BrickC = Col(0.62f, 0.33f, 0.24f, 0.82f),
		SteelC = Col(0.30f, 0.36f, 0.33f, 0.68f), ConcreteC = Col(0.72f, 0.71f, 0.68f, 0.88f), TimberC = Col(0.47f, 0.36f, 0.26f, 0.94f);

	static Vector3 Nrm(Vector3 a, Vector3 b, Vector3 c) => (b - a).Cross(c - a).Normalized();
	/// a block from 4 bottom and 4 top corners (the shader lights whichever side is seen, so the winding does not matter)
	static void Prism(Buf B, Vector3[] Bt, Vector3[] Tp, Color col, bool caps)
	{
		for (int e = 0; e < 4; e++)
		{
			var a = Bt[e]; var b = Bt[(e + 1) % 4]; var c = Tp[(e + 1) % 4]; var d = Tp[e];
			B.Quad4(a, b, c, d, Nrm(a, b, c), col, new(0, 0), new((b - a).Length(), 0), new((b - a).Length(), 0), new(0, 0));
		}
		if (caps)
		{
			B.Quad4(Tp[0], Tp[1], Tp[2], Tp[3], Nrm(Tp[0], Tp[1], Tp[2]), col, new(Tp[0].X, Tp[0].Z), new(Tp[1].X, Tp[1].Z), new(Tp[2].X, Tp[2].Z), new(Tp[3].X, Tp[3].Z));
			B.Quad4(Bt[3], Bt[2], Bt[1], Bt[0], Nrm(Bt[3], Bt[2], Bt[1]), col, Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down);
		}
	}
	static Vector3 Fw(Q q) => new(MathF.Cos(q.h), 0, MathF.Sin(q.h));
	/// a box centred on c, lined up with the track at q
	static void Box(Buf B, Vector3 c, Q q, float hl, float hw, float hh, Color col)
	{
		var f = Fw(q); var l = Lat(q, 1);
		Vector3 P(float a, float b, float d) => c + f * a * hl + l * b * hw + new Vector3(0, d * hh, 0);
		Prism(B, new[] { P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1) }, new[] { P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1) }, col, true);
	}
	/// a square bar from A to B, half-width r
	static void Bar(Buf B, Vector3 A, Vector3 Bp, float r, Color col)
	{
		var d = (Bp - A).Normalized(); var sd = new Vector3(-d.Z, 0, d.X); if (sd.Length() < 0.2f) sd = Vector3.Right; sd = sd.Normalized();
		var t = d.Cross(sd).Normalized();
		Vector3 C(Vector3 P, float a, float b) => P + (sd * a + t * b) * r;
		Prism(B, new[] { C(A, -1, -1), C(A, 1, -1), C(A, 1, 1), C(A, -1, 1) }, new[] { C(Bp, -1, -1), C(Bp, 1, -1), C(Bp, 1, 1), C(Bp, -1, 1) }, col, true);
	}
	/// a beam along the track from t0 to t1, at lateral offset la and height dy (half sizes hw, hh)
	static void Along(Buf B, Seg s, float t0, float t1, float la, float dy, float hw, float hh, Color col, float step = 2)
	{
		int n = Math.Max(1, (int)MathF.Ceiling((t1 - t0) / step));
		for (int i = 0; i < n; i++)
		{
			var a = At(s, t0 + (t1 - t0) * i / n); var b = At(s, t0 + (t1 - t0) * (i + 1) / n);
			Prism(B, new[] { Wp(a, la - hw, dy - hh), Wp(b, la - hw, dy - hh), Wp(b, la + hw, dy - hh), Wp(a, la + hw, dy - hh) },
				new[] { Wp(a, la - hw, dy + hh), Wp(b, la - hw, dy + hh), Wp(b, la + hw, dy + hh), Wp(a, la + hw, dy + hh) }, col, i == 0 || i == n - 1);
		}
	}
	/// is there other track below this point (within r metres, lower than top)? A pier would stand on it.
	static bool TrackUnder(Seg self, Seg[] all, float x, float z, float top, float r)
	{
		foreach (var o in all)
		{
			if (o.Id == self.Id) continue;
			var (t, d) = TrackGeo.Nearest(o, x, z); float tc = Math.Clamp(t, 0, o.L);
			if (t != tc) { var p = TrackGeo.Point(o, tc); d = new Vector2(x - p.x, z - p.z).Length(); }
			if (d < r && TrackGeo.Y(o, tc) < top - 0.5f) return true;
		}
		return false;
	}
	/// where a bridge crosses other track at a flat angle no pier can stand for a long way: a portal carries it there, two legs beside that track (or all of it) with a beam over the trains.
	/// The feet of the legs, the way the track below runs, and how low the beam may be; null: no room for one
	static (Vector2 a, Vector2 b, float h, float low)? Frame(Seg self, Seg[] all, Q q, float r)
	{
		float bd = r, h = 0, low = -1e9f, m0 = 1e9f, m1 = -1e9f, top = q.y - 4.5f; foreach (var o in all) { if (o.Id == self.Id) continue; var (t, d) = TrackGeo.Nearest(o, q.x, q.z); if (t >= 0 && t <= o.L && d < bd && TrackGeo.Y(o, t) < top) { bd = d; h = TrackGeo.Point(o, t).h; } }
		if (bd >= r) return null; var ax = new Vector2(-MathF.Sin(h), MathF.Cos(h)); var c = new Vector2(q.x, q.z);
		void Take(Vector2 at, float reach) { foreach (var o in all) { if (o.Id == self.Id) continue; var (t, d) = TrackGeo.Nearest(o, at.X, at.Y); if (t < 0 || t > o.L || d >= reach) continue; float y = TrackGeo.Y(o, t); if (y >= top) continue; var p = TrackGeo.Point(o, t); float u = (new Vector2(p.x, p.z) - c).Dot(ax); m0 = Math.Min(m0, u); m1 = Math.Max(m1, u); low = Math.Max(low, y + 4.4f); } }
		Take(c, r); for (int k = 0; k < 4; k++) { float a = Math.Min(m0 - LegOff, -2), b = Math.Max(m1 + LegOff, 2), w0 = m0, w1 = m1; if (b - a > 18) return null; Take(c + ax * a, LegOff - 0.1f); Take(c + ax * b, LegOff - 0.1f); if (m0 == w0 && m1 == w1) return (c + ax * a, c + ax * b, h, low); }
		return null;
	}
	const float LegOff = 4.3f;
	static void Portal(Buf B, Seg s, Seg[] all, Q q, float top, float r, float leg, Color col, Color? cap)
	{
		if (Frame(s, all, q, r) is not { } f) return; float thick = Math.Max(0.5f, leg * 1.8f), under = Math.Max(top - thick, f.low), over = Math.Min(under + thick, q.y - 0.35f); var d = new Q { h = f.h };
		foreach (var p in new[] { f.a, f.b }) { float g = Math.Min(Ground(p.X, p.Y), TrackGeo.T.SampleH(p.X, p.Y)); if (g > under) continue; Box(B, new Vector3(p.X, (g - 1.5f + under) / 2, p.Y), d, leg * 1.15f, leg, (under - g + 1.5f) / 2, col); if (under - g > 3 && leg > 0.3f) Box(B, new Vector3(p.X, g + 0.3f, p.Y), d, leg * 1.15f + 0.3f, leg + 0.3f, 0.5f, col); }
		var m = (f.a + f.b) / 2; float hw = (f.b - f.a).Length() / 2 + leg + 0.35f; Box(B, new Vector3(m.X, (under + over) / 2, m.Y), d, leg * 1.15f + 0.12f, hw, (over - under) / 2, cap ?? col);
	}
	/// is the bridge carried by a portal here, not by a pier under its middle?
	public static bool OnPortal(Seg s, Span sp, Seg[] all, float t) { var (_, half, bat) = Spans(s, sp); var q = At(s, t); return TrackUnder(s, all, q.x, q.z, q.y - 4, half + (q.y - Ground(q.x, q.z)) * bat + 1.6f); }
	/// where a bridge touches the ground: its piers and the legs of its portals (a pier that cannot stand counts where it should have been)
	public static IEnumerable<(float t, Vector2 p)> Feet(Seg s, Span sp, Seg[] all)
	{
		var (_, half, bat) = Spans(s, sp); foreach (float t in PiersOf(s, sp, all)) { var q = At(s, t); float r = half + (q.y - Ground(q.x, q.z)) * bat + 1.6f; if (TrackUnder(s, all, q.x, q.z, q.y - 4, r) && Frame(s, all, q, r) is { } f) { yield return (t, f.a); yield return (t, f.b); } else yield return (t, new(q.x, q.z)); }
	}
	/// the height of the highest other track below this point (within r metres, lower than top), or -1e9
	static float OtherBelow(Seg self, Seg[] all, float x, float z, float top, float r)
	{
		float y = -1e9f; foreach (var o in all) { if (o.Id == self.Id || (o.X0 - x) * (o.X0 - x) + (o.Z0 - z) * (o.Z0 - z) > (o.L + r) * (o.L + r)) continue; var (t, d) = TrackGeo.Nearest(o, x, z); if (t < 0 || t > o.L || d > r) continue; float v = TrackGeo.Y(o, t); if (v < top) y = Math.Max(y, v); }
		return y;
	}
	/// the ground a pier takes its shape from: over the deep sea no lower than the shelf (its foot goes on straight down), or it grew into a wall
	public static float Ground(float x, float z) => TrackGeo.T.DeepSea && TrackGeo.T.Sea is { } sea ? Math.Max(TrackGeo.T.SampleH(x, z), sea - WorldGen.ShelfDeep) : TrackGeo.T.SampleH(x, z);
	/// a pier from the ground up to top: tapered (batter), with a cap and a plinth; skipped where it would stand on track below
	static void Pier(Buf B, Seg s, Seg[] all, Q q, float top, float hw, float hl, Color col, float bat, Color? cap)
	{
		float gy = Ground(q.x, q.z), g = gy - 1.5f, h = top - g, deep = TrackGeo.T.SampleH(q.x, q.z);
		if (h < 1.5f) return; float reach = hw + h * bat + 1.6f; if (TrackUnder(s, all, q.x, q.z, q.y - 4, reach)) { Portal(B, s, all, q, top, reach, 0.62f, col, cap); return; }
		var f = Fw(q); var l = Lat(q, 1); float kb = 1 + h * bat / Math.Max(hw, hl);
		Vector3 Pt(float a, float b, float y, float k) => new(q.x + f.X * a * hl * k + l.X * b * hw * k, y, q.z + f.Z * a * hl * k + l.Z * b * hw * k);
		Prism(B, new[] { Pt(-1, -1, g, kb), Pt(1, -1, g, kb), Pt(1, 1, g, kb), Pt(-1, 1, g, kb) }, new[] { Pt(-1, -1, top, 1), Pt(1, -1, top, 1), Pt(1, 1, top, 1), Pt(-1, 1, top, 1) }, col, true);
		if (deep < gy - 0.5f) { Prism(B, new[] { Pt(-1, -1, deep - 1.5f, kb), Pt(1, -1, deep - 1.5f, kb), Pt(1, 1, deep - 1.5f, kb), Pt(-1, 1, deep - 1.5f, kb) }, new[] { Pt(-1, -1, g, kb), Pt(1, -1, g, kb), Pt(1, 1, g, kb), Pt(-1, 1, g, kb) }, col, true); gy = deep; }
		if (cap != null) Box(B, new Vector3(q.x, top + 0.15f, q.z), q, hl + 0.25f, hw + 0.25f, 0.15f, cap.Value);
		if (h > 3) Box(B, new Vector3(q.x, gy + 0.3f, q.z), q, hl * kb + 0.35f, hw * kb + 0.35f, 0.5f, col);
	}

	/// where the spans of a bridge meet: n even ones, but the piers that would stand on (or reach into) track below move to beside it, so the span over it is a longer one
	static List<float> Breaks(Seg s, Span sp, Seg[] all, int n, float half, float bat)
	{
		var L = new List<float>(); float len = sp.T1 - sp.T0; for (int k = 0; k <= n; k++) L.Add(sp.T0 + len * k / n); if (all == null || n < 1) return L;
		var c = TrackGeo.Point(s, (sp.T0 + sp.T1) / 2); var by = all.Where(o => { if (o.Id == s.Id) return false; var m = TrackGeo.Point(o, o.L / 2); float R = (o.L + len) / 2 + 20; return (m.x - c.x) * (m.x - c.x) + (m.z - c.z) * (m.z - c.z) < R * R; }).ToArray(); if (by.Length == 0) return L;
		bool Bad(float t) { var q = At(s, t); return TrackUnder(s, by, q.x, q.z, q.y - 4, half + Math.Max(0, q.y - Ground(q.x, q.z)) * bat + 3.2f); }
		for (float t = sp.T0; t < sp.T1;)
		{
			if (!Bad(t)) { t += 1; continue; } float a = t - 1, b = t; while (b < sp.T1 && Bad(b)) b += 1; t = b + 1;
			for (int k = 1; k < L.Count - 1; k++) if (L[k] > a && L[k] < b) L[k] = L[k] - a < b - L[k] ? a : b;
		}
		L.Sort(); for (int k = L.Count - 2; k > 0; k--) if (L[k] - L[k - 1] < 5 && L.Count > 2 || L[k] <= sp.T0 + 0.1f || L[k] >= sp.T1 - 0.1f) L.RemoveAt(k); if (L.Count > 2 && L[^1] - L[^2] < 5) L.RemoveAt(L.Count - 2);
		// too long a way without a pier: portals over the track in between
		float even = len / n, most = Math.Max(30, Math.Min(48, even * 1.4f)); for (int k = L.Count - 1; k > 0; k--) { float a = L[k - 1], g = L[k] - a; if (g <= most) continue; int m = Math.Max(2, (int)MathF.Round(g / Math.Max(16, even))); for (int i = m - 1; i > 0; i--) { float t = a + g * i / m; var q = At(s, t); if (!Bad(t) || Frame(s, by, q, half + Math.Max(0, q.y - Ground(q.x, q.z)) * bat + 1.6f) != null) L.Insert(k, t); } }
		return L;
	}
	/// the number of even spans of a bridge, half the width of its piers and how much these widen with every metre down
	static (int n, float half, float bat) Spans(Seg s, Span sp)
	{
		float len = sp.T1 - sp.T0; var mid = At(s, (sp.T0 + sp.T1) / 2); float h = sp.H > 0 ? sp.H : mid.y - Ground(mid.x, mid.z); int N(float want) => Math.Max(1, (int)MathF.Round(len / (sp.W > 0 && sp.Style != 5 ? sp.W : want)));
		return Math.Clamp(sp.Style, 0, 5) switch { 0 => (N(Math.Clamp(h * 0.9f, 9, 22)), 2.9f, 0.03f), 1 => (N(Math.Clamp(h * 0.65f, 7, 15)), 2.9f, 0.02f), 2 => (N(Math.Clamp(len, 24, 48)), 3.3f, 0.02f), 3 => (N(Math.Clamp(h * 1.1f, 14, 26)), 2, 0.025f), 4 => (N(Math.Clamp(len, 20, 40)), 1, 0.012f), _ => (N(4.5f), 1.7f, 0.17f) };
	}
	/// t, but not nearer than this to the ends of the bridge (in a stretch too short for that: its middle)
	static float InSpan(Span sp, float t, float end) { end = Math.Min(end, (sp.T1 - sp.T0) / 2); return Math.Max(sp.T0 + end, Math.Min(sp.T1 - end, t)); }
	/// where the piers of a bridge stand, along the piece, given the other track (as Bridge below; world/Contracts.cs sends an inspector there)
	public static IEnumerable<float> PiersOf(Seg s, Span sp, Seg[] all = null)
	{
		var (n, half, bat) = Spans(s, sp); float end = sp.Style switch { <= 1 => 1.1f, 5 => 0.6f, _ => 0 }; foreach (float t in Breaks(s, sp, sp.Style == 5 ? null : all, n, half, bat)) yield return InSpan(sp, t, end);
	}

	/// the ones that are really there (as Pier: over other track only where a portal fits)
	public static IEnumerable<float> Standing(Seg s, Span sp, Seg[] all) { var (_, half, bat) = Spans(s, sp); foreach (float t in PiersOf(s, sp, all)) { var q = At(s, t); float r = half + (q.y - Ground(q.x, q.z)) * bat + 1.6f; if (!TrackUnder(s, all, q.x, q.z, q.y - 4, r) || Frame(s, all, q, r) != null) yield return t; } }

	/// far: seen from more than StFar metres: longer steps, and without parts of a few centimetres (a tenth of a pixel there)
	public const float StFar = 600;
	static void Bridge(Buf B, Seg s, Span sp, Seg[] all, bool far)
	{
		float St(float near) => far ? 9 : near;
		var T = TrackGeo.T; float len = sp.T1 - sp.T0;
		var mid = At(s, (sp.T0 + sp.T1) / 2); float hMid = sp.H > 0 ? sp.H : mid.y - Ground(mid.x, mid.z);
		var (nEven, half, bat) = Spans(s, sp); var br = sp.Style == 5 ? null : Breaks(s, sp, all, nEven, half, bat); int nSp = (br?.Count ?? 1) - 1;
		float Gy(Q q) => Ground(q.x, q.z);
		int bt = Math.Clamp(sp.Style, 0, 5);
		if (bt <= 1)
		{
			// masonry arch viaducts: stone (segmental arches) or brick (near-semicircular, closer together)
			bool brick = bt == 1; var wm = brick ? BrickC : StoneC; var cm = StoneCapC;
			var rise = new float[nSp];   // each arch: its own height; one over other track leaves room for the trains there
			for (int k = 0; k < nSp; k++)
			{
				float L = br[k + 1] - br[k]; rise[k] = Math.Min(L * (brick ? 0.48f : 0.32f), Math.Max(0, hMid - 3) * 0.6f); if (all.Length < 2) continue;
				for (float t = br[k] + 1; t < br[k + 1]; t += 1.5f) { var q = At(s, t); float u = 2 * (t - br[k]) / L - 1, y = OtherBelow(s, all, q.x, q.z, q.y - 4, 3); if (y > -1e8f) rise[k] = Math.Min(rise[k], Math.Max(0.3f, (q.y - 1.6f - y - 4.4f) / Math.Max(0.02f, u * u))); }
			}
			int Arch(float t) { int k = 0; while (k < nSp - 1 && t >= br[k + 1]) k++; return k; }
			float Under(float t) { int k = Arch(t); float u = Math.Clamp((t - br[k]) / (br[k + 1] - br[k]), 0, 1); return -1.6f - rise[k] * (2 * u - 1) * (2 * u - 1); }
			int m = far ? nSp * Math.Clamp((int)MathF.Round(len / nSp / 2.5f), 4, 8) : Math.Max(4, (int)MathF.Ceiling(len / 1.0f));
			for (int i = 0; i < m; i++)
			{
				var a = At(s, sp.T0 + len * i / m); var b = At(s, sp.T0 + len * (i + 1) / m); float ua = Under(a.t), ub = Under(b.t);
				foreach (int e in new[] { -1, 1 })
				{
					float o = e * 2.75f;
					B.Quad4(Wp(a, o, 0.65f), Wp(a, o, ua), Wp(b, o, ub), Wp(b, o, 0.65f), Lat(a, e), wm, new(a.t, 0), new(a.t, 0), new(b.t, 0), new(b.t, 0));
					if (!far) B.Quad4(Wp(a, o - e * 0.4f, 0.65f), Wp(a, o - e * 0.4f, -0.36f), Wp(b, o - e * 0.4f, -0.36f), Wp(b, o - e * 0.4f, 0.65f), Lat(a, -e), wm, new(a.t, 0), new(a.t, 0), new(b.t, 0), new(b.t, 0));
					// the arch ring: a band of dressed voussoirs along the intrados on both faces
					float o2 = e * 2.76f;
					B.Quad4(Wp(a, o2, ua), Wp(a, o2, ua + 0.55f), Wp(b, o2, ub + 0.55f), Wp(b, o2, ub), Lat(a, e), cm, new(a.t * 1.8f, 0), new(a.t * 1.8f, 0), new(b.t * 1.8f, 0), new(b.t * 1.8f, 0));
				}
				B.Quad4(Wp(a, -2.75f, ua), Wp(a, 2.75f, ua), Wp(b, 2.75f, ub), Wp(b, -2.75f, ub), Vector3.Down, wm, new(-1.4f, a.t), new(1.4f, a.t), new(1.4f, b.t), new(-1.4f, b.t));
			}
			foreach (int e in new[] { -1, 1 }) { Along(B, s, sp.T0, sp.T1, e * 2.62f, 0.72f, 0.3f, 0.08f, cm, St(3)); if (!far) Along(B, s, sp.T0, sp.T1, e * 2.86f, -0.25f, 0.14f, 0.14f, cm, 3); }
			for (int k = 0; k <= nSp; k++)
			{
				var q = At(s, InSpan(sp, br[k], 1.1f)); float top = q.y - 1.6f - Math.Min(rise[Math.Max(0, k - 1)], rise[Math.Min(nSp - 1, k)]);
				// in a long viaduct every sixth pier is half as thick again, with a pilaster up to the parapet
				bool king = sp.H > 0 && k % 6 == 0 && k > 1 && k < nSp - 1 && Math.Min(br[k] - br[k - 1], br[k + 1] - br[k]) > 6; float hl = 1.05f + (top - Gy(q)) * 0.02f;
				Pier(B, s, all, q, top + 0.02f, 2.9f, king ? hl * 1.5f : hl, wm, brick ? 0.02f : 0.03f, cm);
				if (king) foreach (int e in new[] { -1, 1 }) { Box(B, Wp(q, e * 2.86f, (top - q.y + 0.65f) / 2), q, 0.95f, 0.16f, (q.y + 0.65f - top) / 2, wm); Box(B, Wp(q, e * 2.8f, 0.76f), q, 1.1f, 0.3f, 0.12f, cm); }
			}
		}
		else if (bt == 2)
		{
			// steel through truss (Warren with verticals) on stone piers
			const float H = 5.4f; var sm = SteelC;
			Along(B, s, sp.T0, sp.T1, 0, -0.78f, 2.65f, 0.16f, sm, St(3));
			for (int k = 0; k < nSp; k++)
			{
				float t0 = br[k] + 0.4f, t1 = br[k + 1] - 0.4f; int np = Math.Max(3, (int)MathF.Round((t1 - t0) / 4.8f)); float pl = (t1 - t0) / np;
				foreach (int e in new[] { -1, 1 })
				{
					float o = e * 2.8f;
					Vector3 Bo(float i) => Wp(At(s, t0 + i * pl), o, -0.6f); Vector3 Tn(float i) => Wp(At(s, t0 + i * pl), o, H);
					Along(B, s, t0, t1, o, -0.6f, 0.18f, 0.22f, sm, pl);
					for (int i = 0; i < np; i++) { Bar(B, Bo(i), Tn(i + 0.5f), 0.11f, sm); Bar(B, Tn(i + 0.5f), Bo(i + 1), 0.11f, sm); if (i > 0) Bar(B, Bo(i), Tn(i), 0.07f, sm); }
					for (int i = 0; i < np - 1; i++) Bar(B, Tn(i + 0.5f), Tn(i + 1.5f), 0.2f, sm);
				}
				for (int i = 0; i < np; i++)
				{
					var q = At(s, t0 + (i + 0.5f) * pl); Bar(B, Wp(q, -2.8f, H), Wp(q, 2.8f, H), 0.08f, sm);
					if (i < np - 1 && !far) { var q2 = At(s, t0 + (i + 1.5f) * pl); Bar(B, Wp(q, -2.8f, H), Wp(q2, 2.8f, H), 0.05f, sm); }
				}
				foreach (float tt in new[] { t0, t1 }) { var q = At(s, tt); Pier(B, s, all, q, q.y - 0.95f, 3.3f, 1.3f + (q.y - Gy(q)) * 0.015f, StoneC, 0.02f, ConcreteC); }
			}
		}
		else if (bt == 3)
		{
			// deck plate girders: two deep I-girders with stiffeners, walkways and handrails, on stone piers
			float D = Math.Max(1.4f, len / nEven / 12); var sm = SteelC;
			for (int k = 0; k < nSp; k++)
			{
				float t0 = br[k] + 0.25f, t1 = br[k + 1] - 0.25f;
				foreach (int e in new[] { -1, 1 })
				{
					float o = e * 1.25f;
					Along(B, s, t0, t1, o, -0.4f - D / 2, 0.06f, D / 2, sm, St(3)); Along(B, s, t0, t1, o, -0.43f, 0.28f, 0.04f, sm, St(3)); Along(B, s, t0, t1, o, -0.38f - D, 0.28f, 0.04f, sm, St(3));
					if (!far) for (float u = t0 + 0.9f; u < t1 - 0.5f; u += 1.8f)
					{ var q = At(s, u); Box(B, Wp(q, o + e * 0.1f, -0.4f - D / 2), q, 0.04f, 0.06f, D / 2 - 0.05f, sm); Box(B, Wp(q, o - e * 0.1f, -0.4f - D / 2), q, 0.04f, 0.06f, D / 2 - 0.05f, sm); }
					Along(B, s, t0, t1, e * 2.05f, -0.44f, 0.55f, 0.035f, sm, St(3)); if (far) continue; Along(B, s, t0, t1, e * 2.55f, 0.95f, 0.03f, 0.03f, sm, 3); Along(B, s, t0, t1, e * 2.55f, 0.5f, 0.025f, 0.025f, sm, 3);
					for (float u = t0; u <= t1; u += 2.4f) { var q = At(s, u); Bar(B, Wp(q, e * 2.55f, -0.44f), Wp(q, e * 2.55f, 0.98f), 0.03f, sm); Bar(B, Wp(q, o, -0.4f - D * 0.9f), Wp(q, e * 2.5f, -0.44f), 0.03f, sm); }
				}
				if (!far) for (float u = t0 + 1.5f; u < t1; u += 3) { var q = At(s, u); Bar(B, Wp(q, -1.2f, -0.5f), Wp(q, 1.2f, -0.3f - D), 0.04f, sm); Bar(B, Wp(q, 1.2f, -0.5f), Wp(q, -1.2f, -0.3f - D), 0.04f, sm); }
				foreach (float tt in new[] { t0 - 0.25f, t1 + 0.25f }) { var q = At(s, tt); Pier(B, s, all, q, q.y - 0.42f - D - 0.05f, 2.0f, 1.0f + (q.y - Gy(q)) * 0.02f, StoneC, 0.025f, ConcreteC); }
			}
		}
		else if (bt == 4)
		{
			// concrete box girder on single columns with hammerhead caps, concrete parapets
			float D = Math.Max(1.6f, len / nEven / 16); var cm = ConcreteC; int m = Math.Max(2, (int)MathF.Ceiling(len / St(2)));
			for (int i = 0; i < m; i++)
			{
				var a = At(s, sp.T0 + len * i / m); var b = At(s, sp.T0 + len * (i + 1) / m); float top = -0.45f, bot = top - D;
				Vector2[] S = { new(-3.1f, top), new(-3.1f, top - 0.25f), new(-1.7f, bot), new(1.7f, bot), new(3.1f, top - 0.25f), new(3.1f, top) };
				for (int k = 0; k < S.Length - 1; k++)
				{
					var p0 = S[k]; var p1 = S[k + 1]; var A0 = Wp(a, p0.X, p0.Y); var B0 = Wp(b, p0.X, p0.Y); var B1 = Wp(b, p1.X, p1.Y); var A1 = Wp(a, p1.X, p1.Y);
					B.Quad4(A0, B0, B1, A1, Nrm(A0, B0, B1), cm, new(a.t, 0), new(b.t, 0), new(b.t, 0), new(a.t, 0));
				}
			}
			foreach (int e in new[] { -1, 1 }) Along(B, s, sp.T0, sp.T1, e * 2.95f, 0.15f, 0.13f, 0.6f, cm, St(3));
			for (int k = 0; k <= nSp; k++)
			{
				var q = At(s, InSpan(sp, br[k], 1.5f)); float top = q.y - 0.45f - D - 0.9f;
				Box(B, new Vector3(q.x, top + 0.45f, q.z), q, 0.9f, 2.3f, 0.45f, cm); Pier(B, s, all, q, top, 1.0f, 0.75f, cm, 0.012f, null);
			}
		}
		else
		{
			// timber trestle: framed bents every 4.5 m (battered posts, caps, girts, X-bracing), stringers, guard timbers
			var wm = TimberC;
			foreach (int e in new[] { -1, 1 }) { Along(B, s, sp.T0, sp.T1, e * 0.85f, -0.75f, 0.17f, 0.24f, wm, St(2.25f)); Along(B, s, sp.T0, sp.T1, e * 1.9f, -0.3f, 0.12f, 0.12f, wm, St(2.25f)); }
			int nb = Math.Max(1, (int)MathF.Round(len / 4.5f));
			for (int k = 0; k <= nb; k++)
			{
				var q = At(s, InSpan(sp, sp.T0 + k * len / nb, 0.6f)); float topY = q.y - 1.0f, g = Gy(q) - 0.5f, H = topY - g;
				if (H < 0.8f) continue; float reach = half + (q.y - Gy(q)) * bat + 1.6f; if (TrackUnder(s, all, q.x, q.z, q.y - 4, reach)) { Portal(B, s, all, q, topY + 0.2f, reach, 0.2f, wm, null); continue; }   // (its posts stand wide)
				Box(B, new Vector3(q.x, topY + 0.1f, q.z), q, 0.2f, 2.2f, 0.13f, wm);
				(Vector3 a, Vector3 b) Post(float la) { float sg = MathF.Sign(la), bl = la + sg * H * (MathF.Abs(la) > 1 ? 0.17f : 0.06f); return (Wp(q, la, -1.0f), Wp(q, bl, -1.0f - H)); }
				var posts = new[] { Post(-1.55f), Post(-0.55f), Post(0.55f), Post(1.55f) };
				foreach (var (pa, pb) in posts) Bar(B, pa, pb, 0.13f, wm);
				int lvl = Math.Max(1, (int)MathF.Ceiling(H / 5.5f));
				Vector3 On((Vector3 a, Vector3 b) p, float f) => p.a + (p.b - p.a) * f;
				for (int v = 1; v <= lvl; v++)
				{
					float f0 = (v - 1f) / lvl, f1 = (float)v / lvl;
					if (v < lvl || H > 3) Bar(B, On(posts[0], f1 * 0.97f), On(posts[3], f1 * 0.97f), 0.09f, wm);
					Bar(B, On(posts[0], f0 + 0.02f), On(posts[3], f1 - 0.02f), 0.06f, wm); Bar(B, On(posts[3], f0 + 0.02f), On(posts[0], f1 - 0.02f), 0.06f, wm);
				}
			}
		}
	}
}
