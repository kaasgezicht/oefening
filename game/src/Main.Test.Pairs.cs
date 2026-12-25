using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// self-test `pairs` (plan, RW2e): every kind of piece followed by every other kind, and the main threesomes, built with the player's own tools on ground shaped to ask for them; after each
// the rules of NetLab, the structures that ground asks for and no others, save and load, and undo. --pair=a,b[,c] builds one row, --part=k/n only a part of them
public partial class Main
{
	/// a kind of piece: its parts (dir as in Planner.PieceGeom, length, grade as a share of the limit; NaN follows the ground), the ground along it over the line (v: 0..1), what it should become
	sealed record Bit(string Name, (int dir, float len, float g)[] Parts, Func<float, float> Rise = null, char Want = 'o', string Extra = "");
	static float Hump(float v, float half) { float k = Math.Clamp((half - MathF.Abs(v - 0.5f)) / 0.12f, 0, 1); return k * k * (3 - 2 * k); }
	static readonly Bit[] Bits =
	{
		new("straight", new[] { (0, 60f, 0f) }), new("wide left", new[] { (-1, 0f, 0f) }), new("wide right", new[] { (1, 0f, 0f) }), new("tight left", new[] { (-2, 0f, 0f) }), new("tight right", new[] { (2, 0f, 0f) }),
		new("S curve", new[] { (-2, 0f, 0f), (2, 0f, 0f) }), new("climb", new[] { (0, 80f, 1f) }), new("fall", new[] { (0, 80f, -1f) }), new("crest", new[] { (0, 50f, 1f), (0, 50f, -1f) }), new("dip", new[] { (0, 50f, -1f), (0, 50f, 1f) }),
		new("climb in a curve", new[] { (2, 0f, 1f) }), new("along the ground", new[] { (0, 100f, float.NaN) }, v => 2 * MathF.Sin(v * Mathf.Tau)),
		new("tunnel", new[] { (0, 130f, 0f) }, v => 20 * Hump(v, 0.36f), 't'), new("tunnel in a curve", new[] { (-2, 0f, 0f), (-2, 0f, 0f) }, v => 20 * Hump(v, 0.38f), 't'), new("bridge", new[] { (0, 130f, 0f) }, v => -14 * Hump(v, 0.36f), 'b'),
		new("bridge in a curve", new[] { (2, 0f, 0f), (2, 0f, 0f) }, v => -14 * Hump(v, 0.38f), 'b'), new("bridge over water", new[] { (0, 130f, 0f) }, v => -5 * Hump(v, 0.36f), 'b', "water"),
		new("over a line", new[] { (0, 130f, 0f) }, v => -8 * Hump(v, 0.36f), 'b', "over"), new("under a line", new[] { (0, 130f, 0f) }, v => 11 * Hump(v, 0.36f), 't', "under"),
		new("cutting", new[] { (0, 90f, 0f) }, v => 5 * Hump(v, 0.34f)), new("bank", new[] { (0, 90f, 0f) }, v => -3.5f * Hump(v, 0.34f)),
		new("station", new[] { (0, 90f, 0f) }, null, 'o', "station"), new("junction left", new[] { (0, 90f, 0f) }, null, 'o', "left"), new("junction right on a curve", new[] { (-1, 0f, 0f) }, null, 'o', "right"),
	};

