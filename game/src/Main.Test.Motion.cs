using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13D: the motion (self-test "motion"; pictures: --build=loco-green --black --view=motion --turn=<degrees>, or --view=run with --frames)
public partial class Main
{
	async System.Threading.Tasks.Task TestMotion(Action<bool, string> Check)
	{
		// ---- every rod keeps its length over a turn, forward and backward, whatever the reverser; the spindle slides level; the valve opens by the lead at both ends in every gear
		{
			float worst = 0, slide = 0, jump = 0; var travel = new List<string>(); float RD = Motion.N("RADIUS"), LV = Motion.N("LEVER"), K = Motion.N("KEEP");
			foreach (int e in new[] { 0, 1 }) foreach (int way in new[] { 1, -1 }) foreach (float die in new[] { 1f, 0.3f, 0, -0.3f, -1 })
			{
				float W = e == 0 ? 1 : 0.925f, lo = 9, hi = 0; Motion.Joints was = default;
				for (int i = 0; i <= 720; i++)
				{
					var j = Motion.At(-way * i * MathF.PI / 360, die, e, W); void Len(Vector2 a, Vector2 b, float l) => worst = MathF.Max(worst, MathF.Abs(a.DistanceTo(b) - l));
					Len(j.P, new(0, W), Motion.N("CRANK")); Len(j.P, j.Q, Motion.N("ROD" + e)); slide = MathF.Max(slide, MathF.Abs(j.Q.Y - W)); if (e == 1) continue;   // (its valve gear is inside)
					Len(j.E, j.F, Motion.N("ECCROD")); Len(j.F, j.L, Motion.N("FOOT")); Len(j.D, j.T, RD); Len(j.A, j.U, Motion.N("UNION")); Len(j.T, j.U, LV); Len(j.T, j.S, K * LV); Len(j.S, j.U, (1 - K) * LV); slide = MathF.Max(slide, MathF.Abs(j.S.Y - Motion.N("SPINDLE")));
					lo = MathF.Min(lo, j.S.X); hi = MathF.Max(hi, j.S.X); if (i > 0) foreach (var (p, q) in new[] { (j.E, was.E), (j.F, was.F), (j.T, was.T), (j.S, was.S), (j.U, was.U), (j.D, was.D) }) jump = MathF.Max(jump, p.DistanceTo(q)); was = j;
				}
				if (e == 0 && way == 1) travel.Add($"{(hi - lo) * 1000:0}");
			}
			Check(worst < 0.001f && slide < 0.0005f && jump < 0.006f && int.Parse(travel[0]) > int.Parse(travel[1]) && int.Parse(travel[1]) > int.Parse(travel[2]), $"motion: over a turn, both ways and in every gear, no rod is more than {worst * 1000:0.00} mm off its length, no joint jumps ({jump * 1000:0.0} mm a step); the valve travels {string.Join(", ", travel)} mm from full forward to full back");
			var f = Motion.At(0, 1, 0, 1); var b = Motion.At(0, -1, 0, 1); var f2 = Motion.At(MathF.PI, 1, 0, 1); var b2 = Motion.At(MathF.PI, -1, 0, 1); Check(MathF.Abs(f.Link) < 0.002f && MathF.Abs(f2.Link) < 0.002f && MathF.Abs(f.S.X - b.S.X) < 0.003f && MathF.Abs(f2.S.X - b2.S.X) < 0.003f, $"motion: with the crank at either end the link stands upright ({Mathf.RadToDeg(f.Link):0.00}°, {Mathf.RadToDeg(f2.Link):0.00}°) and moving the reverser right over shifts the valve {MathF.Abs(f.S.X - b.S.X) * 1000:0.0} and {MathF.Abs(f2.S.X - b2.S.X) * 1000:0.0} mm");
		}
		// ---- the parts of the models lie between the joints the shader turns them about, on both sides and every level
		foreach (var (name, e) in new[] { ("loco01", 0), ("loco", 1) })
		{
			var bad = new List<string>(); int found = 0; foreach (var (l, lv) in World.TrainsView.LevelsOf(name).Select((l, i) => (l, i)))
			{
				var box = new Dictionary<(int ty, float a), (Vector2 lo, Vector2 hi, float w)>();
				for (int q = 0; q < l.Mesh.GetSurfaceCount(); q++)
				{
					var arr = l.Mesh.SurfaceGetArrays(q); var vs = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var c1 = arr[(int)Mesh.ArrayType.Custom1].AsFloat32Array();
					for (int i = 0; i < vs.Length; i++) { int ty = (int)c1[i * 4]; if (ty < 4 || ty > 14 || ty is 12 or 13) continue; if ((int)c1[i * 4 + 2] != e) bad.Add("engine"); var k = (ty, c1[i * 4 + 1]); var p = new Vector2(vs[i].X, vs[i].Y); box[k] = box.TryGetValue(k, out var o) ? (o.lo.Min(p), o.hi.Max(p), o.w) : (p, p, c1[i * 4 + 3]); }
				}
				foreach (var (k, o) in box)
				{
					var j = Motion.At(k.a, 1, e, o.w); var ax = new Vector2(Motion.N("AXLE" + e), 0); var ends = k.ty switch { 4 => new[] { j.P, j.Q }, 5 => new[] { j.Q }, 6 => new[] { j.E, j.F }, 7 => new[] { j.L, j.F }, 8 => new[] { j.D, j.T }, 9 => new[] { j.T, j.S, j.U }, 10 => new[] { j.S }, 14 => new[] { j.A, j.U }, _ => Array.Empty<Vector2>() }; found++;
					float room = k.ty is 5 or 8 or 10 ? 9 : k.ty == 4 ? 0.18f : 0.13f; Vector2 lo = ends.Length == 0 ? o.lo : ends.Aggregate((p, q) => p.Min(q)) + ax, hi = ends.Length == 0 ? o.hi : ends.Aggregate((p, q) => p.Max(q)) + ax;
					if (o.lo.X > lo.X + 0.002f || o.lo.Y > lo.Y + 0.002f || o.hi.X < hi.X - 0.002f || o.hi.Y < hi.Y - 0.002f || k.ty != 7 && (lo.X - o.lo.X > room || o.hi.X - hi.X > room)) bad.Add($"{name}@{lv} part {k.ty}");
				}
				if (lv == 0) Check(box.Count == (e == 0 ? 18 : 4), $"motion: {name} has {box.Count} moving parts beside its wheels and coupling rods");
			}
			Check(bad.Count == 0, $"motion: {name}: {found} parts, all hung on the joints they turn about {string.Join(", ", bad.Take(4))}");
		}
		// ---- on the road: way = turn of the wheel, four beats a turn both ways; a heavy start slips once and grips; a light one doesn't
		{
			var TR = World.Trains; var L = TR.List; var had = L.ToList(); L.Clear(); int sp0 = Clock.Speed; Clock.Speed = 0; var undo = LineForTest(); var ln = World.Net.Segs.OrderByDescending(q => q.L).First(); var m = TrackGeo.Point(ln, ln.L * 0.6f); int beats = 0; Action<Train> on = _ => beats++; TR.Puff += on; float adh0 = Trains.Adhesion; Trains.Adhesion = 1;
			foreach (string id in new[] { "01", "green" })
			{
				var tr = TR.Add(new Vector3(m.x, 0, m.z), 1, false, null, id); if (tr == null) { Check(false, $"motion: no room for {id}"); continue; } float one = 2 * MathF.PI * LocoKind.Of(tr).R / 4; var said = new List<string>(); bool right = true;
				foreach (int way in new[] { 1, -1 })
				{
					tr.V = 0; tr.Auto = false; tr.Rev = way; tr.Brake = 0; tr.Throttle = 1; float d0 = tr.Dist, turn0 = tr.Dist + tr.Spin; beats = 0; int n = 0; while (MathF.Abs(tr.Dist - d0) < 40 && n++ < 4000) TR.Step(0.02); float went = tr.Dist - d0, turned = tr.Dist + tr.Spin - turn0; right &= MathF.Abs(MathF.Abs(turned) / one - beats) <= 1.01f && MathF.Abs(turned - went) < 0.001f && went * way > 39; said.Add($"{went:0.0} m, wheels {turned:0.0} m, {beats} beats");
				}
				Check(right, $"motion: {id} with one coach, there and back: {string.Join("; ", said)} (one every {one:0.00} m)");
				// heavy: the same train with stones in its coach
				tr.V = 0; tr.Throttle = 0; TR.Step(0.02); tr.SlipT = tr.GripT = tr.SlipV = 0; var c = tr.Veh[2]; float M0 = c.M; c.M = 400000; tr.Rev = 1; tr.Throttle = 1; float s0 = tr.Spin, x0 = tr.Dist, fast = 0; int slips = 0; bool was = false; beats = 0; for (int i = 0; i < 200; i++) { TR.Step(0.02); fast = MathF.Max(fast, tr.SlipV); bool now = tr.SlipT > 0; if (now && !was) slips++; was = now; }
				float extra = tr.Spin - s0, way1 = tr.Dist - x0; Check(slips == 1 && tr.SlipV == 0 && extra is > 3 and < 8 && fast == 5 && beats >= (int)(extra / one), $"motion: {id} with 400 t behind it slips {slips} time in its first 4 s: the wheels run {extra:0.0} m farther than the {way1:0.0} m of the train (at most {fast:0.0} m/s, {tr.SlipV:0.0} at the end), {beats} beats, then they grip"); c.M = M0; tr.Throttle = 0; L.Remove(tr);
			}
			TR.Puff -= on; Trains.Adhesion = adh0; undo(); L.Clear(); L.AddRange(had); Clock.Speed = sp0; await Frames(3);
		}
		// ---- the reverser: over for a start, notched up at speed, over the other way for going back; and the graphics card gets it, with the turn of the slipping wheel
		{
			var TR = World.Trains; var L = TR.List; var had = L.ToList(); L.Clear(); var V = World.TrainsView; var c = Cam.Target; var cam = (Cam.Dist, Cam.Pitch); var t = Fleet(1, _ => new Vector3(c.X, 60, c.Z - 500))[0]; float R(float v, int rev) { t.V = v; t.Rev = rev; return Motion.Reverser(t); } bool ok = R(0, 1) == 1 && R(0, -1) == -1 && MathF.Abs(R(20, 1) - 0.3f) < 0.01f && R(8, 1) is > 0.4f and < 0.9f; t.V = 20; t.Rev = 1; t.Dist = t.PrevDist = 5; t.Spin = t.PrevSpin = 2; L.Add(t); await Frames(4);
			var n = V.FindChildren("loco01_far*", "MultiMeshInstance3D", true, false).OfType<MultiMeshInstance3D>().FirstOrDefault(q => q.Visible); var b = n?.Multimesh.Buffer; Check(ok && b != null && b[12] == 7 && MathF.Abs(b[15] - 0.3f) < 0.011f, $"motion: the reverser stands right ({ok}); the engine is drawn at {b?[12]:0.0} m of turning, reverser {b?[15]:0.00}");
			Cam.Dist = 60; await Frames(3); int low = V.SmokeOrder; Cam.Dist = 2500; Cam.Pitch = 1.2f; await Frames(3); int high = V.SmokeOrder; (Cam.Dist, Cam.Pitch) = cam; await Frames(3); Check(low > 100 && high < 100, $"motion: smoke is drawn over the clouds behind it ({low} against their 100), and under them when the camera is above ({high})");
			// what it costs the processor
			var all = Fleet(50, _ => c); foreach (var q in all) q.V = 9; float sum = 0; double us = 1e9; for (int r = 0; r < 20; r++) { var sw = System.Diagnostics.Stopwatch.StartNew(); for (int k = 0; k < 50; k++) foreach (var q in all) sum += Motion.Reverser(q) + Motion.Beat(q, k).at; us = Math.Min(us, sw.Elapsed.TotalMilliseconds * 1000 / 50); } Check(us < 60 && sum != 0, $"motion: reverser and beat of 50 trains take {us:0.0} µs a frame; the rods cost the processor nothing"); L.Clear(); L.AddRange(had); await Frames(3);
		}
	}
}
