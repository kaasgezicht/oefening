using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Contracts for the submarine (plan step SUB6), like the rescue missions: three on offer at every harbour, one taken at a time, paid when it is done.
//  - Lost cargo: a sealed crate on the sea floor. The claw takes it, any harbour quay takes it in.
//  - Bridge piers: your own bridge over the sea. Look at up to three piers from close by, a few seconds each. Only offered when there is such a bridge.
//  - A whale in a net: cut the four ropes that hold it down. It thanks you: it knows where a wreck lies.
//  - A lost wagon: hold still above it, fill its air bags, move away; a tug does the rest.
// What is on offer follows from the world, the harbour, the day and how many were done, so nothing of it is saved; the one you took is.
public class Contracts
{
	public class Point { public float X, Y, Z, K; public bool Done; public Vector3 At => new(X, Y, Z); }   // (K: how far, 0 to 1)
	public class Job { public string Kind, From, Where; public float X, Y, Z, Rot, Deep, D; public double Pay; public bool Bridge; public List<Point> P = new(); public int Left => P.Count(q => !q.Done); }
	/// what goes its own way once it is free: the whale, the wagon under its bags
	public class Freed { public string Kind; public Vector3 At; public float Rot, V, T; }
	public Terrain T; public Coast C; public Sub S; public Dive D; public TrackNet Net; public Villages Vil; public Money Money; public Action<string> Say = _ => { }; public Action Sing; public Func<int> Day = () => 0; public int Seed;
	public Job M; public int Done, Round, Whales, Finished; public readonly List<Freed> Going = new();   // (Finished: counts, for the sound)
	/// the place in reach now, and whether you are busy with it
	public Point Aim; public bool Working; float songT, lookT;
	public const float PierS = 3, RopeS = 2.5f, BagS = 6, PierR = 12, Beside = 8, WagonTop = 3.4f, WhaleUp = 5;

