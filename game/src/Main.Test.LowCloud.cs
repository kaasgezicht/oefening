using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13K: clouds over the land (self-test "lowcloud"; pictures: --build=clouds --sky=<folder> --low [--only=ridge,flow,…] [--off])
public partial class Main
{
	async System.Threading.Tasks.Task LowPictures(string dir, Camera3D c0)
	{
		var args = OS.GetCmdlineUserArgs(); var only = args.FirstOrDefault(a => a.StartsWith("--only="))?[7..].Split(','); var W = World.Weather; var C = World.Clouds; var T = World.T; float sea = T.Sea ?? 0; Settings.D.Msaa = 0; Settings.D.LowClouds = !args.Contains("--off"); ApplySettings();
		Vector3 top = default; for (int j = 0; j < 200; j++) for (int i = 0; i < 200; i++) { float x = (i + 0.5f) * T.W / 200, z = (j + 0.5f) * T.W / 200, h = T.SampleH(x, z); if (h > top.Y) top = new Vector3(x, h, z); } float P = top.Y - sea; var w = new Vector3(C.Wind.X, 0, C.Wind.Y).Normalized(); var side = new Vector3(-w.Z, 0, w.X); GD.Print($"low: highest {top} ({P:0} m)");
		async System.Threading.Tasks.Task See(string name, Vector3 at, Vector3 to, int push = 0) { Cam.Follow = null; Cam.Target = to; Cam.Dist = at.DistanceTo(to); at.Y = Math.Max(at.Y, T.Surface(at.X, at.Z) + 12); c0.GlobalPosition = at - Origin.Shift; c0.LookAt(to - Origin.Shift, Vector3.Up); c0.Current = true; C.Push(push); W.Look(to, 1000); C.LandAgain(); var o = C.LowNow.map; for (ulong t = Time.GetTicksMsec(); Settings.D.LowClouds && (C.LowNow.map == null || C.LowNow.map == o) && Time.GetTicksMsec() - t < 20000;) await Frames(1); await Frames(1); C.LandAgain(); o = C.LowNow.map; for (ulong t = Time.GetTicksMsec(); Settings.D.LowClouds && C.LowNow.map == o && Time.GetTicksMsec() - t < 20000;) await Frames(1); c0.GlobalPosition = at - Origin.Shift; c0.LookAt(to - Origin.Shift, Vector3.Up); await Frames(4); GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); GD.Print($"low: {name} most {C.LowNow.most:0.00} top {C.LowNow.top:0}"); }
		void Now(string wx, float hour) { W.SetNow(wx); W.Mode = wx; Clock.TimeOfDay = hour; } bool On(string n) => only == null || only.Contains(n);
		if (On("ridge")) { Now("cloudy", 10); await See("ridge", top + w * 1300 + side * 2300 - Vector3.Up * P * 0.25f, top + w * 300 - Vector3.Up * P * 0.25f); }
		if (On("flow")) for (int i = 0; i < 6; i++) { Now("cloudy", 10); await See($"flow{i}", top + w * 1300 + side * 1500 - Vector3.Up * P * 0.2f, top + w * 400 - Vector3.Up * P * 0.25f, i == 0 ? 0 : 12); }
		if (On("above")) { Now("overcast", 11); await See("above", top - w * 1800 + side * 900 + Vector3.Up * 350, top - Vector3.Up * P * 0.4f); }
		if (On("inside")) { Now("cloudy", 10); await See("inside", top + w * 500 + side * 160, top - Vector3.Up * P * 0.3f); }
		if (On("train"))
		{
			// a line along the contour at a little over half the mountain's height, from beside the wind's side to beyond it: into the cloud and out again
			var pts = new List<Vector2>(); float y = sea + P * 0.56f; var c = new Vector2(top.X, top.Z); float a0 = MathF.Atan2(-w.Z, -w.X) - 1.9f; for (float a = a0; a < a0 + 3.8f; a += 0.012f) { var d = new Vector2(MathF.Cos(a), MathF.Sin(a)); float r = 60; while (r < 3000 && T.SampleH(c.X + d.X * r, c.Y + d.Y * r) > y) r += 4; pts.Add(c + d * r); }
			for (int k = 0; k < 6; k++) for (int i = 1; i < pts.Count - 1; i++) pts[i] = (pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4;
			var h = pts[8] - pts[0]; var bs = new BuildStart { X = pts[0].X, Z = pts[0].Y, H = MathF.Atan2(h.Y, h.X), Y = TrackGeo.Ground0(pts[0].X, pts[0].Y) + TrackGeo.FormationDrop }; TNode e = null; int laid = 0;
			for (int i = 0; i + 1 < pts.Count; i += 24) { var pl = Planner.Draw(World.Net, bs, pts.Skip(i).Take(26).ToList(), null, ProfileMode.Follow); if (pl is not { Ok: true }) { GD.Print("low: line " + pl?.Msg); break; } e = World.Net.AddPieces(e, pl.Pieces); bs = BuildStart.Of(e); laid++; } GD.Print($"low: line in {laid} strokes, {World.Net.Segs.Sum(q => q.L):0} m"); await Frames(30);
			World.Money.Cash = 5e7; var tr = World.Trains.Add(new Vector3(pts[20].X, 0, pts[20].Y), 3); float total = World.Net.Segs.Sum(q => q.L), step = total / 11; Clock.Speed = 0; if (tr == null) { GD.Print("low: no train"); return; }
			for (int i = 0; i < 8; i++) { float d0 = tr.Dist; for (int k = 0; k < 6000 && tr.Dist - d0 < step; k++) World.Trains.Step(0.1); var q = tr.Pose[0].Origin; var o = new Vector3(q.X - top.X, 0, q.Z - top.Z).Normalized(); Now("overcast", 10); await See($"train{i}", q + o * 150 + Vector3.Up * 45 + new Vector3(-o.Z, 0, o.X) * 60, q); }
		}
		if (On("dawn") || On("dawnlow"))
		{
			Now("fair", 6.6f); await See("tmp", top + Vector3.Up * 900 + side * 900, top); var L = C.LowNow; Vector3 v = default; float best = 0; for (int j = 4; j < LowCloud.N - 4; j++) for (int i = 4; i < LowCloud.N - 4; i++) { float s = 0; for (int b = -4; b <= 4; b += 2) for (int a = -4; a <= 4; a += 2) { int q = ((j + b) * LowCloud.N + i + a) * 4; s += L.map[q] * MathF.Min(1, L.map[q + 3] / 15); if (L.map[q + 3] < 6) s -= 5; } if (s > best) { best = s; v = new Vector3(L.x0 + (i + 0.5f) * LowCloud.Cell, L.map[(j * LowCloud.N + i) * 4 + 3] + sea, L.z0 + (j + 0.5f) * LowCloud.Cell); } }
			GD.Print($"low: the best valley {v} ({best:0.0})"); if (On("dawn")) await See("dawn", v + side * 1500 + Vector3.Up * 520, v); if (On("dawnlow")) await See("dawnlow", v + side * 700 + Vector3.Up * 60, v + Vector3.Up * 80);
		}
	}

