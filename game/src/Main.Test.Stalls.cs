using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Self-test "stalls": no single slow frames while the camera flies (plan step P2): big work is done ahead, on workers or in slices, and what is made again and again uses its memory again.
public partial class Main
{
	async System.Threading.Tasks.Task TestStalls(Action<bool, string> Check)
	{
		var W = World; var T = W.T; var VV = W.VillagesView; int sp0 = Clock.Speed; float show0 = VV.ShowR; var (ct, cd, cp, cy) = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); Cam.Follow = null; bool ui0 = ui.Visible; int fps0 = Engine.MaxFps; var vs0 = DisplayServer.WindowGetVsyncMode();
		async System.Threading.Tasks.Task Rest() { for (int i = 0; i < 900 && (Jobs.Pending > 1 || !Props.Resting || VV.Coming > 0 || i < 5); i++) await Frames(1); }
		// ---- the plants: lists that are used again give the same plants as new ones, and the count of trees the fires use is right
		{
			var rnd = new Random(5); int tiles = 0, plants = 0, wrong = 0, trees = 0, off = 0; int n = (int)(T.W / Vegetation.TS);
			for (int k = 0; k < 400 && (tiles < 8 || trees < 200) && tiles < 40; k++)
			{
				int i = rnd.Next(n), j = rnd.Next(n); if (T.SampleH((i + 0.5f) * Vegetation.TS, (j + 0.5f) * Vegetation.TS) < (T.Sea ?? 0) + 8) continue; var V = W.Veg.Tile(i, j); var a = W.PlantsOf(i, j); int all = V.Trees.Sum(t => t.Count / 8) + V.Rocks.Count / 8; tiles++; plants += all; if (a.Count != all) { wrong++; continue; }
				int at = 0; foreach (var l in V.Trees.Append(V.Rocks)) for (int q = 0; q + 7 < l.Count; q += 8, at++) if (a[at].T.Origin != new Vector3(l[q], l[q + 1], l[q + 2]) || a[at].Rnd != (at < all - V.Rocks.Count / 8 ? l[q + 6] : a[at].Rnd)) wrong++;
				int c = 0; for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) c += W.Veg.TreesAt(i * 16 + x, j * 16 + y); int t0 = new[] { "tree_spruce", "tree_oak", "tree_pine", "tree_birch" }.Sum(m => a.Count(p => Props.Kinds[p.K] == m)); trees += t0; if (c != t0) off++;
			}
			Check(wrong == 0 && off == 0 && plants > 500 && trees >= 200, $"stalls: {plants} plants of {tiles} tiles the same from used lists as from new ones ({wrong} wrong), {trees} trees counted per square for the fires ({off} tiles wrong)");
		}
		// ---- models read ahead are the same, and nothing waits for a house, train, station or signal
		{
			var l = WebModels.Ahead(new[] { "culvert@0", "castle" }); int asked = l.Count; WebModels.Late.Clear(); foreach (var q in l) _ = q.Value; var m1 = WebModels.Get("culvert@0"); var m2 = WebModels.Get("castle");
			Check(asked == 2 && m1 != null && m2 != null && WebModels.Late.Count == 0 && WebModels.Has("castle") && m2.Box.Size.Y > 5, $"stalls: two models read ahead are there without waiting ({string.Join(" ", WebModels.Late)})");
			for (int i = 0; i < 1200 && WebModels.Reading > 0; i++) await Frames(1);
			WebModels.Late.Clear(); foreach (var n in GameWorld.HouseModels().Concat(new[] { "loco01", "coachRed", "hopper", "farmHouse@0", "heli_body", "beaver_body" })) WebModels.Get(n); foreach (var n in new[] { "station", "stationT", "plat0", "plat3", "signal", "footbr" }) Models.Get(n);
			double most = WebModels.Late.Select(q => q.ms).DefaultIfEmpty(0).Max(); Check(most < 60, $"stalls: houses, trains, stations and planes were read before they are needed (waited at most {most:0.0} ms for one)");
		}
		// ---- a new wind: the wave spectrum on a worker
		{
			Cam.Target = new Vector3(T.W / 2, T.Sea ?? 0, T.W / 2); int main1 = System.Environment.CurrentManagedThreadId; float u0 = W.Water.WindSpeed; W.Water.SetWind(u0 * 1.5f + 1); int by = main1; W.Water.Afloat = Always(W.Water.Afloat, out var back);
			for (int i = 0; i < 300 && (by = W.Water.WaveInitThread) == main1; i++) await Frames(1); W.Water.Afloat = back; W.Water.SetWind(u0); Check(by != main1 && by != 0, $"stalls: a new wind's waves are worked out on a worker (thread {by}, the main one is {main1})");
		}
		// ---- a plot cleared while its plants are on their way: they stay away
		{
			Clock.Speed = 0; int tries = 0, had = 0, left = 0, before = 0; var rnd = new Random(6);
			for (int k = 0; k < 12 && had < 3; k++)
			{
				float x = 300 + (float)rnd.NextDouble() * (T.W - 600), z = 300 + (float)rnd.NextDouble() * (T.W - 600), v0 = Props.ViewDistance; Props.ViewDistance = 300; Cam.Target = new Vector3(x, T.SampleH(x, z), z); Cam.Dist = 80; await Rest(); Props.ViewDistance = 1500; tries++; Props.FillMs = 0;   // (they wait in line as long as we like)
				for (int i = 0; i < 60; i++) { await Frames(1); if (Props.Waiting is { } q) { var r = new Rect2(q.X - 15, q.Z - 15, 30, 30); before += Props.CountIn(r); Props.RemoveWhere(r, _ => true); had++; Props.FillMs = 1.5; await Rest(); left += Props.CountIn(r); break; } }
				Props.FillMs = 1.5; Props.ViewDistance = v0;
			}
			Check(had >= 3 && before == 0 && left == 0, $"stalls: {had} plots cleared while their plants were being put down: {left} plants came back");
		}
		// ---- villages coming into view: their houses one after another, all of them in the end
		{
			int want = 0; var far = new Vector3(-9000, 300, -9000); Cam.Target = far; Cam.Dist = 200; VV.ShowR = 100; await Frames(30); for (int i = 0; i < 300 && VV.HouseCount > 0; i++) await Frames(1); int h0 = VV.HouseCount; VV.ShowR = 60000;
			foreach (var v in W.Villages.List) if (v.Ready) want += v.Houses.Count(h => !h.Gone && h.Done); int last = h0, step = 0, fr = 0; Prof.Fine = true; Prof.Take(); var w = new Dictionary<string, (double ms, double cpu, int over)>();
			for (int i = 0; i < 1200 && (VV.HouseCount < want || VV.Coming > 0); i++) { await Frames(1); Prof.Worst(w, 8); if (VV.HouseCount > last) fr++; step = Math.Max(step, VV.HouseCount - last); last = VV.HouseCount; }
			Prof.Fine = false; double ms = w.GetValueOrDefault("Villages").cpu; Check(h0 == 0 && last == want && want > 10 && ms < 8, $"stalls: {want} houses came into view over {fr} frames, at most {step} in one ({ms:0.0} ms)"); VV.ShowR = show0;
		}
		// ---- the bench's fast flight: no system over 8 ms in one frame
		{
			var c = ct; Cam.Target = ct; Cam.Dist = 250; Clock.Speed = sp0; await Rest(); int r0 = Tidy.Rounds, l0 = Props.ListsMade; var s = await Stalls("drag", 8, 6); var top = s.Worst.Where(q => q.Key != "Main").OrderByDescending(q => q.Value.cpu).First();
			Check(s.Frames > 100 && top.Value.cpu < 8, $"stalls: the fast flight, {s.Frames} frames: the slowest system is {top.Key} with {top.Value.cpu:0.0} ms (the longest frame {s.Worst.GetValueOrDefault("Main").cpu:0.0} ms)");
			Check(s.Garbage / 6 < 10 && Tidy.Rounds - r0 >= s.Garbage / 6, $"stalls: {s.Garbage / 6:0.0} MB garbage a second, cleared in {Tidy.Rounds - r0} small rounds (longest {s.Pause:0.0} ms); {Props.ListsMade - l0} new plant lists for {Props.Tiles} tiles");
			Check(s.Late.Count == 0 && s.Plants > 300 && s.Houses > 1500, $"stalls: no model waited for ({string.Join(" ", s.Late)}), plants missing from {Math.Min(s.Plants, 99999):0} m and houses from {Math.Min(s.Houses, 99999):0} m at the nearest");
		}
		ui.Visible = ui0; Engine.MaxFps = fps0; DisplayServer.WindowSetVsyncMode(vs0); Cam.Target = ct; Cam.Dist = cd; Cam.Pitch = cp; Cam.Yaw = cy; Clock.Speed = sp0; VV.ShowR = show0; await Frames(5);
	}
	static Func<bool> Always(Func<bool> was, out Func<bool> back) { back = was; return () => true; }
}
