using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Fishing at the coastal harbours (the web's fishing.js). The moored boats go out to work: they leave the quay, steam to a fishing
// ground (open water where gulls circle over a shoal) along a sea route round the land, shoot their nets and drift round the shoal,
// haul and come home. Any moored boat can be taken out: steer it, set the nets on a ground (slowly), haul, and sell the catch at any
// harbour quay. A trip is a string of choices (Fishing.Trip.cs: shoals, the net's depth and strain, freshness, what harbours pay).
// Grounds are fished out a little by every haul and recover. Boats ride the
// swell on ten buoyancy points (heave, pitch, roll with a 13 m trawler's periods). Plain C#.
public partial class Fishing
{
	public class Ground { public float X, Z, R = 90, Stock, Price; public string Fish; public Coast.Harbour H; public float Ph; public readonly List<Coast.Gull> Gulls = new(); }
	public class BoatState
	{
		public string St = "moor"; public float Wait, V, Net, A, FishT, HaulT, Fill; public int Leg; public Ground G; public string NetSt, FishName; public float Price = 18;
		public float Py = float.NaN, Vy, Pt, Wp, Rl, Wr, Yr, Hd0 = float.NaN, Dry; public List<Vector2> Nav; public int NavI; public string NavKey; public bool Lights, NetWant, SellWant;
		public readonly List<Lot> Lots = new(); public float Kg { get { float k = 0; foreach (var l in Lots) k += l.Kg; return k; } }
		public int NetD = 1; public float NetY = 0.5f, Strain, Mend, SnagT, Near, Match, DeckT = 1e9f; public bool Snag, Torn;
	}
	public const float Hold = 600, Speed = 9, NetV = 2.5f, SellR = 70, Half = 6.5f;
	static readonly (float u, float v)[] Pts = { (5.4f, -0.9f), (5.4f, 0.9f), (3, -1.8f), (3, 1.8f), (0.5f, -2.1f), (0.5f, 2.1f), (-2.5f, -2.05f), (-2.5f, 2.05f), (-5.6f, -1.8f), (-5.6f, 1.8f) };
	const float PD = 1.2f, WH = 6.2832f / 2.8f, ZH = 0.32f, WP = 6.2832f / 2.6f, ZP = 0.3f, WR = 6.2832f / 4.6f, ZR = 0.1f, NearPhys = 1300;

	public readonly List<Ground> G = new(); public readonly HashSet<Ground> Known = new();   // wrecks you have been near: on the map from then on
	public readonly Dictionary<Coast.Boat, BoatState> S = new();
	public Coast.Boat Drv; public Coast.Harbour DrvH;
	public float InSteer, InThr;                  // the player's helm (−1..1, + to starboard) and throttle (−1..1)
	public Money Money; public Action<string> Say = _ => { };
	public Func<bool> Night = () => false; public FishMonsters Beasts;   // (Beasts: sea monsters while fishing, world/FishMonsters.cs; without the setting it changes nothing)
	Coast C; public Coast C0 => C; Terrain T; float sea; readonly Random rnd = new(31); float R() => (float)rnd.NextDouble();

	bool Sea(float x, float z, float d = 1.2f) => x < 0 || z < 0 || x > T.W || z > T.W || T.LookH(x, z, true) < sea - d;   // (a boat never waits for land to be made)
	bool SeaC(float x, float z, float d) => x < 0 || z < 0 || x > T.W || z > T.W || T.SampleH(x, z, T.H) < sea - d;   // the coarse map: fishing grounds are placed at its scale
	static float WrapPi(float a) { while (a > MathF.PI) a -= MathF.Tau; while (a < -MathF.PI) a += MathF.Tau; return a; }
	public BoatState Of(Coast.Boat b) => S.TryGetValue(b, out var s) ? s : null;
	Vector2 Gate(Coast.Harbour h) => new(h.X + MathF.Cos(h.Rot) * 60, h.Z + MathF.Sin(h.Rot) * 60);
	/// a boat's place at the quay. With tides it lies where the water is deep enough at low water too, a hand further from the wall (at high
	/// water the hull rides up beside the deck); two boats on one side lie side by side
	Vector2 Moor(Coast.Harbour h, Coast.Boat b)
	{
		float c = MathF.Cos(h.Rot), s = MathF.Sin(h.Rot), lz = b.Side * 4.6f, u = b.At;
		if (C.TideMix > 0) { var d = DeepBerth(h, b); float k = C.TideMix; k = k * k * (3 - 2 * k); u += (d.X - u) * k; lz += (d.Y - lz) * k; }
		return new(h.X + c * u - s * lz, h.Z + s * u + c * lz);
	}
	public Vector2 Berth(Coast.Harbour h, Coast.Boat b) => Moor(h, b);
	public static (float u, float v)[] Hull => Pts;   // the points that float
	public const float Keel = 1.3f;   // m of boat under the water
	readonly Dictionary<Coast.Boat, Vector2> berths = new();
	Vector2 DeepBerth(Coast.Harbour h, Coast.Boat b)
	{
		if (berths.TryGetValue(b, out var r)) return r; float c = MathF.Cos(h.Rot), s = MathF.Sin(h.Rot); int row = h.Boats.TakeWhile(q => q != b).Count(q => q.Side == b.Side);
		float lz = b.Side * (4.9f + 4.9f * row), best = -99, u = b.At;
		float Deep(float at) { float m = 99; for (float a = -6; a <= 6; a += 2) foreach (float v in new[] { -1.5f, 1.5f }) { float x = h.X + c * (at + a) - s * (lz + v), z = h.Z + s * (at + a) + c * (lz + v); if (x > 0 && z > 0 && x < T.W && z < T.W) m = MathF.Min(m, sea - T.SampleH(x, z)); } return m; }
		// the first place along the quay with half a metre to spare at low water, else the deepest one (at most half a boat past its end)
		for (float at = 8; at <= 36; at++) { float d = MathF.Min(Deep(at), Keel + 0.5f + C.TideAmp); if (d > best + 0.05f) { best = d; u = at; } }
		return berths[b] = new Vector2(u, lz);
	}

	/// the fishing grounds: two or three spots 400–2000 m out in open, deep water, reachable in a line from each harbour's mouth
	public void Init(Coast c, Terrain t, int seed)
	{
		C = c; T = t; G.Clear(); Known.Clear(); S.Clear(); berths.Clear(); Drv = null; if (!c.On) return; sea = t.Sea.Value; var rng = new Random(seed * 733 + 11); float Rn() => (float)rng.NextDouble();
		string[] fish = { "herring", "mackerel", "cod", "plaice" }; float[] price = { 18, 22, 30, 26 };
		foreach (var h in c.H)
		{
			var gate = Gate(h); int made = 0;
			for (int k = 0; k < 160 && made < 3; k++)
			{
				float a = h.Rot + (Rn() - 0.5f) * 2.4f, d = 400 + Rn() * 1600, x = gate.X + MathF.Cos(a) * d, z = gate.Y + MathF.Sin(a) * d; if (!SeaC(x, z, 6) || t.DeepSea && x > 0 && z > 0 && x < T.W && z < T.W && sea - T.SampleH(x, z, T.H) > WorldGen.ShelfDeep + 5) continue;   // (fish live on the shelf, not over the deep)
				bool ok = true; for (float tt = 0.05f; tt <= 1 && ok; tt += 0.05f) if (!SeaC(gate.X + (x - gate.X) * tt, gate.Y + (z - gate.Y) * tt, 2.5f)) ok = false;
				for (int j = 0; j < 8 && ok; j++) { float b = j / 8f * 6.283f; if (!SeaC(x + MathF.Cos(b) * 90, z + MathF.Sin(b) * 90, 3)) ok = false; }
				if (!ok || G.Any(g => new Vector2(g.X - x, g.Z - z).Length() < 350)) continue;
				int f = rng.Next(4); G.Add(new Ground { X = x, Z = z, Stock = 0.6f + Rn() * 0.4f, Fish = fish[f], Price = price[f], H = h }); made++;
				G[^1].Ph = (x * 0.013f + z * 0.029f) % MathF.Tau; for (int i = 0; i < 5; i++) { var gu = new Coast.Gull { Cx = x, Cz = z, R = 30 + Rn() * 40, Y = 6 + Rn() * 10, A = Rn() * 6.283f, W = (Rn() < 0.5f ? -1 : 1) * (7 + Rn() * 3), Ph = Rn() * 20 }; c.Gulls.Add(gu); G[^1].Gulls.Add(gu); }
			}
			foreach (var b in h.Boats) { var m = Moor(h, b); b.X = m.X; b.Z = m.Y; b.Hd = h.Rot; S[b] = new BoatState { Wait = 20 + Rn() * 240 }; }
		}
		foreach (var w in c.Wrecks) { int f = rng.Next(4); G.Add(new Ground { X = w.X, Z = w.Z, R = 70, Stock = 0.85f + Rn() * 0.15f, Fish = fish[f], Price = MathF.Round(price[f] * 1.3f), Ph = w.X % MathF.Tau }); }   // fish gather at the wrecks
		Log.Info($"fishing: {G.Count} fishing grounds off {c.H.Count} harbours");
	}

	/// a harbour got its real place or went (big worlds): its boats at the quay go along
	public void Moved(Coast.Harbour h)
	{
		foreach (var b in h.Boats) { berths.Remove(b); if (Of(b) is { St: "moor" }) { var m = Moor(h, b); b.X = m.X; b.Z = m.Y; b.Hd = h.Rot; } }
		routes.Clear();
	}
	public bool IsWreck(Ground g) => g.H == null;
	(Ground g, float d)? NearestG(float x, float z) { Ground b = null; float bd = 1e18f; foreach (var g in G) { float d = new Vector2(g.X - x, g.Z - z).Length(); if (d < bd) { bd = d; b = g; } } return b == null ? null : (b, bd); }
	public Coast.Harbour HarbourOf(Coast.Boat b) => C?.H.FirstOrDefault(h => h.Boats.Contains(b));
	public (Coast.Harbour h, float d)? NearestH(float x, float z) { Coast.Harbour b = null; float bd = 1e18f; foreach (var h in C.H) { float d = new Vector2(h.X - x, h.Z - z).Length(); if (d < bd) { bd = d; b = h; } } return b == null ? null : (b, bd); }

	// ---- steering toward a point, keeping off the land: probe ahead and turn toward open water when the way is blocked
	float Steer(Coast.Boat b, BoatState s, float tx, float tz, float dt, float vmax)
	{
		float want = MathF.Atan2(tz - b.Z, tx - b.X);
		int Probe(float a) { int free = 0; foreach (float d in new[] { 12f, 25f, 45f }) { if (Sea(b.X + MathF.Cos(a) * d, b.Z + MathF.Sin(a) * d, C.Ebb > 0 ? Keel + C.Ebb : 1.0f)) free++; else break; } return free; }
		float dist = new Vector2(tx - b.X, tz - b.Z).Length();
		if (Probe(want) < 3 && dist > 40) { float best = want; int bs = -1; foreach (float o in new[] { 0.4f, -0.4f, 0.8f, -0.8f, 1.2f, -1.2f, 1.7f, -1.7f }) { int f = Probe(want + o); if (f > bs) { bs = f; best = want + o; } if (f == 3) break; } want = best; }
		float da = WrapPi(want - b.Hd); b.Hd = WrapPi(b.Hd + Math.Clamp(da, -0.35f * dt, 0.35f * dt));
		float v = Math.Min(vmax, 0.4f + dist * 0.08f) * (MathF.Abs(da) > 1.2f ? 0.4f : 1); s.V += (v - s.V) * Math.Min(1, dt * 0.5f);
		b.X += MathF.Cos(b.Hd) * s.V * dt; b.Z += MathF.Sin(b.Hd) * s.V * dt; return dist;
	}
	/// a long leg along a sea route round the land
	float Nav(Coast.Boat b, BoatState s, float tx, float tz, float dt, float vmax)
	{
		string key = $"{MathF.Round(tx)},{MathF.Round(tz)}";
		if (s.NavKey != key) { s.NavKey = key; s.Nav = Route(new Vector2(b.X, b.Z), new Vector2(tx, tz)); s.NavI = 1; }
		float wx = tx, wz = tz; bool mid = s.Nav != null && s.NavI < s.Nav.Count - 1;
		if (mid) { var w = s.Nav[s.NavI]; wx = w.X; wz = w.Y; if (new Vector2(wx - b.X, wz - b.Z).Length() < 30) s.NavI++; }
		Steer(b, s, wx, wz, dt, mid ? vmax * 1.6f : vmax); return new Vector2(tx - b.X, tz - b.Z).Length();
	}
	readonly Dictionary<string, List<Vector2>> routes = new(); float routesEbb;
	/// A* on a 16 m water grid round both ends (deep first; then shallower; never over land), pulled straight where the water allows
	public List<Vector2> Route(Vector2 a, Vector2 b)
	{
		if (routesEbb != C.Ebb) { routesEbb = C.Ebb; routes.Clear(); }   // tides: ways that are deep enough at low water too
		string key = $"{MathF.Round(a.X / 8)},{MathF.Round(a.Y / 8)}>{MathF.Round(b.X / 8)},{MathF.Round(b.Y / 8)}"; if (routes.TryGetValue(key, out var r0)) return r0;
		const float Cc = 16; float dep = 1, cl = 6;
		bool Wet(float x, float z) => Sea(x, z, C.Ebb > 0 ? dep + C.Ebb + 0.3f : dep);
		bool Los(Vector2 p, Vector2 q) { float d = p.DistanceTo(q); int n = Math.Max(1, (int)MathF.Ceiling(d / 4)); for (int k = 1; k < n; k++) { var m = p.Lerp(q, k / (float)n); if (!Wet(m.X, m.Y)) return false; } return true; }
		List<Vector2> outp = null;
		foreach (var (d0, c0) in new[] { (1.0f, 6f), (0.4f, 4f), (0.05f, 2f) })
		{
			dep = d0; cl = c0; if (Los(a, b)) { outp = new() { a, b }; break; }
			foreach (float M in new[] { 300f, 900f })
			{
				float x0 = Math.Max(0, Math.Min(a.X, b.X) - M), z0 = Math.Max(0, Math.Min(a.Y, b.Y) - M), x1 = Math.Min(T.W, Math.Max(a.X, b.X) + M), z1 = Math.Min(T.W, Math.Max(a.Y, b.Y) + M);
				int NX = (int)MathF.Ceiling((x1 - x0) / Cc), NZ = (int)MathF.Ceiling((z1 - z0) / Cc); var Gr = new bool[NX * NZ];
				for (int j = 0; j < NZ; j++) for (int i = 0; i < NX; i++) { float x = x0 + (i + 0.5f) * Cc, z = z0 + (j + 0.5f) * Cc; Gr[j * NX + i] = Wet(x, z) && Wet(x + cl, z) && Wet(x - cl, z) && Wet(x, z + cl) && Wet(x, z - cl); }
				int Cell(Vector2 p) { int i0 = (int)((p.X - x0) / Cc), j0 = (int)((p.Y - z0) / Cc), best = -1, bd = int.MaxValue; for (int dj = -8; dj <= 8; dj++) for (int di = -8; di <= 8; di++) { int i = i0 + di, j = j0 + dj; if (i < 0 || j < 0 || i >= NX || j >= NZ || !Gr[j * NX + i]) continue; int d = di * di + dj * dj; if (d < bd) { bd = d; best = j * NX + i; } } return best; }
				int s0 = Cell(a), s1 = Cell(b); if (s0 < 0 || s1 < 0) continue;
				var g = new float[NX * NZ]; Array.Fill(g, 1e30f); var from = new int[NX * NZ]; Array.Fill(from, -1); var done = new bool[NX * NZ]; var pq = new PriorityQueue<int, float>();
				float Hh(int n) => new Vector2(n % NX - s1 % NX, n / NX - s1 / NX).Length();
				g[s0] = 0; pq.Enqueue(s0, Hh(s0)); bool found = false;
				while (pq.TryDequeue(out int n, out _))
				{
					if (done[n]) continue; done[n] = true; if (n == s1) { found = true; break; }
					int i = n % NX, j = n / NX;
					for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++)
						{
							if (di == 0 && dj == 0) continue; int ii = i + di, jj = j + dj; if (ii < 0 || jj < 0 || ii >= NX || jj >= NZ) continue; int m = jj * NX + ii; if (!Gr[m] || done[m]) continue;
							if (di != 0 && dj != 0 && (!Gr[j * NX + ii] || !Gr[jj * NX + i])) continue; float ng = g[n] + (di != 0 && dj != 0 ? 1.4142f : 1);
							if (ng < g[m]) { g[m] = ng; from[m] = n; pq.Enqueue(m, ng + Hh(m)); }
						}
				}
				if (!found) continue;
				var raw = new List<Vector2>(); for (int n = s1; n >= 0; n = from[n]) { raw.Add(new Vector2(x0 + (n % NX + 0.5f) * Cc, z0 + (n / NX + 0.5f) * Cc)); if (n == s0) break; }
				raw.Reverse(); raw.Insert(0, a); raw.Add(b);
				outp = new() { raw[0] }; int ii0 = 0; while (ii0 < raw.Count - 1) { int jj = raw.Count - 1; while (jj > ii0 + 1 && !Los(raw[ii0], raw[jj])) jj--; outp.Add(raw[jj]); ii0 = jj; }
				break;
			}
			if (outp != null) break;
		}
		routes[key] = outp; if (routes.Count > 200) routes.Remove(routes.Keys.First()); return outp;
	}

	/// buoyancy at ten points along the hull: heave, pitch and roll, each a spring on its depth below the drawn sea, with damping
	public event Action<float, float, float, float> BowSpray;   // x, y, z, how hard (0..1): the bow digs into a wave
	void Phys(Coast.Boat b, BoatState s, float dt, Vector3 cam, double now)
	{
		if (float.IsNaN(s.Py)) { s.Py = C.Level; s.Vy = s.Pt = s.Wp = s.Rl = s.Wr = 0; }
		if (new Vector2(b.X - cam.X, b.Z - cam.Z).Length() > NearPhys) { s.Py = C.Height(b.X, b.Z, now); s.Vy = s.Pt = s.Wp = s.Rl = s.Wr = 0; Pose(b, s); return; }
		float c = MathF.Cos(b.Hd), sn = MathF.Sin(b.Hd), yr = float.IsNaN(s.Hd0) ? 0 : WrapPi(b.Hd - s.Hd0) / Math.Max(dt, 1e-3f); s.Hd0 = b.Hd; s.Yr += (yr - s.Yr) * Math.Min(1, dt * 3);
		var h = Pts.Select(p => C.Height(b.X + c * p.u - sn * p.v, b.Z + sn * p.u + c * p.v, now)).ToArray();
		float su2 = Pts.Sum(p => p.u * p.u), sv2 = Pts.Sum(p => p.v * p.v);
		float trim = 0.035f * Math.Clamp(s.V / Speed, -0.5f, 1), heel = Math.Clamp(0.03f * s.Yr * s.V, -0.12f, 0.12f); int n = Math.Max(1, (int)MathF.Ceiling(dt / 0.02f)); float hdt = dt / n;
		for (int k = 0; k < n; k++)
		{
			float fy = 0, fp = 0, fr = 0, sp = MathF.Sin(s.Pt), sr = MathF.Sin(s.Rl);
			for (int i = 0; i < Pts.Length; i++) { var (u, v) = Pts[i]; float e = h[i] - (s.Py + u * sp + v * sr), f = Math.Clamp(e + PD, 0, 2 * PD) - PD; fy += f; fp += f * u; fr += f * v; }
			float ay = WH * WH * fy / Pts.Length - 2 * ZH * WH * s.Vy, ap = WP * WP * (fp / su2 + trim) - 2 * ZP * WP * s.Wp, ar = WR * WR * (fr / sv2 + heel) - 2 * ZR * WR * s.Wr;
			s.Vy += ay * hdt; s.Wp += ap * hdt; s.Wr += ar * hdt; s.Py += s.Vy * hdt; s.Pt = Math.Clamp(s.Pt + s.Wp * hdt, -0.5f, 0.5f); s.Rl = Math.Clamp(s.Rl + s.Wr * hdt, -0.5f, 0.5f);
		}
		Pose(b, s);
		float dig = (h[0] + h[1]) / 2 - (s.Py + 5.4f * MathF.Sin(s.Pt)); s.Dry += dt;   // the bow under the water beside it: spray flies
		if (dig > 0.45f && s.V > 2.5f && s.Dry > 0.9f) { s.Dry = 0; BowSpray?.Invoke(b.X + c * 5.6f, s.Py + 0.8f, b.Z + sn * 5.6f, Math.Clamp((dig - 0.45f) * 1.2f + (s.V - 2.5f) / 14, 0, 1)); }
	}
	static void Pose(Coast.Boat b, BoatState s) { b.Y = s.Py; b.Pitch = s.Pt; b.Roll = s.Rl; }

	/// the boats' day, the player's boat, the grounds recovering (real seconds, capped)
	public void Step(float dt, Vector3 cam)
	{
		if (C == null || !C.On) return; dt = Math.Min(dt, 0.5f); double now = Coast.ShaderTime;
		foreach (var g in G)
		{
			g.Stock = Math.Min(1, g.Stock + dt * 0.0015f); if (Drv != null && IsWreck(g) && MathF.Abs(g.X - Drv.X) < 250 && MathF.Abs(g.Z - Drv.Z) < 250 && Known.Add(g)) Say("A wreck lies here on the sea floor: it is on your map now");
			if (g.Gulls.Count > 0 && MathF.Abs(g.X - cam.X) < 1500 && MathF.Abs(g.Z - cam.Z) < 1500) { var q = Shoal(g); foreach (var gu in g.Gulls) { gu.Cx = q.X; gu.Cz = q.Z; } }   // the gulls stay over the shoal
		}
		Clk += dt; if (Drv != null) { bool gone = Beasts?.GullsGone == true; foreach (var gu in mine) { gu.Cx = Drv.X + (gone ? 420 : 0); gu.Cz = Drv.Z; } Hints(); }
		SonarScan();
		foreach (var h in C.H)
		{
			// boats of harbours far from the camera wait (nobody sees them; 1 785 harbours in a 128 km world took 7 ms a frame)
			if ((MathF.Abs(h.X - cam.X) > 3000 || MathF.Abs(h.Z - cam.Z) > 3000) && (Drv == null || !h.Boats.Contains(Drv))) continue;
			foreach (var b in h.Boats)
			{
				var s = Of(b); if (s == null) continue; s.DeckT += dt;
				if (s.St != "moor") foreach (var l in s.Lots) l.Age += dt;
				if (b != Drv)
				{
					var gate = Gate(h);
					switch (s.St)
					{
						case "moor":
							{ var m = Moor(h, b); b.X = m.X; b.Z = m.Y; b.Hd = h.Rot; s.V = 0; if ((s.Wait -= dt) <= 0) { var gs = G.Where(g => g.H == h).ToList(); if (gs.Count == 0) { s.Wait = 600; break; } s.G = gs[rnd.Next(gs.Count)]; s.St = "out"; s.Leg = 0; } break; }
						case "out":
							{ float d = s.Leg == 0 ? Steer(b, s, gate.X, gate.Y, dt, 2.5f) : Nav(b, s, s.G.X, s.G.Z, dt, Speed * 0.8f); if (s.Leg == 0 && d < 15) s.Leg = 1; else if (s.Leg == 1 && d < s.G.R * 0.6f) { s.St = "fish"; s.FishT = 90 + R() * 120; s.A = MathF.Atan2(b.Z - s.G.Z, b.X - s.G.X); s.Net = 0; } break; }
						case "fish":
							{ s.Net = Math.Min(1, s.Net + dt / 20); s.A += dt * 0.025f; Steer(b, s, s.G.X + MathF.Cos(s.A) * s.G.R * 0.5f, s.G.Z + MathF.Sin(s.A) * s.G.R * 0.5f, dt, 1.4f); if ((s.FishT -= dt) <= 0) { s.St = "haul"; s.HaulT = 30; } break; }
						case "haul":
							{ s.V *= 1 - dt * 0.5f; b.X += MathF.Cos(b.Hd) * s.V * dt; b.Z += MathF.Sin(b.Hd) * s.V * dt; s.Net = Math.Max(0, s.Net - dt / 30); if ((s.HaulT -= dt) <= 0) { s.G.Stock = Math.Max(0, s.G.Stock - 0.05f); s.St = "back"; s.Leg = 0; s.Net = 0; } break; }
						case "back":
							{ var m = Moor(h, b); float d = s.Leg == 0 ? Nav(b, s, gate.X, gate.Y, dt, Speed * 0.8f) : Steer(b, s, m.X, m.Y, dt, 1.6f); if (s.Leg == 0 && d < 15) s.Leg = 1; else if (s.Leg == 1 && d < 2.5f) { s.St = "moor"; s.Wait = 120 + R() * 360; } break; }
					}
				}
				else Drive(b, s, dt);
				Phys(b, s, dt, cam, now);
			}
		}
	}

	// ---- the player's boat
	/// take a boat of this harbour: the one clicked (moored or out at work: you take over where it is), else the first one in
	public bool Take(Coast.Harbour h, Coast.Boat pick = null)
	{
		if (pick != null && pick == Drv) return true;
		var b = pick ?? h.Boats.FirstOrDefault(q => Of(q)?.St == "moor"); if (b == null) { Say("All boats of this harbour are out fishing: click one at sea to take it over"); return false; }
		if (Drv != null) Leave();
		var s = Of(b); s.Nav = null; s.NavKey = null; s.G = null; s.Leg = 0; s.Fill = 0; Drv = b; DrvH = h; s.St = "player"; s.V = 0; s.Net = 0; s.NetSt = null; s.NetWant = s.SellWant = s.Snag = s.Torn = false; s.Strain = 0; s.Lights = Night(); InSteer = InThr = 0; Beasts?.NewTrip();
		for (int i = 0; i < 4; i++) { var gu = new Coast.Gull { Cx = b.X, Cz = b.Z, R = 18 + R() * 16, Y = 7 + R() * 6, A = R() * 6.283f, W = (R() < 0.5f ? -1 : 1) * 7, Ph = R() * 20 }; mine.Add(gu); C.Gulls.Add(gu); }   // gulls follow a fishing boat (the web's take)
		Say(Log1.Hint > 0 ? $"Your boat at {h.V?.Name ?? "the harbour"}: the compass points to fish. M: what the harbours pay" : "1/3 · Follow the compass to the circling gulls: the dark water under them is a shoal"); Log1.Hint = Math.Max(1, Log1.Hint); return true;
	}
	public void Leave()
	{
		var b = Drv; if (b == null) return; Beasts?.Leave(); var s = Of(b); Drv = null; s.St = "back"; s.Leg = 0; s.Net = 0; s.NetSt = null; s.NetWant = s.SellWant = s.Snag = false; foreach (var gu in mine) C.Gulls.Remove(gu); mine.Clear();
		Say(s.Kg > 0 ? $"The crew takes the boat home; your {s.Kg:0} kg stay in its hold for next time" : "The crew takes the boat home");
	}
	// ---- the engine telegraph: −1 astern, 0 stop, 1 slow (3.5 knots: the speed to set and tow a net), 2 half, 3 full
	public float OrderV(int o) => o switch { < 0 => -3, 0 => 0, 1 => TowV, 2 => MathF.Max(SpeedMax * 0.5f, 4), _ => SpeedMax };
	public int Order { get { if (InThr < -0.02f) return -1; float v = InThr * SpeedMax; int b = 0; for (int o = 1; o <= 3; o++) if (MathF.Abs(OrderV(o) - v) < MathF.Abs(OrderV(b) - v)) b = o; return b; } }
	public void SetOrder(int o) { o = Math.Clamp(o, -1, 3); InThr = o < 0 ? -1 : OrderV(o) / SpeedMax; if (Drv != null && o > 1) Of(Drv).NetWant = Of(Drv).SellWant = false; }
	/// beside a harbour quay (near enough to sell and fit gear)
	public bool AtQuay => Drv != null && NearestH(Drv.X, Drv.Z) is { } q && q.d <= SellR;
	public double Worth() => NearestH(Drv.X, Drv.Z) is { } q ? Quote(q.h, Of(Drv).Lots) : 0;
	/// sell; still moving: stop first, then sell
	public void SellSoon() { var s = Of(Drv); if (MathF.Abs(s.V) > 1) { SetOrder(0); s.SellWant = true; Say("Stopping at the quay to sell"); } else Sell(); }
	void Drive(Coast.Boat b, BoatState s, float dt)
	{
		Beasts?.Step(b, s, dt); if (s.NetWant && MathF.Abs(s.V) <= NetV + 0.3f) { s.NetWant = false; NetButton(); }
		if (s.SellWant && MathF.Abs(s.V) <= 1) { s.SellWant = false; Sell(); }
		float tv = InThr >= 0 ? Math.Min(InThr * SpeedMax, s.Snag ? 0.5f : s.Net > 0 ? 4.5f : 99) : InThr * 3; if (Beasts != null) tv = Beasts.Limit(tv); s.V += Math.Clamp(tv - s.V, -dt * 1.2f, dt * Accel);
		b.Hd = WrapPi(b.Hd + InSteer * Math.Clamp(MathF.Abs(s.V) / 3, 0.15f, 1) * MathF.Sign(s.V == 0 ? 1 : s.V) * 0.32f * dt);
		float nx = b.X + MathF.Cos(b.Hd) * s.V * dt, nz = b.Z + MathF.Sin(b.Hd) * s.V * dt, sg = MathF.Sign(s.V == 0 ? 1 : s.V);
		float bx = MathF.Cos(b.Hd) * Half * sg, bz = MathF.Sin(b.Hd) * Half * sg; bool deep = Sea(nx + bx, nz + bz, C.Ebb > 0 ? Keel + C.Ebb : 0.6f);   // with tides: only where the keel stays off the bottom at low water
		if (!deep && C.Ebb > 0) deep = Sea(nx + bx, nz + bz, 0.4f - C.Tide) && T.SampleH(nx + bx, nz + bz) < T.SampleH(b.X + bx, b.Z + bz);   // caught in the shallows when the tides were switched on: toward deeper water is always free
		if (!deep) { if (MathF.Abs(s.V) > 1.5f) Say("Aground! Back off with the engine astern"); s.V = 0; }
		else { b.X = nx; b.Z = nz; }
		NetStep(b, s, dt);
	}
	public void NetButton()
	{
		var b = Drv; if (b == null) return; var s = Of(b);
		if (Beasts?.Holding == true) { Beasts.CutNet(); return; }
		if (s.NetSt == "out") { s.NetSt = "haul"; s.Snag = false; Say("Hauling the nets in…"); return; }
		if (s.NetSt != null) return; if (s.Mend > 0) { Say($"The crew is still mending the net ({s.Mend:0} s)"); return; }
		if (s.Kg >= HoldKg) { Say("The hold is full: sell the catch at a harbour first"); return; }
		if (MathF.Abs(s.V) > NetV + 0.3f) { SetOrder(1); s.NetWant = true; return; }   // slow down first; the net goes out by itself
		s.NetSt = "out"; s.Fill = 0; s.Strain = 0; s.Torn = false; s.NetY = 0; s.SnagT = 0; Beasts?.NetOut(); var g = NearestShoal(b.X, b.Z);
		Say(g is { } q && q.d < 90 ? $"Net out: tow it slowly through the {q.g.Fish}" : "Net out, but there are no fish here: look for circling gulls");
	}
	public void Sell()
	{
		var b = Drv; if (b == null) return; var s = Of(b); var hh = NearestH(b.X, b.Z);
		if (hh == null || hh.Value.d > SellR || MathF.Abs(s.V) > 1) { Say("Stop beside a harbour quay to sell"); return; }
		if (s.Kg <= 0) { Say("Nothing in the hold yet"); return; }
		SellAt(hh.Value.h, s);
	}
	// ---- gear for every boat you take out (bought at a harbour quay; kept as Store ids, so it is saved with the store)
	public Store Gear;
	public static readonly (string id, string name, string what, double price)[] Upgrades =
	{
		("nets1", "Better nets", "Nets fill 1.5× faster, hold 900 kg", 40000), ("nets2", "Trawl nets", "Nets fill 2.2× faster, hold 1 200 kg", 120000),
		("engine1", "Bigger engine", "12 m/s (23 kn), quicker to speed", 60000), ("engine2", "Twin diesel", "15 m/s (29 kn), quicker still", 150000),
		("sonar", "Sonar", "Shows the seabed round the boat (in the water and on a small tilted 3D screen)", 200000),
	};
	public bool Owns(string id) => Gear?.Has(id) == true;
	public int NetsLv => Owns("nets2") ? 2 : Owns("nets1") ? 1 : 0;
	public int EngineLv => Owns("engine2") ? 2 : Owns("engine1") ? 1 : 0;
	public float HoldKg => Hold + 300 * NetsLv;
	public float NetMul => NetsLv switch { 2 => 2.2f, 1 => 1.5f, _ => 1 };
	public float SpeedMax => Speed + 3 * EngineLv + (Owns("boatscrew") ? 1.5f : 0);
	public float Accel => 0.9f + 0.35f * EngineLv;
	/// can it be bought now: owned, the level below missing, or the boat not at a quay
	public string UpgradeBlock(string id)
	{
		if (Owns(id)) return "owned";
		if (id.EndsWith("2") && !Owns(id[..^1] + "1")) return "needs the first level";
		var b = Drv; if (b == null) return "take a boat out"; var hh = NearestH(b.X, b.Z);
		if (hh == null || hh.Value.d > SellR || MathF.Abs(Of(b).V) > 1) return "stop beside a quay";
		return null;
	}
	public bool BuyUpgrade(string id)
	{
		var u = Array.Find(Upgrades, q => q.id == id); if (u.id == null || Gear == null) return false;
		var why = UpgradeBlock(id); if (why != null) { Say($"{u.name}: {why}"); return false; }
		if (Money != null && !Money.Has(u.price)) { Say($"Not enough money: {u.name} costs € {Trein.Money.F(u.price)}"); return false; }
		Money?.Spend(u.price, u.name); Gear.Owned.Add(id); Say($"Fitted: {u.name} — {u.what}"); if (id == "sonar") SonarOn = true; return true;
	}

	// ---- sonar: the seabed depth on a grid round the player's boat (snapped to the grid, so the points stay put as the boat moves)
	public const int SonarN = 96; public const float SonarStep = 3f, SonarR = SonarN / 2 * SonarStep;   // 144 m radius
	public bool SonarOn; public readonly float[] SonarDepth = new float[SonarN * SonarN];   // metres below the sea; < 0 = land
	public float SonarX, SonarZ; public int SonarVer; float sonarT;
	public bool SonarShown => SonarOn && Drv != null && Owns("sonar");
	void SonarScan()
	{
		if (!SonarShown) return; var b = Drv; float now = (float)Coast.ShaderTime;
		float cx = MathF.Round(b.X / SonarStep) * SonarStep, cz = MathF.Round(b.Z / SonarStep) * SonarStep;
		if (now - sonarT < 0.25f && cx == SonarX && cz == SonarZ && SonarVer > 0) return;
		sonarT = now; SonarX = cx; SonarZ = cz;
		for (int j = 0; j < SonarN; j++) for (int i = 0; i < SonarN; i++)
			{
				float x = cx + (i - SonarN / 2 + 0.5f) * SonarStep, z = cz + (j - SonarN / 2 + 0.5f) * SonarStep;
				SonarDepth[j * SonarN + i] = C.Level - T.SampleH(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W));
			}
		SonarVer++;
	}

	/// for the boat card: speed, hold, the nearest ground and harbour
	public string Hud()
	{
		var b = Drv; if (b == null) return ""; var s = Of(b); var g = NearestG(b.X, b.Z); var h = NearestH(b.X, b.Z); float kn = MathF.Abs(s.V) * 1.944f;
		string D(float d) => d < 1000 ? $"{d:0} m" : $"{d / 1000:0.0} km";
		return $"{kn:0.0} kn · hold {s.Kg:0}/{HoldKg:0} kg" + (s.NetSt == "out" ? $" · nets out{(s.Fill > 1 ? $" (~{Math.Min(s.Fill, HoldKg - s.Kg):0} kg)" : "")}" : s.NetSt == "haul" ? " · hauling" : "") +
			(g is { } q ? $" · ⚑ {q.g.Fish} {(q.d < q.g.R ? "here" : D(q.d))}" : "") + (h is { } r && s.Kg > 0 ? $" · ⚓ {r.h.V?.Name} {D(r.d)}" : "");
	}
}
