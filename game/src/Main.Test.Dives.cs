using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB6, the balance: two pilots play dive after dive with the real submarine, claw, monsters and workshop. The careful one works one wreck at a time, at half
// speed, within what the hull stands, and comes up when something stirs. The greedy one goes at full speed with the lamps on, on to the next wreck until the rack is
// full, deeper than the hull likes, and stays whatever comes. Self-test "dives"; --dives=<n> sets the number of worlds.
public class DivePilot
{
	public class Trip { public double Income, Repair, Secs; public int Finds, Parts, Wreck, Zone; public bool Lost, Scared, Far; public string Note = ""; }
	public readonly List<Trip> Trips = new(); public readonly bool Greedy; readonly Terrain T; readonly Coast C; public readonly Sub S; public readonly Dive D; public readonly Workshop W; readonly Monsters M; public readonly Money Cash = new(); public readonly Store Gear = new(); readonly Random rnd;
	const float dt = 0.05f, G = 25; readonly int n; double time; public double Spent; public int FittedAt, FoundAt; bool scared; public double Aid;   // (Aid: what the trains earned meanwhile)
	public DivePilot(Terrain t, Coast c, int seed, bool greedy, double aid)
	{
		T = t; C = c; Greedy = greedy; Aid = aid; rnd = new Random(seed); n = (int)(T.W / G); Gear.Owned.Add("sub"); Cash.Cash = 0; S = new Sub { T = t, C = c, Money = Cash, Gear = Gear }; D = new Dive { T = t, C = c, S = S, Money = Cash, Seed = seed }; D.Init(); S.Solid = D.Solid; S.Hold = D.InHold; W = D.Shop = new Workshop { Gear = Gear, D = D, Money = Cash };
		M = new Monsters { T = t, C = c, S = S, D = D, Gear = Gear, Seed = seed, Hunts = () => true, Gentle = () => false }; M.Init(); D.Keep = () => M.Lairs.Select(l => l.At); D.PlaceFerry();
	}
	void Run(float s, Func<bool> stop = null)
	{
		for (float t = 0; t < s && stop?.Invoke() != true; t += dt)
		{
			if (M.Holding) { if (M.CanShock) M.Shock(); else { S.SetOrder(-1); S.InSteer = (int)(time / 1.5) % 2 == 0 ? 1 : -1; } }
			S.Step(dt); D.Step(dt); M.Step(dt); time += dt; if (!Greedy && S.Under && (M.About || M.BigLine != null)) { scared = true; S.Blow = true; }
		}
	}
	bool Wet(int i, int j) => i > 1 && j > 1 && i < n - 1 && j < n - 1 && T.SampleH((i + 0.5f) * G, (j + 0.5f) * G) < C.Level - 4.2f && !C.H.Any(h => MathF.Abs(h.X - (i + 0.5f) * G) < 45 && MathF.Abs(h.Z - (j + 0.5f) * G) < 45);
	int[] Field(float x, float z)
	{
		var f = new int[n * n]; Array.Fill(f, int.MaxValue); var q = new Queue<int>(); int gi = (int)(x / G), gj = (int)(z / G); for (int r = 0; r < 12 && q.Count == 0; r++) for (int b = -r; b <= r; b++) for (int a = -r; a <= r; a++) if (Math.Max(Math.Abs(a), Math.Abs(b)) == r && Wet(gi + a, gj + b)) { int c = (gj + b) * n + gi + a; f[c] = 0; q.Enqueue(c); }
		while (q.Count > 0) { int c = q.Dequeue(), i = c % n, j = c / n; if (f[c] > 400) break; foreach (var (a, b) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) if (f[c + a + b * n] == int.MaxValue && Wet(i + a, j + b)) { f[c + a + b * n] = f[c] + 1; q.Enqueue(c + a + b * n); } } return f;
	}
	/// to a place, at the surface or under water; under water the depth is kept by the ground
	bool Sail(float x, float z, float near, double most, int order)
	{
		var f = new Vector2(x - S.X, z - S.Z).Length() > 60 ? Field(x, z) : null; double t0 = time; while (time - t0 < most)
		{
			float d = new Vector2(x - S.X, z - S.Z).Length(); if (d < near) return true; if ((scared || S.Hull <= 0) && S.Under) return false; float tx = x, tz = z; int i = (int)(S.X / G), j = (int)(S.Z / G); if (d > 45 && f != null) { int best = int.MaxValue; for (int b = -3; b <= 3; b++) for (int a = -3; a <= 3; a++) { int u = i + a, v = j + b; if (u < 0 || v < 0 || u >= n || v >= n || f[v * n + u] >= best) continue; bool clear = true; for (int k = 1; k < 6 && clear; k++) if (T.SampleH(S.X + ((u + 0.5f) * G - S.X) * k / 6, S.Z + ((v + 0.5f) * G - S.Z) * k / 6) > C.Level - 3.4f) clear = false; if (clear) { best = f[v * n + u]; tx = (u + 0.5f) * G; tz = (v + 0.5f) * G; } } }
			float da = Mathf.AngleDifference(S.Hd, MathF.Atan2(tz - S.Z, tx - S.X)); S.InSteer = Math.Clamp(da * 2.5f, -1, 1); S.SetOrder(d < 40 || MathF.Abs(da) > 0.9f ? 1 : order); Run(0.25f);
		}
		return false;
	}
	bool Missing(Find f) => f.What == "part" && Workshop.All.Any(w => w.Part == f.Id && !Gear.Has(w.Id)) && !D.Stock.Contains(f.Id) && !D.Hold.Any(h => h.F == f);
	float Dp(Dive.Site s) => C.Level - s.Y; bool Get(Dive.Site s, Dive.Item i) => Missed.GetValueOrDefault(i) < 2 && !(s.Ship && s.Shut && i.In && (i.X - s.X) * MathF.Cos(s.W.Rot) + (i.Z - s.Z) * MathF.Sin(s.W.Rot) < 2);
	float Worth(Dive.Item i) => (float)(Missing(i.F) ? 60000 : i.F.What == "treasure" ? i.F.Pay : i.F.What == "chart" ? 3000 : i.F.What == "goods" ? i.Pay : 0) / i.F.Size;
	/// where to: things seen and left behind that are still wanted, else the next wreck, first where parts are still to be found
	Dive.Site Lead(Vector2 at, HashSet<Dive.Site> not, float most)
	{
		float max = S.MaxDepth + (Greedy && S.Hull > 0.8f ? 8 : -3); int want = Workshop.All.Where(w => !Gear.Has(w.Id) && !D.Dealt.Contains(w.Part)).Select(w => Find.Of(w.Part).Zone).DefaultIfEmpty(9).Min();
		float Far(Dive.Site s) => new Vector2(s.X - at.X, s.Z - at.Y).Length(); var ok = D.Sites.Where(s => !not.Contains(s) && !s.Ferry && s.Left && Dp(s) < max && Far(s) < most).ToList();
		return ok.Where(s => s.Open && s.Items.Any(i => Get(s, i) && Missing(i.F))).OrderBy(Far).FirstOrDefault() ?? ok.Where(s => s.Lost && s.Items.Count > 0).OrderBy(Far).FirstOrDefault() ?? ok.Where(s => !s.Open && s.W != null).OrderBy(s => (want < 9 && s.Zone == want ? 0 : 1e5f) - (want == 9 ? s.Zone * 2e4f : 0) + Far(s)).FirstOrDefault() ?? ok.Where(s => s.Items.Any(i => Get(s, i))).OrderByDescending(s => s.Items.Max(i => Worth(i))).FirstOrDefault();
	}
	public double Sum(int k) => Trips.Take(k).Sum(t => t.Income); public string Beasts => $"{M.Grabs}/{M.Rams}/{M.Slaps}/{M.Knocks}";
	public Trip Go()
	{
		var tr = new Trip(); Trips.Add(tr); Cash.Cash += Aid; if (Trips.Count % 3 == 0) D.Uncover(); time = 0; scared = false; var not = new HashSet<Dive.Site>(); Dive.Site s = null; Coast.Harbour h = null;
		// the harbour nearest to the lead (you choose where to go aboard)
		for (int k = 0; k < 12 && h == null; k++) { s = Lead(new Vector2(S.X, S.Z), not, 1e9f); if (s == null) break; h = C.H.Where(q => S.Berth(q) != null).OrderBy(q => new Vector2(q.X - s.X, q.Z - s.Z).Length()).FirstOrDefault(); var f = Field(s.X, s.Z); var b = S.Berth(h).Value; if (new Vector2(h.X - s.X, h.Z - s.Z).Length() > 3500 || Around(f, b) == int.MaxValue) { not.Add(s); h = null; } }
		if (h == null) { tr.Note = "nothing left to dive for"; return tr; } if (!S.Take(h)) { tr.Note = "no berth"; return tr; } double cash0 = Cash.Cash; tr.Zone = s.Zone;
		if (S.Hull < 0.995f) { double c = Cash.Cash; S.Repair(); tr.Repair = c - Cash.Cash; }
		while (s != null)
		{
			not.Add(s); if (!Sail(s.X, s.Z, 14, 900, Greedy || !S.Under ? 3 : 2)) { tr.Note += $"not there ({new Vector2(s.X - S.X, s.Z - S.Z).Length():0} m) "; if (scared || S.Hull <= 0) break; } D.Look(); tr.Wreck++;
			var seen = new HashSet<Dive.Item>(); while (!scared && S.Hull > 0)
			{
				if (S.Under && S.Batt < (Greedy ? 0.12f : 0.35f)) { S.Blow = true; S.SetOrder(0); Run(200, () => !S.Under); if (Greedy) Run(30); else break; }
				float dark = MathF.Exp(-S.Depth / 36); S.Lights = Greedy || S.Under && dark < 0.3f; if (Greedy && S.Under && S.PingReady) S.Ping();
				var i = D.Near.Where(q => !seen.Contains(q) && D.Room(q.F) && Worth(q) > 0 && new Vector2(q.X - s.X, q.Z - s.Z).Length() < 60 && (q.At == null || Get(q.At, q))).OrderByDescending(Worth).FirstOrDefault(); if (i == null) break; seen.Add(i); Take(i);
			}
			if (scared || S.Hull <= 0) break; int room = D.Rack - D.Used; if (room < 2 || !Greedy && (D.Used >= 4 || S.Batt < 0.6f) || time > (Greedy ? 1100 : 700)) break; var here = Field(S.X, S.Z); do { s = Lead(new Vector2(S.X, S.Z), not, Greedy ? 1200 : 600); if (s == null || Around(here, new Vector2(s.X, s.Z)) is var w && w < 100) break; not.Add(s); } while (true);
		}
		tr.Scared = scared; if (S.Under) { S.Blow = true; S.InRise = 0; S.SetOrder(0); Run(300, () => !S.Under); } tr.Lost = S.Hull <= 0; scared = false; tr.Finds = D.Hold.Count; tr.Parts = D.Hold.Count(q => Missing(q.F) || q.F.What == "part");
		var way = Field(S.X, S.Z); var home = C.H.Where(q => S.Berth(q) != null).OrderBy(q => Around(way, S.Berth(q).Value)).First(); var qy = S.Berth(home).Value; if (!Sail(qy.X, qy.Y, 40, 900, 3)) tr.Note += "not home "; S.SetOrder(0); Run(3); tr.Secs = time; double c1 = Cash.Cash; if (D.Hold.Count > 0 && !D.CanUnload) { tr.Note += "no quay "; S.On = false; } D.Unload(); foreach (var id in D.Stock.ToList()) if (Find.Of(id).What == "treasure") D.SellTreasure(id); tr.Income = Cash.Cash - c1;
		if (S.Hull < 0.995f) { double c = Cash.Cash; S.Repair(); tr.Repair += c - Cash.Cash; }
		foreach (var w in Workshop.All) if (!Gear.Has(w.Id) && D.Stock.Contains(w.Part) && W.Block(w) == null && Cash.Has(w.Price)) { Spent += w.Price; W.Do(w.Id); }
		if (FoundAt == 0 && Workshop.All.All(w => Gear.Has(w.Id) || D.Stock.Contains(w.Part))) FoundAt = Trips.Count; if (FittedAt == 0 && Workshop.All.All(w => Gear.Has(w.Id))) FittedAt = Trips.Count; S.Stop(); return tr;
	}
	int Around(int[] f, Vector2 b) { int i = (int)(b.X / G), j = (int)(b.Y / G), m = int.MaxValue; for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++) if (i + x >= 0 && j + y >= 0 && i + x < n && j + y < n) m = Math.Min(m, f[(j + y) * n + i + x]); return m; }
	public readonly Dictionary<Dive.Item, int> Missed = new(); public readonly List<string> Stuck = new();
	void Take(Dive.Item i)
	{
		double tt = time; Reach(i); if (D.Hold.Contains(i) || scared || S.Hull <= 0) return; Missed[i] = Missed.GetValueOrDefault(i) + 1; var r = D.Root;
		Stuck.Add($"dive {Trips.Count} {i.F.Id}{(i.In ? " in hold" : "")} at {i.At?.Name} zone {i.At?.Zone}, {C.Level - i.Y:0.0} m deep, boat {new Vector2(i.X - r.X, i.Z - r.Z).Length():0.0} m off, {S.Y - Sub.Keel - i.Y:0.0} m above, free {S.Free:0.0}, under {S.Under}, batt {S.Batt:0.00}, ground there {C.Level - T.SampleH(i.X, i.Z):0.0}, item0 {D.Item0?.F.Id}, {time - tt:0} s, blow {S.Blow}, hull {S.Hull:0.00}, rack {D.Used}/{D.Rack}, near {D.Near.Contains(i)}, {how}");
	}
	// close to a wreck in shallow water the boat goes round it: a map of 5 m squares, 100 m to each side, with what stands in the way
	const int K = 41; const float Q = 5; static float Px(float x, int i) => x + (i - K / 2) * Q;
	/// where a boat afloat can be round a place, and how far each square is from there
	public static int[] Near5(Terrain T, float level, Func<float, float, float> solid, float x, float z, float reach, float wide = 4.5f)
	{
		var ok = new bool[K * K]; for (int j = 0; j < K; j++) for (int i = 0; i < K; i++) { float m = -1e9f, a = Px(x, i), b = Px(z, j); foreach (var (u, w) in new[] { (0f, 0f), (wide, 0), (-wide, 0), (0, wide), (0, -wide), (wide * 0.7f, wide * 0.7f), (-wide * 0.7f, wide * 0.7f), (wide * 0.7f, -wide * 0.7f), (-wide * 0.7f, -wide * 0.7f) }) m = Math.Max(m, Math.Max(T.SampleH(a + u, b + w), solid(a + u, b + w))); ok[j * K + i] = m < level - 3; }
		var f = new int[K * K]; Array.Fill(f, int.MaxValue); var q = new Queue<int>(); for (int c = 0; c < K * K; c++) if (ok[c] && new Vector2(Px(x, c % K) - x, Px(z, c / K) - z).Length() < reach) { f[c] = 0; q.Enqueue(c); }
		while (q.Count > 0) { int c = q.Dequeue(), i = c % K, j = c / K; foreach (var (a, b) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }) if (a >= 0 && b >= 0 && a < K && b < K && ok[b * K + a] && f[b * K + a] == int.MaxValue) { f[b * K + a] = f[c] + 1; q.Enqueue(b * K + a); } } return f;
	}
	/// how the boat can lie to take it: a place and a heading with nothing under the hull that keeps it too high, and a clear way in from behind
	public static (Vector2 at, float hd, float back)? Pose(Terrain T, float level, Func<float, float, float> solid, Dive.Item it, float slack = 0.4f, List<float> not = null)
	{
		float Under(Vector2 p, Vector2 d, float grow = 0) { float m = -1e9f; foreach (var (u, w) in new[] { (5f, 0f), (2.5f, 2f), (2.5f, -2f), (0, 0), (0, 2.2f), (0, -2.2f), (-2.8f, 1.7f), (-2.8f, -1.7f), (-5.8f, 0) }) { float x = p.X + d.X * u - d.Y * w * (1 + grow), z = p.Y + d.Y * u + d.X * w * (1 + grow); m = Math.Max(m, Math.Max(T.SampleH(x, z), solid(x, z))); } return m; }
		(Vector2, float, float)? best = null; float low = it.Y + (it.In ? 4.4f : Dive.ReachDown) - Sub.Clear - slack, bs = 1e9f; for (int k = 0; k < 32; k++) for (float e = -4; e <= 5; e += 1) for (float side = -3; side <= 3; side += 1.5f)
			{
				float a = k * MathF.Tau / 32; if (not != null && not.Any(q => MathF.Abs(Mathf.AngleDifference(q, a)) < 0.7f)) break; var d = new Vector2(MathF.Cos(a), MathF.Sin(a)); var p = new Vector2(it.X, it.Z) - d * (2.6f + e) + new Vector2(-d.Y, d.X) * side; if (e * e + side * side > 30) continue; float m = Math.Max(Under(p, d), Under(p, d, 0.35f) - (it.In ? 0 : 1)); if (it.In) m = Math.Max(m, Math.Max(Under(p + d * 0.7f, d), Under(p - d * 0.7f, d))); if (m > low || m + Sub.Keel > level - Sub.Draft - 0.3f) continue; float back = 0; if (!it.In) for (float b = 4; b <= 14; b += 2) if (Under(p - d * b, d) + Sub.Keel < level - 0.6f) back = b; else break; else back = 16;
				if (back < 6) continue; float sc = MathF.Sqrt(e * e + side * side) + 0.4f * Math.Max(0, m - it.Y) + (14 - Math.Min(14, back)) * 0.3f; if (sc < bs) { bs = sc; best = (p, a, back); }
			}
		return best;
	}
	/// round what stands in the way, afloat, to within 3 m
	bool Round(float x, float z)
	{
		if (S.Under) return true; var f = Near5(T, C.Level, D.Solid, x, z, 5); { int c = Math.Clamp((int)MathF.Round((S.Z - z) / Q) + K / 2, 0, K - 1) * K + Math.Clamp((int)MathF.Round((S.X - x) / Q) + K / 2, 0, K - 1); if (f[c] == int.MaxValue) f = Near5(T, C.Level, D.Solid, x, z, 5, 2.2f); } double t0 = time, push = 0; var last = new Vector2(S.X, S.Z); double lt = time; while (time - t0 < 60)
		{
			if (time - lt > 8) { if (last.DistanceTo(new Vector2(S.X, S.Z)) < 2.5f) push = time + 14; last = new(S.X, S.Z); lt = time; }   // (it touches: engine on, then it slides free)
			if (new Vector2(x - S.X, z - S.Z).Length() < 3) return true; int i = (int)MathF.Round((S.X - x) / Q) + K / 2, j = (int)MathF.Round((S.Z - z) / Q) + K / 2, best = int.MaxValue; float tx = x, tz = z; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int u = i + a, v = j + b; if (u >= 0 && v >= 0 && u < K && v < K && f[v * K + u] < best) { best = f[v * K + u]; tx = Px(x, u); tz = Px(z, v); } }
			if (best == int.MaxValue) { S.SetOrder(-1); Run(2); S.SetOrder(0); return false; } if (best == 0) { tx = x; tz = z; } float da = Mathf.AngleDifference(S.Hd, MathF.Atan2(tz - S.Z, tx - S.X)); S.InSteer = Math.Clamp(da * 3, -1, 1); S.SetOrder(time < push ? (int)(push / 30) % 2 == 0 ? 1 : -1 : MathF.Abs(da) > 0.5f ? 0 : 1); Run(0.2f); if (S.Hull <= 0 || scared && S.Under) return false;
		}
		return false;
	}
	string how = "";
	void Reach(Dive.Item i)
	{
		how = "";
		var tried = new List<float>(); for (int go = 0; go < 3 && !scared && S.Hull > 0; go++) { if (Pose(T, C.Level, D.Solid, i, i.In ? 0.6f : 0.4f, tried) is not var (at, hd, back)) break; tried.Add(hd); if (ReachFrom(i, at, hd, back)) return; }
	}
	bool ReachFrom(Dive.Item i, Vector2 at, float hd, float back)
	{
		var d = new Vector2(MathF.Cos(hd), MathF.Sin(hd)); var from = at - d * back; float up = Math.Min(i.Y + (i.In ? 22 : 15), C.Level);
		void Height() => S.InRise = !S.Under ? 0 : up > C.Level - 4 ? 1 : Math.Clamp((up - S.Y) * 0.6f, -1, 1); bool Off() => scared || S.Hull <= 0; if (S.Under) { S.SetOrder(0); S.InRise = 1; Run(25, () => S.Y > up - 2 || !S.Under); S.InRise = 0; }
		for (int k = 0; k < 1; k++)
		{
			if (up > C.Level - 4) { if (!Round(from.X, from.Y)) { how += $"not round to {from - new Vector2(S.X, S.Z)}; "; continue; } } else { double t1 = time; while (time - t1 < 70 && !Off() && from.DistanceTo(new Vector2(S.X, S.Z)) is var l && l > 2.5f) { float a = Mathf.AngleDifference(S.Hd, MathF.Atan2(from.Y - S.Z, from.X - S.X)); S.InSteer = Math.Clamp(a * 3, -1, 1); S.SetOrder(MathF.Abs(a) > 0.4f ? 0 : 1); Height(); if (!S.Under) S.InRise = -1; Run(0.2f); } }
			double t0 = time; S.SetOrder(0); while (time - t0 < 25 && !Off() && MathF.Abs(Mathf.AngleDifference(S.Hd, hd)) > 0.02f) { S.InSteer = Math.Clamp(Mathf.AngleDifference(S.Hd, hd) * 3, -1, 1); Height(); Run(0.1f); }
			t0 = time; while (time - t0 < 25 && !Off() && (new Vector2(S.X, S.Z) - at).Dot(d) < -1.2f) { float v = (new Vector2(S.X, S.Z) - at).Dot(new Vector2(-d.Y, d.X)); S.InSteer = Math.Clamp((Mathf.AngleDifference(S.Hd, hd) - v * 0.12f) * 3, -1, 1); S.SetOrder(1); Height(); Run(0.1f); }
			S.SetOrder(0); S.InSteer = 0; Run(2); t0 = time; S.InRise = -1; Run(140, () => D.InReach(i) && (i.In || S.Y - Sub.Keel - i.Y < 6.3f) || Off() || time - t0 > 6 && MathF.Abs(S.W) < 0.05f); S.InRise = 0; if (D.InReach(i) || Off()) break; how += $"down {S.Y - Sub.Keel - i.Y:0.0} above, free {S.Free:0.0}, {at.DistanceTo(new Vector2(S.X, S.Z)):0.0} m off, under {S.Under}; "; S.InRise = 1; Run(8, () => !S.Under); S.InRise = 0;
		}
		if (!D.InReach(i)) return false; D.Use = true; Run(10, () => D.Hold.Contains(i) || scared); D.Use = false; Run(1.2f, () => D.Carry == null); return D.Hold.Contains(i);
	}
}

