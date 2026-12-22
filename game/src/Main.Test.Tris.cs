using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Self-test "tris": fewer triangles, the same picture (plan step P3): a budget per fixed view, whole models close by, coarser ones only where nobody can see it.
public partial class Main
{
	async System.Threading.Tasks.Task TestTris(Action<bool, string> Check)
	{
		var W = World; var T = W.T; int sp0 = Clock.Speed; var (ct, cd, cp, cy) = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); Cam.Follow = null; Clock.Speed = 0; 
		// without a screen the window is 64 × 64: everything here is for the Deck's picture
		var win = GetWindow(); var size0 = win.Size; win.Size = new Vector2I(1280, 800); await Frames(2); float off = GetViewport().MeshLodThreshold; var seen0 = GetViewport().GetVisibleRect().Size;
		Check(MathF.Abs(seen0.X / seen0.Y - 1.6f) < 0.01f && MathF.Abs(Detail.PixelOff * 858 - off) < 0.01f * off, $"tris: counted for a picture of {seen0}, a level may be {Detail.PixelOff * 100000:0} mm off at 100 m");
		// ---- edges: FSR 2 smooths them itself; a coarser level may be off by one pixel as it is drawn
		{
			var (m1, o1) = Settings.Edges(true, 0.67f); var (m2, o2) = Settings.Edges(false, 0.5f); var vp = GetViewport();
			Check(m1 == Viewport.Msaa.Disabled && o1 == 1 && m2 == Viewport.Msaa.Msaa2X && o2 == 2 && vp.Msaa3D == Viewport.Msaa.Msaa2X && MathF.Abs(off * Settings.D.RenderScale - 1) < 0.01f, $"tris: no MSAA while FSR 2 smooths, else 2×; coarser levels at most {off:0.00} of the screen's pixels off at {Settings.D.RenderScale * 100:0} % resolution");
		}
		// ---- automatic levels: a locomotive is whole from its cab, a fraction far away; kept on disk; a broken file is made again
		{
			var m = WebModels.Get("loco01"); var lv = LevelsOf(m.Mesh); int full = m.Tris; var at = new Vector3(500, 40, 500); var n = WebModels.Place("loco01", Transform3D.Identity, moves: true); AddChild(n); n.Position = at - Origin.Shift; await Frames(2);
			int At(Vector3 cam) { for (int i = 0; i < 9; i++) Detail.Step(cam); var box = new Transform3D(Basis.Identity, at) * m.Box; return TrisAt(m.Mesh, n.LodBias, Detail.Reach(box, cam, (at - cam).Normalized()), 858, off); }
			int cab = At(at + new Vector3(m.Box.Size.X / 2 + 1, 3, 0)), side = At(at + new Vector3(0, 4, 25)), far = At(at + new Vector3(3000, 200, 0)); n.QueueFree(); await Frames(1); int f0 = Detail.Followed; Detail.Step(at); Detail.Step(new Vector3(-900, 0, 0));
			Check(lv.Sum(q => q.lods.Length) > 0 && cab == full && side == full && far < full * 0.45f && Detail.Followed < f0, $"tris: a locomotive has {full} triangles from its cab ({cab}) and beside it ({side}), {far} at 3 km; forgotten when it is gone");
			// the same surface three times: made, read, and made again when the file is cut short
			var V = new List<Vector3>(); var I = new List<int>(); const int N = 40; for (int z = 0; z <= N; z++) for (int x = 0; x <= N; x++) V.Add(new Vector3(x, MathF.Sin(x * 0.3f) * MathF.Cos(z * 0.2f), z)); for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) { int o = z * (N + 1) + x; I.AddRange(new[] { o, o + 1, o + N + 2, o, o + N + 2, o + N + 1 }); }
			var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = V.ToArray(); arr[(int)Mesh.ArrayType.Normal] = V.ConvertAll(_ => Vector3.Up).ToArray(); arr[(int)Mesh.ArrayType.Index] = I.ToArray();
			string file = ProjectSettings.GlobalizePath("user://levels/" + WebModels.FileOf("selftest_wave") + ".lv"); if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
			(int, int, int) Again() { var a = new ArrayMesh(); int m0 = Detail.Made, r0 = Detail.Read_; Detail.AddSurface(a, arr, V.ToArray(), I.ToArray(), 0, "selftest_wave"); return (Detail.Made - m0, Detail.Read_ - r0, LevelsOf(a)[0].lods.Sum(q => q.tris)); }
			while (WebModels.Reading > 0) await Frames(1); Check(WebModels.Elsewhere == 0 && WebModels.Coming > 20, $"tris: {WebModels.Coming} models read ahead, {WebModels.Elsewhere} of them off the main thread without a screen"); var a1 = Again(); var a2 = Again(); System.IO.File.WriteAllBytes(file, System.IO.File.ReadAllBytes(file)[..40]); var a3 = Again(); System.IO.File.Delete(file);
			Check(a1.Item1 == 1 && a2 == (0, 1, a1.Item3) && a3 == a1 && a1.Item3 > 0, $"tris: levels are made once and read after that ({a1} {a2}), a file cut short is made again {a3}");
		}
		// ---- houses: whole from close by, then never off by more than 0.4 of a drawn pixel; shadows from level 1 close by and level 2 further on
		{
			var at = new Vector3(500, 40, 500); var b = WebModels.Building("cottage", Transform3D.Identity); AddChild(b); b.Position = at - Origin.Shift; await Frames(2); int t0 = WebModels.Get("cottage@0").Tris, t1 = WebModels.Get("cottage@1").Tris, t2 = WebModels.Get("cottage@2").Tris, worst = 0; string seen = "";
			foreach (float d in new[] { 14f, 60f, 130f, 200f, 400f, 900f })
			{
				var cam = at + new Vector3(0, 5, d); Detail.Step(cam + new Vector3(9000, 0, 0)); Detail.Step(cam); long pic = 0, all = 0, sh = 0;
				foreach (var c in b.GetChildren()) if (c is MultiMeshInstance3D g && d >= g.VisibilityRangeBegin && (g.VisibilityRangeEnd == 0 || d < g.VisibilityRangeEnd))
				{
					var m = g.Multimesh.Mesh; var box = new Transform3D(Basis.Identity, at) * g.CustomAabb; float reach = Detail.Reach(box, cam, Vector3.Forward); int t = TrisAt(m, g.LodBias, reach, 858, off);
					if (g.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly)
					{
						pic += t; all += TrisOf(m); float near = MathF.Max(0.5f, d - MathF.Max(box.End.X - at.X, box.End.Z - at.Z));
						foreach (var (full, lods) in LevelsOf(m)) foreach (var (size, tris) in lods) if (size * g.LodBias * 858 / reach <= off && size * 858 / near > off * 0.45f) worst++;   // (what is really drawn, at its true distance)
					}
					if (g.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off) sh += t;
				}
				seen += $" {d:0} m {pic}+{sh}"; if (pic == 0 || sh == 0 || sh > (all == t0 ? t1 : t2) || d < 15 && pic != t0) worst++;
			}
			b.QueueFree(); await Frames(1); Check(worst == 0, $"tris: a cottage of {t0}, picture + shadow:{seen}");
		}
		// ---- viaducts: from 600 m on a simpler one that stands in the same place
		{
			var at = SidingSpots().flat; var net = W.Net; double cash0 = W.Money.Cash; int bt = RailSettings.BridgeType; string s = ""; bool ok = true;
			for (int k = 0; k <= 5; k++)
			{
				RailSettings.BridgeType = k; var sg = new Seg { Id = -5, X0 = at.X - 60, Z0 = at.Y, L = 120, Y0 = TrackGeo.Ground0(at.X, at.Y) + 14 }; sg.Spans = new List<Span> { new() { T0 = 5, T1 = 115, Type = 'b', Style = k } };
				int near = TrackView.StructTris(sg, net, false), far = TrackView.StructTris(sg, net, true); ok &= near > 500 && far > 60 && far < near * (k <= 1 || k == 3 ? 0.45f : 0.95f); s += $" {near}→{far}";
			}
			RailSettings.BridgeType = bt; Check(ok, $"tris: 110 m of bridge of each kind, near → far:{s}");
		}
		// ---- the sea: never hidden with a drop of it in view; hidden between the hills; coarser from high up
		{
			var rnd = new Random(4); int wrong = 0, truth = 0, hid = 0, none = 0; float sea = T.Sea ?? 0; var wet = new List<int>(); for (int i = 0; i < T.N * T.N; i += 3) if (T.H[i] < sea) wet.Add(i); float ty = MathF.Tan(Mathf.DegToRad(25)), tx = ty * 1.6f; (Vector3 p, Basis b)? dry = null;
			for (int n = 0; n < 300; n++)
			{
				float x = T.W * (0.1f + 0.8f * (float)rnd.NextDouble()), z = T.W * (0.1f + 0.8f * (float)rnd.NextDouble()), h = 15 + MathF.Pow((float)rnd.NextDouble(), 2) * 400; var p = new Vector3(x, MathF.Max(sea, T.SampleH(x, z)) + h, z); var b = Basis.FromEuler(new Vector3(-0.45f - (float)rnd.NextDouble() * 1.1f, (float)rnd.NextDouble() * 6.28f, 0)); bool see = false;
				foreach (int k in wet) { var q = new Vector3((k % T.N + 0.5f) * T.cs, sea, (k / T.N + 0.5f) * T.cs) - p; float a = -q.Dot(b.Z); if (a > 1 && MathF.Abs(q.Dot(b.X)) < a * tx && MathF.Abs(q.Dot(b.Y)) < a * ty) { see = true; break; } }
				bool inside = true; for (int k = 0; k < 4 && !see; k++) { var r = b * new Vector3((k & 1) == 0 ? -tx : tx, (k & 2) == 0 ? -ty : ty, -1); float t = r.Y > -0.02f ? 1e9f : (p.Y - sea) / -r.Y; var q = p + r * t; inside &= q.X > 0 && q.Z > 0 && q.X < T.W && q.Z < T.W; } if (!see && inside) none++;   // (past the edge of the map it is all sea)
				bool on = W.Water.SeaInView(p, b, new Vector2(tx, ty), 100000); if (see) truth++; if (see && !on) wrong++; if (!on) { hid++; dry ??= (p, b); }
			}
			Check(wrong == 0 && truth > 40 && none >= 10 && hid >= none * 0.6f, $"tris: 300 views: sea in {truth}, none at all in {none}, hidden in {hid}, wrongly in {wrong}");
			if (dry is { } d)
			{
				Cam.Goal = null; Cam.ProcessMode = ProcessModeEnum.Disabled; var g0 = Cam.GlobalTransform; Cam.GlobalTransform = new Transform3D(d.b, d.p - Origin.Shift); bool hidden = false; for (int i = 0; i < 200 && !hidden; i++) { W.Water.Update(d.p); hidden = !W.Water.SeaState.shown; }
				var up = d.p with { Y = sea + 900 }; Cam.GlobalTransform = new Transform3D(new Basis(Vector3.Right, -0.3f), up - Origin.Shift); W.Water.Update(up); var hi = W.Water.SeaState; var low = d.p with { Y = sea + 200 }; Cam.GlobalTransform = new Transform3D(new Basis(Vector3.Right, -0.1f), low - Origin.Shift); W.Water.Update(low); var lo = W.Water.SeaState;
				int F(float quad, float near) => WaterView.SeaGrid(quad, near).idx.Length / 3; int f1 = F(WaterView.SeaQuad, WaterView.SeaNear), f2 = F(5, 160); Cam.GlobalTransform = g0; Cam.ProcessMode = ProcessModeEnum.Inherit; await Frames(2);
				Check(hidden && hi == (true, true) && lo == (true, false) && f2 < f1 * 0.7f, $"tris: the sea is hidden between the hills {hidden}, coarser from 900 m ({f1} → {f2} triangles), fine again lower");
			}
		}
		// ---- the views
		{
			var budget = Budgets; string over = "", all = ""; int bare = 0, views = 0;
			foreach (var (name, at, dist, pitch, yaw) in FixedViews())
			{
				if (!await ViewAt(at, dist, pitch, yaw)) bare++; Detail.Step(Cam.World); Props.Update(Cam.World, 1, true); var c = CountTris(); long n = c.Values.Sum(q => q.pic + q.shadow) / 1000; views++; all += $" {name} {n}k"; if (Test_ShowTris) GD.Print($"tris {name}: {TrisLine()}");
				if (n > budget.GetValueOrDefault(name)) over += $" {name} ({string.Join(" ", c.OrderByDescending(q => q.Value.pic + q.Value.shadow).Take(3).Select(q => $"{q.Key} {(q.Value.pic + q.Value.shadow) / 1000}k"))})";
			}
			Check(over == "" && views >= 5 && bare == 0, $"tris: picture and shadows per view:{all}{(over != "" ? "; over the budget:" + over : "")}; {bare} with plants missing");
		}
		win.Size = size0; await Frames(2);
		Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = (ct, cd, cp, cy); await Frames(2);
	}
	static readonly bool Test_ShowTris = OS.GetCmdlineUserArgs().Contains("--tris");
	/// thousands of triangles (picture + shadows) a view of the self-test's world may ask for: a sixth above what they were on 22 Dec 2026
	static readonly Dictionary<string, long> Budgets = new() { ["village"] = 3020, ["harbour"] = 3230, ["forest"] = 3500, ["mountain"] = 800, ["plane"] = 615 };
}
