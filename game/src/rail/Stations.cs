using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Stations on the track (the web version's Track.stations, Build's station ghost and Net.levelStation). A station stands at a point
// on a piece (Seg, T); its local frame has x along the track, y up and z toward the building (Side flips it to the other side of the
// line: the frame turns half round). The platform (top 1 m above the rail top, z 1.5–5.7) is made of 4.1 m pieces that follow the
// track, the building stands behind it (z ≥ 5.8) and is straight. The track under the platform is made level with ramps either side,
// and the ground under the platform and building is levelled when the station is built.
public partial class TrackNet
{
	public const float PlatY = 1.0f, PlatPiece = 4.1f;
	static readonly string[] HaltNames = { "Halte Heide", "Halte Bos", "Halte Meer", "Kruispunt", "Halte Berg", "Halte Veld", "Halte Duin", "Halte Beek" };

	public Seg SegById(int id) => Segs.Find(s => s.Id == id);
	List<Seg> LinkedAt(int nid, Seg except) => Segs.Where(o => o != except && !o.Pend && (o.A == nid || o.B == nid)).ToList();

	/// the heading of travel leaving node nid along piece o
	public static float LeaveDir(Seg o, int nid) => o.A == nid ? o.H0 : TrackGeo.WrapPi(TrackGeo.Point(o, o.L).h + Mathf.Pi);

	/// the piece that carries on from s through node nid (the straightest way on; null at a track end or where the only way on turns back)
	public Seg NextAt(Seg s, int nid)
	{
		var ss = LinkedAt(nid, s); if (ss.Count == 0) return null;
		float arrive = s.B == nid ? TrackGeo.Point(s, s.L).h : TrackGeo.WrapPi(s.H0 + Mathf.Pi);
		Seg best = null; float bd = 1.6f;
		foreach (var o in ss) { float d = MathF.Abs(TrackGeo.WrapPi(LeaveDir(o, nid) - arrive)); if (d < bd) { bd = d; best = o; } }
		return best;
	}

	/// d metres along the track from (s, t), travelling with the piece (dir +1) or against it (−1); blocked at a track end
	public (Seg seg, float t, int dir, bool blocked) Advance(Seg s, float t, int dir, float d)
	{
		if (d < 0) { dir = -dir; d = -d; }
		for (int g = 0; g < 80; g++)
		{
			float rem = dir > 0 ? s.L - t : t;
			if (d <= rem) return (s, t + dir * d, dir, false);
			d -= rem; int node = dir > 0 ? s.B : s.A; var n = NextAt(s, node);
			if (n == null) return (s, dir > 0 ? s.L : 0, dir, true);
			dir = n.A == node ? 1 : -1; t = dir > 0 ? 0 : n.L; s = n;
		}
		return (s, t, dir, true);
	}

	/// on a curve tighter than 450 m the building must stand on the outside (its straight front would close in on the track inside).
	/// k > 0 turns toward +z of the frame, so the outside is side −1.
	public static int CurveSide(Seg s) => MathF.Abs(s.K) > 1f / 450 ? (s.K > 0 ? -1 : 1) : 0;

	static Transform3D Frame(float x, float y, float z, float h, int side)
	{
		var X = new Vector3(MathF.Cos(h), 0, MathF.Sin(h)) * side; var Z = new Vector3(-MathF.Sin(h), 0, MathF.Cos(h)) * side;
		return new Transform3D(new Basis(X, Vector3.Up, Z), new Vector3(x, y, z));
	}

	/// the station's frame (origin on the track at its centre, rail-top height)
	public Transform3D? StationFrame(Station st)
	{
		var s = SegById(st.Seg); if (s == null) return null;
		var q = TrackGeo.Point(s, st.T); return Frame(q.x, TrackGeo.Y(s, st.T), q.z, q.h, st.Side);
	}

	/// the frame of the platform piece whose centre lies x metres along the station's own x axis (following the track); null past a track end
	public Transform3D? PlatformFrame(Station st, float x, int flip = 1)
	{
		var s = SegById(st.Seg); if (s == null) return null;
		float u = x * st.Side;   // along the piece's direction
		var a = Advance(s, st.T, 1, u); if (a.blocked) return null;
		var q = TrackGeo.Point(a.seg, a.t); float th = q.h + (a.dir < 0 ? Mathf.Pi : 0);   // heading of travel there
		float hx = u >= 0 ? th : th + Mathf.Pi;   // the direction of the piece's +u
		return Frame(q.x, TrackGeo.Y(a.seg, a.t), q.z, hx, st.Side * flip);
	}