public partial class Main
{
	async System.Threading.Tasks.Task TestDives(Action<bool, string> Check)
	{
		var T = World.T; var C = World.Coast; if (C?.On != true) { Check(false, "dives: no sea in the test world"); return; }
		var args = OS.GetCmdlineUserArgs(); string arg = args.FirstOrDefault(q => q.StartsWith("--dives="))?[8..]; int seeds = arg != null ? int.Parse(arg) : 3; bool all = args.Contains("--trips"); const int N = 18; double aid = args.Contains("--noaid") ? 0 : 10000; ulong t0 = Time.GetTicksMsec();
		// can the submarine lie so that the claw gets it? Everything in every wreck of four worlds, the wreck itself in the way; and lying still above a hold, close to its walls, it goes down into it
		{
			int n = 0, holds = 0, down = 0; var bad = new List<string>(); for (int seed = 100; seed < 104; seed++)
			{
				var sb = new Sub { T = T, C = C, Gear = new Store() }; var d = new Dive { T = T, C = C, S = sb, Seed = seed }; d.Init(); sb.Solid = d.Solid; sb.Hold = d.InHold; foreach (var st in d.Sites.Where(q => q.W != null && !q.Ferry).ToList())
				{
					sb.X = st.X; sb.Z = st.Z; sb.On = true; d.Look(); if (!st.Open) d.Open(st); foreach (var i in st.Items.Where(i => !Dive.Loco.Contains(i.F.Id)))
					{
						sb.X = st.X; sb.Z = st.Z; d.Look(); n++; if (DivePilot.Pose(T, C.Level, d.Solid, i, 0) is not var (at, hd, _)) { bad.Add($"{i.F.Id} at {st.Name}, {C.Level - i.Y:0.0} m"); continue; } if (!i.In) continue;
						holds++; sb.Put(at.X, at.Y, st.Y + 20, hd); sb.InRise = -1; for (float t = 0; t < 40 && !d.InReach(i); t += 0.05f) sb.Step(0.05f); if (d.InReach(i)) down++;
					}
				}
			}
			Check(n > 200 && bad.Count == 0 && holds > 8 && down == holds, $"dives: the claw can get at all {n} things in the wrecks of four worlds ({bad.Count} not: {string.Join("; ", bad.Take(5))}); lying still above a hold it goes down to {down} of {holds} things in it");
		}
		// two pilots, dive after dive, on worker threads: the careful one and the greedy one, in some worlds, until everything is fitted and at least twelve times
		var P = new DivePilot[seeds * 2]; var why = new string[seeds * 2];
		await System.Threading.Tasks.Task.Run(() => System.Threading.Tasks.Parallel.For(0, P.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, i => { try { var p = P[i] = new DivePilot(T, C, 100 + i / 2, i % 2 == 1, aid); for (int k = 0; k < N && (all || k < 12 || p.FittedAt == 0); k++) p.Go(); } catch (Exception e) { why[i] = e.ToString(); } }));
		for (int i = 0; i < P.Length; i++)
		{
			if (why[i] != null) { Check(false, $"dives: pilot {i} stopped: {why[i][..Math.Min(500, why[i].Length)]}"); return; } var p = P[i]; Log.Info($"dives: {(p.Greedy ? "greedy" : "careful")} {i / 2}: parts by {p.FoundAt}, fitted by {p.FittedAt}, {p.Sum(12) / 12000:0.0}k a dive (first 5: {p.Sum(5) / 5000:0.0}k), grabs {p.Beasts}, lost {p.Trips.Count(t => t.Lost)}, repairs {p.Trips.Sum(t => t.Repair) / 1000:0}k, left {p.Cash.Cash / 1000:0}k, open: {string.Join(" ", Workshop.All.Where(w => !p.Gear.Has(w.Id)).Select(w => w.Part))}; " + string.Join(" | ", p.Trips.Select((t, k) => $"{k + 1}: z{t.Zone} {t.Income / 1000:0.0}k −{t.Repair / 1000:0.0} {t.Finds}f{t.Parts}p {t.Secs / 60:0}m{(t.Lost ? " LOST" : "")}{(t.Scared ? " scared" : "")} {t.Note}"))); if (all) foreach (var q in p.Stuck.Take(5)) Log.Info($"dives: missed: {q}");
		}
		var ca = P.Where(p => !p.Greedy).ToList(); var gr = P.Where(p => p.Greedy).ToList(); double early = ca.Average(p => p.Sum(5) / 5), c12 = ca.Average(p => p.Sum(12) / 12), g12 = gr.Average(p => p.Sum(12) / 12), cr = ca.Average(p => p.Trips.Take(12).Sum(t => t.Repair)), gt = gr.Average(p => p.Trips.Take(12).Sum(t => t.Repair)); int empty = P.Sum(p => p.Trips.Take(12).Count(t => t.Finds == 0 && !t.Lost)); double mins = P.Average(p => p.Trips.Take(12).Average(t => t.Secs)) / 60;
		Check(early is > 8000 and < 15000 && ca.All(p => p.Sum(12) > p.Trips.Take(12).Sum(t => t.Repair) + 60000) && g12 > c12 * 1.15 && gt > cr, $"dives: {seeds} worlds, 12 dives each of {mins:0} minutes: careful € {early:0} a dive at first and € {c12:0} over all with € {cr:0} of repairs, greedy € {g12:0} with € {gt:0} of repairs and {gr.Sum(p => p.Trips.Count(t => t.Lost))} hauls lost");
		Check(P.All(p => p.FittedAt is >= 9 and <= N) && ca.Average(p => p.FittedAt) is >= 12 and <= 18 && empty == 0, $"dives: all {Workshop.All.Length} upgrades fitted after {string.Join(", ", ca.Select(p => p.FittedAt))} careful and {string.Join(", ", gr.Select(p => p.FittedAt))} greedy dives (0: never); {empty} dives came home with nothing");
		Log.Info($"dives: {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s");
	}
}
