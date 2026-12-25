using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Where the route search puts its tunnels, cuttings and bridges, on ground made to have one sensible answer (docs/railway-style.md, A; self-test "engineer")
public partial class Main
{
	/// a plain at height y0 round mid with hills on it: shape(a, c) = how high the ground lies above the plain at a along the journey and c to its right
	static void Shape(Terrain W, Vector2 mid, float hd, float y0, Func<float, float, float> shape)
	{
		var G = W.G; float cs = G.cs; for (int j = 0; j <= G.Cell(W.W - 1); j++) for (int i = 0; i <= G.Cell(W.W - 1); i++)
			{
				float x = (i + 0.5f) * cs - mid.X, z = (j + 0.5f) * cs - mid.Y, a = x * MathF.Cos(hd) + z * MathF.Sin(hd), c = -x * MathF.Sin(hd) + z * MathF.Cos(hd); G.SetH0(i, j, y0 + shape(a, c));
				int k = (Math.Min(j, W.N - 1) * W.N + Math.Min(i, W.N - 1)) * 4; W.Water[k] = 0; W.Water[k + 3] = 0;
			}
	}
	/// a ridge: its height over the plain at d from its middle, the top this high, the sides 1 in this, and the foot rounded
	static float Ridge(float d, float top, float side) => Math.Clamp(top * 1.15f - MathF.Abs(d) / side, 0, top) * Math.Clamp((top * 1.15f * side - MathF.Abs(d)) / 30, 0, 1);

	/// --build=fieldline: a railway in a cutting (--up=1: on a bank) through a field
	async System.Threading.Tasks.Task FieldLineScene()
	{
		var net = World.Net; World.Money.Cash = 1e9; float dy = OS.GetCmdlineUserArgs().Contains("--up=1") ? 2.5f : -2.5f; if (FieldLine(dy) is not { plan: { } pl } r) { Log.Info("fieldline: no field to go through"); return; }
		net.BuildPlan(pl); Builder.Close(); ui.Visible = false; await Frames(5); for (int i = 0; i < 900 && (World.FarmView.Coming > 0 || World.Dress.Busy); i++) await Frames(1); Cam.Goal = null; Cam.Target = new Vector3(r.f.X, World.T.SampleH(r.f.X, r.f.Z), r.f.Z); Cam.Yaw = -pl.Pieces[0].H0 + 0.7f; Cam.Pitch = 0.6f; Cam.Dist = 95;
	}
	/// a straight, level or evenly climbing line through a field, this much above (or under) the ground at its ends
	(Farms.Field f, Plan plan) FieldLine(float dy)
	{
		foreach (var q in World.Farms.Fields) for (int k = 0; k < 8; k++)
			{
				float h = k * Mathf.Pi / 8, len = q.HX * 2 + 12; float G(float a) => TrackGeo.Ground0(q.X + MathF.Cos(h) * a, q.Z + MathF.Sin(h) * a); float a0 = G(-len / 2), a1 = G(len / 2); if (MathF.Abs(a1 - a0) / len > RailSettings.MaxGrade) continue;
				var st = new BuildStart { X = q.X - MathF.Cos(h) * len / 2, Z = q.Z - MathF.Sin(h) * len / 2, H = h, Y = a0 + TrackGeo.FormationDrop + dy }; var p = Planner.Make(st, new List<Piece> { Planner.PieceGeom(st, 0, len) }, null, ProfileMode.Fixed, (a1 - a0) / len); if (p.Ok && p.Bridge + p.Tunnel == 0) return (q, p);
			}
		return default;
	}