	/// ground shaped along a line, on a copy of nothing: what it was is kept and put back
	sealed class Paint
	{
		readonly Terrain T; readonly Dictionary<(int, int), (float h, float w, float p)> was = new(); public Paint(Terrain t) { T = t; }
		public void Back() { foreach (var ((i, j), q) in was) { T.G.SetH0(i, j, q.h); int k = (Math.Min(j, T.N - 1) * T.N + Math.Min(i, T.N - 1)) * 4; T.Water[k] = q.w; T.Water[k + 3] = q.p; } was.Clear(); }
		public void Along(List<(float x, float z, float y, float water)> l)
		{
			var G = T.G; float cs = G.cs, m = 90, x0 = l.Min(p => p.x) - m, x1 = l.Max(p => p.x) + m, z0 = l.Min(p => p.z) - m, z1 = l.Max(p => p.z) + m;
			for (int j = G.Cell(z0); j <= G.Cell(z1); j++) for (int i = G.Cell(x0); i <= G.Cell(x1); i++)
				{
					float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs, bd = 1e9f; int b = 0; for (int k = 0; k < l.Count; k++) { float d = (l[k].x - x) * (l[k].x - x) + (l[k].z - z) * (l[k].z - z); if (d < bd) { bd = d; b = k; } }
					float e = MathF.Sqrt(bd), w = 1 - Math.Clamp((e - 34) / 56, 0, 1); w = w * w * (3 - 2 * w); int c = (Math.Min(j, T.N - 1) * T.N + Math.Min(i, T.N - 1)) * 4; float h = G.H0(i, j); was.TryAdd((i, j), (h, T.Water[c], T.Water[c + 3]));
					G.SetH0(i, j, h + (l[b].y - h) * w); bool wet = l[b].water > -1e8f && e < 34; T.Water[c] = wet ? l[b].water : 0; T.Water[c + 3] = wet ? 1 : 0;
				}
		}
	}