	/// the platform pieces' centres along x (−len/2 … len/2), and the ramp ends
	public static float[] PlatformXs(Station st)
	{
		int n = Math.Max(4, (int)MathF.Round(st.Len / PlatPiece)); var r = new float[n];
		for (int k = 0; k < n; k++) r[k] = (k - (n - 1) / 2f) * PlatPiece;
		return r;
	}
	public static float PlatformHalf(Station st) => Math.Max(4, (int)MathF.Round(st.Len / PlatPiece)) * PlatPiece / 2;

	/// how far the track runs on from (s, t) up to want metres (less at a track end)
	float Reach(Seg s, float t, int dir, float want)
	{
		if (!Advance(s, t, dir, want).blocked) return want;
		float lo = 0, hi = want; for (int k = 0; k < 14; k++) { float m = (lo + hi) / 2; if (Advance(s, t, dir, m).blocked) hi = m; else lo = m; }
		return lo;
	}

	/// keeps the whole platform (and its end ramps) on track: slides the centre back from a dead end
	public void FitPlatform(Station st)
	{
		float half = PlatformHalf(st) + PlatPiece;
		for (int k = 0; k < 3; k++)
		{
			var s = SegById(st.Seg); if (s == null) return;
			float f = Reach(s, st.T, 1, half), b = Reach(s, st.T, -1, half), sh = (half - f) - (half - b);
			if (MathF.Abs(sh) < 0.05f) break;
			var a = Advance(s, st.T, 1, -sh); if (a.blocked) break;
			if (a.seg != s && a.dir < 0) st.Side = -st.Side;   // went onto a piece that runs the other way: the same side of the line
			st.Seg = a.seg.Id; st.T = a.t;
		}
	}

	/// the most the ground may rise or fall across a station's footprint: the carve digs it level with banks (CarveStations)
	public const float MaxRise = 25;

	/// can it stand here? the footprint must be in the world, on land, not too steep, clear of other stations and other track
	public (bool ok, string msg) CheckStation(Station st)
	{
		var T = TrackGeo.T; if (st.TwinOf != 0) return (true, ""); var fr = StationFrame(st); if (fr == null) return (false, "No track here");
		var F = fr.Value; float hl = PlatformHalf(st); float lo = 1e9f, hi = -1e9f;
		foreach (float a in new[] { -hl, -hl / 2, 0, hl / 2, hl })
			foreach (float b in new[] { 0f, 4, 10, 15 })
			{
				var w = F * new Vector3(a, 0, b);
				if (w.X < 30 || w.Z < 30 || w.X > T.W - 30 || w.Z > T.W - 30) return (false, "Too close to the edge of the world");
				float gy = TrackGeo.Ground0(w.X, w.Z); var (ws, wp) = TrackGeo.Water0(w.X, w.Z);
				if (wp > 0 && ws > gy - 0.2f) return (false, "The water is in the way");
				lo = Math.Min(lo, gy); hi = Math.Max(hi, gy);
			}
		float yr = F.Origin.Y - 0.25f; if (Math.Max(hi - yr, yr - lo) > MaxRise) return (false, $"Too steep here ({Math.Max(hi - yr, yr - lo):0} m above or below the line)");
		if (hi - lo > MaxRise) return (false, $"Too steep here ({hi - lo:0} m difference; up to {MaxRise:0} m can be dug level)");
		// the platform must not run onto a bridge or into a tunnel
		foreach (float x in PlatformXs(st))
		{
			var s = SegById(st.Seg); var a = Advance(s, st.T, 1, x * st.Side);
			if (TrackGeo.SpanAt(a.seg.Spans, a.t) != null) return (false, "The platform would stand on a bridge or in a tunnel");
		}
		// other stations: their footprints
		foreach (var o in Stations)
		{
			if (o.Id == st.Id || o.TwinOf == st.Id) continue; var of = StationFrame(o); if (of == null) continue;
			var inv = of.Value.AffineInverse(); float oh = PlatformHalf(o);
			for (float a = -hl - 3; a <= hl + 3.01f; a += 3) foreach (float b in st.Town ? new[] { -12f, -8, -3.6f, -1, 2.5f, 5, 8, 12 } : new[] { -1f, 2.5f, 5, 8, 12 })
				{
					var l = inv * (F * new Vector3(a, 0, b));
					if (MathF.Abs(l.X) < oh + 6 && l.Z > (o.Town ? -14 : -5) && l.Z < 16) return (false, "Another station is in the way");
				}
		}
		// other track where the building and its platform stand
		for (float a = -22; a <= (st.Town ? 26 : 18); a += 3) foreach (float b in st.Town ? new[] { -3.6f, 3, 6, 9, 12, 15 } : new[] { 3f, 6, 9, 12, 15 })
			{
				var w = F * new Vector3(a, 0, b); var n = NearestOnTrack(w.X, w.Z, 3.5f);
				if (n != null && n.Value.seg.Id != st.Seg && Math.Abs(TrackGeo.Y(n.Value.seg, n.Value.t) - F.Origin.Y) < 9) return (false, "Other track is in the way");
			}
		return (true, "");
	}

