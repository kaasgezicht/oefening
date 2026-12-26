using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The traffic test (plan, RW6a): whole networks with 2–8 trains that drive themselves for an hour. A network grows by itself from the shapes a player builds: passing loops, some
// with a crossover in the middle, triangles, turning loops, termini with 2–4 tracks, junctions close together, on curves and on climbs (it all lies on a slope).
// What it checks it works out from where the trains are, not from the blocks the dispatcher keeps
public sealed class TrafficLab
{
	public readonly TrackNet N = new(); public readonly Trains T; public readonly Random R; readonly float ax, az; public string Shape = ""; public int Loops, Room;
	readonly List<(float x, float z, int part)> pts = new(); int part;
	public class Tip { public float X, Z, H; public TNode Node; public int Part; }
	public readonly SortedDictionary<string, (int n, string ex)> Faults = new(); public int[] Calls; public float Stand; public string StandWhy = ""; public int Backs; public double Km;
	public TrafficLab(int seed) { R = new Random(seed); T = new Trains(N); float g = 0.02f * (float)R.NextDouble(), a = Mathf.Tau * (float)R.NextDouble(); (ax, az) = (g * MathF.Cos(a), g * MathF.Sin(a)); }
	float U(float a, float b) => a + (b - a) * (float)R.NextDouble();
	float Y(float x, float z) => 300 + ax * x + az * z;
	void Fault(string k, string ex) { var f = Faults.GetValueOrDefault(k); Faults[k] = (f.n + 1, f.n < 2 ? (f.ex == null ? "" : f.ex + " | ") + ex : f.ex); }

	/// pieces (curvature, length) one after another from a tip; the tip at their end
	Tip Go(Tip t, (float k, float l)[] way, TNode snap = null)
	{
		var p = new List<Piece>(); float x = t.X, z = t.Z, h = t.H;
		foreach (var (k, l) in way) { var q = new Piece { X0 = x, Z0 = z, H0 = h, K = k, L = l, Y0 = Y(x, z), G0 = ax * MathF.Cos(h) + az * MathF.Sin(h) }; var e = TrackGeo.Point(q, l); for (float d = 0; d <= l; d += 6) { var m = TrackGeo.Point(q, d); pts.Add((m.x, m.z, part)); } (x, z, h) = (e.x, e.z, e.h); q.Y1 = Y(x, z); q.G1 = ax * MathF.Cos(h) + az * MathF.Sin(h); p.Add(q); }
		var first = N.Nodes.Count; var n = N.AddPieces(t.Node, p, snap, pushUndo: false); t.Node ??= N.Nodes[first]; return new Tip { X = x, Z = z, H = h, Node = n, Part = part };
	}
	const float Rs = 200; static (float th, float arc, float run) Side(float gap) { float th = MathF.Acos(1 - gap / (2 * Rs)); return (th, Rs * th, 2 * Rs * MathF.Sin(th)); }
	/// a signal on the track nearest to a place that is so far along and beside a tip
	Signal Sig(Tip t, float along, float side) { float c = MathF.Cos(t.H), s = MathF.Sin(t.H); var w = N.NearestOnTrack(t.X + c * along - s * side, t.Z + s * along + c * side, 2).Value; var g = new Signal { Id = N.NextId++, Seg = w.seg.Id, T = w.t }; N.Signals.Add(g); return g; }
	void Stop(Tip t, float along, float side, string name) { float c = MathF.Cos(t.H), s = MathF.Sin(t.H); var w = N.NearestOnTrack(t.X + c * along - s * side, t.Z + s * along + c * side, 2).Value; N.Stations.Add(new Station { Id = N.NextId++, Seg = w.seg.Id, T = w.t, Len = 66, Name = name + (N.Stations.Count + 1) }); }