	/// builds one row of kinds and looks at it; returns what is wrong
	NetLab Row(Terrain W, Vector2 o, float hd, float y0, Bit[] row, Paint paint, Action<NetLab> built = null, TrackNet net = null)
	{
		string name = string.Join(" + ", row.Select(b => b.Name)); var L = new NetLab(W, 1) { Where = name }; if (net != null) L.N = net; var N = L.N; float gm = Math.Min(RailSettings.BuildGrade, RailSettings.MaxGrade);
		// ---- first on paper: where the line will run, and the ground for it
		var way = new List<(float x, float z, float y, float water)>(); var st = new BuildStart { X = o.X, Z = o.Y, H = hd, Y = y0 }; var mids = new List<(float x, float z, float h, float y, Bit b)>();
		foreach (var b in row)
		{
			var ps = new List<(Piece p, float y0, float g)>(); foreach (var (dir, len, g) in b.Parts) { var p = Planner.PieceGeom(st, dir, len); float gg = float.IsNaN(g) ? 0 : g * gm; ps.Add((p, st.Y, gg)); var e = TrackGeo.Point(p, p.L); st = new BuildStart { X = e.x, Z = e.z, H = e.h, Y = st.Y + gg * p.L }; }
			float all = ps.Sum(q => q.p.L), s0 = 0, half = 0; foreach (var (p, y, g) in ps) { for (float t = 0; t < p.L; t += 3) { var q = TrackGeo.Point(p, t); float v = (s0 + t) / all, line = y + g * t, r = b.Rise?.Invoke(v) ?? 0; way.Add((q.x, q.z, line - TrackGeo.FormationDrop + r, b.Extra == "water" && r < -2.5f ? line - 3.2f : -1e9f)); if (half == 0 && v >= 0.48f) { half = 1; mids.Add((q.x, q.z, q.h, line, b)); } } s0 += p.L; }
		}
		paint.Back(); paint.Along(way);
		// ---- the lines that are there already
		foreach (var m in mids) if (m.b.Extra is "over" or "under") { float h = m.h + MathF.PI / 2, y = m.y + (m.b.Extra == "over" ? -8 : 11); if (!LevelLine(N, new(m.x - MathF.Cos(h) * 32, m.z - MathF.Sin(h) * 32), h, y, 64).All(p => p.Ok)) L.Fault("the crossing line was refused", name); foreach (var s in N.Segs) L.Crossing.Add(s.Id); }
		// ---- the line itself, piece by piece; before each step what it was, for undo
		var before = new List<string>(); void Step(Action a) { int u = N.UndoCount; var p = L.Print(); a(); while (before.Count < N.UndoCount) before.Add(before.Count == u ? p : null); }
		for (int u = 0; u < N.UndoCount; u++) before.Add(null);
		var at = new BuildStart { X = o.X, Z = o.Y, H = hd, Y = y0 }; bool stop = false; var mine = new HashSet<int>();
		foreach (var b in row)
		{
			foreach (var (dir, len, g) in b.Parts)
			{
				if (stop) break; var had = N.Segs.Select(s => s.Id).ToHashSet(); var p = Planner.Pieces(N, at, dir, len, float.IsNaN(g) ? ProfileMode.Follow : ProfileMode.Fixed, float.IsNaN(g) ? 0 : g * gm); if (!p.Ok) { L.Fault("refused: " + System.Text.RegularExpressions.Regex.Replace(p.Msg, @"[\d.,]+", "#"), b.Name); stop = true; break; }
				Step(() => at = BuildStart.Of(N.BuildPlan(p))); foreach (var s in N.Segs) if (!had.Contains(s.Id)) mine.Add(s.Id);
			}
			if (stop) break; var last = N.Segs.Where(s => mine.Contains(s.Id)).OrderBy(s => s.Id).Last();
			if (b.Extra == "station") Step(() => { var g = new Station { Len = 60, Seg = last.Id, T = last.L / 2, Side = 1 }; N.FitPlatform(g); var (ok, why) = N.CheckStation(g); if (ok) N.PlaceStation(g); else L.Fault("station refused: " + why, b.Name); });
			if (b.Extra is "left" or "right")
			{
				var ids = N.Segs.Select(s => s.Id).ToHashSet(); float t = last.L * 0.4f; var q = TrackGeo.Point(last, t); var j = new BuildStart { JuncSeg = last, JuncT = t, X = q.x, Z = q.z, Y = TrackGeo.Y(last, t), H = q.h, G = TrackGeo.Grade(last, t) }; var p = Planner.Pieces(N, j, b.Extra == "left" ? -2 : 2, 0, ProfileMode.Fixed, 0);
				if (!p.Ok) L.Fault("branch refused: " + p.Msg, b.Name); else { var end = at.Node; Step(() => N.BuildPlan(p)); at = BuildStart.Of(N.Node(end.Id)); }
			}
		}
		if (stop) return L;
		// ---- what came of it
		L.All(); var made = N.Segs.SelectMany(s => s.Spans ?? new()).Select(z => z.Type).ToHashSet(); foreach (char c in new[] { 't', 'b' }) { bool want = row.Any(b => b.Want == c), has = made.Contains(c); if (want && !has) L.Fault(c == 't' ? "a hill without a tunnel" : "a valley or water without a bridge", name); if (has && !want) L.Fault(c == 't' ? "a tunnel nobody needs" : "a bridge nobody needs", name); }
		if (built != null) { built(L); if (net == null) N.Carve(W); return L; }
		Saved(L); int count = N.UndoCount; while (N.UndoCount > 0) { int u = N.UndoCount; N.Undo(); if (before[u - 1] is { } was && L.Print() != was) L.Fault("undo does not give the same track back", $"step {u} of {count}"); } N.Carve(W); if (N.Segs.Count > 0 || L.GroundSum() != 0) L.Fault("undo does not give the same ground back", $"{L.GroundSum()}");
		return L;
	}
	/// saved and loaded as the game does it: the same track, ground, mouths and walls, and it goes on where it was
	static void Saved(NetLab L)
	{
		var N = L.N; N.Carve(L.T); double g = L.GroundSum(); string was = L.Print(), sig = System.Text.Json.JsonSerializer.Serialize(N.Signals, SaveGameOpt); int next = N.NextId; int Look(TrackNet n) => n.Segs.Aggregate(0, (h, s) => HashCode.Combine(h, TrackView.Hash(s), n.GroundHash(s))); int look = Look(N);
		var d = System.Text.Json.JsonSerializer.Deserialize<SaveData>(System.Text.Json.JsonSerializer.Serialize(new SaveData { Nodes = N.Nodes, Segs = N.Segs, Stations = N.Stations, Signals = N.Signals, NextId = N.NextId }, SaveGameOpt), SaveGameOpt);
		var M = new NetLab(L.T, 0) { N = new TrackNet { Nodes = d.Nodes, Segs = d.Segs, Stations = d.Stations, Signals = d.Signals, NextId = d.NextId }, Where = L.Where }; M.N.Carve(L.T);
		if (M.Print() != was || M.N.NextId != next || System.Text.Json.JsonSerializer.Serialize(M.N.Signals, SaveGameOpt) != sig) L.Fault("saved and loaded it is other track", L.Where); if (M.GroundSum() != g || Look(M.N) != look) L.Fault("saved and loaded it lies in other ground", L.Where); N.Carve(L.T);
	}
	static System.Text.Json.JsonSerializerOptions SaveGameOpt => Saves.Opt;