	/// builds the station: levels the track under the platform; the ground follows in the next carve
	public Station PlaceStation(Station g)
	{
		PushUndo();
		int n = Stations.Count;
		string name = HaltNames[n % HaltNames.Length]; if (Stations.Any(q => q.Name == name)) name += " " + (Stations.Count(q => q.Name.StartsWith(name)) + 1);
		var st = new Station { Id = NextId++, Seg = g.Seg, T = g.T, Side = g.Side, Len = g.Len, Name = name, Town = g.Town };
		Stations.Add(st); LevelStation(st);
		Log.Info($"station {name} built ({st.Len:0} m platform)");
		RaiseChanged(); return st;
	}

	public bool RemoveStationNear(float x, float z, float reach)
	{
		Station best = null; float bd = reach;
		foreach (var o in Stations) { var f = StationFrame(o); if (f == null) continue; var p = f.Value * new Vector3(0, 0, 6); float d = new Vector2(p.X - x, p.Z - z).Length(); if (d < bd) { bd = d; best = o; } }
		if (best == null) return false;
		PushUndo(); Stations.Remove(best); Log.Info($"station {best.Name} removed"); RaiseChanged(); return true;
	}

	/// the platform stretch (centre ± half + 4 m) is made level at the centre's height, with ramps either side that blend back into
	/// the old profile (they stop at junctions and track ends). Pieces are replaced by changed copies (undo keeps the old ones).
	public bool LevelStation(Station st)
	{
		var s0 = SegById(st.Seg); if (s0 == null) return false;
		float yc = TrackGeo.Y(s0, st.T), H = PlatformHalf(st) + 4;
		var visit = new List<(Seg seg, Func<float, float> d)> { (s0, t => t - st.T) };
		foreach (int sg in new[] { 1, -1 })
		{
			var seg = s0; int node = sg > 0 ? s0.B : s0.A; float dEnd = sg > 0 ? s0.L - st.T : st.T;
			for (int g = 0; dEnd < H + 160 && g < 40; g++)
			{
				var nx = LinkedAt(node, seg); if (nx.Count != 1) break; var n2 = nx[0]; if (visit.Any(v => v.seg == n2)) break;
				bool fromA = n2.A == node; float d0 = dEnd; int sgn = sg; var nn = n2;
				visit.Add((n2, fromA ? t => sgn * (d0 + t) : t => sgn * (d0 + nn.L - t)));
				dEnd += n2.L; seg = n2; node = fromA ? n2.B : n2.A;
			}
		}
		float dev = 0;
		foreach (var v in visit) for (float t = 0; t <= v.seg.L; t += 2) if (MathF.Abs(v.d(t)) <= H) dev = Math.Max(dev, MathF.Abs(TrackGeo.Y(v.seg, t) - yc));
		if (dev < 0.03f) return false;
		float ramp = Math.Clamp(dev / 0.025f, 12, 160);
		var lim = new Dictionary<int, float> { [1] = 0, [-1] = 0 };
		foreach (var v in visit) foreach (float t in new[] { 0f, v.seg.L }) { float d = v.d(t); int sg = d < 0 ? -1 : 1; if (d != 0) lim[sg] = Math.Max(lim[sg], MathF.Abs(d)); }
		float W(float d)
		{
			float a = MathF.Abs(d), R = Math.Max(0, Math.Min(ramp, lim[d < 0 ? -1 : 1] - H));
			if (a <= H) return 1; if (R <= 0 || a >= H + R) return 0; float u = 1 - (a - H) / R; return u * u * (3 - 2 * u);
		}
		var changed = new HashSet<int>();
		foreach (var v in visit)
		{
			var sg = v.seg; int n = Math.Max(2, (int)MathF.Ceiling(sg.L / 2)); var prof = new float[n + 1]; bool any = false;
			for (int i = 0; i <= n; i++) { float t = sg.L * i / n, y = TrackGeo.Y(sg, t), k = W(v.d(t)); if (k > 0) any = true; prof[i] = y + (yc - y) * k; }
			if (!any) continue;
			var c = new Seg { Id = sg.Id, A = sg.A, B = sg.B, X0 = sg.X0, Z0 = sg.Z0, H0 = sg.H0, K = sg.K, L = sg.L, G0 = sg.G0, G1 = sg.G1, Spans = sg.Spans, Pend = sg.Pend, Prof = prof, Y0 = prof[0], Y1 = prof[n] };
			Segs[Segs.IndexOf(sg)] = c; changed.Add(c.A); changed.Add(c.B);
		}
		foreach (var nd in Nodes)
		{
			if (!changed.Contains(nd.Id)) continue; var s1 = Segs.Find(q => !q.Pend && (q.A == nd.Id || q.B == nd.Id)); if (s1 == null) continue;
			bool atA = s1.A == nd.Id; nd.Y = TrackGeo.Y(s1, atA ? 0 : s1.L); nd.G = atA ? -TrackGeo.Grade(s1, 0) : TrackGeo.Grade(s1, s1.L);
		}
		Log.Info($"station {st.Name}: track levelled over {2 * H:0} m (it was {dev:0.00} m off level), ramps {ramp:0} m");
		return true;
	}

