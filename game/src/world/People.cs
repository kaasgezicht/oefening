using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// People in the villages (the web's life.js updateWalkers / newWalker / pickStrollTarget / vgraph / vpath): strollers walk the
// street graph between gates, street points and the square, and go home as night falls; passengers walk from a house to the
// station, in through the building and out onto the platform, wait there facing the track, step to the train when it boards
// them, and those who get off walk out through the building and home. Plain C# on the 10 Hz game step; PeopleView draws them.
public enum WState { Stroll, Home, ToStation, Wait, Board, Leave }

public class Walker
{
	public float X, Z, Rot, Hash, Sc = 1, Wait, Spd; public float? Y;   // Y: on a platform (null: on the ground)
	public string Var; public WState S; public Village V; public int St = -1;
	public float Tx, Tz; public List<Vector2> Wp;                      // street path (on the ground)
	public List<(Vector3 p, int flag)> Bp;                              // exact path (platform, doors); flag 1 goes in, 2 comes out
	public bool Hidden, Done, Moving, Inside;
	public float PX = float.NaN, PZ, PY;   // where it was at the last step (the view interpolates)
	public float FaceRot; public Vector3? Tag;   // the platform spot it is heading for
}

/// a station as the people see it: its frame (x along the track, z away, building side +z), platform half length, the village
public class StationSpot { public int Id; public Transform3D F; public float Half; public Village V; public bool Building; }

public class People
{
	public readonly List<Walker> List = new();
	public Func<float, float, float> Ground = (x, z) => 0;
	public Func<float> Night = () => 0;
	public Func<int, float> Waiting = _ => 0;
	public float PeopleF = 1;                // the world setting: how many people
	public const int MaxStroll = 320, CrowdMax = 30;
	public List<StationSpot> Stations = new();
	public int NBoarded, NAlighted;          // figures that stepped on / got off (the self-test)
	readonly Villages vil; public Func<Walker, float, float, bool> Stop;   // a barrier that is down lies between here and there
	readonly Random rnd = new(7);
	float R() => (float)rnd.NextDouble();
	public People(Villages v) { vil = v; }

	public static string VarOf(float h) => h < 0.44f ? "man" : h < 0.86f ? "woman" : h < 0.94f ? "elder" : "child";
	Walker New(float x, float z, Village v)
	{
		float h = R(); var w = new Walker { X = x, Z = z, Tx = x, Tz = z, Rot = R() * 6.28f, V = v, Hash = h, Var = VarOf(h), Wait = R() * 3 };
		if (w.Var == "child") w.Sc = 0.62f; return w;
	}

	public int Count(WState s) { int n = 0; foreach (var w in List) if (w.S == s) n++; return n; }
	public int AtStation(int id) { int n = 0; foreach (var w in List) if (w.St == id && (w.S == WState.Wait || w.S == WState.ToStation)) n++; return n; }

