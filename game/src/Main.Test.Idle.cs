using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Self-test "idle": nothing is worked out while nothing changes (plan step P1), and everything is right again as soon as something does.
public partial class Main
{
	async System.Threading.Tasks.Task TestIdle(Action<bool, string> Check)
	{
		var W = World; var T = W.T; var VV = W.VillagesView; int sp0 = Clock.Speed; float show0 = VV.ShowR; var (ct, cd, cp, cy) = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); Cam.Follow = null; Clock.Speed = 0;
		async System.Threading.Tasks.Task Look(float x, float z, float dist, float pitch, float yaw)
		{
			Cam.Goal = null; Cam.Target = new Vector3(x, T.SampleH(x, z), z); Cam.Dist = dist; Cam.Pitch = pitch; Cam.Yaw = yaw; await Frames(4);
			for (int i = 0; i < 900 && (Jobs.Pending > 1 || !Props.Resting || W.Villages.Laying > 0 || i < 10); i++) await Frames(1);
		}
		// ---- the waves never rest with water in the picture: random views against every water cell looked at one by one
		{
			var rnd = new Random(3); int wrong = 0, shows = 0, rests = 0, truth = 0; string first = ""; float ty = MathF.Tan(Mathf.DegToRad(50) / 2), tx = ty * 1.6f, focal = 400 / ty; (Vector3 p, Basis b)? dry = null; var wet = Enumerable.Range(0, T.N * T.N).Where(k => T.Water[k * 4 + 3] > 0).ToList();
			for (int n = 0; n < 160; n++)
			{
				float x = (float)rnd.NextDouble() * T.W, z = (float)rnd.NextDouble() * T.W, h = 3 + MathF.Pow((float)rnd.NextDouble(), 2) * 500; var p = new Vector3(x, T.SampleH(x, z) + h, z);
				var b = Basis.FromEuler(new Vector3(-0.05f - (float)rnd.NextDouble() * 1.2f, (float)rnd.NextDouble() * 6.28f, 0)); bool see = false; int o = rnd.Next(wet.Count);
				for (int m = 0; m < wet.Count && !see; m += 7)
				{
					int k = wet[(o + m) % wet.Count]; float sp = new Vector2(T.Water[k * 4 + 1], T.Water[k * 4 + 2]).Length(); var q = new Vector3((k % T.N + 0.5f) * T.cs, T.Water[k * 4], (k / T.N + 0.5f) * T.cs) - p; float d = new Vector2(q.X, q.Z).Length(), a = -q.Dot(b.Z);
					if (a < 1 || MathF.Abs(q.Dot(b.X)) > a * tx || MathF.Abs(q.Dot(b.Y)) > a * ty || !(sp >= 0.02f ? d < 290 : d < 1100 || ( d * d < 48 * MathF.Max(-q.Y, 8) * focal))) continue;
					see = true; for (float e = 6; e < d - 12 && see; e += 6) { var g = p + q * (e / d); if (T.H[Math.Clamp((int)(g.Z / T.cs), 0, T.N - 1) * T.N + Math.Clamp((int)(g.X / T.cs), 0, T.N - 1)] > g.Y) see = false; }   // no hill between
				}
				bool w = W.Water.WavesShow(p, b, tx, ty, focal); if (see) truth++; if (w) shows++; else { rests++; if (h < 60 && dry == null) dry = (p, b); } if (see && !w) { wrong++; if (first == "") first = $" (at {p.X:0},{p.Y:0},{p.Z:0})"; }
			}
			Check(wrong == 0 && truth > 20 && rests > 10, $"idle: 160 views: water shows in {truth}, the waves run in {shows}, rest in {rests}, and rest wrongly in {wrong}{first}");
			// a dry view: they stand still; the sea comes into view: they run at once; the player's boat is out: they run anyway
			int S() => W.Water.WaveSteps; async System.Threading.Tasks.Task<int> Over(int f) { int s = S(); await Frames(f); return S() - s; }
			if (dry is { } q0)
			{
				Cam.Goal = null; Cam.ProcessMode = ProcessModeEnum.Disabled; var g0 = Cam.GlobalTransform; Cam.GlobalTransform = new Transform3D(q0.b, q0.p - Origin.Shift); for (int i = 0; i < 120 && !W.Water.WavesResting; i++) await Frames(1); await Frames(6); int a = await Over(40); bool rest = W.Water.WavesResting;
				int k = Enumerable.Range(0, T.N * T.N).Where(i => T.Water[i * 4 + 3] > 0 && T.Water[i * 4 + 1] == 0 && T.Water[i * 4 + 2] == 0).OrderBy(i => MathF.Abs(i % T.N - T.N / 2) + MathF.Abs(i / T.N - T.N / 2)).First();
				Cam.GlobalTransform = new Transform3D(Basis.FromEuler(new Vector3(-1.2f, 0, 0)), new Vector3((k % T.N + 0.5f) * T.cs, T.Water[k * 4] + 20, (k / T.N + 0.5f) * T.cs + 5) - Origin.Shift); int b = await Over(40);
				var af = W.Water.Afloat; Cam.GlobalTransform = new Transform3D(q0.b, q0.p - Origin.Shift); await Frames(12); W.Water.Afloat = () => true; int c = await Over(40); W.Water.Afloat = af; Cam.GlobalTransform = g0; Cam.ProcessMode = ProcessModeEnum.Inherit;
				Check(a == 0 && rest && b > 3 && c > 3, $"idle: waves worked out in 40 frames: {a} in a dry view, {b} over water, {c} in the dry view with the boat out");
			}
		}
		// ---- villages: a house going up out of sight costs nothing; near by only its own village is made again, and its streets only when the ground or the ways change
		{
			var L = W.Villages.List.Where(v => v.Ready && v.Houses.Count(h => !h.Gone) > 3).OrderByDescending(v => v.Houses.Count).ToList(); var A = L[0]; var B = L.OrderByDescending(v => new Vector2(v.X - A.X, v.Z - A.Z).Length()).First();
			VV.ShowR = new Vector2(B.X - A.X, B.Z - A.Z).Length() - 700; await Look(A.X, A.Z, 120, 0.5f, 0.4f); await Frames(20);
			var hb = B.Houses.First(h => !h.Gone); var ha = A.Houses.First(h => !h.Gone); hb.Prog = 0.1f; W.Villages.Building.Add(hb); await Frames(3); int r0 = VV.Rebuilds; await Frames(40); int far = VV.Rebuilds - r0;
			ha.Prog = 0.1f; W.Villages.Building.Add(ha); await Frames(3); int near = VV.Rebuilds - r0; bool site = VV.HasSite(ha); ha.Prog = 0.5f; await Frames(3); int stage = VV.Rebuilds - r0 - near;
			ha.Prog = hb.Prog = 0.9999f; for (int i = 0; i < 3; i++) W.Villages.Step(0.1); await Frames(3); bool back = site && !VV.HasSite(ha) && ha.Done && hb.Done; int r1 = VV.Rebuilds; await Frames(40); int after = VV.Rebuilds - r1;
			Check(far == 0 && near == 1 && stage == 1 && back && after == 0, $"idle: a house going up in {B.Name}, out of view: {far} villages made again in 40 frames; one in {A.Name}: {near}, its next stage {stage}, finished {back}, then {after}");
			// new track by the village: its streets are laid on the new ground
			int reach = W.Villages.List.Count(v => MathF.Abs(v.X - A.X) <= v.R + 135 && MathF.Abs(v.Z - A.Z) <= v.R + 135);   // (a neighbour that has grown up to here counts too)
			r0 = VV.Rebuilds; VV.GroundMoved(new Rect2(A.X - 5, A.Z - 5, 10, 10)); await Frames(3); int dug = VV.Rebuilds - r0; r0 = VV.Rebuilds; var fr = Enumerable.Range(0, 400).Select(i => new Vector2((i % 20 + 0.5f) * T.W / 20, (i / 20 + 0.5f) * T.W / 20)).OrderByDescending(q => W.Villages.List.Min(v => new Vector2(v.X - q.X, v.Z - q.Y).Length() - v.R)).First(); VV.GroundMoved(new Rect2(fr.X, fr.Y, 10, 10)); await Frames(3);
			Check(dug == reach && VV.Rebuilds == r0, $"idle: ground dug in the village: {dug} of the {reach} that reach there made again, far from any village: {VV.Rebuilds - r0}"); VV.ShowR = show0;
		}
		// ---- plants: standing still no cell is looked at; after moving every plant has the detail a full round would give it
		{
			var v = W.Villages.List.OrderByDescending(q => q.Houses.Count).First(); await Look(v.X, v.Z, 150, 0.45f, 1); int c0 = Props.Visited; await Frames(40); int still = Props.Visited - c0;
			ulong d0 = Props.Digest(); Cam.Target += new Vector3(90, 0, 40); await Frames(2); int c1 = Props.Visited; await Look(v.X + 90, v.Z + 40, 60, 0.45f, 1); int moved = Props.Visited - c1; ulong d1 = Props.Digest(); Props.Update(Cam.World, 0, true); ulong d2 = Props.Digest();
			await Frames(3); int c2 = Props.Visited, n = Props.RemoveWhere(new Rect2(Cam.Target.X - 150, Cam.Target.Z - 150, 300, 300), q => q.X > Cam.Target.X + 100); await Frames(4); int cut = Props.Visited - c2; ulong d3 = Props.Digest(); Props.Update(Cam.World, 0, true);
			Check(still == 0 && moved > 100 && d1 != d0 && d1 == d2, $"idle: plants: {still} cells looked at in 40 still frames, {moved} after moving 98 m, and nothing was left to do {d1 == d2}");
			Check(n > 0 && cut > 0 && cut < 80 && Props.Digest() == d3, $"idle: {n} plants cleared while standing still: {cut} cells looked at, none missed {Props.Digest() == d3}");
		}
		// ---- the whole game, paused and still: hardly any garbage (3 500 KB a frame before)
		{
			var c = await Measure(1.5f); Check(c.Kb < 60 && c.AllKb < 60 && c.Rebuilds == 0 && c.Cells == 0, $"idle: paused and still: {c.Kb:0} KB of garbage a frame, {c.AllKb:0} with the workers, {c.Rebuilds} villages made again, {c.Cells} plant cells");
			if (c.AllKb >= 60) Log.Info(CostLine("idle", c));
		}
		// ---- the tables of the track are right after any change
		{
			var (n, _) = PassingLine(2000, new[] { (500f, 800f), (1200f, 1500f) }, new[] { 60f }, true); var rnd = new Random(8); int bad = 0, ops = 0;
			void All() { for (int id = -1; id < n.NextId + 2; id++) { if (n.SegById(id) != n.Segs.Find(s => s.Id == id) || n.Node(id) != n.Nodes.Find(s => s.Id == id)) bad++; } foreach (var nd in n.Nodes) { var l = n.Segs.Where(s => !s.Pend && (s.A == nd.Id || s.B == nd.Id)).ToList(); if (!l.SequenceEqual(n.Linked(nd.Id))) bad++; } }
			All(); for (int i = 0; i < 24; i++) { if (i % 3 == 2) n.Undo(); else if (n.Segs.Count > 1) { n.PushUndo(); if (i % 2 == 0) n.Segs.RemoveAt(rnd.Next(n.Segs.Count)); else (n.Segs[0], n.Segs[^1]) = (n.Segs[^1], n.Segs[0]); n.RaiseChanged(); } ops++; All(); }
			Check(bad == 0, $"idle: pieces, nodes and neighbours looked up right after {ops} changes and undos ({bad} wrong)");
		}
		// ---- a train's picture follows it, standing or running (its nodes are only touched when it moves)
		{
			var rnd = new Random(4); int s0 = W.Net.Segs.Count; Train mine = null;
			for (int k = 0; k < 60 && mine == null; k++)
			{
				float x = 400 + (float)rnd.NextDouble() * (T.W - 800), z = 400 + (float)rnd.NextDouble() * (T.W - 800); var c = W.Villages.Nearest(x, z, 4000); if (TrackGeo.Water0(x, z).presence > 0 || c == null || new Vector2(c.X - x, c.Z - z).Length() < 500 || W.Net.NearestOnTrack(x, z, 300) != null) continue;
				if (!W.DemoLine(x, z, Math.Clamp(x + 700, 200, T.W - 200), z)) continue; var q = TrackGeo.Point(W.Net.Segs[^1], W.Net.Segs[^1].L / 2); mine = W.Trains.Add(new Vector3(q.x, 0, q.z), 2); if (mine == null) { W.Net.Undo(); }
			}
			if (mine != null) { mine.Auto = false; mine.Throttle = 0.6f; }
			Clock.Speed = 8; for (int i = 0; i < 900 && MathF.Abs(mine?.Dist ?? 9) < 5; i++) await Frames(1); Clock.Speed = 0; await Frames(3); float worst = 0; foreach (var tr in W.Trains.List) for (int i = 0; i < tr.Pose.Length; i++) worst = MathF.Max(worst, MathF.Min(0.001f + W.TrainsView.CarAt(tr, i).DistanceTo(tr.Pose[i].Origin), 1e6f) - tr.Pose[i].Origin.DistanceTo(tr.Prev[i].Origin));
			Check(mine != null && MathF.Abs(mine.Dist) >= 5 && worst < 0.02f, $"idle: {W.Trains.List.Count} trains drawn where they are after {mine?.Dist ?? 0:0.0} m (off by {worst * 100:0.0} cm at most)");
			if (mine != null) { W.Trains.Remove(mine); W.Net.Undo(); await Frames(2); }
		}
		// ---- the window behind another: 20 pictures a second, and back
		{
			int f0 = Engine.MaxFps; Away(true, true); int f1 = Engine.MaxFps; Away(true, true); Away(false, true); int f2 = Engine.MaxFps; Away(false, true); Check(f1 == AwayFps && f2 == f0 && Engine.MaxFps == f0, $"idle: window not in front {f1} fps, in front again {f2} (as before: {f0})");
		}
		Cam.Target = ct; Cam.Dist = cd; Cam.Pitch = cp; Cam.Yaw = cy; Clock.Speed = sp0; VV.ShowR = show0; await Frames(5);
	}
}
