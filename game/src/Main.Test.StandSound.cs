using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13E3: the train at a stand and at stations (self-test "standsound"; to listen: Main.Journey.cs)
public partial class Main
{
	async System.Threading.Tasks.Task TestStandSound(Action<bool, string> Check)
	{
		var SN = World.TrainsView.Sound; var TR = World.Trains; var L = TR.List; if (!SN.Ready) { Check(false, "standsound: the recordings are missing"); return; }
		var had = L.ToList(); L.Clear(); int sp0 = Clock.Speed; Clock.Speed = 0; bool fx0 = Settings.D.SoundFx; Settings.D.SoundFx = true; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); var (follow0, goal0) = (Cam.Follow, Cam.Goal); Cam.Follow = null; Cam.Goal = null; var c = Cam.Target; Cam.Dist = 40; await Frames(3);
		var said = new List<(double t, string what)>(); double now = 0; int crowd = 0; SN.Said = (q, w) => { said.Add((now, w)); crowd++; }; string Say(string w) => string.Join(" ", said.Where(q => q.what == w).Select(q => $"{q.t:0.0}")); int N(string w) => said.Count(q => q.what == w);
		Train New(int coaches) { SN.Said = null; Clock.Speed = 0; L.Clear(); SN.Step(0.5f, 0.05f); Clock.Speed = 1; var t = Fleet(1, _ => new Vector3(c.X, 60, c.Z - 20), null, coaches)[0]; t.Id = 9000; t.LastStation = 1; t.Auto = true; t.V = 5; L.Add(t); said.Clear(); now = 0; SN.Step(0.5f, 0.05f); SN.Said = (q, w) => said.Add((now, w)); return t; }
		void Run(Train t, float secs, bool dwell) { for (int i = 0; i < secs * 20; i++) { now += 0.05; if (dwell) t.Dwell += 0.05f; SN.Step(0.5f, 0.05f); } }
		// ---- a stop of half a minute at a station
		{
			var t = New(3); t.LastStation = 3; t.V = 0; t.Arrived = true; t.Dwell = 0; t.DepAt = -1; Run(t, Trains.DwellTime - 0.1f, true); float D = Trains.DwellTime; var doors = said.Where(q => q.what == "door").Select(q => q.t).ToList(); double g = said.FirstOrDefault(q => q.what == "guard").t;
			Check(doors.Count == 7 && doors.Take(3).All(q => q < 3) && doors.Skip(3).All(q => q > D - 5 && q < g) && N("guard") == 1 && Math.Abs(g - (D - 2)) < 0.2, $"standsound: doors at {Say("door")} s, the guard whistles at {Say("guard")} s, the train may go after {D:0} s");
			Check(N("pump") is > 10 and < 17 && N("injector") == 1 && N("valve") == 1, $"standsound: the air pump makes {N("pump")} strokes after the stop, the injector opens at {Say("injector")} s, the safety valve lifts at {Say("valve")} s");
			float blow = SN.Of(t).Valve; int b0 = said.Count; t.Arrived = false; t.Dwell = 0; t.V = 6; Run(t, 5, false); Check(said.Skip(b0).All(q => q.what.StartsWith("whistle")) && SN.Of(t).Valve == 0 && SN.Of(t).Still == 0, $"standsound: once it runs, none of these ({said.Count - b0} sounds)");
		}
		{
			var t = New(3); t.LastStation = 2; t.V = 0; t.Arrived = false; Run(t, 40, false); Check(N("door") == 0 && N("guard") == 0 && N("pump") > 10 && N("valve") == 0, $"standsound: before a red signal no doors and no guard, only the engine; and its valve doesn't lift at every stop ({N("pump")} strokes)");
			t = New(3); t.V = 0; t.Veh.RemoveAll(v => v.Kind == "coach"); t.Veh.Add(Veh.Wagon("wood")); World.Trains.Place(t); t.Pose = Enumerable.Repeat(new Transform3D(Basis.Identity, new Vector3(c.X, 60, c.Z - 20)), t.Veh.Count).ToArray(); t.Prev = t.Pose; t.Arrived = true; t.Dwell = 0; Run(t, 29, true); Check(N("door") == 0 && N("guard") == 0, "standsound: a goods train has no doors to slam and no guard who whistles");
			// a timetable: the guard waits for the minute
			t = New(3); t.V = 0; t.Arrived = true; t.Dwell = 0; var clock = TR.MinuteOfDay; var speed = TR.TimeSpeed; float min = 600; TR.MinuteOfDay = () => min; TR.TimeSpeed = () => 30; t.DepAt = 630; for (int i = 0; i < 59 * 20; i++) { now += 0.05; t.Dwell += 0.05f; min += 0.05f * 30 / 60; SN.Step(0.5f, 0.05f); } TR.MinuteOfDay = clock; TR.TimeSpeed = speed; Check(N("guard") == 1 && Math.Abs(said.First(q => q.what == "guard").t - 58) < 0.3, $"standsound: on a timetable the guard whistles 2 s before the minute (at {Say("guard")} of 60 s)");
			t = New(3); t.V = 0; Clock.Speed = 8; int pm = 0; SN.Said = (q, w) => { if (w == "pump") pm++; }; for (int i = 0; i < 20 * 5; i++) SN.Step(0.5f, 0.05f); Check(pm is > 8 and < 17, $"standsound: at 8× as many strokes ({pm}), eight times as fast"); Clock.Speed = 1;
		}
		// ---- a train that drives itself into a station: does one hear its brakes
		{
			var (_, road) = PassingLine(2400, new[] { (1000f, 1400f) }, new[] { 60f, 2300f }, false); var tr = road.Add(new Vector3(300, 0, 0), 3, true, null, "01"); tr.AutoKmh = 80; float most = 0, early = 0, dist = 0; bool ran = false; for (int i = 0; i < 4000 && !(ran && tr.V == 0); i++) { road.Step(0.1); ran |= tr.Kmh > 60; float b = TrainSound.Brakes(tr); if (tr.Kmh > 30) early = MathF.Max(early, b); else if (ran) { most = MathF.Max(most, b); if (b > 0.3f) dist += MathF.Abs(tr.V) * 0.1f; } }
			Check(ran && tr.V == 0 && most > 0.5f && early == 0 && dist is > 5 and < 60, $"standsound: a train that drives itself into a station squeals to a stop ({most:0.00} over the last {dist:0} m), not before ({early:0.00})");
		}
		// ---- the whistle before a tunnel, a crossing and a station, on a line of its own
		{
			SN.Said = null; Clock.Speed = 0; L.Clear(); SN.Step(0.5f, 0.05f); var W = World.Net; var (segs, nodes, stats, sigs) = (W.Segs.ToList(), W.Nodes.ToList(), W.Stations.ToList(), W.Signals.ToList()); W.Segs.Clear(); W.Nodes.Clear(); W.Stations.Clear(); W.Signals.Clear(); W.AddPieces(null, new List<Piece> { new() { X0 = c.X - 450, Z0 = c.Z, L = 900, Y0 = 300, Y1 = 300 } }, pushUndo: false); W.RaiseChanged(); double cash = World.Money.Cash; World.Money.Cash = 3e5; var ln = W.Segs[0]; var p0 = TrackGeo.Point(ln, 90); var tr = TR.Add(new Vector3(p0.x, 0, p0.z), 1, true, null, "green"); Check(tr != null, "standsound: a train on the line");
			if (tr != null)
			{
				ln.Spans = null; float lead = tr.Head.T, way = tr.Head.Dir * tr.Rev; float at = way > 0 ? ln.L * 0.6f : ln.L * 0.3f; ln.Spans = new() { new Span { T0 = at, T1 = at + 60, Type = 't' } }; Cam.Target = tr.Pose[0].Origin; Cam.Dist = 60; await Frames(3); Clock.Speed = 1; var got = new List<(float left, string what)>(); int steam = 0; var tooted = SN.Tooted; SN.Tooted = q => { steam++; tooted?.Invoke(q); };
				float Left() => way > 0 ? at - tr.Head.T : tr.Head.T - (at + 60); SN.Said = (q, w) => { if (w.StartsWith("whistle")) got.Add((Left(), w)); }; float v = 14; void Drive(float metres) { for (float d = 0; d < metres; d += v * 0.05f) { tr.V = v * tr.Rev; tr.Head = TR.Advance(tr.Head, v * 0.05f * tr.Rev).pos; SN.Step(0.5f, 0.05f); } }
				var h0 = tr.Head.Copy(); float room = Math.Max(20, Left() - 5); Drive(room); Check(SN.Of(tr) != null, "standsound: the camera is near enough to hear it"); Check(got.Count == 1 && got[0].what == "whistle: tunnel" && got[0].left is > 40 and < 130 && steam == 1, $"standsound: before a tunnel it whistles {got.Count} time, {(got.Count > 0 ? got[0].left : 0):0} m ahead ({(got.Count > 0 ? got[0].what : "")}), with steam from the whistle ({steam})");
				SN.Tooted = tooted; ln.Spans = null; got.Clear(); void Back() { tr.Head = h0.Copy(); SN.Said = null; Clock.Speed = 0; SN.Step(0.5f, 0.05f); Clock.Speed = 1; SN.Step(0.5f, 0.05f); SN.Said = (q, w) => { if (w.StartsWith("whistle")) got.Add((Left(), w)); }; }
				Back(); var old = World.Net.Stations.ToList(); World.Net.Stations.Add(new Station { Id = 987654, Seg = ln.Id, T = way > 0 ? at : at + 60, Name = "Test" }); Drive(room); World.Net.Stations.Clear(); World.Net.Stations.AddRange(old); Check(got.Count == 1 && got[0].what == "whistle: station" && got[0].left is > 40 and < 130, $"standsound: and before a station ({got.Count}, {(got.Count > 0 ? got[0].left : 0):0} m)"); got.Clear();
				Back(); Drive(room); int none = got.Count(q => q.what != "whistle: crossing"); tr.Auto = false; ln.Spans = new() { new Span { T0 = at, T1 = at + 60, Type = 't' } }; Back(); got.Clear(); Drive(room); Check(none == 0 && got.Count == 0, $"standsound: with nothing ahead it is quiet ({none}), and a train you drive yourself leaves the whistle to you ({got.Count})");
			}
			Clock.Speed = 0; SN.Said = null; L.Clear(); W.Segs.Clear(); W.Nodes.Clear(); W.Stations.Clear(); W.Signals.Clear(); W.Segs.AddRange(segs); W.Nodes.AddRange(nodes); W.Stations.AddRange(stats); W.Signals.AddRange(sigs); W.RaiseChanged(); World.Money.Cash = cash; World.Money.Baseline(W, TR); Check(W.Segs.Count == segs.Count && W.Stations.Count == stats.Count, "standsound: the lines are back as they were");
			var C = World.Crossings; if (C != null && C.List.Count > 0) { var x = C.List.First(q => !q.Under); Check(C.Near(x.X, x.Z).Contains(x), "standsound: a crossing is found where the train will be"); }
		}
		SN.Said = null; Clock.Speed = 0; L.Clear(); L.AddRange(had); Settings.D.SoundFx = fx0; Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; (Cam.Follow, Cam.Goal) = (follow0, goal0); await Frames(3);
	}
}