	// ---- the street graph of a village: lane points, way ends joined to the nearest point of another way, every gate joined to its foot
	class Graph { public int Key; public List<Vector2> N = new(); public List<List<(int j, float d)>> E = new(); public Dictionary<House, int> Gate = new(); }
	readonly Dictionary<Village, Graph> graphs = new();
	Graph G(Village v)
	{
		int key = v.Ways.Count * 10007 + v.Houses.Count;
		if (graphs.TryGetValue(v, out var g) && g.Key == key) return g;
		g = new Graph { Key = key };
		int Node(Vector2 p) { g.N.Add(p); g.E.Add(new()); return g.N.Count - 1; }
		void Link(int a, int b) { if (a == b) return; float d = g.N[a].DistanceTo(g.N[b]); g.E[a].Add((b, d)); g.E[b].Add((a, d)); }
		var ids = v.Ways.Select(W => { var r = W.P.Select(Node).ToList(); for (int i = 0; i + 1 < r.Count; i++) Link(r[i], r[i + 1]); return r; }).ToList();
		// a way's ends join the nearest point on another way within 9 m (a new point on that segment when it meets it mid-way)
		for (int wi = 0; wi < ids.Count; wi++)
			foreach (int e in new[] { ids[wi][0], ids[wi][^1] })
			{
				int bo = -1, bi = -1; float bd = 9; Vector2 bp = default;
				for (int oi = 0; oi < ids.Count; oi++)
				{
					if (oi == wi) continue; var P = v.Ways[oi].P;
					for (int i = 0; i + 1 < P.Count; i++) { var q = Foot(P[i], P[i + 1], g.N[e]); float d = q.DistanceTo(g.N[e]); if (d < bd) { bd = d; bo = oi; bi = i; bp = q; } }
				}
				if (bo < 0) continue;
				int a0 = ids[bo][bi], a1 = ids[bo][bi + 1];
				if (bp.DistanceTo(g.N[a0]) < 0.5f) Link(e, a0); else if (bp.DistanceTo(g.N[a1]) < 0.5f) Link(e, a1);
				else { int f = Node(bp); Link(f, a0); Link(f, a1); Link(e, f); }
			}
		// the square: every point on or near it joins its middle (people cross it)
		if (v.Plaza is Vector3 pl) { int c = Node(new Vector2(pl.X, pl.Y)); for (int k = 0; k < c; k++) if (g.N[k].DistanceTo(g.N[c]) < pl.Z + 4) Link(k, c); }
		// pieces still apart (ways that end short of another, a lane across a field) join at their closest points, the closest pair
		// first, up to 120 m (people cross the grass between them)
		while (true)
		{
			var comp = new int[g.N.Count]; Array.Fill(comp, -1); int nc = 0;
			for (int k = 0; k < comp.Length; k++)
			{
				if (comp[k] >= 0) continue; var st = new Stack<int>(); st.Push(k); comp[k] = nc;
				while (st.Count > 0) { int u = st.Pop(); foreach (var (j2, _) in g.E[u]) if (comp[j2] < 0) { comp[j2] = nc; st.Push(j2); } }
				nc++;
			}
			if (nc <= 1) break;
			int ba = -1, bb = -1; float bd2 = 120 * 120;
			for (int a = 0; a < comp.Length; a++) for (int b2 = a + 1; b2 < comp.Length; b2++) if (comp[a] != comp[b2]) { float d = g.N[a].DistanceSquaredTo(g.N[b2]); if (d < bd2) { bd2 = d; ba = a; bb = b2; } }
			if (ba < 0) break; Link(ba, bb);
		}
		foreach (var h in v.Houses)
		{
			if (h.Gone) continue; float bd = 60; int bw = -1, bi = -1; Vector2 bp = default;
			for (int wi = 0; wi < v.Ways.Count; wi++)
			{
				var P = v.Ways[wi].P;
				for (int i = 0; i + 1 < P.Count; i++) { var q = Foot(P[i], P[i + 1], h.Front); float d = q.DistanceTo(h.Front); if (d < bd) { bd = d; bw = wi; bi = i; bp = q; } }
			}
			if (bw < 0) continue;
			int fo = Node(bp); Link(fo, ids[bw][bi]); Link(fo, ids[bw][bi + 1]); int gt = Node(h.Front); Link(gt, fo); g.Gate[h] = gt;
		}
		graphs[v] = g; return g;
	}
	static Vector2 Foot(Vector2 a, Vector2 b, Vector2 p) { var ab = b - a; float L2 = ab.LengthSquared(); float u = L2 > 0 ? Math.Clamp((p - a).Dot(ab) / L2, 0, 1) : 0; return a + ab * u; }