	// ---- what is on offer
	const int N = 161; const float St = 30; readonly Dictionary<Coast.Harbour, List<Vector2>> open = new();
	/// the deeper water a submarine reaches from this harbour: middles of squares of 30 m, joined to its berth, within 2.4 km
	List<Vector2> Open(Coast.Harbour h, Vector2 b)
	{
		if (open.TryGetValue(h, out var L)) return L; L = new(); var wet = new bool[N * N]; float Px(int i) => b.X + (i - N / 2) * St; float Pz(int j) => b.Y + (j - N / 2) * St;
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float x = Px(i), z = Pz(j); wet[j * N + i] = x > 80 && z > 80 && x < T.W - 80 && z < T.W - 80 && T.SampleH(x, z) < C.Level - 5; }
		var todo = new Queue<int>(); for (int j = -4; j <= 4; j++) for (int i = -4; i <= 4; i++) { int c = (N / 2 + j) * N + N / 2 + i; if (wet[c]) { wet[c] = false; todo.Enqueue(c); } }   // (the berth itself may be shallower)
		while (todo.Count > 0) { int c = todo.Dequeue(), i = c % N, j = c / N; L.Add(new Vector2(Px(i), Pz(j))); foreach (var (a, e) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }) if (a >= 0 && e >= 0 && a < N && e < N && wet[e * N + a]) { wet[e * N + a] = false; todo.Enqueue(e * N + a); } }
		return open[h] = L;
	}
	float Deep(float x, float z) => C.Level - T.SampleH(x, z);
	string VName(float x, float z) => Vil?.Nearest(x, z, 1e9f)?.Name ?? "the coast";
	static double Round100(double v) => Math.Round(v / 100) * 100;
	(string key, List<Job> L) last;
	/// three contracts (two at the least) for a harbour, all within what the hull stands and joined to it by deep water
	public List<Job> Offers(Coast.Harbour h)
	{
		if (h == null || C?.On != true) return new(); if (S.Berth(h) is not { } b) { h = S.Near(h.X, h.Z); if (h == null) return new(); b = S.Berth(h).Value; }
		int hi = C.H.IndexOf(h); string key = $"{hi},{Round},{Day()},{S.HullLv},{Net?.Segs.Count},{Net?.Segs.Sum(s => s.Id)}"; if (last.key == key) return last.L;
		var L = new List<Job>(); var rnd = new Random((int)((uint)(Seed * 7919 + hi * 104729 + Round * 1299709 + Day() * 15485863) & 0x7fffffff)); var sea = Open(h, b); var bridges = Bridges(sea, b); var kinds = new List<string> { "cargo", "whale", "wagon" }; for (int i = 2; i > 0; i--) { int k = rnd.Next(i + 1); (kinds[i], kinds[k]) = (kinds[k], kinds[i]); } if (bridges.Count > 0) kinds.Insert(rnd.Next(3), "piers"); kinds.Add("cargo"); kinds.Add("cargo"); List<Coast.Harbour> next = null;
		foreach (var kind in kinds)
		{
			if (L.Count == 3) break; var m = kind switch { "piers" => Piers(bridges, b, rnd), "wagon" => Wagon(bridges, sea, b, rnd, L), _ => Spot(kind, sea, b, rnd, L) };
			// a harbour on a small bay has hardly any deep water of its own: then it is off one of the next harbours
			if (m == null) { next ??= C.H.Where(q => q != h && (T.Land == null || q.Set)).OrderBy(q => new Vector2(q.X - h.X, q.Z - h.Z).LengthSquared()).Where(q => S.Berth(q) != null).Take(5).ToList(); foreach (var o in next) { var ob = S.Berth(o).Value; if ((m = Spot(kind, Open(o, ob), ob, rnd, L)) != null) break; } }
			if (m == null) continue;
			m.Kind = kind; m.From = h.V?.Name ?? "the harbour"; m.D = new Vector2(m.X - b.X, m.Z - b.Y).Length(); m.Deep = C.Level - m.P.Select(p => p.Y).Append(m.Y).Min(); m.Where = VName(m.X, m.Z);
			m.Pay = Round100(kind switch { "piers" => 3000 + 1400 * m.P.Count, "whale" => 7500, "wagon" => 6500 + 45 * m.Deep, _ => 4500 + 55 * m.Deep } + m.D * 1.2f); L.Add(m);
		}
		last = (key, L); return L;
	}
	/// level enough round it for something of this size (r: half its length)
	bool Level(float x, float z, float r, float un) { float h = T.SampleH(x, z); for (int k = 0; k < 8; k++) { float a = k * MathF.PI / 4; if (MathF.Abs(T.SampleH(x + MathF.Cos(a) * r, z + MathF.Sin(a) * r) - h) > un) return false; } return true; }
	bool Clear(float x, float z, List<Job> L) => !D.Sites.Any(q => MathF.Abs(q.X - x) < 70 && MathF.Abs(q.Z - z) < 70) && !L.Any(q => new Vector2(q.X - x, q.Z - z).Length() < 120) && (D.Keep == null || !D.Keep().Any(k => new Vector2(k.X - x, k.Z - z).Length() < 260));
	Job Spot(string kind, List<Vector2> sea, Vector2 b, Random rnd, List<Job> L)
	{
		// (at first where there is something to dive for; a sea without such places gives its deepest ones)
		if (sea.Count == 0) return null; float max = S.MaxDepth - 5, lo = kind == "cargo" ? S.HullLv == 0 ? 15 : Sub.HullDepth[S.HullLv - 1] * 0.6f : kind == "whale" ? 18 : 16, hi = kind == "whale" ? Math.Min(max, 42) : kind == "wagon" ? Math.Min(max, 90) : max, r = kind == "whale" ? 11 : kind == "wagon" ? 6 : 3;
		for (int pass = 0; pass < 4; pass++, lo *= 0.7f) for (int k = 0; k < 500; k++)
			{
				var q = sea[rnd.Next(sea.Count)]; float x = q.X + ((float)rnd.NextDouble() - 0.5f) * 20, z = q.Y + ((float)rnd.NextDouble() - 0.5f) * 20, d = q.DistanceTo(b), dp = Deep(x, z); if (dp < Math.Max(lo, kind == "whale" ? 13 : 8) || dp > hi || d < 250 || d > 1100 + 450 * pass || !Level(x, z, r, r * (0.25f + 0.08f * pass)) || !Clear(x, z, L)) continue;
				return Lay(kind, x, z, (float)rnd.NextDouble() * MathF.Tau);
			}
		return null;
	}
	Job Lay(string kind, float x, float z, float rot)
	{
		float g = T.SampleH(x, z); var m = new Job { X = x, Z = z, Y = g, Rot = rot }; float c = MathF.Cos(rot), s = MathF.Sin(rot);
		if (kind == "wagon") m.P.Add(new Point { X = x, Z = z, Y = g + WagonTop });
		if (kind == "whale") { for (int i = 0; i < 4; i++) { float u = i < 2 ? 5.5f : -7.5f, v = i % 2 == 0 ? -8 : 8, px = x + c * u - s * v, pz = z + s * u + c * v; m.P.Add(new Point { X = px, Z = pz, Y = T.SampleH(px, pz) + 1 }); m.Y = Math.Max(m.Y, m.P[i].Y - 1); } m.Y += WhaleUp; }
		return m;
	}
	/// your bridges with piers in this water: each with the piers a submarine can get to
	List<(Seg s, Span sp, List<Point> P)> Bridges(List<Vector2> sea, Vector2 b)
	{
		var L = new List<(Seg, Span, List<Point>)>(); if (Net == null) return L; HashSet<(int, int)> near = null; Seg[] segs = null; (int, int) Sq(float x, float z) => ((int)MathF.Round((x - b.X) / St), (int)MathF.Round((z - b.Y) / St));
		foreach (var s in Net.Segs) foreach (var sp in s.Spans ?? new()) if (sp.Type == 'b')
				{
					var P = new List<Point>(); foreach (float t in TrackView.PiersOf(s, sp, segs ??= Net.Segs.ToArray()))
					{
						if (TrackView.OnPortal(s, sp, segs, t)) continue; var q = TrackGeo.Point(s, t); if (MathF.Abs(q.x - b.X) > N / 2 * St || MathF.Abs(q.z - b.Y) > N / 2 * St || Deep(q.x, q.z) < 9) continue; near ??= sea.Select(p => Sq(p.X, p.Y)).ToHashSet(); if (!near.Contains(Sq(q.x, q.z))) continue;
						if (P.Any(p => new Vector2(p.X - q.x, p.Z - q.z).Length() < 22)) continue; float side = P.Count % 2 == 0 ? Beside : -Beside, mx = q.x - MathF.Sin(q.h) * side, mz = q.z + MathF.Cos(q.h) * side, g = Math.Max(T.SampleH(q.x, q.z), T.SampleH(mx, mz)); P.Add(new Point { X = mx, Z = mz, Y = Math.Max(g + 3, C.Level - Math.Min(14, S.MaxDepth * 0.4f)) });
					}
					if (P.Count > 0) L.Add((s, sp, P));
				}
		return L;
	}
	Job Piers(List<(Seg s, Span sp, List<Point> P)> all, Vector2 b, Random rnd)
	{
		if (all.Count == 0) return null; var (_, _, P) = all[rnd.Next(all.Count)]; var pick = P.OrderBy(p => T.SampleH(p.X, p.Z)).Take(3).OrderBy(p => new Vector2(p.X - b.X, p.Z - b.Y).Length()).Select(p => new Point { X = p.X, Y = p.Y, Z = p.Z }).ToList(); var m = pick[0]; return new Job { X = m.X, Z = m.Z, Y = m.Y, P = pick };
	}
	Job Wagon(List<(Seg s, Span sp, List<Point> P)> all, List<Vector2> sea, Vector2 b, Random rnd, List<Job> L)
	{
		// beside one of your bridges when there is one over deeper water; else it slid off a barge
		foreach (var (s, sp, P) in all) for (int k = 0; k < 20; k++) { float t = Mathf.Lerp(sp.T0, sp.T1, (float)rnd.NextDouble()); var q = TrackGeo.Point(s, t); float side = rnd.Next(2) == 0 ? -1 : 1, x = q.x - MathF.Sin(q.h) * side * 15, z = q.z + MathF.Cos(q.h) * side * 15, dp = Deep(x, z); if (dp < 13 || dp > S.MaxDepth - 5 || !Level(x, z, 6, 2.2f) || !Clear(x, z, new())) continue; var m = Lay("wagon", x, z, q.h + 0.5f); m.Bridge = true; return m; }
		return Spot("wagon", sea, b, rnd, L);
	}
	public static string Title(Job m) => m.Kind switch { "piers" => $"Bridge piers near {m.Where}", "whale" => $"A whale in a net, off {m.Where}", "wagon" => $"A lost wagon off {m.Where}", _ => $"Lost cargo off {m.Where}" };
	public static string What(Job m) => m.Kind switch
	{
		"piers" => $"Dive to {(m.P.Count == 1 ? "the marked pier" : $"{m.P.Count} marked piers")} of your bridge and hold the claw key close by, to see if all is well",
		"whale" => "An old net holds it down. Stop above each of the four red floats and hold the claw key to cut the rope",
		"wagon" => $"It {(m.Bridge ? "fell off your bridge" : "slid off a barge")}. Hold still above it, fill its air bags, then move away: a tug takes it home",
		_ => "A sealed crate, two places in the rack. Take it with the claw and unload it at any harbour quay",
	};
	/// how far along it is, for the sheet
	public string Progress => M == null ? null : M.Kind switch { "piers" => $"{M.P.Count - M.Left} of {M.P.Count} piers looked at", "whale" => $"{M.P.Count - M.Left} of 4 ropes cut", "wagon" => M.Left == 0 ? "The bags are full: move away from above it" : "Not raised yet", _ => Aboard ? "On board: unload it at any harbour quay" : "Still on the sea floor" };
	public double Fee => M == null ? 0 : Math.Max(1000, Round100(M.Pay * 0.1));

	public bool Accept(Job m)
	{
		if (M != null) { Say("Finish or cancel the contract you have first"); return false; } if (m == null) return false; M = m; Aim = null; songT = 4; Crate(); Say($"Contract: {Title(m)}. It is on your compass and your map"); return true;
	}
	public void Cancel()
	{
		var m = M; if (m == null) return; double fee = Fee; Money?.Spend(fee, "contract cancelled"); DropCrate(); End();
		Say($"Contract cancelled (−€ {Money.F(fee)}). " + m.Kind switch { "piers" => "The bridge inspector puts on a diving helmet and goes himself", "whale" => $"Divers from {m.From} have freed the whale", "wagon" => "A crane ship will fetch the wagon", _ => "A fisherman has it in his net already" });
	}
	void End() { M = null; Aim = null; Working = false; Round++; }
	void Pay(string how) { var m = M; Money?.Earn(m.Pay, "contract"); Done++; Finished++; End(); Say($"{how} Contract done: € {Money.F(m.Pay)}"); }

	// ---- the crate: an ordinary thing on the sea floor, for the claw and the rack
	const string CrateId = "cargo"; static bool IsCrate(Dive.Item i) => i.F.Id == CrateId;
	public bool Aboard => D.Hold.Any(IsCrate) || D.Carry is { } c && IsCrate(c);
	void Crate()
	{
		if (M?.Kind != "cargo" || Aboard || D.Sites.Any(s => s.Items.Any(IsCrate))) return; D.Lay(new Dive.Item { F = Find.Of(CrateId), Rot = M.Rot }, M.X, M.Z); var s = D.Sites[^1]; s.Den = "contract";
	}
	void DropCrate() { D.Hold.RemoveAll(IsCrate); D.Near.RemoveAll(IsCrate); if (D.Carry is { } c && IsCrate(c)) { D.Carry = null; D.Arm = 0; } if (D.Item0 is { } i && IsCrate(i)) D.Item0 = null; foreach (var s in D.Sites) s.Items.RemoveAll(IsCrate); D.Sites.RemoveAll(s => s.W == null && s.Items.Count == 0); }
	/// at a quay with it: called when the rack is unloaded. What was paid
	public double Deliver() { if (M?.Kind != "cargo" || !D.Hold.Any(IsCrate)) return 0; double p = M.Pay; D.Hold.RemoveAll(IsCrate); Money?.Earn(p, "contract"); Done++; Finished++; End(); return p; }

	// ---- under water
	/// where it calls now (null: to a harbour, or nowhere)
	public Vector3? Goal
	{
		get
		{
			if (M == null) return null; if (M.Kind == "cargo") { if (Aboard) return null; foreach (var s in D.Sites) foreach (var i in s.Items) if (IsCrate(i)) return i.Pos; return null; }
			var p = M.P.Where(q => !q.Done).OrderBy(q => new Vector2(q.X - S.X, q.Z - S.Z).LengthSquared()).FirstOrDefault() ?? M.P[0]; return p.At;
		}
	}
	/// what stands in the way there: the submarine goes over it
	public float Solid(float x, float z)
	{
		if (M == null || M.Kind is not ("wagon" or "whale")) return -1e9f; float dx = x - M.X, dz = z - M.Z, c = MathF.Cos(M.Rot), s = MathF.Sin(M.Rot), u = dx * c + dz * s, v = -dx * s + dz * c; return M.Kind == "wagon" ? MathF.Abs(u) < 6 && MathF.Abs(v) < 2 ? M.Y + WagonTop : -1e9f : u * u / 81 + v * v / 9 < 1 ? M.Y + 2.2f : -1e9f;
	}
	bool InReach(Point p)
	{
		if (M.Kind == "piers") return new Vector2(p.X - S.X, p.Z - S.Z).Length() < PierR && MathF.Abs(S.Y - p.Y) < 9; var r = D.Root; float dy = S.Y - Sub.Keel - p.Y; if (M.Kind == "whale") return new Vector2(p.X - r.X, p.Z - r.Z).Length() < 5.5f && dy is > -1.6f and < 8;
		float dx = r.X - M.X, dz = r.Z - M.Z, c = MathF.Cos(M.Rot), s = MathF.Sin(M.Rot); return MathF.Abs(dx * c + dz * s) < 5.5f && MathF.Abs(-dx * s + dz * c) < 4.5f && dy is > -0.6f and < 6;
	}
	/// each step of a dive; true: the claw is busy here
	public bool Step(float dt)
	{
		Working = false; foreach (var g in Going) { g.T += dt; bool w = g.Kind == "whale"; g.V = Math.Min(w ? 5 : 2.6f, g.V + dt * (w ? 0.6f : 0.4f)); g.At += w ? new Vector3(MathF.Cos(g.Rot) * g.V, g.At.Y < C.Level - 5 ? Math.Min(1.4f, g.T * 0.2f) : 0, MathF.Sin(g.Rot) * g.V) * dt : Vector3.Up * g.V * dt; }
		Going.RemoveAll(g => g.Kind == "whale" ? g.T > 40 : g.At.Y > C.Level + 2); if (M == null) { Aim = null; return false; } if (M.Kind == "cargo") { Aim = null; return false; }
		// a bridge that isn't there any more needs no inspector
		if (M.Kind == "piers" && (lookT -= dt) <= 0) { lookT = 1; if (Net == null || !M.P.Any(p => Stands(p))) { End(); Say("That bridge is gone, and so is the contract. It costs you nothing"); return false; } }
		if (M.Kind == "whale" && S.Under && (songT -= dt) <= 0) { songT = 14; if (new Vector2(M.X - S.X, M.Z - S.Z).Length() < 220) Sing?.Invoke(); }
		if (M.Kind == "wagon" && M.P[0].Done)
		{
			float dx = S.X - M.X, dz = S.Z - M.Z, c = MathF.Cos(M.Rot), s = MathF.Sin(M.Rot); if (S.Y > M.Y && MathF.Abs(dx * c + dz * s) < 11 && MathF.Abs(-dx * s + dz * c) < 6.5f) { Aim = null; return false; } Going.Add(new Freed { Kind = "wagon", At = new Vector3(M.X, M.Y, M.Z), Rot = M.Rot }); Pay("Up it goes, and a tug takes it home!"); return false;
		}
		Aim = !S.Under || D.Carry != null || D.Arm > 0 ? null : M.P.Where(p => !p.Done && InReach(p)).OrderBy(p => new Vector2(p.X - S.X, p.Z - S.Z).LengthSquared()).FirstOrDefault(); if (Aim == null || !D.Use) return false;
		if (S.Order != 0) S.SetOrder(0); S.Steady(dt); Working = true; S.Batt = Math.Max(0, S.Batt - 0.0012f * dt); if ((Aim.K += dt / (M.Kind == "piers" ? PierS : M.Kind == "whale" ? RopeS : BagS)) < 1) return true;
		Aim.K = 1; Aim.Done = true; int left = M.Left, n = M.P.Count - left; Working = false; Aim = null;
		if (M.Kind == "wagon") Say("The air bags are full, it wants to go up! Move away from above it");
		else if (left > 0) Say(M.Kind == "piers" ? new[] { "Solid as a rock, with a few mussels. ", "A crab lives here, and is very pleased with the bridge. " }[(n - 1) % 2] + $"{left} more to look at" : $"Snap goes the rope! {(left == 1 ? "One" : left.ToString())} more");
		else if (M.Kind == "piers") Pay("All is well down there: your trains can go on.");
		else
		{
			Going.Add(new Freed { Kind = "whale", At = new Vector3(M.X, M.Y, M.Z), Rot = M.Rot }); Whales++; Sing?.Invoke(); var w = D.Sites.Where(s => s.Own && !s.Found && !s.Ferry && C.Level - s.Y < S.MaxDepth).OrderBy(s => new Vector2(s.X - S.X, s.Z - S.Z).Length()).FirstOrDefault(); if (w != null) w.Found = true;
			Pay($"Free! It sings a thank-you{(w != null ? ", and shows you where a wreck lies: it is on your map" : " and swims off")}.");
		}
		return true;
	}
	bool Stands(Point p) => Net.NearestOnTrack(p.X, p.Z, Beside + 2) is { } q && TrackGeo.SpanAt(q.seg.Spans, q.t)?.Type == 'b';
	/// for the strip: what you are near to
	public string Line => M == null ? null : Aim == null ? M.Kind == "wagon" && M.P[0].Done ? "Move away from above it" : null : M.Kind switch { "piers" => Working ? "Looking it over..." : "A pier to look at", "whale" => Working ? "Cutting the rope..." : "A rope of the net", _ => Working ? "Air into the bags..." : "The lost wagon" };
	public string Act => Aim == null ? null : M.Kind switch { "piers" => "Hold: look at the pier", "whale" => "Hold: cut the rope", _ => "Hold: fill the air bags" };
	/// what a ping hears of it
	public IEnumerable<Sub.Echo> Echoes(float x, float z, float r) { if (M != null && M.Kind is "whale" or "wagon" && new Vector2(M.X - x, M.Z - z).Length() < r) yield return new Sub.Echo { At = new Vector3(M.X, M.Y + 1, M.Z), R = 7, Kind = 3, Name = M.Kind == "whale" ? "The whale" : "The lost wagon" }; }

	public class Saved { public Job M; public int Done, Round, Whales; }
	public Saved Save() => M == null && Round == 0 ? null : new Saved { M = M, Done = Done, Round = Round, Whales = Whales };
	public void Load(Saved o)
	{
		M = null; Aim = null; Working = false; Going.Clear(); Done = o?.Done ?? 0; Round = o?.Round ?? 0; Whales = o?.Whales ?? 0; last = default; var m = o?.M; if (m == null || C?.On != true || m.Kind is not ("cargo" or "piers" or "whale" or "wagon") || m.Kind != "cargo" && (m.P == null || m.P.Count == 0)) return; m.P ??= new(); M = m; Crate();
	}
}
