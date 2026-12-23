using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB1, the look under water: the scenario --build=under [--depth=10|60|130|220] [--at=wreck|bridge|top|above] [--hour=] [--wx=storm] [--look=up|down] (use --size=8192 --seed=7
// for all depths) and the self-test "under".
public partial class Main
{
	/// a place in the sea about this deep, the nearest to it; grown: of eighty such places the one with the most growing
	Vector2 SeaSpot(float depth, bool grown = false)
	{
		var T = World.T; int n = T.N, st = Math.Max(1, (int)(24 / T.cs)); var L = new List<(float s, Vector2 p)>();
		for (int j = st * 4; j < n - st * 4; j += st) for (int i = st * 4; i < n - st * 4; i += st)
			{
				int k = j * n + i; float d = T.Sea.Value - T.H[k], x = (i + 0.5f) * T.cs, z = (j + 0.5f) * T.cs; if (d < 3 || Math.Abs(d - depth) > Math.Max(3, depth * 0.15f) || Math.Min(Math.Min(x, z), Math.Min(T.W - x, T.W - z)) < 150 || T.Water[k * 4 + 3] <= 0 || MathF.Abs(T.Water[k * 4] - T.Sea.Value) > 0.5f) continue;
				L.Add((Math.Abs(d - depth) / depth, new Vector2(x, z)));
			}
		if (L.Count == 0) return new Vector2(T.W / 2, T.W / 2); L = L.OrderBy(q => q.s).ToList(); if (!grown) return L[0].p; int every = Math.Max(1, L.Count / 80);
		return L.Where((_, i) => i % every == 0).OrderBy(q => q.s * 3 - UnderView.Scatter(T, World.P.seed, q.p.X, q.p.Y).Select((c, a) => c.Length / 16 * (a == SeaPlants.Grass || a == SeaPlants.Rock ? 0.2f : 1)).Sum() / 60).First().p;
	}

	async System.Threading.Tasks.Task UnderScene()
	{
		var args = OS.GetCmdlineUserArgs(); string A(string n) => args.FirstOrDefault(q => q.StartsWith($"--{n}="))?[(n.Length + 3)..]; float depth = float.Parse(A("depth") ?? "10"); CloseBuild(); World.UnderView.AtOnce = true;
		if (A("hour") is { } h) Clock.TimeOfDay = float.Parse(h); if (A("wx") is { } wx) { World.Weather.SetNow(wx); World.Weather.AutoT = 1e9f; }
		var T = World.T; float sea = T.Sea.Value; var sp = SeaSpot(depth, depth < 45); float yaw = 0.8f, pitch = A("look") == "up" ? 0.95f : A("look") == "down" ? -0.6f : -0.05f, up = depth < 45 ? 3.2f : 4.5f;
		if (A("at") == "wreck") { var w = World.Coast.Wrecks.OrderBy(q => Math.Abs(sea - T.SampleH(q.X, q.Z) - depth)).First(); yaw = w.Rot + 0.9f; sp = new Vector2(w.X + MathF.Sin(yaw) * 26, w.Z + MathF.Cos(yaw) * 26); up = 6; pitch = -0.1f; }
		if (A("at") == "bridge") { RailSettings.BridgeType = int.Parse(A("kind") ?? "0"); var pc = new List<Piece> { new() { X0 = sp.X - 150, Z0 = sp.Y, H0 = 0, L = 300 } }; TrackGeo.ProfileGrade(pc, sea + 9, sea + 9, null, null); TrackGeo.Classify(pc); World.Net.AddPieces(null, pc); sp.Y += 26; yaw = 0.25f; up = Math.Max(4, depth - 14); pitch = -0.1f; }
		if (A("at") == "above") { Cam.Follow = null; Cam.Goal = null; Cam.Target = new Vector3(sp.X, sea, sp.Y); Cam.Dist = 150; Cam.Pitch = 0.5f; ui.ShowHud(true); await Frames(40); return; }
		if (A("at") == "top") { up = 1e4f; pitch = 0.12f; }
		Cam.Follow = null; Cam.Goal = null; Cam.Target = new Vector3(sp.X, sea, sp.Y); Cam.Dive(depth); float bed = T.SampleH(sp.X, sp.Y); Cam.PutEye(new Vector3(sp.X, Math.Min(bed + up, sea - 2), sp.Y), yaw, pitch); ui.ShowHud(true); await Frames(40);
		var U = World.UnderView; Log.Info($"under scene: {U.Depth:0.0} m deep over {sea - bed:0} m, sees {U.Sees:0} m, {U.Plants} plants of {U.PlantTris} triangles, drawn {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)} triangles");
	}

	async System.Threading.Tasks.Task TestUnder(Action<bool, string> Check)
	{
		if (World.Coast?.On != true) { Check(false, "under: no sea in the test world"); return; }
		var U = World.UnderView; var T = World.T; float sea = World.Coast.Level; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; var win = GetWindow(); var size0 = win.Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch, Cam.Follow, Cam.Goal); int sp0 = Clock.Speed; float tod0 = Clock.TimeOfDay; var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First();
		win.Size = new Vector2I(1280, 800); Clock.Speed = 0; Clock.TimeOfDay = 12; Guide = false; Pad.Active = false; ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); Cam.Follow = null; Cam.Goal = null; await Frames(3); U.AtOnce = true; var spot = SeaSpot(14);
		void Over(float dist = 150) { Cam.ComeUp(); Cam.Goal = null; Cam.Follow = null; Cam.Target = new Vector3(spot.X, sea, spot.Y); Cam.Dist = dist; Cam.Pitch = 0.6f; Cam.Yaw = 1; }
		bool Key1(Key k) => ui.OnKey(new InputEventKey { Keycode = k, Pressed = true }); async System.Threading.Tasks.Task<bool> Until(Func<bool> c, double s = 4) { ulong t = Time.GetTicksMsec(); while (!c() && Time.GetTicksMsec() - t < s * 1000) await Frames(1); return c(); }
		Node3D[] land = { Props, World.VillagesView, World.StationsView, World.TrainsView, World.PeopleView, World.Grass, World.WildView, World.FarmView, World.Clouds, World.WeatherView };
		// a new player: the button is there close over the sea only; down with it, U and X, up with it, U, X, Esc and B; the view from before is back
		{
			Over(900); await Frames(3); bool far = await Until(() => !ui.DivePill.Visible); Over(); bool near = await Until(() => ui.DivePill.Visible) && ui.DivePill.Text.EndsWith("U"); var bad = new List<string>();
			foreach (var (n, down, up) in new (string, Action, Action)[] { ("button", () => ui.DivePill.EmitSignal(BaseButton.SignalName.Pressed), () => ui.UpButton.EmitSignal(BaseButton.SignalName.Pressed)), ("U/U", () => Key1(Key.U), () => Key1(Key.U)), ("X/X", () => pd.Press(JoyButton.X), () => pd.Press(JoyButton.X)), ("U/Esc", () => Key1(Key.U), () => Key1(Key.Escape)), ("U/B", () => Key1(Key.U), () => pd.Press(JoyButton.B)) })
			{
				Over(); await Frames(2); down(); await Frames(3); bool d = Cam.Under && U.On && await Until(() => ui.UnderSays?.Contains("m deep") == true); up(); await Frames(3); if (!d || Cam.Under || U.On || ui.SheetOpen || MathF.Abs(Cam.Dist - 150) > 0.01f || MathF.Abs(Cam.Pitch - 0.6f) > 0.01f || Cam.World.Y < sea) bad.Add(n + (d ? " up" : " down"));
			}
			Over(); var v = World.Villages.List.OrderByDescending(q => T.SampleH(q.X, q.Z)).First(); Cam.Target = new Vector3(v.X, 0, v.Z); Key1(Key.U); await Frames(2); bool dry = !Cam.Under || new Vector2(Cam.Eye.X - v.X, Cam.Eye.Z - v.Z).Length() < 230;
			Check(far && near && bad.Count == 0 && dry, $"under: the button shows close over the sea ({near}), not from afar ({far}); down and up with it, U, X, Esc and B{(bad.Count > 0 ? ": NOT " + string.Join(", ", bad) : "")}; no diving on land ({dry})");
		}
		// what is drawn: land and plants are off and back as they were; the haze closes before the far plane; darker with depth; the lamp only in the dark
		{
			World.Grass.Visible = false; Over(); await Frames(3); var was = land.Select(q => q.Visible).ToArray(); bool sh = Sky.Sun.ShadowEnabled; float sun = Sky.Sun.LightEnergy, farP = Cam.Far; Cam.Dive(); await Frames(3); bool off = land.All(q => !q.Visible), shut = Cam.Far > U.Sees && Cam.Far < 130; float sun2 = Sky.Sun.LightEnergy; Cam.ComeUp(); await Frames(3);
			bool back = land.Select(q => q.Visible).SequenceEqual(was) && Sky.Sun.ShadowEnabled == sh && Math.Abs(Sky.Sun.LightEnergy - sun) < 0.02f && Cam.Far == farP && Sky.Env.Environment.BackgroundMode == Godot.Environment.BGMode.Sky; World.Grass.Visible = true;
			bool dims = Enumerable.Range(0, 24).All(i => UnderView.Light(i * 10) > UnderView.Light(i * 10 + 10) && UnderView.See(i * 10) >= UnderView.See(i * 10 + 10) - 0.01f) && UnderView.See(5) > 60 && UnderView.See(230) >= 38;
			Check(off && back && shut && sun2 < sun && dims, $"under: land, plants, villages and clouds are not drawn ({off}) and all of it comes back ({back}); the view ends just past the haze ({shut}); it gets darker with depth ({dims})");
		}
		// swimming: 60 seconds of random strokes from several places never end in the ground, over the waves or on land
		{
			var rnd = new Random(3); int inGround = 0, over = 0, dryN = 0; float went = 0; foreach (float dep in new[] { 6f, 14f, 30f })
			{
				Over(); var q = SeaSpot(dep); Cam.Target = new Vector3(q.X, sea, q.Y); if (!Cam.Dive()) continue; var a = Cam.Eye; Vector2 dir = Vector2.One;
				for (int i = 0; i < 300; i++) { if (i % 25 == 0) { dir = new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.3f) * 400; Cam.TurnBy(new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 500); } Cam.PanBy(dir); Cam.Dist *= 1 + ((float)rnd.NextDouble() - 0.5f) * 0.2f; await Frames(1); var e = Cam.Eye; went += (e - a).Length(); a = e; if (e.Y < T.SampleH(e.X, e.Z) + 1) inGround++; if (Cam.Sea(e.X, e.Z) is not float s) dryN++; else if (e.Y > s - 1) over++; }
				Cam.ComeUp();
			}
			Check(inGround == 0 && over == 0 && dryN == 0 && went > 200, $"under: 900 strokes ({went:0} m) never in the ground ({inGround}), through the waves ({over}) or on land ({dryN})");
		}
		// plants: the same place grows the same, each stands on the floor where its kind lives; kelp ends below the waves; the triangles fit
		{
			bool same = true, right = true; int most = 0, all = 0; foreach (float dep in new[] { 8f, 14f, 30f })
			{
				var q = SeaSpot(dep); var a = UnderView.Scatter(T, World.P.seed, q.X, q.Y); var b = UnderView.Scatter(T, World.P.seed, q.X, q.Y); same &= a.Zip(b).All(w => w.First.SequenceEqual(w.Second)); int tr = 0;
				for (int k = 0; k < a.Length; k++) for (int o = 0; o < a[k].Length; o += 16) { float x = a[k][o + 3], y = a[k][o + 7], z = a[k][o + 11], h = a[k][o + 5], g = T.SampleH(x, z), d = T.Sea.Value - g; all++; tr += SeaPlants.Tris[k]; if (d < 2.4f || y > g || y < g - 3 || k == SeaPlants.Kelp && y + h > T.Sea.Value - 1 || k == SeaPlants.Lantern && d < 80) right = false; } most = Math.Max(most, tr);
			}
			Check(same && right && all > 60 && most < 250000, $"under: {all} plants and rocks at three places, always the same ({same}), on the floor where they belong ({right}), at most {most / 1000}k triangles");
		}
		// saved down there: the save has the view from above; a train, the map or a boat takes the view up
		{
			Over(); Cam.Dive(); await Frames(2); var d = Capture(); bool save = MathF.Abs(d.Camera[3] - 150) < 0.01f && MathF.Abs(d.Camera[5] - 0.6f) < 0.01f; Cam.Goal = new Vector3(T.W / 2, 0, T.W / 2); await Frames(2); bool goal = !Cam.Under; Over(); Cam.Dive(); await Frames(2); OpenBuild(); bool build = await Until(() => !Cam.Under); CloseBuild();
			Over(); Cam.Dive(); await Frames(2); bool sound = AudioServer.GetBusEffectCount(0) > 0; Cam.ComeUp(); await Frames(3); sound &= AudioServer.GetBusEffectCount(0) == 0; Check(save && goal && build && sound, $"under: a save keeps the view from above ({save}); going somewhere ({goal}) or building ({build}) comes up; sounds are muffled only down there ({sound})");
		}
		Cam.ComeUp(); await Frames(2); U.AtOnce = false; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch, Cam.Follow, Cam.Goal) = cam0; Clock.Speed = sp0; Clock.TimeOfDay = tod0; win.Size = size0; Pad.Active = pad0; Guide = guide0; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
