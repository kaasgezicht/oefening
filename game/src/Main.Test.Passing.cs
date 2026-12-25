using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test's railway for passing trains: a line of its own (no ground, no pictures), with passing loops, stations and signals.
public partial class Main
{
	/// a straight line of length len along x with loops (from, to) of two tracks `gap` apart, stations at xs and, when asked, a signal at each end of both tracks of every loop
	static (TrackNet net, Trains tr) PassingLine(float len, (float a, float b)[] loops, float[] xs, bool signals = true, float gap = 5, bool outer = false)
	{
		const float y = 300; later.Clear(); var net = new TrackNet(); var tr = new Trains(net); TNode at = null; float x = 0;
		Piece Str(float x0, float z0, float h, float l) => new() { X0 = x0, Z0 = z0, H0 = h, L = l, Y0 = y, Y1 = y };
		void Main(float to) { if (to - x > 1) at = net.AddPieces(at, new List<Piece> { Str(x, 0, 0, to - x) }, pushUndo: false); x = to; }
		float R = 200, th = MathF.Acos(1 - gap / (2 * R)), arc = R * th, run = 2 * R * MathF.Sin(th);
		foreach (var (a, b) in loops)
		{
			if (outer) Sig(a - 12, 0, true);
			Main(a); var n0 = at; Main(b); var n1 = at;
			var p = new List<Piece>(); float px = a, pz = 0, ph = 0;
			void Go(float k, float l) { var q = new Piece { X0 = px, Z0 = pz, H0 = ph, K = k, L = l, Y0 = y, Y1 = y }; p.Add(q); var e = TrackGeo.Point(q, l); (px, pz, ph) = (e.x, e.z, e.h); }
			Go(1 / R, arc); Go(-1 / R, arc); Go(0, b - a - 2 * run); Go(-1 / R, arc); Go(1 / R, arc); net.AddPieces(n0, p, n1, pushUndo: false);
			if (signals) foreach (var z in new[] { 0, gap }) { Sig(a + 45, z); Sig(b - 45, z); }
			if (outer) later.Add(b + 12);
		}
		Main(len);
		foreach (var q in later) Sig(q, 0);
		foreach (var s in xs) { var w = net.NearestOnTrack(s, 0, 1).Value; net.Stations.Add(new Station { Id = net.NextId++, Seg = w.seg.Id, T = w.t, Len = 66, Name = $"S{s:0}" }); }
		net.ClearRouting(); return (net, tr);
		void Sig(float sx, float sz, bool wait = false) { if (wait) { later.Add(sx); return; } var w = net.NearestOnTrack(sx, sz, 1.5f).Value; net.Signals.Add(new Signal { Id = net.NextId++, Seg = w.seg.Id, T = w.t }); }
	}
	static readonly List<float> later = new();

	/// runs the trains for `min` game minutes (0.1 s ticks): calls at stations, the longest stand with its reason, bumps
	static (int[] calls, float stand, string why, int bumps) RunPassing(Trains T, float min, Action<int> each = null)
	{
		var calls = new int[T.List.Count]; var last = T.List.Select(t => t.LastStation).ToArray(); var still = new float[T.List.Count]; float worst = 0; string why = ""; int bumps = 0;
		void Say(string s) { if (s.Contains("collided")) bumps++; } T.Say += Say;
		for (int i = 0; i < min * 600; i++)
		{
			T.Step(0.1); each?.Invoke(i);
			for (int k = 0; k < calls.Length; k++) { var t = T.List[k]; if (t.LastStation != last[k]) { last[k] = t.LastStation; calls[k]++; } if (MathF.Abs(t.V) > 0.2f) still[k] = 0; else if ((still[k] += 0.1f) > worst) { worst = still[k]; why = $"{t.Name} {t.Status} at x {t.Pose[0].Origin.X:0}, {i / 600} min"; } }
		}
		T.Say -= Say; return (calls, worst, why, bumps);
	}