	/// --build=engineer [--steep=1 (a line that winds up) --viaduct=0..5 (one of that kind) --view=mouth|above|cut --bare=1 (without the rocks and bushes) --nth=0.. --prefer=0..3 --preset=green --size=4096]: a journey the route search found, looked at where its tunnel is
	async System.Threading.Tasks.Task EngineerScene()
	{
		string A(string n) => OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith($"--{n}=")) is { } a ? a[(n.Length + 3)..] : null; if (A("into") is { } folder) { await EngineerSheet(folder, int.Parse(A("row") ?? "0")); return; } var net = World.Net; var L = new NetLab(World.T, 5) { N = net }; World.Money.Cash = 1e9; int nth = int.Parse(A("nth") ?? "0"); var pr = (Route.Prefer)int.Parse(A("prefer") ?? "0"); Plan plan = null; float a0 = 0, a1 = 0;
		for (int i = 0; i < (A("steep") != null || A("viaduct") != null ? 90 : 40) && plan == null; i++)
		{
			if (L.Land() is not { } a || L.Land(a, 1500) is not { } b || a.DistanceTo(b) < 600) continue; var p = L.RouteTo(new BuildStart { X = a.X, Z = a.Y, Y = TrackGeo.Ground0(a.X, a.Y) + TrackGeo.FormationDrop }, b, null, pr); if (A("viaduct") is { } vk) { if (p?.Ok != true) continue; float s0 = 0, from = -1, to = -1; int kind = int.Parse(vk); foreach (var q in p.Pieces) { foreach (var sp in q.Spans ?? new()) if (sp.Type == 'b' && sp.Style == kind) { if (s0 + sp.T0 - to > 1) { if (to - from > (kind == 5 ? 12 : 90)) break; from = s0 + sp.T0; } to = s0 + sp.T1; } s0 += q.L; } if (to - from < (kind == 5 ? 12 : 90) || nth-- > 0) continue; plan = p; (a0, a1) = (from, to); break; } if (A("steep") != null) { if (p?.Ok != true || p.Pieces.Sum(q => MathF.Abs(q.K) * q.L) < 6 || p.Length < 1.9f * a.DistanceTo(b) || nth-- > 0) continue; plan = p; (a0, a1) = (0, p.Length); break; } if (p?.Ok != true || p.Lie == null || !p.Lie.Tunnels.Any(t => t.b - t.a is > 90 and < 420)) continue; if (nth-- > 0) continue; plan = p; (a0, a1) = p.Lie.Tunnels.First(t => t.b - t.a is > 90 and < 420);
		}
		if (plan == null) { Log.Info("engineer: no journey with a tunnel"); return; } Log.Info($"engineer: lie {plan.Lie != null}, {plan.Msg}, tunnel {a0:0}-{a1:0}"); (float x, float z, float h) P(float s) { foreach (var q in plan.Pieces) { if (s <= q.L) return TrackGeo.Point(q, s); s -= q.L; } var l = plan.Pieces[^1]; return TrackGeo.Point(l, l.L); }
		net.BuildPlan(plan); Builder.Close(); ui.ShowBuild(null); await Frames(20); string view = A("view"); Cam.Goal = null; var m = P(view == "mouth" ? a0 : (a0 + a1) / 2); Cam.Target = new Vector3(m.x, TrackGeo.Ground0(P(a0).x, P(a0).z), m.z); Cam.Yaw = view == "mouth" ? Mathf.Pi / 2 * 0 - m.h + Mathf.Pi / 2 + 0.5f + Mathf.Pi : -m.h + 0.6f; Cam.Pitch = view == "mouth" ? 0.25f : view == "above" ? 1.1f : 0.5f; Cam.Dist = view == "mouth" ? 90 : view == "above" ? 900 : 420;
		if (view == "cut")   // its deepest cutting, from the train and from above
		{
			float best = 0, at = 0, sum = 0; foreach (var q in plan.Pieces) { for (float t = 4; t < q.L; t += 4) { var e = TrackGeo.Point(q, t); float d = TrackGeo.Ground0(e.x, e.z) - TrackGeo.Y(q, t); if (d > best && TrackGeo.SpanAt(q.Spans, t) == null) (best, at) = (d, sum + t); } sum += q.L; }
			var c = P(at); ui.Visible = false; for (int i = 0; i < 300 && World.Dress.Busy; i++) await Frames(1); Cam.Target = new Vector3(c.x, TrackGeo.Ground0(c.x, c.z) - best + 2, c.z); Cam.Yaw = -c.h + Mathf.Pi * 1.5f + 0.25f; Cam.Pitch = 0.32f; Cam.Dist = 48; Log.Info($"cutting: {best:0.0} m deep");
		}
		if (A("bare") != null) World.Dress.Visible = false;
		if (view == "mouth") { ui.Visible = false; if (A("dist") is { } di) Cam.Dist = int.Parse(di); for (int i = 0; i < 300 && World.Dress.Busy; i++) await Frames(1); Log.Info($"dressing: {World.Dress.Spots.Count} rocks and bushes, by mouth {string.Join(" ", net.Portals.Select(q => World.Dress.Spots.Count(o => new Vector2(o.X - q.X, o.Z - q.Z).Length() < 16)))}, walls {string.Join(" ", net.Portals.Select(q => $"{q.WL:0.0}/{q.WR:0.0}/{q.Front:0.0}/{q.Back:0.0}"))}"); }
		if (A("viaduct") != null) { ui.Visible = false; float d = Math.Clamp((a1 - a0) * 0.75f, 45, 170); Cam.Target = new Vector3(m.x, TrackGeo.Ground0(m.x, m.z) + 10, m.z); Cam.Yaw = -m.h + 0.55f; Cam.Pitch = float.Parse(A("pitch") ?? "0.42", System.Globalization.CultureInfo.InvariantCulture); Cam.Dist = d; Log.Info($"viaduct: {a1 - a0:0} m, spans {string.Join(" ", net.Segs.SelectMany(s => s.Spans ?? new()).Where(q => q.Type == 'b').Select(q => $"{q.Style}:{q.T1 - q.T0:0}/{q.W:0.0}"))}"); var at = P(a0); var tr = World.Trains.Add(new Vector3(P(Math.Max(0, a0 - 120)).x, 0, P(Math.Max(0, a0 - 120)).z), 4); for (int i = 0; i < 6000 && tr != null && new Vector2(tr.Pose[0].Origin.X - m.x, tr.Pose[0].Origin.Z - m.z).Length() > 12; i++) World.Trains.Step(0.1); }
		await Frames(20);
	}

	/// --build=engineer --into=<folder> [--row=0..3]: three journeys of every choice, each from above, close by its first tunnel (or bridge) and from the train going there
	async System.Threading.Tasks.Task EngineerSheet(string into, int row)
	{
		var net = World.Net; var L = new NetLab(World.T, 5 + row) { N = net }; World.Money.Cash = 1e9; var pr = (Route.Prefer)row; int got = 0; Builder.Close(); ui.ShowBuild(null); ui.Visible = false; Cam.Goal = null;
		for (int i = 0; i < 60 && got < 3; i++)
		{
			if (L.Land() is not { } a || L.Land(a, 1300) is not { } b || a.DistanceTo(b) < 600) continue; var p = L.RouteTo(new BuildStart { X = a.X, Z = a.Y, Y = TrackGeo.Ground0(a.X, a.Y) + TrackGeo.FormationDrop }, b, null, pr); if (p?.Ok != true) continue;
			float s0 = 0, at = -1, len = 0; char kind = ' '; foreach (char want in "tb") { s0 = 0; foreach (var q in p.Pieces) { foreach (var sp in q.Spans ?? new()) if (at < 0 && sp.Type == want && s0 + sp.T0 > 70) { at = s0 + sp.T0; len = sp.T1 - sp.T0; kind = want; } s0 += q.L; } if (at >= 0) break; } if (at < 0) continue;
			(float x, float y, float z, float h) P(float s) { foreach (var q in p.Pieces) { if (s <= q.L) { var e = TrackGeo.Point(q, s); return (e.x, TrackGeo.Y(q, s), e.z, e.h); } s -= q.L; } var l = p.Pieces[^1]; var z = TrackGeo.Point(l, l.L); return (z.x, TrackGeo.Y(l, l.L), z.z, z.h); }
			int had = net.UndoCount; net.BuildPlan(p); await Frames(30); Log.Info($"sheet {pr} {got}: {p.Msg}; {(kind == 't' ? "tunnel" : "bridge")} at {at:0}, {a.X:0},{a.Y:0} to {b.X:0},{b.Y:0}");
			foreach (var view in new[] { "above", "close", "train" })
			{
				var m = P(view == "above" ? s0 / 2 : view == "close" ? at : at - 25); float g = m.y;
				if (view == "above") { Cam.Target = new Vector3(m.x, g, m.z); Cam.Yaw = -m.h; Cam.Pitch = 1.2f; Cam.Dist = a.DistanceTo(b) * 1.15f; }
				else if (view == "close") { Cam.Target = new Vector3(m.x, g + 3, m.z); Cam.Yaw = -m.h + Mathf.Pi * 1.5f + 0.6f; Cam.Pitch = 0.3f; Cam.Dist = 85; }
				else { Cam.Target = new Vector3(m.x, g + 3, m.z); Cam.Yaw = -m.h + Mathf.Pi * 1.5f; Cam.Pitch = 0.09f; Cam.Dist = 34; }
				await Frames(26); GetViewport().GetTexture().GetImage().SavePng($"{into}/{row}{got}-{view}.png");
			}
			got++; while (net.UndoCount > had) net.Undo(); await Frames(10);
		}
		ui.Visible = true;
	}

	void TestEngineer(Action<bool, string> Check)
	{
		var T0 = TrackGeo.T; var lim = (RailSettings.MinRadius, RailSettings.MaxGrade); bool follow = RailSettings.FollowProfile; var W = NetLab.World(4, 7); TrackGeo.T = W; RailSettings.SetLimits(150, 0.04f); RailSettings.FollowProfile = true; var mid = new Vector2(W.W / 2, W.W / 2); const float hd = 0.4f, y0 = 80; float far = 1700;
		Vector2 At(float a, float c) => new(mid.X + MathF.Cos(hd) * a - MathF.Sin(hd) * c, mid.Y + MathF.Sin(hd) * a + MathF.Cos(hd) * c);
		// the runs of a line: tunnels and bridges, each with its length, depth and how its mouths lie in the hill
		(List<(char c, float len, float deep, float off, float up)> runs, string text, Plan plan) Look(Route.Prefer pr, float half)
		{
			var L = new NetLab(W, 1); var a = At(-half, 0); var p = L.RouteTo(new BuildStart { X = a.X, Z = a.Y, Y = TrackGeo.Ground0(a.X, a.Y) + TrackGeo.FormationDrop }, At(half, 0), null, pr); var o = new List<(char, float, float, float, float)>(); if (p?.Ok != true) return (o, $"no line ({p?.Msg})", p);
			L.N.AddPieces(null, p.Pieces); var c = L.Chains().Single(); foreach (var r in NetLab.Runs(c)) { if (r.C == 'o') continue; var (off, up) = r.C == 't' ? Mouths(c, r) : (0, 0); o.Add((r.C, r.L, r.Deep, off, up)); } return (o, $"{p.Length:0} m" + string.Join("", o.Select(r => r.Item1 == 't' ? $", tunnel {r.Item2:0} m ({r.Item4:0}°)" : $", bridge {r.Item2:0} m")), p);
		}
		var ways = new[] { Route.Prefer.Scenic, Route.Prefer.Direct, Route.Prefer.Tunnel };
		try
		{
			string s = ""; bool ok = true; void Case(string name, Route.Prefer[] who, float half, Func<List<(char c, float len, float deep, float off, float up)>, Plan, bool> good) { s = ""; ok = true; foreach (var pr in who) { var (r, t, p) = Look(pr, half); bool g = p?.Ok == true && good(r, p); ok &= g; s += $"; {BuildTool.PreferName(pr)} {t}{(g ? "" : " WRONG")}"; } Check(ok, $"engineer: {name}{s}"); }
			Shape(W, mid, hd, y0, (a, c) => MathF.Max(0, 8.5f * MathF.Cos(Math.Clamp(a / 110, -1, 1) * Mathf.Pi / 2)));
			Case("a low hump is dug through, not tunnelled", ways[..2], 500, (r, p) => r.Count == 0 && p.Length < 1060);
			Shape(W, mid, hd, y0, (a, c) => Ridge(a, 60, 2)); float wide = 2 * 60 * 1.15f * 2;
			Case("a long ridge between two plains gets one tunnel, square to it", ways, 600, (r, p) => r.Count == 1 && r[0].c == 't' && r[0].len > 60 && r[0].len < wide && r[0].off < 30 && r[0].up > 0.25f && p.Length < 1350);
			Shape(W, mid, hd, y0, (a, c) => Ridge(a * MathF.Cos(0.8f) + c * MathF.Sin(0.8f), 60, 2));
			Case("a ridge at 46 degrees across the way: the line turns towards it", ways[..2], 700, (r, p) => r.Count == 1 && r[0].c == 't' && r[0].off < 40 && r[0].len < wide / MathF.Cos(0.8f));
			Shape(W, mid, hd, y0, (a, c) => MathF.Max(Ridge(a - 95, 40, 1.5f), Ridge(a + 95, 40, 1.5f)));
			Case("two ridges close together: no scrap of daylight between two tunnels", ways, 600, (r, p) => r.Count(q => q.c == 't') is 1 or 2 && r.All(q => q.len > 60) && Gap(p) >= 44);
			Shape(W, mid, hd, y0, (a, c) => -Ridge(a, 24, 2.2f));
			Case("a valley gets one bridge from side to side", ways, 500, (r, p) => r.Count == 1 && r[0].c == 'b' && r[0].len > 60 && p.Length < 1200);
			// a hill that ends: Scenic may go round it, Direct goes through
			Shape(W, mid, hd, y0, (a, c) => Ridge(MathF.Sqrt(a * a + c * c * 0.12f), 70, 2));
			Case("a broad hill: straight on is a tunnel", new[] { Route.Prefer.Direct, Route.Prefer.Tunnel }, 600, (r, p) => r.Count == 1 && r[0].c == 't' && p.Length < 1300);
			Case("a broad hill on the surface: round it", new[] { Route.Prefer.Surface }, 600, (r, p) => !r.Any(q => q.c == 't'));
			// the label says what a tunnel is for (BuildTool.WhyTunnel): against the way along the ground
			var dp = Look(Route.Prefer.Direct, 600).plan; var sp = Look(Route.Prefer.Surface, 600).plan; string w1 = BuildTool.WhyTunnel(dp, Route.Prefer.Direct, sp); float more = sp.Length - dp.Length;
			string w0 = BuildTool.WhyTunnel(sp, Route.Prefer.Surface, null); bool right1 = more >= 100 ? w1.Contains("saves") : w1.Contains("needs no such tunnel");
			Shape(W, mid, hd, y0, (a, c) => Ridge(a, 100, 1.5f)); var d2 = Look(Route.Prefer.Direct, 600).plan; var s2 = Look(Route.Prefer.Surface, 600).plan; string w2 = BuildTool.WhyTunnel(d2, Route.Prefer.Direct, s2), w3 = BuildTool.WhyTunnel(s2, Route.Prefer.Surface, null);
			Check(right1 && w0 == "" && w2.StartsWith("No way round") && (s2 == null || w3.StartsWith("Needs the tunnel")), $"engineer: why a tunnel: broad hill \"{w1}\" ({more:0} m more round it); endless ridge \"{w2}\", Surface \"{w3}\"");
			// a wiggly line over a plain is drawn again in long straights and wide curves, with the same ends, close to where it lay; on a hillside it keeps to its height, at a tunnel to its mouths
			foreach (var (land, hole) in new[] { ("a plain", false), ("a hillside", false), ("a plain with a tunnel", true) })
			{
				Shape(W, mid, hd, y0, (a, c) => land == "a hillside" ? Math.Clamp(c * 0.5f + 200, 0, 400) : 0); var A = At(-400, 0); var old = new List<Piece>(); float x = A.X, z = A.Y, h = hd - 0.1f; for (int i = 0; i < 24; i++) { var q = new Piece { X0 = x, Z0 = z, H0 = h, K = (i % 4 is 1 or 2 ? -1 : 1) / 170f, L = 32 }; old.Add(q); (x, z, h) = TrackGeo.Point(q, q.L); }
				(float x, float z, float h) On(List<Piece> l, float s) { foreach (var q in l) { if (s <= q.L) return TrackGeo.Point(q, s); s -= q.L; } return TrackGeo.Point(l[^1], l[^1].L); }
				float Snakes(List<Piece> l) { int sign = 0, n = 0; float since = 0; foreach (var q in l) { int k = MathF.Abs(q.K) < 1e-4f ? 0 : Math.Sign(q.K); if (k == 0) { since += q.L; continue; } if (sign != 0 && k != sign && since < 23.9f) n++; sign = k; since = 0; } return n; }
				float Off(List<Piece> l, float from, float to) { float w = 0, L = l.Sum(q => q.L); for (float s = from; s <= to; s += 4) { var p = On(old, s); float d = 1e9f; for (float t = Math.Max(0, s - 60); t <= Math.Min(L, s + 60); t += 1) { var q = On(l, t); d = Math.Min(d, MathF.Sqrt((q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z))); } w = Math.Max(w, d); } return w; }
				var holes = hole ? new[] { (300f, 500f) } : Array.Empty<(float, float)>(); var line = Flow.Draw(old, true, true, 12, 2, 150, holes, () => false); float join = 0, tight = 0; if (line != null) { for (int i = 1; i < line.Count; i++) { var e = TrackGeo.Point(line[i - 1], line[i - 1].L); join = Math.Max(join, MathF.Sqrt((e.x - line[i].X0) * (e.x - line[i].X0) + (e.z - line[i].Z0) * (e.z - line[i].Z0)) + 20 * MathF.Abs(TrackGeo.WrapPi(e.h - line[i].H0))); } tight = line.Max(q => MathF.Abs(q.K)); }
				float gap = 1e9f; if (line != null) { var e = On(line, 1e9f); gap = MathF.Sqrt((e.x - x) * (e.x - x) + (e.z - z) * (e.z - z)) + 20 * MathF.Abs(TrackGeo.WrapPi(e.h - h)) + MathF.Abs(TrackGeo.WrapPi(line[0].H0 - old[0].H0)) * 20; } float off = line == null ? 1e9f : Off(line, 0, 768), mouth = line == null || !hole ? 0 : Math.Max(Off(line, 280, 320), Off(line, 480, 520));
				Check(line != null && Snakes(old) >= 10 && Snakes(line) <= (land == "a plain" ? 0 : 2) && join < 0.1f && gap < 0.1f && tight <= 1 / 149f && off < (land == "a hillside" ? 6 : 14) && mouth < 4.5f, $"engineer: a wiggly line over {land}: {Snakes(old)} snakes become {(line == null ? -1 : Snakes(line))}, {old.Count} pieces {line?.Count}, at most {off:0.0} m aside{(hole ? $", {mouth:0.0} at the mouths" : "")}; joins {join:0.000}, ends {gap:0.000}");
			}
			// a viaduct is made of what suits the land, one kind and one rhythm of arches over all its pieces, laid at once or one by one; what the player picks stays
			{
				int type0 = RailSettings.BridgeType; string said = ""; bool right = true; void Wet(float half) { for (int j = 0; j < W.N; j++) for (int i = 0; i < W.N; i++) { float cs = W.W / W.N, x = (i + 0.5f) * cs - mid.X, z = (j + 0.5f) * cs - mid.Y; if (MathF.Abs(x * MathF.Cos(hd) + z * MathF.Sin(hd)) < half) { int k = (j * W.N + i) * 4; W.Water[k] = y0 - 6; W.Water[k + 3] = 1; } } }
				List<Piece> Line() { var l = new List<Piece>(); float a = -210; foreach (float len in new[] { 61f, 23, 47, 34, 58, 29, 71, 26, 60 }) { var q = At(a, 0); l.Add(new Piece { X0 = q.X, Z0 = q.Y, H0 = hd, L = len, Y0 = y0 + TrackGeo.FormationDrop, Y1 = y0 + TrackGeo.FormationDrop }); a += len; } return l; }
				foreach (var (land, want, wet, shape) in new (string, int, float, Func<float, float, float>)[] { ("a mountain valley", 0, 0, (a, c) => (MathF.Abs(a) < 100 ? -24 : 0) + Math.Max(0, MathF.Abs(c) - 60) * 0.7f), ("a low valley", 1, 0, (a, c) => MathF.Abs(a) < 100 ? -14 : 0), ("a dip", 5, 0, (a, c) => MathF.Abs(a) < 14 ? -6.5f : 0), ("a strait", 2, 80, (a, c) => MathF.Abs(a) < 80 ? -12 : 0) })
				{
					Shape(W, mid, hd, y0, shape); if (wet > 0) Wet(wet); RailSettings.BridgeType = Viaduct.ByLand; var l = Line(); TrackGeo.Classify(l); var brs = l.SelectMany(p => (p.Spans ?? new()).Where(q => q.Type == 'b').Select(q => (p, q))).ToList(); var arch = new List<float>();
					foreach (var (p, q) in brs) if (q.T1 - q.T0 > 20) { var ts = TrackView.PiersOf(new Seg { Id = -9, X0 = p.X0, Z0 = p.Z0, H0 = p.H0, L = p.L, Y0 = p.Y0, Y1 = p.Y1 }, q).ToList(); arch.Add((q.T1 - q.T0) / (ts.Count - 1)); } float even = arch.Count == 0 ? 1 : arch.Max() / arch.Min(); bool one = brs.Count > 0 && brs.All(q => q.q.Style == want && MathF.Abs(q.q.H - brs[0].q.H) < 0.01f);
					// one by one, each going on from the track that lies there
					var N = new TrackNet(); BuildStart st = null; foreach (var p in Line()) { st ??= new BuildStart { X = p.X0, Z = p.Z0, Y = p.Y0, H = p.H0 }; var pl = Planner.Pieces(N, st, 0, p.L, ProfileMode.Fixed, 0); if (!pl.Ok) { said += $" refused: {pl.Msg}"; right = false; break; } st = BuildStart.Of(N.BuildPlan(pl)); } var kinds = N.Segs.SelectMany(q => q.Spans ?? new()).Where(q => q.Type == 'b').Select(q => q.Style).Distinct().ToList();
					Viaduct.Restyle(l, 4); bool picked = brs.All(q => q.q.Style == 4); Viaduct.Restyle(l, Viaduct.ByLand); picked &= brs.All(q => q.q.Style == want); RailSettings.BridgeType = 3; var l3 = Line(); TrackGeo.Classify(l3); picked &= l3.SelectMany(p => p.Spans ?? new()).All(q => q.Style == 3);
					right &= one && even < 1.45f && kinds.Count == 1 && picked; said += $"; {land}: {(brs.Count > 0 ? TrackView.BridgeNames[brs[0].q.Style] : "none")} in {brs.Count} pieces, one {one}, longest/least span {even:0.00}, one by one {string.Join("+", kinds)}, picked {picked}";
				}
				RailSettings.BridgeType = type0; Check(right, $"engineer: bridges by the land{said}");
			}
			// grades start and end softly: pieces laid by hand on a chosen grade, and a line over a sharp ridge
			{
				float Hard(List<Piece> l) { var ys = new List<float>(); foreach (var q in l) for (float t = ys.Count > 0 ? 4 : 0; t <= q.L + 0.01f; t += 4) ys.Add(TrackGeo.Y(q, t)); float m = 0; for (int i = 2; i < ys.Count; i++) m = Math.Max(m, MathF.Abs(ys[i] - 2 * ys[i - 1] + ys[i - 2]) / 4); return m; }
				Piece Bit(float a) { var q = At(a, 0); return new Piece { X0 = q.X, Z0 = q.Y, H0 = hd, L = 40 }; } List<Piece> Row(float a, int n) => Enumerable.Range(0, n).Select(i => Bit(a + 40 * i)).ToList();
				var hand = Row(-200, 2); TrackGeo.ProfileFixed(hand, y0, 0.04f, 0, 0.04f); float up = TrackGeo.Y(hand[1], 40) - y0; Shape(W, mid, hd, y0, (a, c) => Math.Max(0, 6 - MathF.Abs(a) * 0.04f)); var ridge = Row(-200, 10); bool done = TrackGeo.ProfileFollow(ridge, y0, null, 0.04f, 0); Check(done && Hard(hand) < 0.0135f && up > 2.6f && Hard(ridge) < 0.0135f, $"engineer: grades start softly: at most {Hard(hand) * 100:0.0} % change in 4 m by hand (up {up:0.0} m in 80), {Hard(ridge) * 100:0.0} % over a sharp ridge");
			}
			// down a long steep slope: the line may be dear, but it says why and what helps
			Shape(W, mid, hd, y0, (a, c) => Math.Clamp((a + 300) / 600, 0, 1) * 130); { var A = At(-500, 0); var B = At(500, 0); var ea = new Route.End { X = A.X, Z = A.Y, Y = TrackGeo.Ground0(A.X, A.Y) + TrackGeo.FormationDrop }; var eb = new Route.End { X = B.X, Z = B.Y }; var res = Route.Plan(ea, eb, Route.Prefer.Scenic, () => false); var p = res == null ? null : Planner.FromRoute(new TrackNet(), res, ea, eb, Route.Prefer.Scenic);
				float turned = 0, over = 0, under = 0; if (p?.Ok == true) { float Of(char c) => p.Pieces.Sum(q => (q.Spans ?? new()).Where(o => o.Type == c).Sum(o => o.T1 - o.T0)); (turned, over, under) = (p.Pieces.Sum(q => MathF.Abs(q.K) * q.L) * 57.3f, Of('b'), Of('t')); }
				Check(p?.Ok == true && turned > 180 && over < 250 && p.Length < 3250 * 1.25f, $"engineer: 130 m up a slope of 1 in 5 it winds up: {p?.Length:0} m long (3250 at least), {turned:0} degrees of curves, {over:0} m of bridges, {under:0} m of tunnels"); if (OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--steepmap=")) is { } png) RouteMap(W, new() { p }).SavePng(png[11..]);
				string note = p?.Ok == true ? BuildTool.RouteNote(res, p) : BuildTool.NoRoute(ea, eb, Route.Prefer.Scenic); Check(p?.Ok == true ? p.Steep <= 0.0405f && note.Contains("takes long bridges or tunnels") : note.Contains("higher"), $"engineer: 130 m up a slope of 1 in 5: {p?.Msg}{note}"); }
		}
		finally { TrackGeo.T = T0; RailSettings.SetLimits(lim.MinRadius, lim.MaxGrade); RailSettings.FollowProfile = follow; }
	}
	/// the least daylight between two tunnels of a plan
	static float Gap(Plan p) { float s0 = 0, last = -1e9f, gap = 1e9f; foreach (var q in p.Pieces) { foreach (var sp in q.Spans ?? new()) if (sp.Type == 't') { if (s0 + sp.T0 - last > 1) gap = Math.Min(gap, s0 + sp.T0 - last); last = s0 + sp.T1; } s0 += q.L; } return gap; }

	/// how the mouths of a tunnel lie in the hill, the worse of the two: degrees off the way straight up the slope, and how much the ground rises over the first 24 m
	static (float off, float up) Mouths(List<(char c, float deep, Seg s, float t)> c, NetLab.Run r) => (MathF.Max(MouthOf(c, r, false).off, MouthOf(c, r, true).off), MathF.Min(MouthOf(c, r, false).up, MouthOf(c, r, true).up));
	static (float off, float up) MouthOf(List<(char c, float deep, Seg s, float t)> c, NetLab.Run r, bool far)
	{
		int k = far ? r.B - 1 : r.A, i = Math.Clamp(far ? k - 6 : k + 6, r.A, r.B - 1); var x = TrackGeo.Point(c[k].s, c[k].t); var y = TrackGeo.Point(c[i].s, c[i].t); var v = new Vector2(y.x - x.x, y.z - x.z).Normalized();
		float G(float f, float s) => TrackGeo.Ground0(x.x + v.X * f - v.Y * s, x.z + v.Y * f + v.X * s); float up = (G(20, 0) - G(-4, 0)) / 24, side = (G(8, 12) - G(8, -12)) / 24; return (MathF.Abs(MathF.Atan2(side, up)) * 57.3f, up);
	}
}