	/// a passing loop with signals at both ends of both tracks; cross: a crossover from one track to the other in the middle, with signals round it too
	Tip Loop(Tip t, bool cross, float half0 = 0)
	{
		const float gap = 5; var (th, arc, run) = Side(gap); float half = half0 > 0 ? half0 : U(150, 220), side = R.Next(2) * 2 - 1; Loops++; Room++; Tip a = t, b, c = null, d = null;
		if (cross) { c = Go(t, new[] { (0f, run + half) }); d = Go(c, new[] { (0f, run) }); b = Go(d, new[] { (0f, half + run) }); } else b = Go(t, new[] { (0f, run * 2 + half * 2) });
		float k = side / Rs, len = cross ? 3 * run + 2 * half : 2 * run + 2 * half;
		if (cross) { var e = Go(a, new[] { (k, arc), (-k, arc), (0f, half + run) }); Go(e, new[] { (0f, half), (-k, arc), (k, arc) }, b.Node); Go(c, new[] { (k, arc), (-k, arc) }, e.Node); }
		else Go(a, new[] { (k, arc), (-k, arc), (0f, 2 * half), (-k, arc), (k, arc) }, b.Node);
		foreach (float z in new[] { 0, gap * side }) { Sig(t, run + 12, z); Sig(t, len - run - 12, z); }
		if (cross) { Sig(t, run + half - 25, 0); Sig(t, run + half - 25, gap * side); Sig(t, 2 * run + half + 25, 0); Sig(t, 2 * run + half + 25, gap * side); }
		if (R.Next(3) == 0) Stop(t, len / 2, R.Next(2) * gap * side, "Loop "); Shape += cross ? "X" : "O"; return b;
	}
	/// a triangle: two ways on, and trains can turn there
	Tip[] Triangle(Tip t)
	{
		float r = U(160, 260), l = r * Mathf.Pi / 3; var b = Go(t, new[] { (1 / r, l) }); var c = Go(t, new[] { (-1 / r, l) }); Go(new Tip { X = b.X, Z = b.Z, H = b.H + Mathf.Pi, Node = b.Node }, new[] { (1 / r, l) }, c.Node); Shape += "Y"; return new[] { b, c };
	}
	/// a turning loop: back the way it came
	void Turn(Tip t)
	{
		float r = U(110, 160); Go(t, new[] { (-1 / r, r * Mathf.Pi / 3), (1 / r, r * Mathf.Pi * 5 / 3), (-1 / r, r * Mathf.Pi / 3) }, t.Node); foreach (int s in new[] { -1, 1 }) { float a = Mathf.Pi / 3 * 0.9f; Sig(t, r * MathF.Sin(a), s * r * (1 - MathF.Cos(a))); } Room++; if (R.Next(2) == 0) Stop(t, r * (MathF.Sqrt(3) + 1), 0, "Round "); Shape += "Q";
	}
	/// a terminus: 2–4 tracks behind points close together, a signal at the way out of each
	void Terminus(Tip t)
	{
		int k = 2 + R.Next(3); const float gap = 6; float side = R.Next(2) * 2 - 1, step = 30, len = 420; var at = t; float x0 = 0, clear = Side(gap * (k - 1)).run; for (int i = k - 1; i >= 1; i--) clear = MathF.Max(clear, (k - 1 - i) * step + Side(gap * i).run);
		for (int i = k - 1; i >= 1; i--) { var (_, arc, run) = Side(gap * i); Go(at, new[] { (side / Rs, arc), (-side / Rs, arc), (0f, len - x0 - run) }); at = Go(at, new[] { (0f, i == 1 ? len - x0 : step) }); x0 += step; }
		for (int i = 0; i < k; i++) { Sig(t, clear + 12, side * gap * i); if (i == 0 || R.Next(2) == 0) Stop(t, len - 60, side * gap * i, "End "); } Room += k - 1; Shape += k;
	}
	bool Apart() { var far = new Dictionary<(int, int), List<(float x, float z, int part)>>(); foreach (var p in pts) { var c = ((int)MathF.Floor(p.x / 40), (int)MathF.Floor(p.z / 40)); if (!far.TryGetValue(c, out var l)) far[c] = l = new(); l.Add(p); } foreach (var p in pts) for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (far.TryGetValue(((int)MathF.Floor(p.x / 40) + i, (int)MathF.Floor(p.z / 40) + j), out var l)) foreach (var q in l) if (Math.Abs(q.part - p.part) > 1 && !near.Contains((Math.Min(q.part, p.part), Math.Max(q.part, p.part))) && (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z) < 20 * 20) return false; return true; }
	readonly HashSet<(int, int)> near = new();   // parts that touch: they are joined

