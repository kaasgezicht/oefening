using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The big track test (plan, Railway first, RW2): networks built by themselves with the functions behind the player's tools (Pieces, Draw, Route, Parallel, junction, station,
// raise and lower, remove, undo) in five worlds, and every rule a railway must keep looked after along every metre of them. Faults are counted by name, each with its first example.
// --selftest=network [--nets=N per world --world=0..4 --seeds=N]; --selftest=routes: 200 routes, how many tunnels and bridges, how long, how deep, where the portals lie.
public class NetLab
{
	public static readonly (string name, string style)[] Worlds = { ("Mountain islands", null), ("Big islands", null), ("High peaks", null), ("Green isles", null), ("Lake land", "land") };
	public static Terrain World(int i, int seed)
	{
		var p = new WorldParams { seed = seed, shoreGen = 1, deepGen = 1 }; var w = Worlds[i]; if (w.style == null) WorldParams.Presets.First(q => q.name == w.name).set(p); else p.mapStyle = w.style; p.worldSize = 4096; return WorldGen.Generate(p);
	}
	/// faults known and not yet put right, with how many of each there may be: empty since RW2e, and it stays so (a new one gets its own check and is put right)
	public static readonly Dictionary<string, int> Open = new();
	public static int Most(string kind) => Open.GetValueOrDefault(kind);
	public static float Jog;   // --jog=N: moves every starting point by N millimetres: other rounding, so other choices, as on another machine
	public readonly Terrain T; public TrackNet N = new(); public readonly Random R; public readonly SortedDictionary<string, (int n, string ex)> Faults = new(); public readonly SortedDictionary<string, int> Did = new(); public string Where = ""; public int Metres;
	public readonly HashSet<int> Crossing = new(); public double Driven;   // the lines the test laid across; metres its trains went
	public NetLab(Terrain t, int seed) { T = t; R = new Random(seed); }
	bool PathShort(Seg a, float ta, Seg b, float tb, float most) { var q = new Queue<(int n, float d)>(); q.Enqueue((a.A, ta)); q.Enqueue((a.B, a.L - ta)); var best = new Dictionary<int, float>(); while (q.Count > 0) { var (n, d) = q.Dequeue(); if (d > most || best.TryGetValue(n, out var o) && o <= d) continue; best[n] = d; if (b.A == n && d + tb <= most || b.B == n && d + b.L - tb <= most) return true; foreach (var s in N.Segs) if (s.A == n || s.B == n) q.Enqueue((s.A == n ? s.B : s.A, d + s.L)); } return false; }
	public void Fault(string kind, string ex) { var f = Faults.GetValueOrDefault(kind); Faults[kind] = (f.n + 1, f.n < 3 ? (f.ex == null ? "" : f.ex + " | ") + $"{Where}: {ex}" : f.ex); }
	static string Short(string s) => s == null ? "" : new string(s.Where(c => !char.IsDigit(c)).ToArray()).Split(':')[0].Split(" (")[0].Trim();
	void Done(string what) => Did[what] = Did.GetValueOrDefault(what) + 1;
	float U(float a, float b) => a + (b - a) * (float)R.NextDouble();

	/// dry ground, some way from the edge and not on a cliff
	public Vector2? Land(Vector2? near = null, float reach = 0, float slope = 0.35f)
	{
		for (int i = 0; i < 400; i++)
		{
			float a = U(0, Mathf.Tau), d = near == null ? 0 : reach * MathF.Sqrt(U(0.2f, 1)); float x = near == null ? U(200, T.W - 200) : near.Value.X + MathF.Cos(a) * d, z = near == null ? U(200, T.W - 200) : near.Value.Y + MathF.Sin(a) * d;
			if (x < 150 || z < 150 || x > T.W - 150 || z > T.W - 150 || TrackGeo.Water0(x, z).presence > 0) continue; float g = TrackGeo.Ground0(x, z), r = Math.Max(MathF.Abs(TrackGeo.Ground0(x + 12, z) - g), MathF.Abs(TrackGeo.Ground0(x, z + 12) - g)) / 12; if (r < slope) return new(x + Jog, z);
		}
		return null;
	}
	public BuildStart Free(Vector2 p) => new() { X = p.X, Z = p.Y, Y = TrackGeo.Ground0(p.X, p.Y) + TrackGeo.FormationDrop, H = U(-3, 3) };
	/// a place on a line for a junction, as the tool chooses it
	BuildStart Junction()
	{
		var ok = N.Segs.Where(s => s.L > 24).ToList(); if (ok.Count == 0) return null; var s = ok[R.Next(ok.Count)]; float t = U(10, s.L - 10); var q = TrackGeo.Point(s, t); int way = R.Next(2) == 0 ? 1 : -1;
		return new BuildStart { JuncSeg = s, JuncT = t, X = q.x, Z = q.z, Y = TrackGeo.Y(s, t), H = way > 0 ? q.h : TrackGeo.WrapPi(q.h + Mathf.Pi), G = TrackGeo.Grade(s, t) * way };
	}
	BuildStart Any() { var e = N.FreeEnds().ToList(); if (N.Segs.Count > 0 && R.NextDouble() < 0.35 && Junction() is { } j) return j; if (e.Count > 0 && R.NextDouble() < 0.9) return BuildStart.Of(e[R.Next(e.Count)]); return Land(N.Nodes.Count > 0 ? new Vector2(N.Nodes[0].X, N.Nodes[0].Z) : null, 900) is { } l ? Free(l) : null; }