	async System.Threading.Tasks.Task TestLowCloud(Action<bool, string> Check)
	{
		// ---- the sums, on made land: a ridge of 500 m across the wind (from the west), a valley of 200 m deep between two plateaus
		const float C = LowCloud.Cell; const int N = LowCloud.N; var wind = new Vector2(6, 0); float Ridge(float x, float z) => 500 * MathF.Exp(-MathF.Pow((x - 8000) / 700, 2)); float Vale(float x, float z) => 250 - 200 * MathF.Exp(-MathF.Pow((x - 8000) / 500, 2));
		var g = LowCloud.Ground(0, 0, Ridge); float At((float[] map, float top, float most) m, float x) => m.map[(N / 2 * N + (int)(x / C)) * 4]; var tw = System.Diagnostics.Stopwatch.StartNew(); var grey = LowCloud.Make(g, wind, 500, (i, j) => 0.42f, 0); double ms = tw.Elapsed.TotalMilliseconds;
		var fair = LowCloud.Make(g, wind, 500, (i, j) => 0.12f, 0); var clear = LowCloud.Make(g, wind, 500, (i, j) => 0, 0);
		float up = 0, down = 0; for (float d = 0; d < 4000; d += C) { if (At(grey, 8000 - d) > 0.1f) up = d; if (At(grey, 8000 + d) > 0.1f) down = d; }
		Check(At(grey, 8000) > 0.9f && down > up + 200 && down < 2500 && At(grey, 8000 + 3000) == 0 && At(grey, 8000 - 3000) == 0, $"lowcloud: it hangs on the ridge ({At(grey, 8000):0.00}), goes over it with the wind ({up:0} m of cloud before it, {down:0} m behind) and is gone lower down");
		int Much((float[] map, float top, float most) m) { int k = 0; for (int i = 0; i < N * N; i++) if (m.map[i * 4] > 0.1f) k++; return k; }
		Check(Much(grey) > Much(fair) * 1.3f && Much(fair) > 0 && Much(clear) == 0, $"lowcloud: more in grey weather ({Much(grey)}) than in fair ({Much(fair)}), none in clear ({Much(clear)})");
		var v = LowCloud.Ground(0, 0, Vale); var damp = LowCloud.Make(v, wind, 250, (i, j) => 0, 1); var dry = LowCloud.Make(v, wind, 250, (i, j) => 0, 0); int mid = (N / 2 * N + N / 2) * 4;
		Check(At(damp, 8000) > 0.9f && At(damp, 5500) < 0.05f && Much(dry) == 0 && damp.map[mid + 2] < 330, $"lowcloud: a damp dawn fills the valley ({At(damp, 8000):0.00}, up to {damp.map[mid + 2]:0} m) and not the high ground ({At(damp, 5500):0.00}); a dry day does not ({Much(dry)})");
		bool edge = true; for (int i = 0; i < N; i++) edge &= grey.map[i * 4] < 0.01f && grey.map[(i * N + N - 1) * 4] < 0.01f; Check(edge && ms < 60, $"lowcloud: fades out at the edge of the map; {ms:0.0} ms a time, on a worker");
		// ---- in the game: with the setting and the realistic clouds only, looked at again after earthworks, thinner while building
		var W = World.Weather; var K = World.Clouds; bool l0 = K.Low, r0 = K.Realistic; string m0 = W.Mode, n0 = W.Name; W.Mode = "overcast"; W.SetNow("overcast"); W.Mode = "overcast";
		async System.Threading.Tasks.Task<bool> Until(Func<bool> f) { for (ulong t = Time.GetTicksMsec(); Time.GetTicksMsec() - t < 8000;) { if (f()) return true; await Frames(1); } return f(); }
		K.Realistic = true; K.Low = true; K.LandAgain(); bool on = await Until(() => K.LowNow.map != null && K.LowNow.most > 0.3f); float most = K.LowNow.most; var one = K.LowNow.map; K.LandAgain(); bool again = await Until(() => K.LowNow.map != one && K.LowNow.map != null);
		K.Low = false; await Frames(3); bool off = K.LowNow.map == null; K.Low = true; K.Realistic = false; await Frames(3); bool classic = K.LowNow.map == null;
		Check(on && again && off && classic, $"lowcloud: in the game round the peaks in grey weather ({most:0.00}), looked at again after earthworks {again}; none with the setting off ({off}) or with other clouds ({classic})");
		var open = K.Clear(); bool act = Builder.Active; Builder.Open(); await Frames(2); var bld = K.Clear(); if (!act) Builder.Close(); await Frames(2); Check(bld.thin < 0.1f && bld.r >= 700 && open.thin > bld.thin && open.r < bld.r, $"lowcloud: clear round the building place (thinned to {bld.thin:0.00} within {bld.r:0} m; else {open.thin:0.00} within {open.r:0} m)");
		K.Low = l0; K.Realistic = r0; W.Mode = m0; W.SetNow(n0); W.Mode = m0;
	}
}