	/// --build=flat [--view=cab|above --style=0..5 --preset=green --size=4096]: a bridge over another line at a flat angle, carried by portals
	async System.Threading.Tasks.Task FlatScene()
	{
		var args = OS.GetCmdlineUserArgs(); var net = World.Net; var land = new NetLab(World.T, 11) { N = net }; if (CrossSpot(land, 200, 120, out float hd) is not { } o) return; World.Money.Cash = 1e8; if (args.FirstOrDefault(q => q.StartsWith("--style=")) is { } sty) RailSettings.BridgeType = int.Parse(sty[8..]);
		var a = new Vector2(o.X - MathF.Cos(hd) * 160, o.Y - MathF.Sin(hd) * 160); float y = TrackGeo.Ground0(o.X, o.Y), h2 = hd + 0.1f; Sculpt(World.T, a, hd, -60, 380, 90, y, u => 0, 60);
		LevelLine(net, a, hd, y + TrackGeo.FormationDrop, 160, 160); LevelLine(net, new(o.X - MathF.Cos(h2) * 120, o.Y - MathF.Sin(h2) * 120), h2, y + 9.5f, 120, 120); Props.RemoveWhere(new Rect2(o.X - 250, o.Y - 250, 500, 500), p => true);
		bool cab = args.Contains("--view=cab"), above = args.Contains("--view=above"); Builder.Close(); ui.ShowBuild(null); await Frames(20); Cam.Goal = null; Cam.Target = new Vector3(o.X, y + 5, o.Y); Cam.Yaw = -hd + (cab ? 1.5f : 0.75f); Cam.Pitch = cab ? 0.05f : above ? 0.9f : 0.2f; Cam.Dist = cab ? 60 : above ? 150 : 75; await Frames(20);
	}

