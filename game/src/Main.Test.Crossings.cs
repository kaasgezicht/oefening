using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The self-test "crossings" (plan step G7): level crossings where a street meets track (world/Crossings.cs), their barriers, and people who wait there. Its picture: --build=levelcrossing --view=down|up|walk
public partial class Main
{
	static (Villages v, Village a) StreetLab(params (Vector2 a, Vector2 b)[] streets)
	{
		var V = new Villages(); var v = new Village { X = 500, Z = 0, R = 900, R0 = 100 }; foreach (var (a, b) in streets) { int n = Math.Max(1, (int)(a.DistanceTo(b) / 10)); v.Ways.Add(new Way { W = 1.75f, P = Enumerable.Range(0, n + 1).Select(i => a.Lerp(b, i / (float)n)).ToList() }); } V.Put(v); return (V, v);
	}

	async System.Threading.Tasks.Task TestCrossings(Action<bool, string> Check)
	{
		const float gy = 300 - TrackGeo.FormationDrop;
		{
			// where they come and where not
			Crossings Lab(float deg, float up = 0, float gap = 0, bool bridge = false) { float a = Mathf.DegToRad(deg); var d = new Vector2(MathF.Cos(a), MathF.Sin(a)) * 60; var n = new TrackNet(); n.AddPieces(null, new List<Piece> { new() { X0 = 0, L = 1000, Y0 = 300, Y1 = 300, Spans = bridge ? new() { new Span { Type = 'b', T0 = 400, T1 = 600 } } : null } }); if (gap > 0) n.AddPieces(null, new List<Piece> { new() { Z0 = gap, L = 1000, Y0 = 300, Y1 = 300 } }); var (V, _) = StreetLab((new Vector2(503, 1) - d, new Vector2(503, 1) + d)); var x = new Crossings(n, V, new Trains(n), (_, _) => gy) { Natural = (_, _) => gy + up }; x.Sync(); return x; }
			string At(Crossings x) => string.Join("+", x.List.Select(c => c.R.Count)); var got = new[] { At(Lab(90)), At(Lab(60)), At(Lab(-30)), At(Lab(15)), At(Lab(90, 1.4f)), At(Lab(90, 3)), At(Lab(90, -3)), At(Lab(90, 0, 0, true)), At(Lab(90, 0, 4.5f)), At(Lab(60, 0, 9)), At(Lab(90, 0, 30)) };
			Check(string.Join(" ", got) == "1 1 1  1    2 2 1+1", $"crossings: tracks at each, for a street at 90, 60, 30°: {got[0]} {got[1]} {got[2]}; at 15° \"{got[3]}\"; 1.4 m higher {got[4]}, 3 m higher or lower \"{got[5]}{got[6]}\", under a bridge \"{got[7]}\"; double track {got[8]}, 9 m apart {got[9]}, 30 m apart {got[10]}");
			var w = Lab(60, 0, 9).List[0]; float worst = 0, last = float.NaN; for (float u = w.E0 - 8; u < w.E1 + 8; u += 0.1f) { float h = w.Top(u, 0, gy); if (!float.IsNaN(last)) worst = MathF.Max(worst, MathF.Abs(h - last)); last = h; } bool deck = w.R.All(r => MathF.Abs(w.Top(r.U, 1, gy) - 299.97f) < 0.01f); var m1 = w.At(w.E0, w.Half + 0.85f); var m2 = w.At(w.E1, -w.Half - 0.85f); float room = new[] { m1, m2 }.Min(p => MathF.Min(MathF.Abs(p.Y), MathF.Abs(p.Y - 9)));
			Check(deck && worst < 0.03f && room > 2.6f, $"crossings: the planks lie level with the rails {deck}, the street goes up to them without a step (at most {worst * 100:0} cm per 10 cm); the posts stand {room:0.0} m from the nearest track");
		}
		{
			// two trains there and back past three streets, one over a passing loop, one just past a platform; twenty people go to and fro
			(int pass, int bad, int on, int over, float shut, float most, int stuck, int still) Run(bool stop)
			{
				var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 300f, 1700f }); T.Supply = _ => (0.01f, 50); float[] sx = { 380, 1050, 1500 }; var (V, _) = StreetLab(sx.Select(x => (new Vector2(x, -50), new Vector2(x + 12, 50))).ToArray());
				var X = new Crossings(n, V, T, (_, _) => gy) { Natural = (_, _) => gy }; X.Sync(); var a = T.Add(new Vector3(500, 300, 0), 2); var b = T.Add(new Vector3(1400, 300, 0), 1); foreach (var t in new[] { a, b }) { T.AddStop(t, n.Stations[0]); T.AddStop(t, n.Stations[1]); t.AutoKmh = 80; }
				var P = new People(V) { Ground = X.Height }; if (stop) P.Stop = (w, x, z) => X.Stops(w.X, w.Z, x, z, w.Hash); var go = new List<(Walker w, Vector2 a, Vector2 b)>(); for (int i = 0; i < 21; i++) { float x = sx[i % 3], v = -1.4f + i * 0.14f; var w = new Walker { X = x + v, Z = -45 + i * 2, Hash = i / 21f, Var = "man", V = V.List[0] }; go.Add((w, new(x + v, -45), new(x + 12 + v, 45))); w.Tx = x + 12 + v; w.Tz = 45; P.List.Add(w); }
				int pass = 0, bad = 0, on = 0, over = 0, still = 0; float shut = 0, most = 0; var was = new bool[X.List.Count]; var since = new float[X.List.Count]; var wait = new float[21]; float worst = 0; const int N = 36000;
				for (int i = 0; i < N; i++)
				{
					T.Step(0.1); X.Step(0.1f); P.Step(0.1f);
					for (int k = 0; k < X.List.Count; k++)
					{
						var c = X.List[k]; bool here = T.List.Any(t => t.Pose.Select((p, j) => (p, j)).Any(q => c.R.Any(r => c.At(r.U, 0) is var m && MathF.Abs(q.p.Origin.Z - m.Y) < 2 && MathF.Abs(q.p.Origin.X - m.X) < t.Veh[q.j].Len / 2 + c.Half))); if (here && !was[k]) pass++; if (here && c.Down < 1) bad++; was[k] = here;
						if (here) on += P.List.Count(w => Crossings.On(c, w.X, w.Z)); if (c.Shut) { shut += 0.1f; since[k] += 0.1f; most = MathF.Max(most, since[k]); } else since[k] = 0; if (c.Shut && T.List.All(t => t.V == 0) && !here) still++;
					}
					for (int j = 0; j < 21; j++) { var (w, p, q) = go[j]; wait[j] = w.Moving ? 0 : wait[j] + 0.1f; worst = MathF.Max(worst, wait[j]); if (MathF.Abs(w.Z - w.Tz) < 2) { over++; bool far = w.Tz > 0; (w.Tx, w.Tz) = far ? (p.X, p.Y) : (q.X, q.Y); } }
				}
				return (pass, bad, on, over, shut / (N * 0.1f * X.List.Count), most, (int)worst, still);
			}
			(int pass, int bad, int on, int over, float shut, float most, int stuck, int still) r, no; r = Run(true); no = Run(false);
			Check(r.pass > 40 && r.bad == 0 && r.shut < 0.35f && r.most < 90 && r.still < 60, $"crossings: an hour, two trains, three streets: {r.pass} times a train came over, the barriers were not down {r.bad} times; shut {r.shut * 100:0} % of the time, at most {r.most:0} s; {r.still * 0.1f:0} s shut for a train that stands still");
			Check(r.on == 0 && no.on > 50 && r.over > 21 * 35 && r.stuck < 90, $"crossings: people wait: {r.on} on the track with a train on it (without barriers {no.on}); they went over {r.over} times ({no.over}), nobody waits longer than {r.stuck} s");
		}
		{
			// red before the crossing: it stays open for the others
			var (n, T) = PassingLine(2000, new[] { (900f, 1200f) }, new[] { 300f, 1700f }); var (V, _) = StreetLab((new Vector2(700, -50), new Vector2(700, 50))); var X = new Crossings(n, V, T, (_, _) => gy) { Natural = (_, _) => gy }; X.Sync(); var a = T.Add(new Vector3(500, 300, 0), 1); T.AddStop(a, n.Stations[1]); if (a.Head.Dir * a.Rev < 0) a.Rev = -a.Rev;
			var s = n.Segs.First(q => q.L > 700 && q.X0 < 100); n.AddSignal(s, 600, 1); var o = T.Add(new Vector3(850, 300, 0), 0); o.Auto = false; bool shut = false; for (int i = 0; i < 1200; i++) { T.Step(0.1); X.Step(0.1f); shut |= X.List[0].Shut; } bool red = a.RedAt != null && a.V == 0; T.List.Remove(o); n.ClearRouting(); bool then = false; float down = 0; for (int i = 0; i < 600; i++) { T.Step(0.1); X.Step(0.1f); then |= X.List[0].Shut; if (X.List[0].Under) { down = X.List[0].Down; break; } } for (int i = 0; i < 400; i++) { T.Step(0.1); X.Step(0.1f); }
			Check(red && !shut && then && down == 1 && X.List[0].Down == 0, $"crossings: a train waits at red 100 m before it {red}: open {!shut}; it goes on: shut {then}, down before the train is there {down == 1}, up again after it {X.List[0].Down == 0}");
		}
		{
			// in the world: the plan says it, the crossing is there after building, and goes with undo
			var net = World.Net; int c0 = World.Crossings.List.Count, u0 = net.UndoCount; bool ok = false; string msg = ""; int c1 = 0, v1 = 0, lit = 0; float ride = 0;
			if (StreetSpot(60) is { } q) { var gone = World.Villages.Houses.Where(h => h.Gone).ToHashSet(); var p = q.plan; msg = p.Msg; net.BuildPlan(p); c1 = World.Crossings.List.Count; v1 = World.CrossingsView.Count; var x = World.Crossings.List.OrderBy(c => new Vector2(c.X - q.x, c.Z - q.z).Length()).First(); ride = World.People.Ground(x.X, x.Z) - x.R[0].Y; await Frames(2); net.Undo(); ok = World.Crossings.List.Count == c0; foreach (var h in World.Villages.Houses.Where(h => h.Gone && !gone.Contains(h))) h.Gone = false; lit = net.UndoCount - u0; }
			Check(ok && msg.Contains("level crossing") && c1 > c0 && v1 == c1 && lit == 0 && MathF.Abs(ride + 0.03f) < 0.02f, $"crossings: in the world: \"{msg}\", {c1 - c0} built and drawn, people walk over the planks ({ride * 100:0} cm to the rail), gone with undo {ok}; post {World.CrossingsView.PostTris} triangles");
		}
	}

	/// a place for a line `half` metres to both sides straight across a village street, no house in its way
	(Plan plan, float x, float z, float h)? StreetSpot(float half)
	{
		(Plan, float, float, float)? best = null; float least = 1e9f; int tried = 0, wet = 0, house = 0; var said = new Dictionary<string, int>();
		foreach (var v in World.Villages.List.Where(v => v.Ready).Take(30)) foreach (var w in v.Ways.Where(w => w.W > 1.6f && w.P.Count > 6)) for (int i = 3; i + 3 < w.P.Count; i++) foreach (float turn in new[] { 0, 0.5f, -0.5f })
					{
						tried++; var a = w.P[i]; var d = (w.P[i + 1] - w.P[i - 1]).Normalized(); float h = MathF.Atan2(d.X, -d.Y) + turn, y = TrackGeo.Ground0(a.X, a.Y) + TrackGeo.FormationDrop; float bad = 0; int hit = 0; bool no = false;
						for (float t = -half; t <= half && !no; t += 5) { float x = a.X + MathF.Cos(h) * t, z = a.Y + MathF.Sin(h) * t; bad = MathF.Max(bad, MathF.Abs(TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop - y)); no = TrackGeo.Water0(x, z).presence > 0 || World.Net.NearestOnTrack(x, z, 25) != null; if (World.Villages.HousesNear(x, z, 12).Any(q => !q.Gone && q.Rect.In(x, z, 5))) hit++; }
						if (no) { wet++; continue; } bad += hit * 4; if (hit > 0) house++; if (bad >= least) continue; var s = new BuildStart { X = a.X - MathF.Cos(h) * half, Z = a.Y - MathF.Sin(h) * half, H = h, Y = TrackGeo.Ground0(a.X - MathF.Cos(h) * half, a.Y - MathF.Sin(h) * half) + TrackGeo.FormationDrop }; var p = Planner.Make(s, new List<Piece> { Planner.PieceGeom(s, 0, 2 * half) }, null, ProfileMode.Follow, 0, true);
						if (!p.Ok || !p.Msg.Contains("level crossing")) { said[p.Msg] = said.GetValueOrDefault(p.Msg) + 1; continue; } least = bad; best = (p, a.X, a.Y, h);
					}
		Log.Info($"level crossing spots: {tried} tried, {wet} wet, {house} with houses in the way; {string.Join(" / ", said.OrderBy(q => -q.Value).Take(3).Select(q => $"{q.Value}× {q.Key}"))}; best {least:0.0}"); return best;
	}

	async System.Threading.Tasks.Task LevelScene()
	{
		string v = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "down"; if (StreetSpot(100) is not { } q) { Log.Info("crossing: no place"); return; } World.Money.Cash = 1e8; World.Net.BuildPlan(q.plan);
		if (v == "double") { var l1 = World.Net.Segs[^1]; World.Net.BuildParallel(World.Net.PlanParallel(l1, 2, l1, l1.L - 2, 1, 4.5f, false, false)); }
		var x = World.Crossings.List.OrderBy(c => new Vector2(c.X - q.x, c.Z - q.z).Length()).First(); Log.Info($"crossing: {q.plan.Msg}; {x.V.Name}, {x.R.Count} tracks"); var l = World.Net.Segs[^1]; var at = TrackGeo.Point(l, 45); var t = World.Trains.Add(new Vector3(at.x, 0, at.z), 1); t.Auto = false; t.Rev = t.Head.Dir;
		for (int i = 0; i < 8; i++) World.People.List.Add(new Walker { X = x.At(-22 + i, 0).X, Z = x.At(0, -1.2f + 0.3f * i).Y, Hash = i / 8f + 0.05f, Var = People.VarOf(i / 8f + 0.05f), V = x.V }); for (int i = 0; i < 8; i++) { var w = World.People.List[^(i + 1)]; int e = i % 2 == 0 ? 1 : -1; var a = x.At(e * (12 + i), -1.1f + 0.3f * i); var b = x.At(-e * 25, -1.1f + 0.3f * i); (w.X, w.Z, w.Tx, w.Tz) = (a.X, a.Y, b.X, b.Y); }
		if (v != "up") for (int i = 0; i < 400 && !(x.Under && x.Down == 1); i++) { t.Throttle = t.Kmh < 25 ? 0.5f : 0; World.Trains.Step(0.1); World.Crossings.Step(0.1f); World.People.Step(0.1f); if (v == "walk" && x.Down > 0.5f) break; }
		Builder.Close(); ui.CloseSheet(); ui.CloseCard(); ui.Visible = false; await Frames(60); Cam.Goal = null; Cam.Target = new Vector3(x.X, x.R[0].Y + 1, x.Z); Cam.Yaw = MathF.Atan2(-x.D.X, -x.D.Y) + 0.6f; Cam.Pitch = v == "far" ? 0.75f : 0.35f; Cam.Dist = v == "far" ? 160 : 27; await Frames(40);
	}
}