	/// what a new player builds first: a short line between two villages, a branch from it to a third with two loops, a signal on each side of the junction; trains turn on the trunk to go from one end to the branch
	public static TrafficLab First(int seed, float legA = 139, float trunk = 370)
	{
		var L = new TrafficLab(seed); var o = new Tip { H = Mathf.Pi }; L.Go(o, new[] { (0f, trunk) }); Tip At() => new() { Node = o.Node }; L.Go(At(), new[] { (0f, legA) });
		var b = L.Go(At(), new[] { (1f / 200, 60f), (-1f / 200, 60f), (0f, 60f) }); b = L.Loop(b, false, 55); b = L.Go(b, new[] { (0f, 100f) }); b = L.Loop(b, false, 55); var end = L.Go(b, new[] { (0f, 700f) });
		L.Stop(At(), legA - 27, 0, "Heide "); L.Stop(o, trunk - 27, 0, "Bos "); L.Stop(b, 550, 0, "Meer "); L.Sig(At(), 60, 0); L.Sig(o, 60, 0); L.Sig(At(), 75, 14); L.N.ClearRouting(); L.OneWay(); foreach (var g in L.N.Signals.ToList()) { var (gs, gt, gd) = L.N.PastPlatform(L.N.SegById(g.Seg), g.T, g.Dir); (g.Seg, g.T, g.Dir) = (gs.Id, gt, gd); } L.N.ClearRouting(); return L;
	}

	/// a network of this many parts; null: it came to lie across itself (another seed)
	public static TrafficLab Make(int seed, int parts)
	{
		var L = new TrafficLab(seed); var R = L.R; void Part(int from) { L.part++; if (from >= 0) L.near.Add((from, L.part)); }
		Tip Bit(Tip t) { Part(t.Part); return L.Go(t, new[] { (0f, L.U(20, 60)) }); }   // (a node has three ways at most: a little track between two junctions)
		var start = new Tip(); var line = L.Go(start, new[] { (0f, 60f) }); var tips = new Queue<Tip>(); var back = new Tip { X = 0, Z = 0, H = Mathf.Pi, Node = start.Node }; tips.Enqueue(line); tips.Enqueue(back); int made = 0;
		while (tips.TryDequeue(out var t))
		{
			// the line to it: a curve and a straight
			Part(t.Part); float k = (R.Next(2) * 2 - 1) / L.U(180, 500); t = L.Go(t, new[] { (0f, L.U(60, 200)), (k, L.U(60, 260)), (0f, L.U(40, 250)) }); Part(t.Part); made++;
			if (made > parts) { if (R.Next(3) == 0) { t = L.Loop(t, false); t = Bit(t); Part(t.Part); L.Turn(t); } else L.Terminus(t); continue; }
			int w = R.Next(5); if (w < 3) { t = L.Loop(t, w == 0); tips.Enqueue(t); }
			else { t = L.Loop(t, false); t = Bit(t); Part(t.Part); foreach (var q in L.Triangle(t)) tips.Enqueue(q); }
		}
		L.N.ClearRouting(); foreach (var q in L.N.Nodes) if (L.N.Linked(q.Id).Count > 3) throw new Exception("a node with four ways");
		return L.N.Stations.Count >= 2 && L.Apart() ? L : null;
	}
	/// trains at random places, none in a block with another; with random orders or none
	public void Fill(int n)
	{
		for (int k = 0; T.List.Count < n && k < 400; k++)
		{
			var s = N.Segs[R.Next(N.Segs.Count)]; var q = TrackGeo.Point(s, U(0, s.L)); var t = T.Add(new Vector3(q.x, 0, q.z), 1 + R.Next(4), loco: R.Next(3) == 0 ? "green" : null); if (t == null) continue; if (T.List.Any(o => o != t && Blocks(o).Overlaps(Blocks(t)))) { T.List.Remove(t); continue; }
			t.AutoKmh = 45 + R.Next(3) * 20; if (R.Next(2) == 0) t.Rev = -1; if (R.Next(2) == 0) t.Orders = N.Stations.OrderBy(_ => R.Next()).Take(2 + R.Next(2)).Select(q => q.Id).ToList();
		}
	}
	public HashSet<string> Blocks(Train q) { var h = new HashSet<string>(); for (float d = 0; d <= q.Length; d += 5) { var w = T.Advance(q.Head, -d).pos; h.Add(N.BlockAt(w.Sid, w.T)); } return h; }