	async System.Threading.Tasks.Task TestPairs(Action<bool, string> Check)
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? a[(n.Length + 3)..] : null; var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; int style = RailSettings.BridgeType; ulong t0 = Time.GetTicksMsec();
		var W = await System.Threading.Tasks.Task.Run(() => NetLab.World(4, 704)); var paint = new Paint(W);
		try
		{
			TrackGeo.T = W; RailSettings.SetLimits(100, 0.04f); RailSettings.FollowProfile = true; RailSettings.BridgeType = 0; if (CrossSpot(new NetLab(W, 11), 300, 150, out float hd) is not { } mid) { Check(false, "pairs: no place for the test"); return; }
			var o = new Vector2(mid.X - MathF.Cos(hd) * 170, mid.Y - MathF.Sin(hd) * 170); float y0 = TrackGeo.Ground0(mid.X, mid.Y) + 12; var rows = new List<(Bit[] b, float r, float g)>(); Bit B(string n) => Bits.First(b => b.Name == n);
			foreach (var a in Bits) foreach (var b in Bits) rows.Add((new[] { a, b }, 100, 0.04f)); int pairs = rows.Count;
			var big = new[] { "tunnel", "bridge", "bridge over water", "over a line", "under a line", "cutting", "bank", "station" }.Select(B).ToArray(); var link = new[] { new Bit("short straight", new[] { (0, 20f, 0f) }), B("tight left"), B("climb") };
			foreach (var a in big) foreach (var m in link) foreach (var b in big) rows.Add((new[] { a, m, b }, 60, 0.06f));
			if (A("pair") is { } one) { var n = one.Split(','); rows = rows.Where(r => r.b.Select(b => b.Name).SequenceEqual(n)).ToList(); } if (A("part") is { } part) { var n = part.Split('/').Select(int.Parse).ToArray(); rows = rows.Where((_, i) => i % n[1] == n[0]).ToList(); }
			var all = new SortedDictionary<string, List<string>>(); foreach (var (b, r, g) in rows) { RailSettings.SetLimits(r, g); var L = Row(W, o, hd, y0, b, paint); foreach (var (f, v) in L.Faults) { if (!all.TryGetValue(f, out var l)) all[f] = l = new(); l.Add(v.ex); } }
			foreach (var (f, l) in all) { Log.Info($"pairs fault: {l.Count,4} × {f}"); foreach (var x in l.Take(A("all") != null ? 999 : 3)) Log.Info($"pairs    {x}"); }
			Check(rows.Count > 0 && all.Count == 0, $"pairs: {rows.Count} rows of pieces ({Math.Min(pairs, rows.Count)} pairs of {Bits.Length} kinds, the rest threesomes): {all.Values.Sum(l => l.Count)} faults of {all.Count} kinds, {(Time.GetTicksMsec() - t0) / 1000.0:0} s");
			if (A("pair") != null || A("part") is { } pt && !pt.StartsWith("0/")) return;
			// ---- two that turned up in other networks. A bridge of two pieces that crosses a line at a flat angle, the joint right over it: something must carry it
			paint.Back(); RailSettings.SetLimits(100, 0.04f); var far = Enumerable.Range(0, 110).Select(i => (o.X + MathF.Cos(hd) * i * 3, o.Y + MathF.Sin(hd) * i * 3, y0 - 9, -1e9f)).ToList(); paint.Along(far); string gaps = "", wrong = "";
			for (int sty = 0; sty < 6; sty++)
			{
				RailSettings.BridgeType = sty; var L = new NetLab(W, 1) { Where = TrackView.BridgeNames[sty] }; float h2 = hd + 0.1f; LevelLine(L.N, new(o.X, o.Y), hd, y0 - 9 + TrackGeo.FormationDrop, 135, 135, 50); var x = new Vector2(o.X + MathF.Cos(hd) * 160, o.Y + MathF.Sin(hd) * 160); LevelLine(L.N, new(x.X - MathF.Cos(h2) * 120, x.Y - MathF.Sin(h2) * 120), h2, y0 + 0.5f, 120, 120);
				L.All(); foreach (var (f, v) in L.Faults) wrong += $" {f} ({v.ex})"; var arr = L.N.Segs.ToArray(); foreach (var s in arr.Where(q => q.Spans != null)) foreach (var sp in s.Spans.Where(z => z.Type == 'b')) { var st = TrackView.Standing(s, sp, arr).ToList(); gaps += $" {st.Zip(st.Skip(1), (a, b) => b - a).DefaultIfEmpty(sp.T1 - sp.T0).Max():0}"; }
			}
			RailSettings.BridgeType = 0; Check(wrong == "", $"pairs: a bridge in two pieces over a line at 6 degrees, six kinds, longest span of each piece{gaps} m{wrong}");
			// a tunnel in the side of a hill, and later a line beside it, 8.7 m lower or as high (found 11 and 12 m from it): no wall of earth stands up in so narrow a space, so that line goes underground too, or is refused
			string ways = ""; int under = 0, no = 0, open = 0, bored = 0; Vector2 Side(float d, float u) => new(o.X + MathF.Cos(hd) * u - MathF.Sin(hd) * d, o.Y + MathF.Sin(hd) * u + MathF.Cos(hd) * d); wrong = "";
			foreach (float far2 in new[] { 9f, 11, 13, 15, 16, 17, 19, 22 }) foreach (var (deep, drop) in new[] { (3f, 9f), (6.8f, 9f), (3f, 0.3f), (0f, 0.3f), (6f, 3f) }) foreach (bool first in new[] { true, false })
					{
						paint.Back(); var hill = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) for (float d = -16; d <= 40; d += 4) { float u = i * 3, w = Math.Clamp(d / far2, 0, 1), v = Math.Clamp((120 + 25 * w - MathF.Abs(u - 150)) / 20, 0, 1), top = d < 0 ? 11 - d * 0.9f : d < far2 ? Mathf.Lerp(11, deep - drop, w) : deep - drop; var q = Side(d, u); hill.Add((q.X, q.Y, y0 + Mathf.Lerp(-drop * w, top, v), -1e9f)); } paint.Along(hill);
						var K = new NetLab(W, 1) { Where = $"{far2:0} m beside a tunnel" }; List<Plan> High() => LevelLine(K.N, Side(0, 0), hd, y0 + TrackGeo.FormationDrop, 100, 100, 100); List<Plan> Low() => LevelLine(K.N, Side(far2, 0), hd, y0 - drop + 0.3f + TrackGeo.FormationDrop, 100, 100, 100);
						if (first) High(); else Low(); var p = first ? Low() : High(); K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]}, {deep} deep, {drop} lower, {(first ? "tunnel" : "low line")} first)"; if (K.N.Segs.Any(s => MathF.Abs(TrackGeo.Nearest(s, Side(0, 150).X, Side(0, 150).Y).d) < 1 && s.Spans?.Any(z => z.Type == 't') == true)) bored++; bool ok = p.All(q => q.Ok), t = p.Count > 1 && p[1].Tunnel > 0; if (!ok) no++; else if (t) under++; else open++; ways += !ok ? "x" : t ? "t" : "o"; if (!ok && !p.First(q => !q.Ok).Msg.Contains("bare")) wrong += " " + p.First(q => !q.Ok).Msg;
					}
			Check(wrong == "" && under > 0 && no > 0 && open > 0 && bored >= 14, $"pairs: a line beside a tunnel, 9 to 22 m from it, as high, 2.7 or 8.7 m lower: {under} go underground, {open} lie open, {no} refused, the high one a tunnel {bored} times ({ways}){wrong}");
			// an open line 3.5 to 5.2 m higher close beside a tunnel, on the slope it goes into; the tunnel in pieces, the second of which carries it back into the first (both found in random networks):
			// the mouth may not come where the bed of that line takes the ground from behind its face
			wrong = ""; under = no = 0; foreach (float high in new[] { 3.5f, 4.4f, 5.2f, 5.6f, 6.4f, 7.5f }) foreach (float d2 in new[] { 6f, 9, 9.8f, 10.6f, 12, 15 }) foreach (float joint in new[] { 100f, 120, 140 }) foreach (bool own in new[] { false, true })   // own: that line lies in a cutting of its own
					{
						paint.Back(); var hill = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) for (float d = -40; d <= 40; d += 4) { float u = i * 3, rise = Math.Clamp((u - 40) / 110, 0, 1.3f) * 13, w = Math.Clamp(1 - MathF.Abs(d - d2) / 7, 0, 1); var q = Side(d, u); hill.Add((q.X, q.Y, y0 + Mathf.Lerp(rise, high, u < 112 && !own ? w : 0), -1e9f)); } paint.Along(hill);
						var K = new NetLab(W, 1) { Where = $"{d2:0} m beside a line {high} m higher{(own ? " in a cutting" : "")}" }; LevelLine(K.N, Side(d2, 0), hd, y0 + high + TrackGeo.FormationDrop, own ? 160 : 105); var p = LevelLine(K.N, Side(0, 0), hd, y0 + TrackGeo.FormationDrop, joint, 60, 60); K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]}, joint at {joint})"; if (!p.All(q => q.Ok)) no++; else if (K.N.Segs.Any(s => s.Spans?.Any(z => z.Type == 't') == true)) under++;
					}
			Check(wrong == "" && under >= 6, $"pairs: a tunnel close under a line 3.5 to 7.5 m higher, 6 to 15 m beside it: {under} built with a tunnel, {no} refused, no mouth laid bare{wrong}");
			// level into a steep hillside, close beside an open line at its foot (which may end just before): that line would lay a tunnel bare, and then it is no cutting of any depth either (found in a random network)
			wrong = ""; under = no = open = 0; foreach (float low in new[] { 0f, 2, 4 }) foreach (float d2 in new[] { 8f, 10, 12, 14, 18, 30 }) foreach (float joint in new[] { 90f, 104 }) foreach (float back in new[] { -100f, 2, 8, 14 })
					{
						paint.Back(); var hill = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) for (float d = -40; d <= 48; d += 4) { float u = i * 3, rise = Math.Clamp((u - 50) / 60, 0, 1.2f) * 15, w = Math.Clamp((d2 - 3 - d) / (d2 - 5), 0, 1); var q = Side(d, u); hill.Add((q.X, q.Y, y0 + Mathf.Lerp(-low, rise, w), -1e9f)); } paint.Along(hill);
						var K = new NetLab(W, 1) { Where = $"{d2:0} m beside an open line {low} m lower that ends {back} m earlier" }; LevelLine(K.N, Side(d2, 0), hd, y0 - low + TrackGeo.FormationDrop, joint - back); var p = LevelLine(K.N, Side(0, 0), hd, y0 + TrackGeo.FormationDrop, joint, 60); K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]}, joint at {joint})"; if (!p.All(q => q.Ok)) no++; else if (K.N.Segs.Any(s => s.Spans?.Any(z => z.Type == 't') == true)) under++; else open++;
					}
			Check(wrong == "" && under > 0 && no > 0, $"pairs: level into a steep hillside, 8 to 30 m beside an open line at its foot: {under} with a tunnel, {open} open, {no} refused, none in a cutting deeper than a tunnel starts{(wrong.Length > 500 ? wrong[..500] : wrong)}");
			// a side track that turns back inside its own tunnel and stops there: its end is not dug through into that tunnel (found in a random network, as the two below)
			wrong = ""; under = no = 0; foreach (float roof in new[] { 6.2f, 7, 9 }) foreach (float len in new[] { 24f, 35, 50, 70 }) foreach (int dir in new[] { -1, 1 }) foreach (float t in new[] { 60f, 82 })
					{
						paint.Back(); var hill = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) for (float d = -24; d <= 24; d += 4) { float u = i * 3, v = Math.Clamp((130 - MathF.Abs(u - 150)) / 20, 0, 1); var q = Side(d, u); hill.Add((q.X, q.Y, y0 + v * (roof + 5 * Math.Clamp((u - 130) / 50, 0, 1)), -1e9f)); } paint.Along(hill);
						var K = new NetLab(W, 1) { Where = $"{roof} m over it, {len} m long, from {t} m in a curve {dir}" }; LevelLine(K.N, Side(0, 0), hd, y0 + TrackGeo.FormationDrop, 100); var bend = Planner.Pieces(K.N, BuildStart.Of(K.N.FreeEnds().Last()), dir, 90, ProfileMode.Fixed, 0); K.N.BuildPlan(Planner.Pieces(K.N, BuildStart.Of(K.N.BuildPlan(bend)), 0, 100, ProfileMode.Fixed, 0)); var main = K.N.Segs[1]; var at = TrackGeo.Point(main, t); var p = Planner.Pieces(K.N, new BuildStart { JuncSeg = main, JuncT = t, X = at.x, Z = at.z, Y = TrackGeo.Y(main, t), H = TrackGeo.WrapPi(at.h + Mathf.Pi) }, 0, len, ProfileMode.Fixed, 0);
						if (p.Ok) K.N.BuildPlan(p); K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]})"; if (!p.Ok) no++; else if (K.N.Segs.Count > 1 && K.N.Segs.All(s => s.Spans?.Any(z => z.Type == 't') == true)) under++;
					}
			Check(wrong == "" && under >= 12, $"pairs: a side track that turns back inside a tunnel and stops there: {under} lie in it, {no} refused{(wrong.Length > 500 ? wrong[..500] : wrong)}");
			// a low bridge beside a tunnel, on the slope below it: the ground that is dug away under its deck is not the tunnel's cover
			wrong = ""; under = no = 0; int decks = 0; foreach (float d2 in new[] { 12f, 14, 16, 18, 20 }) foreach (float low in new[] { 8f, 10, 12 }) foreach (float deep in new[] { 1f, 3, 7 }) foreach (bool first in new[] { true, false })
						{
							paint.Back(); var hill = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) for (float d = -24; d <= 40; d += 4) { float u = i * 3, v = Math.Clamp((90 - MathF.Abs(u - 150)) / 20, 0, 1), w = Math.Clamp(d / d2, 0, 1.4f); var q = Side(d, u); hill.Add((q.X, q.Y, y0 + Mathf.Lerp(11 * v, -low - deep, w), -1e9f)); } paint.Along(hill);
							var K = new NetLab(W, 1) { Where = $"{d2:0} m beside a bridge {low} m lower, {deep} over the ground" }; void Deck() { if (!LevelLine(K.N, Side(d2, 0), hd, y0 - low + TrackGeo.FormationDrop, 100, 100, 100).All(q => q.Ok)) no++; } void Hole() { if (!LevelLine(K.N, Side(0, 0), hd, y0 + TrackGeo.FormationDrop, 100, 100, 100).All(q => q.Ok)) no++; }
							if (first) { Deck(); Hole(); } else { Hole(); Deck(); } K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]})"; if (K.N.Segs.Any(s => s.Spans?.Any(z => z.Type == 't') == true)) under++; if (K.N.Segs.Any(s => s.Spans?.Any(z => z.Type == 'b') == true)) decks++;
						}
			Check(wrong == "" && under >= 30 && decks >= 24 && no > 0 && no < 30, $"pairs: a low bridge 12 to 20 m beside a tunnel, 8 to 12 m lower: {under} with a tunnel, {decks} with a bridge, {no} refused{(wrong.Length > 500 ? wrong[..500] : wrong)}");
			// a station makes the line level: where that digs it deeper into a hill or lifts it over a valley, there comes a longer tunnel or a bridge
			wrong = ""; under = no = open = 0; RailSettings.SetLimits(150, 0.2f); foreach (float hillAt in new[] { 50f, 60, 75, 90 }) foreach (float g in new[] { 0.06f, 0.1f, -0.06f, -0.1f }) foreach (float top in new[] { 8f, 14, -7, -12 })
					{
						paint.Back(); var land = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) { float u = i * 3; var q = Side(0, u); land.Add((q.X, q.Y, y0 + g * u + top * Math.Clamp((u - 130 - hillAt) / 25, 0, 1), -1e9f)); } paint.Along(land);
						var K = new NetLab(W, 1) { Where = $"hill of {top} m {hillAt} m on, {g * 100:0} %" }; var o1 = Side(0, 0); var st1 = new BuildStart { X = o1.X, Z = o1.Y, Y = y0 + TrackGeo.FormationDrop, H = hd, G = g }; for (int i = 0; i < 3; i++) { var p = Planner.Pieces(K.N, st1, 0, i == 0 ? 200 : 60, ProfileMode.Fixed, g); if (!p.Ok) break; st1 = BuildStart.Of(K.N.BuildPlan(p)); }
						if (K.N.Segs.Count == 0) continue; K.All(); if (K.Faults.Count > 0) { K.Faults.Clear(); continue; } var st2 = new Station { Len = 92, Seg = K.N.Segs[0].Id, T = 130, Side = 1 }; if (!K.N.CheckStation(st2).ok) { no++; continue; } string was = K.Print(); K.N.PlaceStation(st2); open++; K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]})"; K.N.Undo(); if (K.Print() != was) wrong += " undo gives another line";
					}
			Check(wrong == "" && open >= 12, $"pairs: a station just before a hill or a valley, on a slope of 6 or 10 %: {open} built, {no} refused{(wrong.Length > 500 ? wrong[..500] : wrong)}"); RailSettings.SetLimits(150, 0.04f);
			// the parallel tool looks at it too: beside an open line 23 m from the tunnel, on the tunnel's side
			paint.Back(); var slope = new List<(float, float, float, float)>(); for (int i = 0; i < 100; i++) for (float d = -16; d <= 40; d += 4) { float u = i * 3, v = Math.Clamp((130 - MathF.Abs(u - 150)) / 20, 0, 1), w = Math.Clamp(d / 14, 0, 1); var q = Side(d, u); slope.Add((q.X, q.Y, y0 + (d < 0 ? 11 - d * 0.9f : Mathf.Lerp(11, 2.7f, w)) * v, -1e9f)); } paint.Along(slope);
			string said = ""; wrong = ""; for (int side = -1; side <= 1; side += 2) { var K = new NetLab(W, 1) { Where = "parallel" }; LevelLine(K.N, Side(0, 0), hd, y0 + TrackGeo.FormationDrop, 300); LevelLine(K.N, Side(23, 0), hd, y0 + TrackGeo.FormationDrop, 300); var e = K.N.Segs.Last(); var p = K.N.PlanParallel(e, 40, e, 260, side, 10, false, false); said += $" {(p.Bad == null ? "built" : p.Bad)};"; if (p.Bad == null) K.N.BuildParallel(p); K.All(); foreach (var (f, v) in K.Faults) wrong += $" {v.n} x {f} ({v.ex.Split('|')[0]})"; }
			Check(wrong == "" && said.Contains("bare") && said.Contains("built"), $"pairs: parallel track 10 m beside a line 23 m from a tunnel, to either side:{said}{wrong}");
		}
		finally { paint.Back(); TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow; RailSettings.BridgeType = style; }
	}
}