	/// the checks: trains that meet at a passing loop each take a track of their own, nobody waits for ever, and the lamps tell the truth.
	/// --selftest=passing --rnd=N: fourteen more railways made up at random (N: which ones)
	static void TestPassing(Action<bool, string> Check)
	{
		if (OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--rnd=")) is { } rs) { int part = int.Parse(rs[6..]); for (int k = 0; k < 14; k++) RandomPassing(part * 1000 + k, 40, Check); return; }
		foreach (var (what, len, loops, xs, nT, outer) in new (string, float, (float, float)[], float[], int, bool)[] {
			("two trains, one loop", 1400, new[] { (600f, 900f) }, new[] { 60f, 1340f }, 2, false),
			("the same with signals before the points too", 1400, new[] { (600f, 900f) }, new[] { 60f, 1340f }, 2, true),
			("two trains, a station in the loop", 1400, new[] { (600f, 900f) }, new[] { 60f, 750f, 1340f }, 2, false),
			("three trains, two loops", 2000, new[] { (500f, 800f), (1200f, 1500f) }, new[] { 60f, 1000f, 1940f }, 3, false) })
		{
			var (_, T) = PassingLine(len, loops, xs, true, 4.5f, outer); int backs = 0; T.Say += q => { if (q.Contains("backs up")) backs++; };
			foreach (var x in nT == 2 ? new[] { 100f, len - 100 } : new[] { 100f, len / 2, len - 100 }) T.Add(new Vector3(x, 0, 0), 2);
			var r = RunPassing(T, 30);
			Check(T.List.Count == nT && r.calls.All(c => c >= 6) && r.stand < 180 && r.bumps == 0 && backs == 0, $"passing: {what}: calls {string.Join(", ", r.calls)} in 30 min, longest stand {r.stand:0} s ({r.why}), {r.bumps} bumps, {backs} backed up");
		}
		foreach (int sd in new[] { 1005, 2004, 5007 }) RandomPassing(sd, 25, Check);
		// the lamp behind a train: red while the train is in the track on either side, then green; and green for the one that may come
		{
			var (n, T) = PassingLine(1400, Array.Empty<(float, float)>(), new[] { 60f, 1340f }); n.Signals.Add(new Signal { Id = n.NextId++, Seg = n.Segs[0].Id, T = 500 }); n.Signals.Add(new Signal { Id = n.NextId++, Seg = n.Segs[0].Id, T = 900 }); n.ClearRouting();
			var (g1, g2) = (n.Signals[0], n.Signals[1]); var t = T.Add(new Vector3(200, 0, 0), 1); t.LastStation = n.Stations[0].Id; t.Rev = t.Head.Dir; string bad = ""; bool green = false, red = false, after = false;
			for (int i = 0; i < 1400 && t.Status[..2] != "At"; i++)
			{
				T.Step(0.1); float a = t.Pose.Min(p => p.Origin.X) - 9, b = t.Pose.Max(p => p.Origin.X) + 9; bool r1 = T.SignalRed(g1, 1), r2 = T.SignalRed(g1, -1), r3 = T.SignalRed(g2, -1);   // (both signals look both ways: the lamps for trains to the left speak of the other side)
				if (b < 498 && !r2) bad += $" the other way green with the train at {b:0};"; if (a > 520 && r2) bad += $" the other way red with the train past it at {a:0};"; if (b > 512 && a < 880 && !r3) bad += $" the next one green the other way at {b:0};";
				if (b > 440 && b < 498) { green |= !r1; if (r1) bad += $" red at {b:0} with a free line;"; }
				if (b > 512 && a < 880) { red |= r1; if (!r1 && a < 895) bad += $" green behind the train at {a:0};"; }
				if (a > 905) { after |= !r1; if (r1) bad += $" still red with the train at {a:0};"; }
			}
			Check(green && red && after && bad == "", $"passing: the lamp is green for the coming train {green}, red behind it {red}, green when its block is free {after}{bad[..Math.Min(bad.Length, 160)]}");
		}
		// an old game: two trains nose to nose in the loop (one has run onto the points): they get out of it
		{
			var (_, T) = PassingLine(1400, new[] { (600f, 900f) }, new[] { 60f, 1340f }); foreach (var (x, right) in new[] { (836f, true), (880f, false) }) { var t = T.Add(new Vector3(x, 0, 0), 1); t.Rev = right == (t.Head.Dir > 0) ? 1 : -1; if (!right) { t.Head.T = t.Rev < 0 ? t.Head.T : 0; } }
			int backs = 0; T.Say += q => { if (q.Contains("backs up")) backs++; }; var r = RunPassing(T, 30); Check(T.List.Count == 2 && backs is > 0 and < 4 && r.calls.All(c => c >= 6), $"passing: two trains stuck in a loop: {backs} backed up, then calls {string.Join(", ", r.calls)}");
		}
		// two trains side by side on tracks 4.5 m apart: there is room for both; not for two on one track
		{
			var (_, T) = PassingLine(1400, new[] { (500f, 900f) }, new[] { 60f, 1340f }, true, 4.5f); var a = T.Add(new Vector3(700, 0, 0), 1); var b = T.Add(new Vector3(700, 0, 4.5f), 1); var c = T.Add(new Vector3(720, 0, 4.5f), 1);
			Check(a != null && b != null && c == null, $"passing: a train beside another on the second track {b != null}, one on top of it refused {c == null}");
		}
		// no signals: they run into each other, and one backs away
		{
			var (_, T) = PassingLine(1400, new[] { (600f, 900f) }, new[] { 60f, 1340f }, false); T.Add(new Vector3(400, 0, 0), 1); T.Add(new Vector3(1000, 0, 0), 1); foreach (var t in T.List) { bool right = t.Pose[0].Origin.X < 700; t.Rev = right == (t.Head.Dir > 0) ? 1 : -1; }
			var r = RunPassing(T, 12); Check(r.bumps > 0 && r.calls.Sum() >= 2 && r.stand < 120, $"passing: without signals: {r.bumps} bumps, then on again (calls {string.Join(", ", r.calls)}, longest stand {r.stand:0} s)");
		}
	}

	static void RandomPassing(int seed, float min, Action<bool, string> Check)
	{
		var R = new Random(seed); int nl = 1 + R.Next(4); var lp = new List<(float, float)>(); var xs = new List<float> { 60 }; float x = 350 + R.Next(400);
		for (int i = 0; i < nl; i++) { float l = 260 + R.Next(200); lp.Add((x, x + l)); int w = R.Next(3); if (w == 0) xs.Add(x + l / 2); float gp = 250 + R.Next(600); if (w == 1) xs.Add(x + l + gp / 2); x += l + gp; }
		xs.Add(x - 60); bool outer = R.Next(2) == 0; var (n, T) = PassingLine(x, lp.ToArray(), xs.ToArray(), true, 5, outer); int nT = Math.Min(2 + R.Next(nl + 1), nl + 1);
		HashSet<string> Bl(Train q) { var h = new HashSet<string>(); for (float d = 0; d <= q.Length; d += 5) { var w = T.Advance(q.Head, -d).pos; h.Add(n.BlockAt(w.Sid, w.T)); } return h; }
		for (int k = 0; T.List.Count < nT && k < 200; k++)
		{
			var t = T.Add(new Vector3(60 + (float)R.NextDouble() * (x - 120), 0, R.Next(2) * 5), 1 + R.Next(5)); if (t == null) continue; if (T.List.Any(o => o != t && Bl(o).Overlaps(Bl(t)))) { T.List.Remove(t); continue; }
			if (R.Next(2) == 0) t.Rev = -1; if (R.Next(3) == 0) t.Orders = n.Stations.OrderBy(_ => R.Next()).Take(2).Select(q => q.Id).ToList();
		}
		var r = RunPassing(T, min); var r2 = RunPassing(T, 20);
		Check(r2.calls.All(c => c > 0) && r.bumps + r2.bumps == 0, $"passing: railway {seed} ({nl} loops, {nT} trains{(outer ? ", signals before the points" : "")}): calls {string.Join(",", r.calls)} in {min:0} min, then {string.Join(",", r2.calls)} in 20; longest stand {Math.Max(r.stand, r2.stand):0} s");
	}
}