	/// every signal looks one way only, as the ones a player or a passing loop places: for trains on their way to the points it stands near
	/// the same track in pieces of about 35 m, as the Parallel tool lays them
	public void Cut() { foreach (var s0 in N.Segs.Where(q => q.L > 60).ToList()) for (var n = N.Split(s0, s0.L - 35, false); n != null;) { var a = N.Segs.Where(q => q.B == n.Id && q.L > 60).FirstOrDefault(); if (a == null) break; n = N.Split(a, a.L - 35, false); } N.ClearRouting(); }

	public void OneWay()
	{
		foreach (var g in N.Signals)
		{
			float To(int dir) { var s = N.SegById(g.Seg); float d = dir > 0 ? s.L - g.T : g.T; int node = dir > 0 ? s.B : s.A; for (int k = 0; k < 20 && N.Junction(node) == null; k++) { var n = N.Next(s, node, false); if (n == null) return 1e6f; d += n.L; node = n.A == node ? n.B : n.A; s = n; } return d; }
			g.Dir = To(1) <= To(-1) ? 1 : -1;
		}
		N.ClearRouting();
	}

	/// so many minutes of traffic, looked at every tick
	public bool Tell;   // --only: what every train does, twice a minute
	public void Run(float min)
	{
		int n = T.List.Count; Calls = new int[n]; var last = T.List.Select(t => t.LastStation).ToArray(); var still = new float[n]; var front = new (int sid, float t, int dir)[n]; var name = N.Stations.ToDictionary(s => s.Id, s => s.Name);
		void Say(string s) { if (s.Contains("collided")) Fault("collision", s + " " + string.Join(" | ", T.List.Where(t => s.Contains(t.Name)).Select(t => $"{t.Name} {t.Status}, {t.V:0.0} m/s, {t.Pose[0].Origin.X:0},{t.Pose[0].Origin.Z:0}, piece {t.Head.Sid} at {t.Head.T:0}, waits for {(t.WaitFor == null ? "nobody" : string.Join(",", t.WaitFor))}"))); if (s.Contains("backs up") || s.Contains("makes room")) Backs++; if (s.Contains("buffers")) Fault("into the buffers", s); } T.Say += Say;
		(int, float, int) Front(Train t) { var p = t.Rev >= 0 ? t.Head : T.Advance(t.Head, -t.Length + Trains.Couple).pos; return (p.Sid, p.T, t.Rev >= 0 ? p.Dir : -p.Dir); }
		for (int i = 0; i < n; i++) front[i] = Front(T.List[i]);
		for (int i = 0; i < min * 600; i++)
		{
			T.Step(0.1); if (Tell && i % 300 == 0) GD.Print($"traffic {i / 600f:0.0}: " + string.Join(" | ", T.List.Select(t => $"{t.Name[6..]}{(t.Rev < 0 ? "<" : ">")} {t.Pose[0].Origin.X:0},{t.Pose[0].Origin.Z:0} L{t.Length:0} to {T.Dest(t)?.Name}: {t.Status} {(t.WaitFor == null ? "" : "for " + string.Join(",", t.WaitFor.Select(id => T.List.Find(o => o.Id == id)?.Name)))}"))); Km += T.List.Sum(t => Math.Abs(t.V)) * 1e-4; for (int k = 0; k < n; k++)
			{
				var t = T.List[k]; string At() => $"{t.Name} ({t.Status}) at {t.Pose[0].Origin.X:0}, {t.Pose[0].Origin.Z:0} after {i / 600f:0.0} min";
				// a train in one piece: points thrown under it would send its wagons another way
				for (int j = 1; j < t.Pose.Length; j++) { float want = t.Veh[j - 1].Len - t.Veh[j - 1].Front + t.Veh[j].Front + Trains.Couple; if (MathF.Abs(t.Pose[j].Origin.DistanceTo(t.Pose[j - 1].Origin) - want) > 2.5f) { Fault("torn apart on points", At()); break; } }
				// past a signal for its way: nobody else may stand in the block behind it
				var f = Front(t); if (f.Item3 == front[k].dir && f.Item1 == front[k].sid && MathF.Abs(t.V) > 0.01f) foreach (var g in N.SignalsOn(f.Item1, f.Item3)) if ((g.Dir == 0 || g.Dir == f.Item3) && (g.T - front[k].t) * f.Item3 >= 0 && (f.Item2 - g.T) * f.Item3 > 0) { var b = N.BlockAt(g.Seg, g.T + f.Item3 * 0.2f); foreach (var o in T.List) if (o != t && Blocks(o).Contains(b)) Fault("past a red signal", At() + $", {o.Name} is there"); }
				front[k] = f;
				if (t.LastStation != last[k]) { last[k] = t.LastStation; Calls[k]++; }
				if (MathF.Abs(t.V) > 0.2f) still[k] = 0; else if ((still[k] += 0.1f) > Stand) { Stand = still[k]; if (t.WaitFor != null || StandWhy == "" || t.Status.StartsWith("At ")) StandWhy = At() + (t.WaitFor == null ? "" : " for " + string.Join(", ", t.WaitFor.Select(id => T.List.Find(o => o.Id == id)?.Name))); }
				if (MathF.Abs(still[k] - 180) < 0.05f && (t.Status == "" || t.Status.StartsWith("Standing") || t.Status == "Stopped" || t.Status.StartsWith("Waiting") && t.WaitFor == null)) Fault("stands without a reason", At());
			}
		}
		T.Say -= Say;
	}
}