	/// the ground under a station's platform back and building: level at the rail top − 0.25 m, then banks back to the land round it
	/// (a cutting into a hillside, an embankment over a dip: as wide as they need, up to MaxRise), bare earth where they changed it
	void CarveStations(Terrain T)
	{
		var G = T.G; int N = G.N; float cs = G.cs;
		foreach (var st in Stations)
		{
			var fr = StationFrame(st); if (fr == null) continue; var F = fr.Value; var inv = F.AffineInverse();
			float hl = PlatformHalf(st), x0 = st.TwinOf != 0 ? -hl : Math.Min(-hl, st.Town ? -25 : -22), x1 = st.TwinOf != 0 ? hl : Math.Max(hl, st.Town ? 26 : 17), z0 = 1.6f, z1 = st.TwinOf != 0 ? 7 : st.Town ? 16 : 14.5f, yG = F.Origin.Y - 0.25f, blend = MaxRise / EmbSlope + 6;
			float r = Math.Max(-x0, x1) + z1 + blend; var o = F.Origin;
			int i0 = Math.Clamp((int)((o.X - r) / cs), 0, N - 1), i1 = Math.Clamp((int)((o.X + r) / cs), 0, N - 1), j0 = Math.Clamp((int)((o.Z - r) / cs), 0, N - 1), j1 = Math.Clamp((int)((o.Z + r) / cs), 0, N - 1);
			for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
				{
					var l = inv * new Vector3((i + 0.5f) * cs, yG, (j + 0.5f) * cs);
					if (l.Z < z0) continue;   // the track's own side is the track carve's
					float dx = Math.Max(0, Math.Max(x0 - l.X, l.X - x1)), dz = Math.Max(0, l.Z - z1), dd = MathF.Sqrt(dx * dx + dz * dz);
					if (dd > blend) continue;
					float h0 = G.H(i, j), nh = dd <= 0 ? yG : Math.Clamp(h0, yG - dd * EmbSlope, yG + dd * CutSlope); if (nh == h0) continue;
					G.SetH(i, j, nh);
					if (dd > 0 && MathF.Abs(nh - h0) > 0.4f) { byte m = (byte)MathF.Round(Math.Clamp(MathF.Abs(nh - h0) * 40, 30, 110)); if (m > G.Mask(i, j)) G.SetMask(i, j, m); }   // the banks: bare earth, no trees
				}
		}
	}
}