	/// the shortest way along the streets from one point to another (Dijkstra; both ends snap to the nearest graph point)
	public List<Vector2> Path(Village v, Vector2 from, Vector2 to)
	{
		var g = G(v); int n = g.N.Count; if (n == 0) return null;
		int Near(Vector2 p) { int b = 0; float bd = float.MaxValue; for (int k = 0; k < n; k++) { float d = g.N[k].DistanceSquaredTo(p); if (d < bd) { bd = d; b = k; } } return b; }
		int s0 = Near(from), s1 = Near(to); var dist = new float[n]; var pr = new int[n]; Array.Fill(dist, float.MaxValue); Array.Fill(pr, -1); dist[s0] = 0;
		var q = new PriorityQueue<int, float>(); q.Enqueue(s0, 0);
		while (q.TryDequeue(out int k, out float dk))
		{
			if (dk > dist[k]) continue; if (k == s1) break;
			foreach (var (j, d) in g.E[k]) if (dk + d < dist[j]) { dist[j] = dk + d; pr[j] = k; q.Enqueue(j, dist[j]); }
		}
		if (s1 != s0 && pr[s1] < 0) return null;
		var o = new List<Vector2>(); for (int k = s1; k >= 0; k = pr[k]) { o.Add(g.N[k]); if (k == s0) break; }
		o.Reverse(); o.Add(to); return o;
	}

	void Stroll(Walker w)
	{
		var v = w.V; float r = R();
		var hs = v.Houses.Where(h => !h.Gone && h.Done).ToList();
		if (r < 0.45f && hs.Count > 0) { var h = hs[rnd.Next(hs.Count)]; w.Tx = h.Front.X; w.Tz = h.Front.Y; }
		else if (r < 0.8f && v.Streets.Count > 0) { var s = v.Streets[rnd.Next(v.Streets.Count)]; float u = R(); w.Tx = s.X + (s.Z - s.X) * u; w.Tz = s.Y + (s.W - s.Y) * u; }
		else { var c = v.Plaza is Vector3 p ? new Vector2(p.X, p.Y) : new Vector2(v.X, v.Z); w.Tx = c.X + (R() - 0.5f) * 14; w.Tz = c.Y + (R() - 0.5f) * 14; }
		w.Wp = Path(v, new Vector2(w.X, w.Z), new Vector2(w.Tx, w.Tz));
	}

	House AnyHouse(Village v) { var hs = v.Houses.Where(h => !h.Gone && h.Done).ToList(); return hs.Count > 0 ? hs[rnd.Next(hs.Count)] : null; }
	static Vector3 At(StationSpot s, float x, float y, float z) => s.F * new Vector3(x, y, z);
	Vector2 Forecourt(StationSpot s) { var p = At(s, 0, 0, 13.6f); return new Vector2(p.X, p.Z); }
	bool Near(StationSpot s) => s.V != null && Forecourt(s).DistanceTo(new Vector2(s.V.X, s.V.Z)) < s.V.R0 + 260;

	/// a waiting spot on the platform: along it, between the edge and the building, facing the track
	(Vector3 p, float rot) Spot(StationSpot s)
	{
		float x = (R() * 2 - 1) * Math.Max(2, s.Half - 4), z = 2.6f + R() * 2.4f;
		var p = At(s, x, TrackNet.PlatY, z); var f = -s.F.Basis.Z; return (p, MathF.Atan2(f.Z, f.X) + (R() - 0.5f) * 0.6f);
	}

	/// in from the forecourt (or straight out of the building when the village is far): through the building to the platform
	List<(Vector3, int)> InPath(StationSpot s, Vector3 spot)
	{
		var o = new List<(Vector3, int)>();
		if (s.Building) { var back = At(s, (R() - 0.5f) * 2, 0, 13.0f); back.Y = Ground(back.X, back.Z); o.Add((back, 1)); }
		o.Add((At(s, (R() - 0.5f) * 1.2f, TrackNet.PlatY, 5.4f), 2)); o.Add((spot, 0)); return o;
	}