	/// builds a plan as BuildTool.Confirm does
	public TNode Build(Plan p, string tool)
	{
		if (p?.Pieces == null) { Done(tool + " refused: no way found"); return null; } if (!p.Ok) { Done(tool + " refused: " + Short(p.Msg)); return null; } Done(tool); Metres += (int)p.Length; return N.BuildPlan(p);
	}
	public Plan RouteTo(BuildStart st, Vector2? b, TNode bn, Route.Prefer pr, BuildStart line = null, Action<Route.Result> look = null)
	{
		var A = new Route.End { Node = st.Node, JuncSeg = st.JuncSeg, JuncT = st.JuncT, X = st.X, Z = st.Z, Y = st.Y, H = st.H }; var B = line != null ? new Route.End { JuncSeg = line.JuncSeg, JuncT = line.JuncT, X = line.X, Z = line.Z, Y = line.Y, H = line.H } : bn != null ? new Route.End { Node = bn, X = bn.X, Z = bn.Z, Y = bn.Y, H = bn.H } : new Route.End { X = b.Value.X, Z = b.Value.Y };
		var res = Route.Plan(A, B, pr, () => false, N.NearFor(A, B)); if (res != null) look?.Invoke(res); return res == null ? null : Planner.FromRoute(N, res, A, B, pr);
	}
	/// one thing a player might do
	public void Act()
	{
		double a = R.NextDouble(); var st = Any(); if (st == null) return; if (N.Segs.Count == 0) a *= 0.6;
		if (a < 0.40)
		{
			int k = R.Next(2, 9); for (int i = 0; i < k; i++) { int dir = new[] { 0, 0, 0, -1, 1, -2, 2 }[R.Next(7)]; float m = Math.Min(RailSettings.BuildGrade, RailSettings.MaxGrade); var (mode, g) = R.Next(6) switch { 0 => (ProfileMode.Fixed, 0f), 1 => (ProfileMode.Fixed, m), 2 => (ProfileMode.Fixed, -m), _ => (ProfileMode.Follow, 0f) }; var p = Planner.Pieces(N, st, dir, U(10, 120), mode, g); var e = Build(p, "piece"); if (e == null || p.Snap != null) break; st = BuildStart.Of(e); }
		}
		else if (a < 0.55)
		{
			var tr = new List<Vector2>(); float x = st.X, z = st.Z, h = st.H, k = 0; for (int i = 0; i < 40 + R.Next(80); i++) { tr.Add(new(x, z)); if (i % 12 == 0) k = U(-0.006f, 0.006f); h += k * 8; x += MathF.Cos(h) * 8; z += MathF.Sin(h) * 8; }
			Build(Planner.Draw(N, st, tr, null, ProfileMode.Follow), "drawn");
		}
		else if (a < 0.75)
		{
			var ends = N.FreeEnds().Where(n => n != st.Node).ToList(); var pr = (Route.Prefer)R.Next(4); if (R.Next(5) == 0 && Junction() is { } onto && onto.JuncSeg != st.JuncSeg) { var p = RouteTo(st, null, null, pr, onto); int n3 = N.Nodes.Count(q => N.Links(q.Id) == 3); if (Build(p, "route to a line") != null && N.Nodes.Count(q => N.Links(q.Id) == 3) < n3 + 1) Fault("a route to a line does not join it", At(onto.X, onto.Z)); } else if (ends.Count > 0 && R.Next(3) == 0) { var n = ends[R.Next(ends.Count)]; Build(RouteTo(st, null, n, pr), "route to an end"); } else if (Land(new Vector2(st.X, st.Z), 1600) is { } to) Build(RouteTo(st, to, null, pr), "route");
		}
		else if (a < 0.83)
		{
			var s = N.Segs[R.Next(N.Segs.Count)]; var e = N.Segs[R.Next(N.Segs.Count)]; var p = N.PlanParallel(s, U(2, s.L - 2), e, U(2, e.L - 2), R.Next(2) * 2 - 1, 4.5f, R.Next(2) == 0, R.Next(2) == 0); if (p.Plan?.Ok == true && p.Bad == null) { N.BuildParallel(p); Done("parallel"); Metres += (int)p.Plan.Length; } else Done("parallel refused: " + Short(p.Bad ?? p.Plan?.Msg));
		}
		else if (a < 0.92)
		{
			var s = N.Segs[R.Next(N.Segs.Count)]; var g = new Station { Len = 44 + 16 * R.Next(4), Seg = s.Id, T = U(0, s.L), Town = R.Next(4) == 0, Side = 1 }; int cs = TrackNet.CurveSide(s); if (cs != 0) g.Side = cs; if (g.Town && g.Len < 60) g.Len = 60; N.FitPlatform(g); var (ok, why) = N.CheckStation(g); if (ok) { N.PlaceStation(g); Done("station"); } else Done("station refused: " + Short(why));
		}
		else if (a < 0.97) { var ns = N.Nodes.Where(q => N.Links(q.Id) != 2).ToList(); if (ns.Count == 0) return; var n = ns[R.Next(ns.Count)]; var p = N.PlanLift(n, U(-6, 6)); if (p.Ok) { N.ApplyLift(p); Done("raised"); } else Done("raise refused: " + Short(p.Msg)); }
		else { N.RemoveSeg(N.Segs[R.Next(N.Segs.Count)].Id); Done("removed"); }
	}

	// ---- the rules
	public static string At(float x, float z) => $"({x:0}, {z:0})";
	static (float x, float z, float y, float h, float g) End(Seg s, bool b) { var q = TrackGeo.Point(s, b ? s.L : 0); return (q.x, q.z, TrackGeo.Y(s, b ? s.L : 0), b ? q.h : TrackGeo.WrapPi(q.h + Mathf.Pi), TrackGeo.Grade(s, b ? s.L : 0) * (b ? 1 : -1)); }   // h, g: running out of the piece