public partial class Main
{
	/// --selftest=traffic [--nets=N --jog=J (other networks) --only=seed --parts=1..4 (one, with what every train does) --signals=one|both (that look one way, or both ways as in old games)]
	static async System.Threading.Tasks.Task TestTraffic(Action<bool, string> Check)
	{
		string A(string n) => OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? a[(n.Length + 3)..] : null; int want = int.Parse(A("nets") ?? "10"), jog = int.Parse(A("jog") ?? "0"); var seeds = new List<(int seed, int parts)>(); if (A("only") is { } o) seeds.Add((int.Parse(o), int.Parse(A("parts") ?? "1")));
		else
		{
			if (A("nets") == null && jog == 0) { seeds.Add((4009, 1)); seeds.Add((2004, 4)); seeds.Add((9002, 2)); }   // the ones that were hard: a train that never got its turn, eight trains, two full termini
			for (int s = 1000 * jog + 1; seeds.Count < want && s < 1000 * jog + 900; s++) { int p = 1 + seeds.Count % 4; if (TrafficLab.Make(s, p) != null) seeds.Add((s, p)); }
		}
		if (A("only") == null) for (int k = 0; k < 8; k++)
		{
			// two trains, each where the other one wants to be, at every start a little different
			var L = TrafficLab.First(k, k < 4 ? 139 : 122); L.T.Add(new Vector3(100 - k * 3, 0, 0), 3); var a = L.T.List[0]; for (int i = 0; i < k * 150; i++) L.T.Step(0.1); string why = null; for (int i = 0; i < 6000 && L.T.List.Count < 2; i++) { L.T.AddAt(L.N.Stations[k % 2], 3, null, out why); if (L.T.List.Count < 2) L.T.Step(0.1); } if (A("tell") != null) L.Tell = true;
			L.Run(60); Check(L.T.List.Count == 2 && L.Faults.Count == 0 && L.Calls.All(c => c >= 6) && L.Stand < 600, $"traffic: a first line with a branch, start {k}{(k < 4 ? "" : ", a signal under the platform")}: {L.T.List.Count} trains, calls {string.Join(" ", L.Calls)} in an hour, longest stand {L.Stand:0} s ({L.StandWhy}), {L.Backs} times one made room{string.Join("", L.Faults.Select(f => $"; {f.Value.n} × {f.Key}: {f.Value.ex}"))}");
		}
		if (A("only") == null)
		{
			// a train bought in the Trains menu, on the track one looks at, while another one drives there: never in a stretch that one uses (then it says so), elsewhere it may
			int put = 0, no = 0, silent = 0; string bad = "";
			for (int k = 0; k < 24; k++)
			{
				var L = TrafficLab.First(1); L.T.Add(new Vector3(100, 0, 0), 3); for (int i = 0; i < 900 + k * 130; i++) L.T.Step(0.1); string said = null; void Hear(string m) => said = m; L.T.Say += Hear;
				var at = k % 3 == 0 ? new Vector3(-250, 0, 0) : k % 3 == 1 ? new Vector3(95, 0, 0) : TrackGeo.Point(L.N.SegById(L.N.Stations[2].Seg), 350) is var q ? new Vector3(q.x, 0, q.z) : default; var t = L.T.Add(at, 3, careful: true); L.T.Say -= Hear;
				if (t == null) { no++; if (said == null) silent++; continue; } put++; L.Run(5); if (L.Faults.TryGetValue("collision", out var c)) bad += $"; {k}: {c.ex}";
			}
			Check(put >= 6 && no >= 3 && silent == 0 && bad == "", $"traffic: a second train bought anywhere on a line in use: {put} times it drives without touching, {no} times refused, {silent} without a word{bad}");
		}
		foreach (bool one in A("signals") switch { "one" => new[] { true }, "both" => new[] { false }, _ => new[] { true, false } }) foreach (var (seed, parts, cut) in seeds.Select(q => (q.seed, q.parts, A("cut") != null)).Concat(A("nets") == null && A("only") == null && jog == 0 && one ? new[] { (1002, 2, true) } : Array.Empty<(int, int, bool)>()).ToList())
		{
			await System.Threading.Tasks.Task.Yield(); var L = TrafficLab.Make(seed, parts); if (L == null) { Check(false, $"traffic: network {seed} does not fit"); continue; } if (cut) L.Cut();   // (a signal right at a joint between two pieces was not seen)
			 if (one) L.OneWay(); L.Fill(Math.Clamp(2 + L.R.Next(L.Loops + 1), 2, Math.Min(8, L.Loops + 1)));
			if (A("only") != null) { L.Tell = true; GD.Print("traffic stations " + string.Join(" ", L.N.Stations.Select(q => { var e = TrackGeo.Point(L.N.SegById(q.Seg), q.T); return $"{q.Name}@{e.x:0},{e.z:0}"; })) + " signals " + string.Join(" ", L.N.Signals.Select(q => { var e = TrackGeo.Point(L.N.SegById(q.Seg), q.T); return $"{e.x:0},{e.z:0}"; })) + " junctions " + string.Join(" ", L.N.Junctions().Select(q => $"{q.X:0},{q.Z:0}"))); }
			L.Run(60); bool all = L.Calls.All(c => c >= 2) && L.Stand < 1200;   // (a queue before one busy stretch may be long, but everybody gets a turn)
			Check(L.Faults.Count == 0 && all && L.T.List.Count >= 2, $"traffic: network {seed} of {parts} parts{(cut ? " in short pieces" : "")} ({L.Shape}, {L.N.Stations.Count} stations, {L.N.Signals.Count} {(one ? "one-way " : "")}signals): {L.T.List.Count} trains, {L.Km:0} km, calls {string.Join(" ", L.Calls)} in an hour, longest stand {L.Stand:0} s ({L.StandWhy}), {L.Backs} times one made room{string.Join("", L.Faults.Select(f => $"; {f.Value.n} × {f.Key}: {f.Value.ex}"))}");
		}
	}
}