	public void Step(float dt)
	{
		foreach (var w in List) { w.PX = w.X; w.PZ = w.Z; w.PY = w.Y ?? Ground(w.X, w.Z); }
		float night = Night(), outF = 1 - Smooth(0.35f, 0.85f, night) * 0.85f;
		var houses = vil.Houses.Where(h => !h.Gone && h.Done && h.Vil != null).ToList();
		int want = (int)MathF.Round(MathF.Min(MaxStroll, houses.Count * 0.7f * PeopleF)), n = Count(WState.Stroll);
		// strollers come out of their gates by day and go home at night
		if (n < want * outF && houses.Count > 0 && R() < dt * 6) { var h = houses[rnd.Next(houses.Count)]; var w = New(h.Front.X, h.Front.Y, h.Vil); Stroll(w); List.Add(w); n++; }
		// passengers: walk to the station until the platform shows how many wait (up to CrowdMax)
		foreach (var s in Stations)
		{
			if (!s.Building) continue;
			int target = Math.Min(CrowdMax, (int)Waiting(s.Id)), have = AtStation(s.Id);
			if (have >= target || R() > dt * 1.5f) continue;
			var (spot, rot) = Spot(s); Walker w;
			if (Near(s) && AnyHouse(s.V) is House h)
			{
				w = New(h.Front.X, h.Front.Y, s.V); w.Wp = Path(s.V, h.Front, Forecourt(s)); var fc = Forecourt(s); w.Tx = fc.X; w.Tz = fc.Y;
			}
			else { var d = At(s, 0, TrackNet.PlatY, 5.4f); w = New(d.X, d.Z, s.V); w.Y = d.Y; w.Bp = InPath(s, spot).Skip(1).ToList(); w.Wait = 0; }   // far village: out of the building
			w.S = WState.ToStation; w.St = s.Id; w.FaceRot = rot; w.Spd = 1.3f; if (w.Bp == null) w.Tag = spot;
			List.Add(w);
		}
		foreach (var w in List)
		{
			if (w.S == WState.Stroll && n > want * outF + 2 && R() < dt * 0.3f && AnyHouse(w.V) is House hh)
			{ w.S = WState.Home; w.Tx = hh.Front.X; w.Tz = hh.Front.Y; w.Wp = Path(w.V, new Vector2(w.X, w.Z), hh.Front); n--; }
			if (w.Wait > 0) { w.Wait -= dt; w.Moving = false; continue; }
			if (w.Bp != null && w.Bp.Count > 0) { FollowExact(w, dt); continue; }
			if (w.S == WState.Wait) { w.Moving = false; continue; }   // stands on the platform until a train boards it
			float gx = w.Tx, gz = w.Tz;
			if (w.Wp != null) { while (w.Wp.Count > 0 && w.Wp[0].DistanceTo(new Vector2(w.X, w.Z)) < 1.6f) w.Wp.RemoveAt(0); if (w.Wp.Count > 0) { gx = w.Wp[0].X; gz = w.Wp[0].Y; } }
			float dx = gx - w.X, dz = gz - w.Z, d = MathF.Sqrt(dx * dx + dz * dz);
			if (d < 0.4f && (w.Wp == null || w.Wp.Count == 0))
			{
				w.Moving = false;
				switch (w.S)
				{
					case WState.Stroll: Stroll(w); w.Wait = 1 + R() * 7; break;
					case WState.Home: case WState.Leave: w.Done = true; break;
					case WState.ToStation:   // at the forecourt: in through the building
						var s = Stations.Find(q => q.Id == w.St); if (s == null) { w.Done = true; break; }
						w.Bp = InPath(s, w.Tag ?? Spot(s).p); break;
					case WState.Board: w.Done = true; break;
				}
				continue;
			}
			if (d < 1e-4f) continue;
			float sp = (w.S == WState.Board ? 2.2f : w.S == WState.Leave ? 1.6f : 1.25f) * dt;
			if (Stop?.Invoke(w, w.X + dx / d * MathF.Min(sp, d), w.Z + dz / d * MathF.Min(sp, d)) == true) { w.Moving = false; w.Rot = LerpAng(w.Rot, MathF.Atan2(dz, dx), dt * 6); continue; }
			w.X += dx / d * MathF.Min(sp, d); w.Z += dz / d * MathF.Min(sp, d); w.Rot = LerpAng(w.Rot, MathF.Atan2(dz, dx), dt * 6); w.Moving = true;
		}
		List.RemoveAll(w => w.Done);
	}