	public const float CutKink = 0.02f;
	public void Joins()
	{
		var by = new Dictionary<int, List<(Seg s, bool b)>>(); foreach (var s in N.Segs) { foreach (var (n, b) in new[] { (s.A, false), (s.B, true) }) { if (!by.TryGetValue(n, out var l)) by[n] = l = new(); l.Add((s, b)); } }
		foreach (var n in N.Nodes)
		{
			if (!by.TryGetValue(n.Id, out var l)) { Fault("node without track", At(n.X, n.Z)); continue; } if (l.Count > 3) Fault("more than three lines in one point", At(n.X, n.Z)); var e = l.Select(q => End(q.s, q.b)).ToList();
			foreach (var q in e) { float d = new Vector2(q.x - n.X, q.z - n.Z).Length(), dy = MathF.Abs(q.y - n.Y); if (d > 0.12f) Fault("gap between pieces", $"{d:0.00} m at {At(n.X, n.Z)}"); if (dy > 0.06f) Fault("step in height between pieces", $"{dy:0.00} m at {At(n.X, n.Z)}"); }
			for (int i = 0; i < e.Count; i++) for (int j = i + 1; j < e.Count; j++)
				{
					float d = MathF.Abs(TrackGeo.WrapPi(e[i].h - e[j].h)), off = Math.Min(d, Mathf.Pi - d); if (off > 0.02f) Fault("kink in the line", $"{Mathf.RadToDeg(off):0.0}° at {At(n.X, n.Z)}");
					bool on = d > 1.5f; if (e.Count == 2 && !on) Fault("the line doubles back", At(n.X, n.Z)); float dg = on ? MathF.Abs(e[i].g + e[j].g) : MathF.Abs(e[i].g - e[j].g); if (dg > CutKink) Fault(e.Count == 3 ? "jump in the grade at a junction" : "jump in the grade between pieces", $"{dg * 100:0.0} % at {At(n.X, n.Z)}");
				}
		}
	}
	public void Limits()
	{
		float gm = RailSettings.MaxGrade, rm = Math.Max(20, RailSettings.MinRadius);
		foreach (var s in N.Segs)
		{
			if (MathF.Abs(s.K) > 1 / (rm * 0.88f)) Fault("curve tighter than the limit", $"{1 / MathF.Abs(s.K):0} m of {rm:0} at {At(s.X0, s.Z0)}"); float g0 = 0, worst = 0, sharp = 0, at = 0; for (float t = 0; t <= s.L; t += 2) worst = Math.Max(worst, MathF.Abs(TrackGeo.Grade(s, t)));
			for (float t = 0; t + 8 <= s.L; t += 4) { float a = (TrackGeo.Y(s, t + 4) - TrackGeo.Y(s, t)) / 4, b = (TrackGeo.Y(s, t + 8) - TrackGeo.Y(s, t + 4)) / 4; if (MathF.Abs(b - a) > sharp) { sharp = MathF.Abs(b - a); at = t; } } g0 = sharp;
			if (worst > gm * 1.03f + 0.0005f) Fault("steeper than the limit", $"{worst * 100:0.0} of {gm * 100:0.0} % at {At(s.X0, s.Z0)}"); if (g0 > Math.Max(0.025f, gm * 0.6f)) { var q = TrackGeo.Point(s, at + 4); Fault("sharp crest or dip", $"the grade changes {g0 * 100:0.0} % within 4 m at {At(q.x, q.z)}"); }
		}
	}
	/// other track within a train's width or height, away from where the two meet
	public void Crossings()
	{
		var S = N.Segs; var box = S.Select(s => { float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f; for (int i = 0; i <= 12; i++) { var q = TrackGeo.Point(s, s.L * i / 12); x0 = Math.Min(x0, q.x); x1 = Math.Max(x1, q.x); z0 = Math.Min(z0, q.z); z1 = Math.Max(z1, q.z); } return (x0: x0 - 8, z0: z0 - 8, x1: x1 + 8, z1: z1 + 8); }).ToList();
		for (int i = 0; i < S.Count; i++) for (int j = i + 1; j < S.Count; j++)
			{
				var a = S[i]; var b = S[j]; if (box[i].x1 < box[j].x0 || box[j].x1 < box[i].x0 || box[i].z1 < box[j].z0 || box[j].z1 < box[i].z0) continue; float bd = 99, by = 0; (float x, float z) at = default;
				for (float t = 0; t <= a.L; t += 2) { var q = TrackGeo.Point(a, t); var (u, d) = TrackGeo.Nearest(b, q.x, q.z); if (u < 0 || u > b.L || d > 4.2f) continue; float dy = MathF.Abs(TrackGeo.Y(a, t) - TrackGeo.Y(b, u)); if (dy < 5.3f && d < bd && !PathShort(a, t, b, u, 170)) { bd = d; by = dy; at = (q.x, q.z); } }
				if (bd < 99 && !N.DiamondsOn(a.Id).Any(x => x.Other(a) == b)) Fault(bd < 1.5f && by < 1 ? "a line runs through another at the same height" : "too little room between two lines", $"{bd:0.0} m apart, {by:0.0} m in height at {At(at.x, at.z)}");
			}
		foreach (var n in N.FreeEnds()) foreach (var s in S) { if (s.A == n.Id || s.B == n.Id) continue; var (u, d) = TrackGeo.Nearest(s, n.X, n.Z); if (u > 1 && u < s.L - 1 && d < 1.2f && MathF.Abs(TrackGeo.Y(s, u) - n.Y) < 2 && MathF.Abs(MathF.Sin(TrackGeo.Point(s, u).h - n.H)) < 0.035f && N.Linked(n.Id).All(o => o.L > 20))   // (shorter: the points of a switch near the end of a line)
					 Fault("a line lies on top of the one it branches from", $"{At(n.X, n.Z)} {d:0.00} m, {N.Linked(n.Id).First().L:0} m long, u {u:0.0} of {s.L:0}"); }
	}
	/// what the line is, every 2 m, over the joints: 'o' open, 'b' bridge, 't' tunnel; with how deep it lies under the old ground
	public IEnumerable<List<(char c, float deep, Seg s, float t)>> Chains()
	{
		var seen = new HashSet<int>();
		foreach (var s0 in N.Segs)
		{
			if (seen.Contains(s0.Id)) continue; var s = s0; int dir = -1; var been = new HashSet<int> { s.Id }; while (true) { int n = dir > 0 ? s.B : s.A; var o = N.Links(n) == 2 ? N.Segs.First(q => q != s && (q.A == n || q.B == n)) : null; if (o == null || !been.Add(o.Id)) break; dir = o.A == n ? 1 : -1; s = o; }
			dir = -dir; var l = new List<(char, float, Seg, float)>();
			while (seen.Add(s.Id))
			{
				int k = Math.Max(2, (int)MathF.Round(s.L / 2)); for (int i = 0; i < k; i++) { float t = s.L * (i + 0.5f) / k; if (dir < 0) t = s.L - t; var q = TrackGeo.Point(s, t); l.Add((TrackGeo.SpanAt(s.Spans, t)?.Type ?? 'o', TrackGeo.Ground0(q.x, q.z) - TrackGeo.Y(s, t) + TrackGeo.FormationDrop, s, t)); }
				int n = dir > 0 ? s.B : s.A; var o = N.Links(n) == 2 ? N.Segs.First(q => q != s && (q.A == n || q.B == n)) : null; if (o == null) break; dir = o.A == n ? 1 : -1; s = o;
			}
			yield return l;
		}
	}
	public class Run { public char C; public int A, B; public float Deep; public float L => (B - A) * 2; }
	public static List<Run> Runs(List<(char c, float deep, Seg s, float t)> l) { var r = new List<Run>(); for (int i = 0; i < l.Count; i++) { if (r.Count == 0 || r[^1].C != l[i].c) r.Add(new Run { C = l[i].c, A = i }); r[^1].B = i + 1; r[^1].Deep = Math.Max(r[^1].Deep, MathF.Abs(l[i].deep)); } return r; }
	public void Structures()
	{
		var all = N.Segs.ToArray(); foreach (var s in all) foreach (var sp in s.Spans ?? new()) if (sp.Type == 'b') foreach (var (t, foot) in TrackView.Feet(s, sp, all)) { if (sp.Style != 5 && (t < sp.T0 + 2 || t > sp.T1 - 2)) continue; var q = (x: foot.X, z: foot.Y); float y = TrackGeo.Y(s, t); foreach (var o in all) { if (o == s) continue; var (u, d) = TrackGeo.Nearest(o, q.x, q.z); if (u >= 0 && u <= o.L && d < 4 && TrackGeo.Y(o, u) < y - 4 && TrackGeo.Y(o, u) > TrackGeo.Ground0(q.x, q.z) - 4) Fault("a pier on other track", $"{d:0.0} m from its middle at {At(q.x, q.z)}"); } }
		// two pieces of a bridge that meet right over other track have no pier there: the ones on either side must still be near enough
		foreach (var n in N.Nodes)
		{
			var e = all.Where(q => q.A == n.Id || q.B == n.Id).Select(q => (s: q, b: q.B == n.Id)).ToList(); if (e.Count != 2) continue; float gap = 0; foreach (var (s, b) in e) { var sp = TrackGeo.SpanAt(s.Spans, b ? s.L : 0); if (sp?.Type != 'b') { gap = -1e9f; break; } var p = TrackView.Standing(s, sp, all).Select(t => b ? s.L - t : t).ToList(); gap += p.Count > 0 ? p.Min() : sp.T1 - sp.T0; }
			if (gap > 60) Fault("a bridge that hangs in the air where two pieces meet", $"{gap:0} m without a pier at {At(n.X, n.Z)}");
		}
		foreach (var l in Chains())
		{
			var r = Runs(l); string P(Run q) { var o = l[q.A]; var w = TrackGeo.Point(o.s, o.t); return At(w.x, w.z); }
			for (int i = 0; i < r.Count; i++)
			{
				var q = r[i]; bool mid = i > 0 && i < r.Count - 1; if (q.C == 'o' && mid && r[i - 1].C == r[i + 1].C && q.L < 14) Fault(r[i - 1].C == 't' ? "a hole of a few metres in a tunnel" : "a gap of a few metres in a bridge", $"{q.L:0} m, {q.Deep:0} m {(r[i - 1].C == 't' ? "deep" : "high")} at {P(q)}");
				if (q.C == 't' && mid && q.L < 24) Fault("a tunnel shorter than a coach", $"{q.L:0} m at {P(q)}"); if (q.C == 'o') for (int k = q.A; k < q.B; k++) { float d = l[k].deep; if (d > RailSettings.TunnelMin + 3 && RailSettings.Tunnels) { Fault("a cutting deeper than a tunnel starts", $"{d:0} m at {P(q)}"); break; } if (-d > RailSettings.BridgeMin + 3) { Fault("a bank higher than a bridge starts", $"{-d:0} m at {P(q)}"); break; } }
			}
		}
	}
	/// the ground after the earthworks: never over the rails, a tunnel has its cover and its mouth is open
	public void Ground()
	{
		N.Carve(T); var G = T.G;
		// the mouths: behind the block the ground lies higher than the tube, not more in one place than can be drawn
		foreach (var p in N.Portals)
		{
			Vector2 W(float la, float f) => new(p.X + p.Dx * f - p.Dz * la, p.Z + p.Dz * f + p.Dx * la);
			foreach (float la in new[] { -p.WL + 0.1f, 0, p.WR - 0.1f }) { var b = W(la, -p.Back); float g = G.Sample(b.X, b.Y); if (g < p.Y + Portal.Crown + 0.1f) { Fault("a gap behind the face of a tunnel", $"{p.Y + Portal.Cap - g:0.0} m at {At(b.X, b.Y)}"); break; } }
			if (N.Portals.Count(q => MathF.Abs(q.X - p.X) < 80 && MathF.Abs(q.Z - p.Z) < 80) > 6) Fault("too many tunnel mouths in one place", At(p.X, p.Z));
		}
		foreach (var s in N.Segs) if (s.Spans != null) foreach (var z in s.Spans) if (z.Type == 't') foreach (bool b in new[] { false, true })
						{
							float t = b ? z.T1 : z.T0; if (b ? t > s.L - 0.01f && N.TunnelContinues(s, true) : t < 0.01f && N.TunnelContinues(s, false)) continue; if (N.Portals.Any(p => p.Seg == s.Id && MathF.Abs(p.T - t) < 0.1f)) continue;
							int n = b ? s.B : s.A; var w = TrackGeo.Point(s, t); bool loose = (b ? t > s.L - 0.01f : t < 0.01f) && N.Segs.Count(o => o.A == n || o.B == n) == 1; if (!loose || TrackGeo.Ground0(w.x, w.z) < TrackGeo.Y(s, t) + 3) Fault("a tunnel without a mouth", At(w.x, w.z));
						}
		foreach (var s in N.Segs) for (float t = 1; t < s.L; t += 2)
			{
				var q = TrackGeo.Point(s, t); float y = TrackGeo.Y(s, t); var sp = TrackGeo.SpanAt(s.Spans, t); float g = G.Sample(q.x, q.z);
				if (sp?.Type == 't')
				{
					float e = Math.Min(t - sp.T0 + (sp.T0 < 0.01f ? On(s, false) : 0), sp.T1 - t + (sp.T1 > s.L - 0.01f ? On(s, true) : 0)); if (e > 14 && g < y + 4) Fault("a tunnel that comes out of the ground", $"{y + 5 - g:0.0} m short of cover at {At(q.x, q.z)}");
					if (e < 14 && g > y - 0.6f && g < y + Portal.Crown - 0.1f && !Opened(q.x, g, q.z) && N.Portals.Any(p => p.Local(q.x, q.z) is var l && MathF.Abs(l.la) < 6 && MathF.Abs(l.f) < 20)) Fault("a tunnel mouth that is closed", At(q.x, q.z)); continue;
				}
				float off = 99; if (s.Spans != null) foreach (var z in s.Spans) off = Math.Min(off, Math.Min(MathF.Abs(t - z.T0), MathF.Abs(t - z.T1))); bool edge = off < T.G.cs * 1.5f || t < T.G.cs * 1.5f && EndSpan(s, false) || s.L - t < T.G.cs * 1.5f && EndSpan(s, true);   // (the coarse ground slopes from bank to bridge there; the abutment covers it)
				if (sp == null) foreach (float o in new[] { -1.6f, 0, 1.6f }) { float gg = G.Sample(q.x - MathF.Sin(q.h) * o, q.z + MathF.Cos(q.h) * o); if (gg > y - 0.45f && !Opened(q.x - MathF.Sin(q.h) * o, gg, q.z + MathF.Cos(q.h) * o)) { Fault("ground over the rails", $"{gg - y + TrackGeo.FormationDrop:0.0} m at {At(q.x, q.z)}"); break; } if (gg < y - 2.6f && o == 0 && !edge && !(N.Walls.TryGetValue(s.Id, out var ws) && ws.Any(w => t >= w.t0 && t <= w.t1))) { Fault("track in the air", $"{y - gg:0.0} m over the ground at {At(q.x, q.z)}"); break; } }
				else if (g > y - 0.45f && !edge) Fault("ground over a bridge", $"{g - y + TrackGeo.FormationDrop:0.0} m at {At(q.x, q.z)}");
				var w = TrackGeo.Water0(q.x, q.z); if (sp?.Type != 't' && w.presence > 0 && w.surface > TrackGeo.Ground0(q.x, q.z) && w.surface > y - 0.5f) Fault("track under water", $"{w.surface - y:0.0} m at {At(q.x, q.z)}");
			}
	}
	/// how far a tunnel goes on beyond the end of a piece
	float On(Seg s, bool b) { float d = 0; int n = b ? s.B : s.A; var from = s; for (int i = 0; i < 20; i++) { var o = N.Segs.FirstOrDefault(q => q != from && (q.A == n && TrackGeo.SpanAt(q.Spans, 0)?.Type == 't' || q.B == n && TrackGeo.SpanAt(q.Spans, q.L)?.Type == 't')); if (o == null) break; bool a = o.A == n; var z = TrackGeo.SpanAt(o.Spans, a ? 0 : o.L); d += z.T1 - z.T0; if (z.T1 - z.T0 < o.L - 0.1f) break; from = o; n = a ? o.B : o.A; } return d; }
	bool Opened(float x, float y, float z) => N.Portals.Any(p => p.Open(x, y, z));
	bool EndSpan(Seg s, bool b) { int n = b ? s.B : s.A; return N.Segs.Any(o => o != s && (o.A == n && o.Spans?.Any(z => z.T0 < 6) == true || o.B == n && o.Spans?.Any(z => z.T1 > o.L - 6) == true)); }
	public string Print() => System.Text.Json.JsonSerializer.Serialize(new { N.Nodes, N.Segs, N.Stations }, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
	public double GroundSum() { double s = 0; foreach (var p in T.G.Edited()) { for (int i = 0; i < p.Ground.Length; i++) s += p.Ground[i] - p.H0[i]; if (p.Hole != null) foreach (var h in p.Hole) s += h; } return Math.Round(s, 1); }
	public void All() { Joins(); Limits(); Crossings(); Structures(); Ground(); }
}

public partial class Main
{
	async System.Threading.Tasks.Task TestNetwork(Action<bool, string> Check)
	{
		// ---- the points asked for by the drawing on worker threads while the track changes on the main thread (13L: this crashed)
		{
			var N0 = World.Net; var ids = N0.Nodes.Select(n => n.Id).Concat(Enumerable.Range(100000, 3000)).ToArray(); int wrong = 0; string first = null; bool stop = false; var was = N0.Junctions().Select(n => n.Id).ToHashSet();
			var ts = Enumerable.Range(0, 3).Select(w => System.Threading.Tasks.Task.Run(() => { try { while (!System.Threading.Volatile.Read(ref stop)) foreach (int id in ids) if (N0.Junction(id) != null != was.Contains(id)) System.Threading.Interlocked.Increment(ref wrong); } catch (Exception ex) { first = ex.GetType().Name; } })).ToArray();
			for (var t = System.Diagnostics.Stopwatch.StartNew(); t.ElapsedMilliseconds < 1200 && first == null;) { N0.ClearRouting(); foreach (int id in ids) N0.Junction(id); } System.Threading.Volatile.Write(ref stop, true); System.Threading.Tasks.Task.WaitAll(ts);
			Check(first == null && wrong == 0, $"network: points asked for from four threads at once: {first ?? "no fault"}, {wrong} wrong answers");
		}
		var args = OS.GetCmdlineUserArgs(); int Arg(string n, int d) => args.FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? int.Parse(a[(n.Length + 3)..]) : d; int only = Arg("world", -1), nets = Arg("nets", 4); NetLab.Jog = Arg("jog", 0) * 1e-3f; var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); var all = new SortedDictionary<string, (int n, string ex)>(); var did = new SortedDictionary<string, int>(); ulong t0 = Time.GetTicksMsec(); int built = 0, metres = 0;
		var worlds = await System.Threading.Tasks.Task.Run(() => Enumerable.Range(0, NetLab.Worlds.Length).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(i => only >= 0 && i != only ? null : NetLab.World(i, 700 + i)).ToList()); Log.Info($"network: worlds made in {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s");
		for (int w = 0; w < worlds.Count; w++)
		{
			if (worlds[w] == null) continue; TrackGeo.T = worlds[w];
			for (int k = 0; k < nets; k++)
			{
				if (Arg("net", k) != k) continue;
				RailSettings.SetLimits(k % 4 == 3 ? 100 : 150, k % 4 == 3 ? 0.06f : 0.04f); var L = new NetLab(worlds[w], 1000 * w + k) { Where = $"{NetLab.Worlds[w].name} {k}" }; var before = new List<(string p, double g)>();
				for (int i = 0; i < 14; i++) { int u = L.N.UndoCount; var p = L.Print(); L.Act(); while (before.Count < L.N.UndoCount) before.Add((before.Count == u ? p : null, 0)); } built++; metres += L.Metres; L.All();
				while (L.N.UndoCount > 0) { int u = L.N.UndoCount; L.N.Undo(); if (before[u - 1].p is { } was && L.Print() != was) L.Fault("undo does not give the same track back", $"step {u}"); } L.N.Carve(worlds[w]); if (L.N.Segs.Count > 0 || L.GroundSum() != 0) L.Fault("undo does not give the same ground back", $"{L.GroundSum()}");
				foreach (var (f, v) in L.Faults) { var o = all.GetValueOrDefault(f); all[f] = (o.n + v.n, o.ex ?? v.ex); } foreach (var (f, v) in L.Did) did[f] = did.GetValueOrDefault(f) + v;
			}
		}
		TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade);
		Log.Info("network did: " + string.Join(", ", did.Select(q => $"{q.Key} {q.Value}"))); foreach (var (f, v) in all) Log.Info($"network fault: {v.n,5} × {f} (first: {v.ex})");
		var worse = only >= 0 || nets != 4 ? new() : all.Where(q => q.Value.n > NetLab.Most(q.Key)).Select(q => $"{q.Key} {q.Value.n} (at most {NetLab.Most(q.Key)})").ToList(); foreach (var q in worse) Log.Info("network worse: " + q);
		Check(built > 0 && worse.Count == 0, $"network: {built} networks, {metres / 1000} km of track in {worlds.Count(q => q != null)} worlds: {all.Values.Sum(v => v.n)} faults of {all.Count} kinds ({worse.Count} kinds more than the list of open faults allows), {(Time.GetTicksMsec() - t0) / 1000.0:0} s");
	}

	/// what the auto routing makes of 200 journeys (plan, RW2 and RW4): tunnels and bridges, how long and deep, where the portals lie, what they cost. --routes=N in all, --prefer=0..3, --routemap=<png>
	async System.Threading.Tasks.Task TestRoutes(Action<bool, string> Check)
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? a[(n.Length + 3)..] : null; int per = int.Parse(A("routes") ?? "20") / NetLab.Worlds.Length; var pr = (Route.Prefer)int.Parse(A("prefer") ?? "0"); var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); ulong t0 = Time.GetTicksMsec();
		var worlds = await System.Threading.Tasks.Task.Run(() => Enumerable.Range(0, NetLab.Worlds.Length).AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(i => NetLab.World(i, 700 + i)).ToList()); RailSettings.SetLimits(150, 0.04f); int asked = 0, found = 0, steps = 0; double way = 0, crow = 0, cost = 0, ms = 0; var tun = new List<(float L, float deep, string at)>(); var bri = new List<float>(); var mouth = new List<float>(); int silent = 0, scraps = 0, holes = 0, gaps = 0, withT = 0, dips = 0, snakes = 0, turns = 0; var made = new Dictionary<(int w, int kind), float>(); int hard = 0, bends = 0; float hardest = 0; var square = new List<float>(); var rise = new List<float>(); var cuts = new List<float>(); var banks = new List<float>(); var maps = new List<Image>();
		for (int w = 0; w < worlds.Count; w++)
		{
			var T = worlds[w]; TrackGeo.T = T; var L = new NetLab(T, 50 + w); var pairs = new List<(Vector2 a, Vector2 b)>(); while (pairs.Count < per) if (L.Land() is { } p && L.Land(p, 2600) is { } q && p.DistanceTo(q) > 700) pairs.Add((p, q));
			var res = pairs.AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(p => { var sw = System.Diagnostics.Stopwatch.StartNew(); bool told = false; var plan = L.RouteTo(new BuildStart { X = p.a.X, Z = p.a.Y, Y = TrackGeo.Ground0(p.a.X, p.a.Y) + TrackGeo.FormationDrop }, p.b, null, pr, null, q => told = q.Scrap); return (p.a, p.b, plan, told, ms: sw.Elapsed.TotalMilliseconds); }).ToList(); int no = 0;
			foreach (var r in res)
			{
				asked++; no++; ms += r.ms; if (r.plan?.Ok != true) { Log.Info($"route {NetLab.Worlds[w].name} {no}: none, {r.a.DistanceTo(r.b):0} m apart ({r.plan?.Msg})"); continue; } found++; crow += r.a.DistanceTo(r.b); way += r.plan.Length; cost += Money.PlanCost(r.plan); var l = new NetLab(T, 0); l.N.AddPieces(null, r.plan.Pieces); int nt = 0;
				// two opposite curves with hardly a straight between; the deepest cutting and the highest bank
				int sign = 0; float since = 0; foreach (var p in r.plan.Pieces) { int k = MathF.Abs(p.K) < 1e-4f ? 0 : Math.Sign(p.K); if (k == 0) { since += p.L; continue; } if (sign != 0) turns++; if (sign != 0 && k != sign && since < 24) snakes++; sign = k; since = 0; }
				foreach (var sp in r.plan.Pieces.SelectMany(p => p.Spans ?? new()).Where(q => q.Type == 'b')) made[(w, sp.Style)] = made.GetValueOrDefault((w, sp.Style)) + sp.T1 - sp.T0;
				// how the grade changes from one 4 m to the next, over the joints too
				{ var ys = new List<float>(); float left = 0; foreach (var p in r.plan.Pieces) { float t = left; for (; t <= p.L; t += 4) ys.Add(TrackGeo.Y(p, t)); left = t - p.L; } for (int i = 2; i < ys.Count; i++) { float b = MathF.Abs(ys[i] - 2 * ys[i - 1] + ys[i - 2]) / 4; bends++; if (b > 0.0135f) hard++; hardest = Math.Max(hardest, b); } }
				float cut = 0, bank = 0; foreach (var c in l.Chains()) foreach (var q in c) if (q.c == 'o') { var x = TrackGeo.Point(q.s, q.t); float v = TrackGeo.Ground0(x.x, x.z) - TrackGeo.Y(q.s, q.t) + TrackGeo.FormationDrop; cut = Math.Max(cut, v); bank = Math.Max(bank, -v); } cuts.Add(cut); banks.Add(bank);
				foreach (var c in l.Chains()) { var rr = NetLab.Runs(c); for (int i = 0; i < rr.Count; i++) { var q = rr[i]; if (q.C == 't') { nt++; if ((q.L < 60 || q.Deep < 11) && r.plan.Lie != null) scraps++; if (q.L < 60 && !(r.plan.Lie == null && r.told)) silent++; tun.Add((q.L, q.Deep, $"{NetLab.Worlds[w].name} {no}")); foreach (var (k, o) in new[] { (q.A, -1), (q.B - 1, 1) }) { var x = TrackGeo.Point(c[k].s, c[k].t); float h0 = TrackGeo.Ground0(x.x, x.z), h1 = 0; for (int a = 0; a < 16; a++) h1 = Math.Max(h1, MathF.Abs(TrackGeo.Ground0(x.x + MathF.Cos(a * Mathf.Tau / 16) * 12, x.z + MathF.Sin(a * Mathf.Tau / 16) * 12) - h0) / 12); mouth.Add(h1);
						// how a mouth lies in the hill (docs/railway-style.md): the angle between the line and the way straight up the slope, and how much the ground rises over the first 24 m
var (off, up) = MouthOf(c, q, o > 0); square.Add(off); rise.Add(up); }
						// a dip inside: the rails go down and up again, water would stand there
						float low = float.MaxValue, y0 = TrackGeo.Y(c[q.A].s, c[q.A].t), y1 = TrackGeo.Y(c[q.B - 1].s, c[q.B - 1].t); for (int k = q.A; k < q.B; k++) low = Math.Min(low, TrackGeo.Y(c[k].s, c[k].t)); if (low < Math.Min(y0, y1) - 0.3f) dips++; } if (q.C == 'b') bri.Add(q.L); if (q.C == 'o' && i > 0 && i < rr.Count - 1 && rr[i - 1].C == rr[i + 1].C && q.L < 60) { if (rr[i - 1].C == 't') holes++; else gaps++; } } } if (nt > 0) withT++;
			}
			if (A("routemap") != null) maps.Add(RouteMap(T, res.Select(r => r.plan).ToList()));
		}
		if (A("routemap") is { } png) { int z = maps[0].GetWidth(); var all = Image.CreateEmpty(z * 3, z * 2, false, Image.Format.Rgb8); for (int i = 0; i < maps.Count; i++) all.BlitRect(maps[i], new Rect2I(0, 0, z, z), new Vector2I(z * (i % 3), z * (i / 3))); all.SavePng(png); }
		TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); string Q(IEnumerable<float> v) { var o = v.OrderBy(q => q).ToList(); return o.Count == 0 ? "none" : $"{o[0]:0.##} / {o[o.Count / 2]:0.##} / {o[^1]:0.##}"; }
		Log.Info($"routes ({pr}): {found} of {asked} found, {way / Math.Max(1, crow):0.00} × as long as the crow flies, € {cost / Math.Max(1, found):0} each, {ms / asked:0} ms a search"); Log.Info($"routes: {tun.Count} tunnels in {withT} routes; length least / middle / most {Q(tun.Select(q => q.L))} m, deepest cover {Q(tun.Select(q => q.deep))} m; shorter than 60 m: {tun.Count(q => q.L < 60)}, never 12 m deep: {tun.Count(q => q.deep < 12)}, one or the other: {tun.Count(q => q.L < 60 || q.deep < 12)}; slope of the ground at the {mouth.Count} portals {Q(mouth)}, below 0.25: {mouth.Count(q => q < 0.25f)}"); Log.Info($"routes: {bri.Count} bridges, {Q(bri)} m, shorter than 12 m: {bri.Count(q => q < 12)}; gaps under 60 m between two tunnels {holes}, between two bridges {gaps}"); Log.Info($"routes: portals against the way straight up the slope {Q(square)} degrees, more than 45: {square.Count(q => q > 45)}, more than 60: {square.Count(q => q > 60)}; the ground behind them rises {Q(rise)}, less than 0.25: {rise.Count(q => q < 0.25f)}; tunnels with a dip inside {dips}; opposite curves with less than 24 m of straight between {snakes} of {turns}; deepest cutting {Q(cuts)} m, over 12 m: {cuts.Count(q => q > 12)}; highest bank {Q(banks)} m, over 9 m: {banks.Count(q => q > 9)}");
		// the targets of docs/railway-style.md; the mouths are for Scenic; a few more are allowed when only a few journeys are asked
		bool Few(int k, int of, float part) => k <= of * part + (of < 100 ? 2 : 0); int over60 = square.Count(q => q > 60), over45 = square.Count(q => q > 45), weak = rise.Count(q => q < 0.25f), M = square.Count; if (pr != Route.Prefer.Tunnel) Check(scraps == 0 && holes <= asked / 50 && dips <= Math.Max(1, asked / 50) && (pr != Route.Prefer.Scenic || Few(over60, M, 0.05f) && Few(over45, M, 0.15f) && Few(weak, M, 0.15f)), $"routes: of {tun.Count} tunnels {scraps} are a scrap though better heights were found, {tun.Count(q => q.L < 60 || q.deep < 11)} at all, {dips} with a dip, {holes} scraps of daylight; of {M} mouths {over60} more than 60 degrees off square, {over45} more than 45, {weak} without a hill behind them");
		Log.Info($"routes: bridges by the land: {string.Join("; ", made.GroupBy(q => q.Key.w).OrderBy(g => g.Key).Select(g => $"{NetLab.Worlds[g.Key].name} {string.Join(", ", g.OrderBy(q => q.Key.kind).Select(q => $"{TrackView.BridgeNames[q.Key.kind]} {q.Value:0} m"))}"))}");
		Check(bends > 0 && hard == 0, $"routes ({pr}): {hard} of {bends} times ({100f * hard / Math.Max(1, bends):0.0} %) the grade changes more than 1.35 % within 4 m; at most {hardest * 100:0.0} %");
		Check(Few(snakes, turns, pr == Route.Prefer.Scenic ? 0.05f : 0.08f), $"routes ({pr}): {snakes} of {turns} times one curve follows on another the wrong way with less than 24 m of straight between");
		Check(silent == 0, $"routes: {tun.Count(q => q.L < 60)} tunnels under 60 m, {silent} of them without a word to the player"); Check(found >= asked * 0.8f, $"routes: {found} of {asked} journeys of 700 to 2600 m in five worlds get a line ({(Time.GetTicksMsec() - t0) / 1000.0:0} s)");
	}
	/// the land from above with its routes: white open, orange bridge, red tunnel
	static Image RouteMap(Terrain T, List<Plan> plans)
	{
		const int Z = 700; var im = Image.CreateEmpty(Z, Z, false, Image.Format.Rgb8); float m = T.W / Z; for (int j = 0; j < Z; j++) for (int i = 0; i < Z; i++) { float x = (i + 0.5f) * m, z = (j + 0.5f) * m, h = TrackGeo.Ground0(x, z); var c = new Color(0.45f, 0.6f, 0.35f).Lerp(new Color(0.75f, 0.68f, 0.55f), Math.Clamp((h - 60) / 350, 0, 1)) * Math.Clamp(0.8f + (h - TrackGeo.Ground0(x + m, z + m)) / m * 0.5f, 0.35f, 1.25f); if (TrackGeo.Water0(x, z).presence > 0) c = new Color(0.2f, 0.4f, 0.6f); im.SetPixel(i, j, c); }
		foreach (var p in plans) if (p?.Ok == true) foreach (var q in p.Pieces) for (float t = 0; t < q.L; t += 2) { var a = TrackGeo.Point(q, t); var sp = TrackGeo.SpanAt(q.Spans, t); var c = sp == null ? Colors.White : sp.Type == 't' ? new Color(1, 0.1f, 0.1f) : new Color(1, 0.7f, 0.1f); int r = sp == null ? 1 : 2; for (int u = 0; u < r; u++) for (int v = 0; v < r; v++) { int i = (int)(a.x / m) + u, j = (int)(a.z / m) + v; if (i < Z && j < Z) im.SetPixel(i, j, c); } }
		return im;
	}
}