	void FollowExact(Walker w, float dt)
	{
		var (q, flag) = w.Bp[0]; float dx = q.X - w.X, dz = q.Z - w.Z, d = MathF.Sqrt(dx * dx + dz * dz), sp = (w.Spd > 0 ? w.Spd : 1.3f) * dt;
		float y0 = w.Y ?? Ground(w.X, w.Z);
		if (d <= sp)
		{
			w.X = q.X; w.Z = q.Z; w.Y = q.Y; w.Bp.RemoveAt(0);
			if (flag == 1) { w.Inside = true; w.Hidden = true; w.Wait = 2 + R() * 2; var nx = w.Bp.Count > 0 ? w.Bp[0].p : q; w.X = nx.X; w.Z = nx.Z; w.Y = nx.Y; }
			else if (flag == 2) { w.Inside = false; w.Hidden = false; }
			if (w.Bp.Count == 0)
			{
				w.Bp = null;
				if (w.S == WState.ToStation) { w.S = WState.Wait; w.Rot = w.FaceRot; w.Moving = false; }
				else if (w.S == WState.Board) w.Done = true;
				else if (w.S == WState.Leave) w.Y = null;   // on through the forecourt along the streets (or away from a far station)
			}
			return;
		}
		w.X += dx / d * sp; w.Z += dz / d * sp; w.Y = y0 + (q.Y - y0) * MathF.Min(1, sp / d);
		if (d > 0.01f) w.Rot = LerpAng(w.Rot, MathF.Atan2(dz, dx), dt * 8); w.Moving = true;
	}

	/// a train stopped at a station: `on` passengers step from the platform to the train, `off` get out and walk home
	public void Stopped(int stId, float trainLen, int off, int on)
	{
		var s = Stations.Find(q => q.Id == stId); if (s == null || !s.Building) return;
		float half = Math.Min(s.Half - 1, trainLen / 2);
		foreach (var w in List.Where(w => w.St == stId && w.S == WState.Wait).Take(on).ToList())
		{
			var local = s.F.AffineInverse() * new Vector3(w.X, 0, w.Z);
NBoarded++; 			w.S = WState.Board; w.Spd = 2.0f; w.Bp = new() { (At(s, Math.Clamp(local.X, -half, half), TrackNet.PlatY, 1.9f), 0) };
		}
		int k = Math.Min(off, 16);
		for (int i = 0; i < k; i++)
		{
NAlighted++; 			var p = At(s, (R() * 2 - 1) * half, TrackNet.PlatY, 2.0f); var w = New(p.X, p.Z, s.V); w.Y = p.Y; w.S = WState.Leave; w.St = -1; w.Spd = 1.5f; w.Wait = R() * 2.5f;
			var door = At(s, (R() - 0.5f) * 1.2f, TrackNet.PlatY, 5.4f); w.Bp = new() { (door, 1) };
			if (s.Building) { var back = At(s, (R() - 0.5f) * 2, 0, 13.4f); back.Y = Ground(back.X, back.Z); w.Bp.Add((back, 2)); }
			if (s.V != null && Near(s) && AnyHouse(s.V) is House h) { w.Wp = Path(s.V, Forecourt(s), h.Front); w.Tx = h.Front.X; w.Tz = h.Front.Y; }
			else { var a = At(s, (R() - 0.5f) * 30, 0, 40); w.Tx = a.X; w.Tz = a.Z; }
			List.Add(w);
		}
	}

	/// the track or the stations changed: people of a station that is gone go home (or just go)
	public void StationsChanged() { foreach (var w in List) if (w.St >= 0 && !Stations.Any(s => s.Id == w.St)) w.Done = true; List.RemoveAll(w => w.Done); }

	static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
	static float LerpAng(float a, float b, float t) { float d = (b - a + MathF.PI * 3) % (MathF.PI * 2) - MathF.PI; return a + d * Math.Clamp(t, 0, 1); }
}
