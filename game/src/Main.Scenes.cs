using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// The picture scenarios (--build=<kind>): a world set up to show one feature, for --shot pictures and dev reports.
public partial class Main
{
	/// the place on the sea shore with the most ground close to sea level round it (at least a fifth of it wet, a fifth dry)
	(float x, float z, float flat) FlatShore()
	{
		var T = World.T; float sl = T.Sea.Value; (float, float, float) best = (T.W / 2, T.W / 2, 0); int R = (int)MathF.Ceiling(60 / T.cs);
		for (int j = R + 4; j < T.N - R - 4; j += 2) for (int i = R + 4; i < T.N - R - 4; i += 2)
			{
				if (MathF.Abs(T.H[j * T.N + i] - sl) > 0.6f) continue; int n = 0, flat = 0, wet = 0;
				for (int b = -R; b <= R; b++) for (int a = -R; a <= R; a++) { float h = T.H[(j + b) * T.N + i + a] - sl; n++; if (MathF.Abs(h) < 0.6f) flat++; if (h < 0) wet++; }
				if (wet < n / 5 || wet > n * 4 / 5) continue; if (flat / (float)n > best.Item3) best = ((i + 0.5f) * T.cs, (j + 0.5f) * T.cs, flat / (float)n);
			}
		return best;
	}

	/// where the river with the most water flows into the sea
	(float x, float z, float flow)? Mouth()
	{
		var T = World.T; float sl = T.Sea.Value; int n = T.N; (float, float, float)? best = null; bool Sea(int k) => T.Water[k * 4 + 3] > 0 && MathF.Abs(T.Water[k * 4] - sl) < 0.6f;
		for (int j = 6; j < n - 6; j++) for (int i = 6; i < n - 6; i++)
			{
				int k = j * n + i; if (T.Water[k * 4 + 3] <= 0 || Sea(k) || T.TideShare(k) < 0.5f || !(Sea(k - 1) || Sea(k + 1) || Sea(k - n) || Sea(k + n))) continue;
				float f = 0; for (int b = -3; b <= 3; b++) for (int a = -3; a <= 3; a++) { int m = k + b * n + a; if (T.Water[m * 4 + 3] > 0 && !Sea(m)) f += new Vector2(T.Water[m * 4 + 1], T.Water[m * 4 + 2]).Length(); }
				if (best == null || f > best.Value.Item3) best = ((i + 0.5f) * T.cs, (j + 0.5f) * T.cs, f);
			}
		return best;
	}

	/// for a station with its own siding: the flattest place on land away from track, a steep one, and open water
	(Vector2 flat, Vector2 steep, Vector2 wet) SidingSpots()
	{
		var T = World.T; Vector2 a = default, b = default, w = default; float best = 1e9f, sb = 1e9f;
		for (float x = 300; x < T.W - 300; x += 60) for (float z = 300; z < T.W - 300; z += 60)
		{
			float lo = 1e9f, hi = -1e9f; bool wet = false, dry = false; for (int i = 0; i < 24; i++) { float r = 15 + i % 3 * 15, an = i * Mathf.Tau / 8, px = x + MathF.Cos(an) * r, pz = z + MathF.Sin(an) * r, g = TrackGeo.Ground0(px, pz); lo = Math.Min(lo, g); hi = Math.Max(hi, g); if (TrackGeo.Water0(px, pz).presence > 0 || g < (T.Sea ?? -1e9f) + 2) wet = true; else dry = true; }
			if (!dry) { w = new Vector2(x, z); continue; } if (wet || World.Net.NearestOnTrack(x, z, 200) != null) continue;
			if (hi - lo < best) { best = hi - lo; a = new Vector2(x, z); } if (MathF.Abs(hi - lo - 60) < sb) { sb = MathF.Abs(hi - lo - 60); b = new Vector2(x, z); }
		}
		return (a, b, w);
	}

	/// a route by tunnel through a mountain that comes out very expensive, and the cheaper way looked up
	async System.Threading.Tasks.Task<bool> DearRoute()
	{
		var b = Builder; var T = World.T; var R = new Random(5); bool Dry(float x, float z) => x > 200 && z > 200 && x < T.W - 200 && z < T.W - 200 && TrackGeo.Water0(x, z).presence <= 0 && TrackGeo.Ground0(x, z) > (T.Sea ?? 0) + 4;
		// ends with the highest land between them, low themselves
		var c = new List<(float s, Vector2 a, Vector2 e)>();
		for (int i = 0; i < 6000; i++)
		{
			float x = (float)R.NextDouble() * T.W, z = (float)R.NextDouble() * T.W, an = (float)R.NextDouble() * Mathf.Tau, l = 1000 + (float)R.NextDouble() * 700; var p = new Vector2(x, z); var q = p + new Vector2(MathF.Cos(an), MathF.Sin(an)) * l; if (!Dry(p.X, p.Y) || !Dry(q.X, q.Y)) continue;
			float ga = TrackGeo.Ground0(p.X, p.Y), gb = TrackGeo.Ground0(q.X, q.Y), mid = 0; for (int k = 1; k < 10; k++) { var m = p.Lerp(q, k / 10f); mid += TrackGeo.Ground0(m.X, m.Y) / 9; } if (MathF.Abs(ga - gb) > l * 0.02f) continue; c.Add((mid - Math.Max(ga, gb), p, q));
		}
		foreach (var (s, p, q) in c.OrderByDescending(v => v.s).Take(6))
		{
			b.SetTool(BuildTool.Mode.Route); b.SetPrefer(Route.Prefer.Tunnel); Route.End E(Vector2 v) => new() { X = v.X, Z = v.Y, Y = TrackGeo.Ground0(v.X, v.Y) + TrackGeo.FormationDrop };
			b.RtA = E(p); b.RtB = E(q); b.RunRoute(); ulong t0 = Time.GetTicksMsec(); while (b.Busy && Time.GetTicksMsec() - t0 < 15000) await Frames(1);
			if (b.Plan?.Ok != true || !BuildTool.Dear(b.Plan)) { b.RouteClear(); continue; }
			while (b.DearLooking && Time.GetTicksMsec() - t0 < 60000) await Frames(1); return !b.DearLooking;
		}
		return false;
	}

	async System.Threading.Tasks.Task BuildScenario(string kind)
	{
		ui.Visible = true; ShowHudForShot(); await Frames(3);
		if (kind == "clouds") { await CloudPictures(OS.GetCmdlineUserArgs().First(a => a.StartsWith("--sky="))[6..]); return; }
		if (kind == "webmodels")
		{
			// the web version's models (tools/export-models.js) in two rows on the ground in front of the camera: buildings behind, vehicles in front
			var c = Cam.Target; var holder = new Node3D { Name = "WebModelsShow" }; World.AddChild(holder);
			Props.RemoveWhere(new Rect2(c.X - 110, c.Z - 50, 220, 80), _ => true);
			string[] bld = { "cottage", "shop", "farmhouse", "tavern", "church", "station" }, veh = { "loco01", "tender01", "coachRed", "coachGreen", "hopper", "plane_body", "heli_body" };
			int placed = 0, tris = 0;
			void Put(Node3D n, float x, float z) { if (n == null) return; float y = TrackGeo.Ground0(c.X + x, c.Z + z); n.Position = new Vector3(c.X + x, y, c.Z + z); holder.AddChild(n); placed++; }
			for (int i = 0; i < bld.Length; i++) { Put(WebModels.Building(bld[i], Transform3D.Identity, 0.3f + 0.1f * i), (i - 2.5f) * 26, -22); tris += WebModels.Get(bld[i] + "@0")?.Tris ?? 0; }
			float vx = -48;
			foreach (var v in veh) { var m = WebModels.Get(v); if (m == null) continue; float w = m.Box.Size.X; Put(WebModels.Place(v, Transform3D.Identity, new Color(0, 0.0f, 0.6f, 0)), vx + w / 2 - m.Box.GetCenter().X, 4); vx += w + 3; tris += m.Tris; }
			Log.Info($"web models: {placed} placed, {tris} triangles at full detail");
			await Frames(30); return;
		}
		if (kind == "water" || kind == "sea")
		{
			// water close up, like the web's reference pictures: low over the deepest lake water (or the sea), looking across it
			var T = World.T; Vector3 best = default; float bd = -1;
			for (int j = 8; j < T.N - 8; j += 4) for (int i = 8; i < T.N - 8; i += 4)
			{
				float x = (i + 0.5f) * T.cs, z = (j + 0.5f) * T.cs; var w = T.SampleWater(x, z); if (w.presence <= 0) continue;
				bool sea = T.Sea is float sl && MathF.Abs(w.surface - sl) < 0.5f; if (sea != (kind == "sea")) continue;
				float dep = w.surface - T.SampleH(x, z); if (dep > bd) { bd = dep; best = new Vector3(x, w.surface, z); }
			}
			if (bd < 0) { Log.Warn($"{kind} scenario: no such water"); return; }
			Cam.Follow = null; Cam.Target = best; Cam.Dist = 40; Cam.Pitch = 0.15f; Log.Info($"{kind} scenario: {bd:0.0} m deep at {best}");
			await Frames(30); return;
		}
		if (kind == "tide")
		{
			// the tide: --tide=-1|0|1, --view=beach (the flattest shore), harbour or mouth (where the widest river meets the sea)
			var T = World.T; var CO = World.Coast; if (T.Sea is not float sl) { Log.Warn("tide scenario: no sea"); return; }
			string view = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--view="))?[7..] ?? "harbour"; Vector3 at = default; Cam.Follow = null; Cam.Dist = 70; Cam.Pitch = 0.45f;
			if (view == "harbour" && CO.H.Count > 0) { var h = CO.H[0]; at = new Vector3(h.X + MathF.Cos(h.Rot) * 16, sl, h.Z + MathF.Sin(h.Rot) * 16); Cam.Dist = 46; Cam.Pitch = 0.3f; Cam.Yaw = -h.Rot + 0.75f; }
			else
			{
				if (view == "mouth") { if (Mouth() is not { } m) { Log.Warn("tide scenario: no river mouth"); return; } at = new Vector3(m.x, sl, m.z); Cam.Dist = 150; }
				else { var s = FlatShore(); at = new Vector3(s.x, sl, s.z); }
				Vector2 toSea = Vector2.Zero; for (int q = 0; q < 24; q++) { var d = Vector2.FromAngle(q / 24f * MathF.Tau); foreach (float r in new[] { 60f, 120f, 200f }) toSea += d * Math.Clamp(sl - T.SampleH(at.X + d.X * r, at.Z + d.Y * r), -4, 4); }
				Cam.Yaw = MathF.Atan2(-toSea.X, -toSea.Y) + (view == "mouth" ? 0 : 0.6f);
			}
			Cam.Target = at; await Frames(3); foreach (var bo in CO.H.SelectMany(h => h.Boats)) World.Fishing.Of(bo).Py = float.NaN; for (int i = 0; i < 60; i++) World.Fishing.Step(0.05f, at);   // (the clock stands still: the boats settle on this water)
			if (OS.GetCmdlineUserArgs().Contains("--ebb")) { Coast.TideFixed = -1; Clock.Speed = 1; await Frames(2); Log.Info("tide scenario: the water falls"); return; }   // for --frames: from here to low water in some seconds
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"tide scenario: {view} at {at}, water {CO.Tide:+0.00;-0.00;0} m, {Coast.TideText(Clock.TimeOfDay)}"); return;
		}
		if (kind == "flatshore")
		{
			// the flattest sea shore of the world, where a small wave moves the waterline far (tides, swash, the water mesh against the ground)
			var T = World.T; if (T.Sea is not float sl) { Log.Warn("flatshore scenario: no sea"); return; }
			var s = FlatShore(); Vector3 at = new(s.x, sl, s.z); Vector2 toSea = Vector2.Zero;
			for (int q = 0; q < 24; q++) { var d = Vector2.FromAngle(q / 24f * MathF.Tau); foreach (float r in new[] { 60f, 120f, 200f }) toSea += d * Math.Clamp(sl - T.SampleH(at.X + d.X * r, at.Z + d.Y * r), -4, 4); }
			Cam.Follow = null; Cam.Target = at; Cam.Dist = 90; Cam.Pitch = 0.45f; Cam.Yaw = MathF.Atan2(-toSea.X, -toSea.Y); Log.Info($"flatshore scenario: {at}, {s.flat * 100:0.0} % of the ground within 60 m lies under 0.6 m from sea level; nearly level coast {WorldGen.FlatCoast(T):P1}");
			await Frames(30); return;
		}
		if (kind == "fire")
		{
			// a forest fire burning for a while, the CL-415 flying toward it, seen from beside it
			ui.Visible = true; ui.Fly(Plane.CL415); var PL = World.Plane; var f = World.Fires.Start(null); if (f == null) { Log.Warn("fire scenario: no wood"); return; }
			for (int i = 0; i < 120; i++) World.Fires.Step(1);
			var dir = new Vector3(1, 0, 0.3f).Normalized(); PL.P = new Vector3(f.X, PL.Ground(f.X, f.Z) + 70, f.Z) - dir * 300; PL.Q = new Quaternion(Vector3.Up, -MathF.Atan2(dir.Z, dir.X)); PL.V = dir * 55; PL.Gear = 0; PL.GearPos = 0; PL.Thr = 0.7f; PL.WaterKg = 6137;
			ui.PlaneCamera("free"); Clock.Speed = 1; for (int i = 0; i < 3; i++) await Frames(10); Cam.Dist = 90; Cam.Pitch = 0.2f; Cam.Yaw = MathF.Atan2(dir.X, dir.Z) + 2.4f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"fire scenario: fire above {f.Place}, {f.Cells.Count} cells, strength {f.H:0.00}"); return;
		}
		if (kind == "rescue")
		{
			// a hiker mission: the helicopter hovering over the slope with the hook down, the smoke over the site
			World.Money.Cash += 200000; foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) if (World.Air.Build(v) == null) break;
			ui.Visible = true; ui.Fly(Plane.Heli); var PL = World.Plane; var RS = World.Rescue; var pd = PL.Pad(PL.P); if (pd == null) { Log.Warn("rescue scenario: no helipad"); return; }
			var pv = new Vector3(pd.Value.x, World.T.SampleH(pd.Value.x, pd.Value.z), pd.Value.z); var hk = RS.Offer(pv).FirstOrDefault(m => m.Type == "hiker"); if (hk == null) { Log.Warn("rescue scenario: no hiker"); return; }
			RS.Accept(hk, pv, pd.Value.h); PL.RotorUp = 1; PL.Thr = 0.5f; PL.P = new Vector3(hk.X - 6, PL.Ground(hk.X, hk.Z) + 16, hk.Z); PL.V = Vector3.Zero; PL.AnDoor = 1; RS.WL = 10; RS.DoorLatched = true; Clock.Speed = 1;
			ui.PlaneCamera("free"); for (int i = 0; i < 4; i++) await Frames(10); Cam.Dist = 40; Cam.Pitch = 0.25f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"rescue scenario: {Rescue.Title(hk)}"); return;
		}
		if (kind == "heli")
		{
			// the rescue helicopter hovering 12 m up beside the chase camera
			ui.Visible = true; ui.Fly(Plane.Heli); var PL = World.Plane; PL.RotorUp = 1; PL.P += Vector3.Up * 12; PL.Thr = 0.5f; Clock.Speed = 1;
			for (int i = 0; i < 12; i++) await Frames(10);
			Log.Info($"heli scenario: {PL.P.Y - PL.Ground(PL.P.X, PL.P.Z):0} m up, crashed {PL.Crashed}"); return;
		}
		if (kind == "beaver")
		{
			// the Beaver on the water, taxiing, seen from the chase camera
			ui.Visible = true; ui.Fly(Plane.Beaver); var PL = World.Plane; PL.Thr = 0.3f; Clock.Speed = 1;
			for (int i = 0; i < 12; i++) await Frames(10);
			Log.Info($"beaver scenario: on the water {PL.OnWater}, {PL.Speed * 3.6f:0} km/h"); return;
		}
		if (kind == "airstrip")
		{
			// an airstrip built at a village, the Staggerwing on its runway, seen from the side
			World.Money.Cash += 200000; string err = "no village"; foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { err = World.Air.Build(v); if (err == null) break; }
			if (World.Air.List.Count == 0) { Log.Warn("airstrip scenario: " + err); return; }
			var s1 = World.Air.List[0]; ui.Visible = true; ui.Fly(); ui.PlaneCamera("free"); if (OS.GetCmdlineUserArgs().Contains("--top")) ui.Visible = false;
			Cam.Dist = 70; Cam.Pitch = 0.32f; Cam.Yaw = -s1.H + 2.2f; if (OS.GetCmdlineUserArgs().Contains("--top")) { Cam.Target = new Vector3(s1.X, s1.C, s1.Z); Cam.Dist = 700; Cam.Pitch = 1.3f; }
			await Frames(5);
			if (OS.GetCmdlineUserArgs().Contains("--sock") && World.AirView.FindChild("Sock", true, false) is Node3D sk) { ui.CloseSheet(); ui.Visible = false; ui.LeavePlane(); await Frames(5); Cam.Goal = null; Cam.Follow = null; GD.Print($"sock at {sk.GlobalPosition + Origin.Shift}, strip {s1.X:0} {s1.Z:0}"); Cam.Target = sk.GlobalPosition + Origin.Shift; Cam.Dist = 24; Cam.Pitch = 0.12f; }
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"airstrip scenario: strip {s1.N} at {s1.V?.Name}; view nodes {World.AirView.GetChildCount()}; ground at centre {World.T.SampleH(s1.X, s1.Z):0.00} vs line {s1.C:0.00}; ends {World.T.SampleH(s1.X + MathF.Cos(s1.H) * 280, s1.Z + MathF.Sin(s1.H) * 280):0.00}/{s1.C + s1.M * 280:0.00}"); return;
		}
		if (kind == "plane")
		{
			// the Staggerwing in the air over the land, the chase camera behind it, gear up
			World.Money.Cash += 400000; int ns = 0; foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) if (World.Air.Build(v) == null && ++ns == 3) break;   // some airstrips for the compass
			ui.Visible = true; ui.Fly(); var PL = World.Plane; if (PL.OnG > 0) { PL.P += Vector3.Up * 120; PL.V = PL.Q * new Vector3(55, 0, 0); }
			PL.Gear = 0; PL.Thr = 0.75f; Clock.Speed = 1; for (int i = 0; i < 10; i++) await Frames(10);
			Log.Info($"plane scenario: {PL.Speed * 3.6f:0} km/h, {PL.P.Y - PL.Ground(PL.P.X, PL.P.Z):0} m up, crashed {PL.Crashed}"); return;
		}
		if (kind == "boat" || kind == "sonar")
		{
			// at the helm of a fishing boat 150 m off its harbour, under way, the chase camera behind it
			var FI = World.Fishing; var hb = World.Coast.H.FirstOrDefault(); if (hb == null || FI == null) { Log.Warn("boat scenario: no harbour"); return; }
			if (kind == "sonar") { World.Store.Owned.Add("sonar"); FI.SonarOn = true; }   // the sonar fitted: point cloud in the water + the round screen
			ui.Visible = true; ui.TakeBoat(hb); var bt = FI.Drv; if (bt == null) return;
			var gr = FI.G.OrderBy(g => new Vector2(g.X - hb.X, g.Z - hb.Z).Length()).FirstOrDefault(); if (gr != null) { bt.X = gr.X; bt.Z = gr.Z; } bt.Hd = 0.5f; FI.Of(bt).V = 6; FI.InThr = 0.7f; Clock.Speed = 1;   // out on the fishing ground (open water)
			if (OS.GetCmdlineUserArgs().Contains("--boatfree")) { FI.InSteer = 0.5f; ui.HoldHelm = true; ui.Visible = false; ui.BoatCam("free"); }   // turning, the camera free (--cam=yaw,pitch,dist)
			if (OS.GetCmdlineUserArgs().Contains("--boatquay")) { bt.X = hb.X + MathF.Cos(hb.Rot) * 45; bt.Z = hb.Z + MathF.Sin(hb.Rot) * 45; bt.Hd = hb.Rot; FI.SetOrder(0); FI.Of(bt).V = 0; FI.Put(FI.Of(bt), "cod", 340, 30); FI.Put(FI.Of(bt), "herring", 40, 18); }   // back at the quay with fish
			if (OS.GetCmdlineUserArgs().Contains("--boatnet")) { bt.X = FI.Shoal(gr).X - 22; bt.Z = FI.Shoal(gr).Z - 14; var bs = FI.Of(bt); bs.V = 1.8f; FI.SetOrder(1); FI.NetButton(); FI.Put(bs, "mackerel", 150, 22); FI.Put(bs, "cod", 60, 30); bs.Net = 1; bs.Fill = 95; bs.Strain = 0.5f; bs.NetD = Math.Clamp((int)(FI.Shoal(gr).Y * 3), 0, 2); bs.NetY = Fishing.NetAt[bs.NetD]; }
			if (OS.GetCmdlineUserArgs().Contains("--boatcatch")) { bt.X = FI.Shoal(gr).X - 30; bt.Z = FI.Shoal(gr).Z - 18; var bs = FI.Of(bt); FI.SetOrder(1); bs.V = 1.8f; bs.NetSt = "haul"; bs.Net = 0.01f; bs.G = gr; bs.Fill = 150; }   // the haul landing on deck
			if (OS.GetCmdlineUserArgs().Contains("--boatbridge")) ui.BoatCam("bridge");
			for (int i = 0; i < 12; i++) await Frames(10);
			if (OS.GetCmdlineUserArgs().Contains("--boatprices")) ui.ShowMarket();
			if (OS.GetCmdlineUserArgs().Contains("--boatcatch")) { FI.Of(bt).DeckT = 3; Clock.Speed = 0; await Frames(4); }
			Log.Info($"boat scenario: {FI.Hud()}"); return;
		}
		if (kind == "fishmonster") { await SetupFishMonster(); return; }
		if (kind == "harbour" || kind == "lighthouse" || kind == "whale")
		{
			// the coast: a fishing harbour with its boats and gulls / a lighthouse (at night with --time=21: its beam) / whales and dolphins at sea
			var CO = World.Coast; Vector3 at; float dist = 60, pitch = 0.28f;
			if (kind == "harbour" && CO.H.Count > 0) { var h = CO.H[0]; at = new Vector3(h.X + MathF.Cos(h.Rot) * 14, World.T.Sea.Value, h.Z + MathF.Sin(h.Rot) * 14); }
			else if (kind == "lighthouse" && CO.L.Count > 0) { var l = CO.L[0]; at = new Vector3(l.X, l.Y + 8, l.Z); dist = 140; pitch = 0.18f; Cam.Yaw = -l.Rot + 2.2f; }
			else if (CO.Whales.Count > 0) { var w = CO.Whales[0]; w.St = "surface"; w.T = 30; w.Y = -0.85f; at = new Vector3(w.X, World.T.Sea.Value, w.Z); dist = 45; pitch = 0.22f; if (CO.Pods.Count > 0) { CO.Pods[0].X = w.X + 25; CO.Pods[0].Z = w.Z + 10; } }
			else { Log.Warn($"{kind} scenario: nothing on this coast"); return; }
			Cam.Follow = null; Cam.Target = at; Cam.Dist = dist; Cam.Pitch = pitch;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"{kind} scenario: {CO.L.Count} lighthouses, {CO.H.Count} harbours ({CO.H.Sum(h => h.Boats.Count)} boats), {CO.Gulls.Count} gulls, {CO.Whales.Count} whales, {World.CoastView.Drawn} drawn"); return;
		}
		if (kind == "goals") { await GoalsScene(); return; }
		if (kind == "map") { await MapScene(); return; }
		if (kind == "under") { await UnderScene(); return; }
		if (kind == "sub") { await SubScene(); return; }
		if (kind == "monster") { await MonsterScene(); return; } if (kind == "chart") { await ChartScene(); return; } if (kind == "ferry") { await FerryScene(); return; } if (kind == "contract") { await ContractScene(); return; }
		if (kind == "busy")
		{
			var (nt, km) = await BusyWorld(); Log.Info($"busy: {nt} trains, {km:0} km, {World.Net.Signals.Count} signals, {World.Net.Stations.Count} stations, {World.Villages.List.Count} villages with {World.Villages.Houses.Count(h => !h.Gone)} houses, {World.Villages.Building.Count} going up, {World.Coast?.H.Sum(h => h.Boats.Count)} boats"); return;
		}
		if (kind == "wild")
		{
			// a herd of deer at the edge of a wood (with a stag when there is one), seen from close by
			var WL = World.Wild; var a0 = WL.L.Where(q => q.K == "deer").OrderByDescending(q => q.Stag).FirstOrDefault() ?? WL.L.FirstOrDefault();
			if (a0 == null) { Log.Warn("wild scenario: no animals"); return; }
			Cam.Follow = null; Cam.Target = new Vector3(a0.Hx, World.T.SampleH(a0.Hx, a0.Hz) + 1, a0.Hz); Cam.Dist = 16; Cam.Pitch = 0.3f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"wild scenario: {WL.L.Count} animals, {WL.Flocks.Count} flocks, {World.WildView.Drawn} drawn"); return;
		}
		if (kind == "grass")
		{
			// low over the tall grass: the densest spot within 400 m of the biggest village, looking across it
			var v = World.Villages.List.OrderByDescending(q => q.Houses.Count).FirstOrDefault(); var c = v != null ? new Vector2(v.X, v.Z) : new Vector2(World.T.W / 2, World.T.W / 2);
			Vector2 best = c; float bd = -1; var rng = new Random(5);
			for (int i = 0; i < 4000; i++) { var p = c + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 800; float d = World.Grass.Dens(p.X, p.Y); if (d > bd) { bd = d; best = p; } }
			Cam.Follow = null; Cam.Target = new Vector3(best.X, World.T.SampleH(best.X, best.Y) + 0.5f, best.Y); Cam.Dist = 9; Cam.Pitch = 0.16f;
			for (int i = 0; i < 6; i++) await Frames(10);
			Log.Info($"grass scenario: density {bd:0.00} at {best}, {World.Grass.Shown} tufts within {World.Grass.Radius:0} m"); return;
		}
		if (kind == "people")
		{
			// the biggest village's square close up with its people out (strollers, a few minutes of game time) and its lamps;
			// with --time=20.6 at dusk: lamps and windows lit
			var VL = World.Villages; var v = VL.List.OrderByDescending(q => q.Houses.Count).FirstOrDefault();
			if (v == null) { Log.Warn("people scenario: no villages"); return; }
			var c = v.Plaza is Vector3 pz ? new Vector2(pz.X, pz.Y) : new Vector2(v.X, v.Z);
			World.People.Night = () => 0; for (int i = 0; i < 1500; i++) World.People.Step(0.1f); World.People.Night = () => Sky.Night;
			Cam.Follow = null; Cam.Target = new Vector3(c.X, World.T.SampleH(c.X, c.Y), c.Y); Cam.Dist = 55; Cam.Pitch = 0.42f;
			Log.Info($"people scenario: {v.Name}, {World.People.Count(WState.Stroll)} strolling, {World.VillagesView.LampCount} lamps");
			Clock.Speed = 1; await Frames(40); Log.Info($"people scenario: {World.PeopleView.Drawn} figures drawn, {World.Grass?.Shown} grass tufts within {World.Grass?.Radius:0} m"); return;
		}
		if (kind == "farm")
		{
			// the farm (or with --site=sawmill the sawmill) bought for the biggest village, seen at an angle from above
			bool saw = OS.GetCmdlineUserArgs().Contains("--site=sawmill"); var FA = World.Farms; string err = "no village"; Farms.Site s1 = null;
			foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { v.Level = Math.Max(v.Level, 1); v.Trans = Math.Max(v.Trans, 100); err = FA.Build(v, saw ? "sawmill" : "farm"); if (err == null) { s1 = FA.Sites[^1]; break; } }
			if (s1 == null) { Log.Warn("farm scenario: " + err); return; }
			Cam.Follow = null; Cam.Target = new Vector3(s1.X, s1.Y, s1.Z); Cam.Dist = 75; Cam.Pitch = 0.5f; Cam.Yaw = s1.Rot + 0.8f; Clock.Speed = 0;
			for (int i = 0; i < 4; i++) await Frames(10);
			Log.Info($"farm scenario: {s1.Kind} for {s1.V.Name} at {s1.X:0},{s1.Z:0}; {FA.Fields.Count} fields, {FA.Animals.Count} animals"); return;
		}
		if (kind == "village")
		{
			// the biggest village from above at an angle, with houses going up (growth points given, a few minutes of game time)
			var VL = World.Villages; var v = VL.List.OrderByDescending(q => q.Houses.Count).FirstOrDefault();
			if (v == null) { Log.Warn("village scenario: no villages"); return; }
			VL.AddGrowth(v, 140); for (int i = 0; i < 1200; i++) VL.Step(0.1);
			Cam.Follow = null; Cam.Target = new Vector3(v.X, World.T.SampleH(v.X, v.Z), v.Z); Cam.Dist = 150; Cam.Pitch = 0.55f;
			Log.Info($"village scenario: {v.Name} ({v.Plan}), {v.Houses.Count(h => !h.Gone)} houses, {VL.Building.Count} building sites, level {v.Level}");
			Clock.Speed = 0; await Frames(30); return;
		}
		OpenBuild(); var b = Builder; var mid = GetViewport().GetVisibleRect().Size / 2;
		b.ToggleNewLine(); b.Tap(mid);
		foreach (var d in new[] { 0, 1, 1, 0, -1, 0 }) { b.SetDir(d); b.Confirm(); }
		b.SetDir(-2);
		if (kind == "draw")
		{
			b.SetTool(BuildTool.Mode.Draw);
			var e = World.Net.FreeEnds().OrderBy(n => n.Id).Last(); var pts = new List<Vector2>(); var p = new Vector2(e.X, e.Z); float h = e.H;
			for (int i = 0; i < 90; i++) { h += MathF.Sin(i * 0.07f) * 0.035f; p += new Vector2(MathF.Cos(h), MathF.Sin(h)) * 4; pts.Add(p); }
			b.TestStroke(pts, e);
		}
		else if (kind == "lastpiece")
		{
			// the mouse on a gold ring: the last piece is red, Backspace takes it up (T2). --taken: after two presses
			var v = World.Villages.List.OrderBy(q => { float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 8, r = 120 + i % 3 * 130, g = TrackGeo.Ground0(q.X + MathF.Cos(a) * r, q.Z + MathF.Sin(a) * r); lo = Math.Min(lo, g); hi = Math.Max(hi, g); } return hi - lo; }).First();   // gentle land
			var bs = new BuildStart { X = v.X - 150, Z = v.Z + 60, H = 1.2f }; bs.Y = TrackGeo.Ground0(bs.X, bs.Z) + TrackGeo.FormationDrop; TNode e = null;
			for (int i = 0; i < 5; i++) { var pl = Planner.Pieces(World.Net, bs, i > 1 ? -2 : 0, 40, ProfileMode.Follow, 0); e = World.Net.AddPieces(e, pl.Pieces); bs = BuildStart.Of(e); }
			b.SetTool(BuildTool.Mode.Pieces); b.Cur = null; b.Refresh(); Pad.Active = false; Cam.Goal = null; Cam.Dist = 190; Cam.Pitch = 0.7f; for (int i = 0; i < 3; i++) { Cam.Target = b.CentreOn(e); await Frames(4); }
			b._UnhandledInput(new InputEventMouseMotion { Position = Cam.Unproject(new Vector3(e.X, e.Y, e.Z)) }); await Frames(3);
			if (OS.GetCmdlineUserArgs().Contains("--taken")) { b.TakeLast(); b.TakeLast(); await Frames(3); }
			Log.Info($"last piece: {b.LastHint}");
		}
		else if (kind == "museum")
		{
			// SUB4: the sea museum in a harbour village: --view=far|close|hall|sheet|village|night, --finds=n (24), --all: the rest in your store, --before: the place without it
			b.Close(); var opt = OS.GetCmdlineUserArgs(); string view = opt.FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "far"; int n = int.Parse(opt.FirstOrDefault(q => q.StartsWith("--finds="))?[8..] ?? "24"); World.Store.Owned.Add("sub"); World.Money.Free = false; World.Money.Check(World.Net, World.Trains); World.Money.Loan = 0; World.Money.Cash = 400000; var MU = World.Museum; string err = "no harbour village"; Village v = null;
			foreach (var q in MU.Offers.OrderByDescending(q => q.Houses.Count)) { err = MU.Build(q); if (err == null) { v = q; break; } } if (v == null) { Log.Warn("museum scenario: " + err); return; }
			foreach (var f in Museum.All) World.Dive.Stock.Add(f.Id); foreach (var f in Museum.All.Take(n)) MU.Give(f.Id); foreach (var f in Museum.All.Skip(n + (opt.Contains("--all") ? 24 : 3))) World.Dive.Stock.Remove(f.Id); MU.Came(11, 0); var s = MU.Site; Log.Info($"museum scenario: {v.Name}, {new Vector2(s.X - v.X, s.Z - v.Z).Length():0} m from the square, {MU.Shown.Count} on show"); if (opt.Contains("--before")) World.Farms.Sites.Remove(s);
			if (view == "night") Clock.TimeOfDay = 22; float cy = -s.Rot + MathF.PI; Vector3 At(float u, float up, float w) => new(s.X + MathF.Cos(s.Rot) * u - MathF.Sin(s.Rot) * w, s.Y + up, s.Z + MathF.Sin(s.Rot) * u + MathF.Cos(s.Rot) * w); Cam.Goal = null; Cam.Follow = null;
			(Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = view switch { "close" => (At(-6, 1.2f, -5), 11, 0.42f, cy + 0.5f), "hall" => (At(0, 4, 2), 34, 0.2f, cy + 0.35f), "far" => (At(0, 0, 0), 150, 0.55f, cy + 0.6f), _ => (At(0, 1, -2), 52, 0.6f, cy + 0.45f) };
			if (view is "sheet" or "village") { ui.Visible = true; ui.Rebuild(); if (view == "sheet") ui.ShowMuseum(); else ui.ShowVillage(v); }
			if (view is not ("sheet" or "village")) { Clock.Speed = 1; await Frames(20); }
		}
		else if (kind == "motors") { b.Close(); await HearMotors(OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--record="))?[9..]); }   // the motors of boats and aircraft (13G)
		else if (kind == "journey") { b.Close(); await Journey(OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--record="))?[9..]); }   // the sounds of a train from station to station, into a file (Main.Journey.cs)
		else if (kind is "steam" or "derail" or "loco-green")
		{
			// steam: starting off with the drain cocks open and the whistle blowing (R5; --before: without); derail: a train that took a curve too fast (R2)
			b.Close(); var opt = OS.GetCmdlineUserArgs(); var at = SidingSpots().flat; var n = World.Net; World.Money.Cash = 3e5; bool steam = kind != "derail"; if (kind == "loco-green" && opt.Any(q => q.StartsWith("--view="))) opt = opt.Append("--before").ToArray(); float X = at.X - 60, Z = at.Y + 40, y = 0; for (int i = 0; i < 24; i++) y = Math.Max(y, TrackGeo.Ground0(X + i * 8, Z)); y += TrackGeo.FormationDrop;
			var p0 = new Piece { X0 = X, Z0 = Z, L = 100, Y0 = y, Y1 = y }; var e0 = TrackGeo.Point(p0, 100); n.AddPieces(null, new List<Piece> { p0, new() { X0 = e0.x, Z0 = e0.z, K = steam ? 0 : 1 / 90f, L = 110, Y0 = y, Y1 = y } }); await Frames(10);
			if (kind == "loco-green") World.Store.Owned.Add(Store.Green.Id); var tr = World.Trains.Add(new Vector3(X + 70, y, Z), 2, false, null, kind == "loco-green" && !opt.Contains("--black") ? "green" : null); if (tr.Head.Dir * MathF.Cos(TrackGeo.Point(n.SegById(tr.Head.Sid), 0).h) < 0) tr.Rev = -1; await Frames(3);
			if (steam) { tr.Throttle = opt.Contains("--before") ? 0 : 0.5f; tr.Brake = opt.Contains("--before") ? 1 : 0; }
			var o = tr.Pose[0]; Cam.Goal = null; Cam.Target = o.Origin + o.Basis.X * 2 + Vector3.Up * 2; Cam.Dist = 26; Cam.Pitch = 0.28f; Cam.Yaw = MathF.Atan2(-o.Basis.Z.X, -o.Basis.Z.Z) - 0.75f;
			if (kind == "loco-green")
			{
				// SUB4/R1: --view=close|far|cab|card|new|get, --black: the other one in its place
				string view = opt.FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "side"; World.Money.Free = view != "get"; World.Money.Cash = 250000; World.Money.Loan = 0; Cam.Target = o.Origin + Vector3.Up * 2 - o.Basis.X * (view == "close" ? 1 : 6); Cam.Dist = view == "close" ? 15 : view == "far" ? 90 : 30; Cam.Pitch = view == "far" ? 0.4f : 0.2f; Cam.Yaw = MathF.Atan2(-o.Basis.Z.X, -o.Basis.Z.Z) + (view == "close" ? 0.5f : 0.35f);
				if (view == "run") { tr.Throttle = opt.Contains("--hard") ? 1 : 0.5f; tr.Brake = 0; tr.V = float.Parse(opt.FirstOrDefault(q => q.StartsWith("--kmh="))?[6..] ?? "0") / 3.6f; Cam.Follow = () => tr.Pose[0].Origin + Vector3.Up * 1.5f; Cam.Dist = 14; } if (view == "cab") ui.EnterCab(tr); if (view == "front") { Cam.Target = o.Origin + Vector3.Up * 2 + o.Basis.X * 4; Cam.Dist = 13; Cam.Pitch = 0.12f; Cam.Yaw = MathF.Atan2(o.Basis.X.X, o.Basis.X.Z) - 0.55f; } if (view == "goods" || opt.Contains("--goods")) { for (int k = 2; k < tr.Veh.Count; k++) tr.Veh.RemoveAt(k--); foreach (var (c, l) in new[] { ("produce", 0f), ("mail", 0f), ("wood", 20f), ("grain", 20f), ("wood", 9f), ("grain", 8f) }) { var w = Veh.Wagon(c); w.Load = l; tr.Veh.Add(w); } World.Trains.Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); int at0 = int.Parse(opt.FirstOrDefault(q => q.StartsWith("--at="))?[5..] ?? "0"); var g = tr.Pose[2 + at0]; Cam.Target = g.Origin + Vector3.Up * 2.2f - g.Basis.X * 5; Cam.Dist = 16; Cam.Pitch = opt.Contains("--top") ? 0.75f : 0.3f; Cam.Yaw += opt.Contains("--sun") ? 2.6f : 0; } if (view == "motion") { float deg = float.Parse(opt.FirstOrDefault(q => q.StartsWith("--turn="))?[7..] ?? "0", System.Globalization.CultureInfo.InvariantCulture); tr.Dist = tr.PrevDist = deg / 180 * MathF.PI * LocoKind.Of(tr).R; if (opt.Contains("--back")) tr.Rev = -1; Cam.Target = o.Origin + o.Basis.X * 1.4f + Vector3.Up * 2.6f; Cam.Dist = 9; Cam.Pitch = 0.05f; Cam.Yaw = MathF.Atan2(o.Basis.Z.X, o.Basis.Z.Z) + 0.12f; } if (view is "coach" or "gap") { if (opt.Contains("--royal")) World.Trains.MakeRoyal(tr); var q = tr.Pose[2]; Cam.Target = q.Origin + Vector3.Up * 2.6f + q.Basis.X * (view == "gap" ? 7.7f : 0); Cam.Dist = view == "gap" ? 9 : 14; Cam.Pitch = 0.16f; Cam.Yaw += opt.Contains("--sun") ? 2.4f : 0; } if (view == "zoom") { ui.Visible = false; Cam.Yaw += MathF.PI; Cam.Pitch = 0.12f; Cam.Target = o.Origin + Vector3.Up * 2 - o.Basis.X * 5; async void Borders() { for (int k = 0; ; k = (k + 1) % 6) { TrainView.Only = k / 2 + k % 2; Cam.Dist = 8 + TrainView.Border(k / 2); await Frames(8); } } Borders(); } if (view == "card") { ui.ShowCard(tr); ui.CardNode.FindChildren("*", "Button", true, false).OfType<Button>().First(q => q.Text == "Vehicles").EmitSignal(BaseButton.SignalName.Pressed); } if (view == "new") ui.ShowTrains(); if (view == "get") { World.Store.Owned.Remove(Store.Green.Id); ui.ShowGreen(ui.ShowTrains); }
			}
			if (!steam) { Trains.DerailOn = true; tr.V = 26 * tr.Rev; for (int i = 0; i < 200 && (tr.Derailed == 0 || tr.V != 0 || tr.DerailT < 1); i++) World.Trains.Step(0.1); o = tr.Pose[0]; Cam.Target = tr.Pose[1].Origin + Vector3.Up; Cam.Dist = 44; Cam.Pitch = 0.45f; Cam.Yaw += 0.2f; ui.ShowCard(tr); await Frames(4); Log.Info($"derail: {tr.Status}, side {tr.Derailed}"); }
			if (steam) { Clock.Speed = 1; await Frames(1); void Again() { if (!World.Trains.List.Contains(tr)) return; World.Trains.Blow(tr); GetTree().CreateTimer(1).Timeout += Again; } if (!opt.Contains("--before")) Again(); await Frames(OS.GetCmdlineUserArgs().Any(q => q.StartsWith("--frames")) ? 1 : 14); Log.Info($"steam: {World.TrainsView.SteamOf(tr)}, {tr.Kmh:0.0} km/h"); }
		}
		else if (kind == "guide")
		{
			// U2: the first steps card (--ui): --step=0 (join two villages, the camera on them) … 4 (done); --pad: with the pad's buttons
			b.Close(); int step = int.Parse(OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--step="))?[7..] ?? "0"); var n = World.Net; Pad.Active = OS.GetCmdlineUserArgs().Contains("--pad"); ui.Visible = true; Guide = true; ui.GuideSoon(); await Frames(5); if (ui.GuideVillages is not { } gp) return; ui.GuideShow();
			if (step > 0)
			{
				b.Open(); b.SetTool(BuildTool.Mode.Route); Route.End E(Village p, Village q) { var d = new Vector2(q.X - p.X, q.Z - p.Z).Normalized() * (p.R + 30); return new() { X = p.X + d.X, Z = p.Z + d.Y, Y = TrackGeo.Ground0(p.X + d.X, p.Z + d.Y) + 0.6f }; }
				World.Money.Cash = 5e7; b.RtA = E(gp.a, gp.b); b.RtB = E(gp.b, gp.a); b.RunRoute(); while (b.Busy) await Frames(1); b.Confirm(); await Frames(20); b.Close(); ui.ShowBuild(null); World.Money.Cash = 3e5;
			}
			if (step > 1) foreach (var v in new[] { gp.a, gp.b }) { float D(Seg q) { var m = TrackGeo.Point(q, q.L / 2); return new Vector2(m.x - v.X, m.z - v.Z).Length(); } var sg = n.Segs.Where(q => q.L > 60 && D(q) < 400).OrderBy(D).FirstOrDefault(); if (sg != null) n.PlaceStation(new Station { Seg = sg.Id, T = sg.L / 2, Len = 60 }); }
			if (step > 2) { var tr = World.Trains.Add(new Vector3(gp.a.X, 0, gp.a.Z), 2); if (step > 3 && tr != null) tr.Earned = 100; }
			ui.GuideSoon(); await Frames(10); Log.Info($"guide: step {ui.GuideStep}, {n.Segs.Count} pieces");
		}
		else if (kind == "aim")
		{
			// what A would take under the Deck's crosshair (F1): --tool=signal|remove|station|junction|route; --even: a drawn line with one even grade, --ground: along the ground (T6)
			var opt = OS.GetCmdlineUserArgs(); string tool = opt.FirstOrDefault(q => q.StartsWith("--tool="))?[7..] ?? "signal"; var at = SidingSpots().flat; var n = World.Net; World.Money.Cash = 3e5;
			var bs = new BuildStart { X = at.X - 90, Z = at.Y + 20, H = 0, Y = TrackGeo.Ground0(at.X - 90, at.Y + 20) + TrackGeo.FormationDrop }; Pad.Active = true;
			if (opt.Contains("--even") || opt.Contains("--ground"))
			{
				// the bumpiest dry 300 m round the village
				(float s, Vector2 a, float h) best = (-1, at, 0); for (int k = 0; k < 24; k++) for (int r = 60; r < 400; r += 40) { float a = k * Mathf.Tau / 24; var p0 = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r; for (int d = 0; d < 8; d++) { float h = d * Mathf.Pi / 4, g0 = 0, sum = 0; bool dry = true; float e0 = TrackGeo.Ground0(p0.X, p0.Y), e1 = TrackGeo.Ground0(p0.X + MathF.Cos(h) * 300, p0.Y + MathF.Sin(h) * 300); if (MathF.Abs(e1 - e0) > 9) continue; for (int i = 0; i <= 30; i++) { float x = p0.X + MathF.Cos(h) * i * 10, z = p0.Y + MathF.Sin(h) * i * 10; if (TrackGeo.Water0(x, z).presence > 0) dry = false; g0 = TrackGeo.Ground0(x, z) - (e0 + (e1 - e0) * i / 30); sum = Math.Max(sum, MathF.Abs(g0)); } if (dry && sum < 9 && sum > best.s) best = (sum, p0, h); } }
				b.SetTool(BuildTool.Mode.Draw); RailSettings.FollowProfile = !opt.Contains("--even"); var pts = new List<Vector2>(); for (int i = 0; i <= 60; i++) pts.Add(best.a + new Vector2(MathF.Cos(best.h), MathF.Sin(best.h)) * i * 5); var c = pts[30]; Cam.Goal = null; Cam.Target = new Vector3(c.X, TrackGeo.Ground0(c.X, c.Y), c.Y); Cam.Dist = 230; Cam.Pitch = 0.55f; Cam.Yaw = -best.h; await Frames(20); b.TestStroke(pts); Log.Info($"heights: hills of {best.s:0.0} m, {b.Plan?.Msg}"); await Frames(5);
				if (opt.Contains("--built")) { b.Confirm(); await Frames(30); }
			}
			else
			{
				n.AddPieces(null, Planner.Make(bs, new List<Piece> { new() { X0 = bs.X, Z0 = bs.Z, L = 200 } }, null, ProfileMode.Follow).Pieces); n.AddSignal(n.Segs.Last(), 110); if (tool == "station") n.PlaceStation(new Station { Seg = n.Segs.Last().Id, T = 90, Side = 1, Len = 44 }); await Frames(10);
				b.SetTool(tool == "signal" ? BuildTool.Mode.Signal : tool == "station" ? BuildTool.Mode.Station : tool == "route" ? BuildTool.Mode.Route : BuildTool.Mode.Pieces); if (tool is "remove" or "station") b.ToggleRemove(); if (tool == "junction") b.ToggleBranch();
				float z = bs.Z + (tool == "station" ? 6 : 0), x = bs.X + (tool is "signal" ? 109 : tool == "station" ? 90 : 60); Cam.Goal = null; Cam.Dist = 130; Cam.Pitch = 0.6f; Cam.Target = new Vector3(x, TrackGeo.Ground0(x, z), z); for (int k = 0; k < 3; k++) { await Frames(12); var h = b.Pick(GetViewport().GetVisibleRect().Size / 2); if (h != null) Cam.Target += new Vector3(x - h.Value.X, 0, z - h.Value.Z); }
				await Frames(12); Log.Info($"aim: {tool}: {b.AimNow?.Kind} {b.AimNow?.Bad}, lit {b.AimLit}");
			}
		}
		else if (kind == "parallel" || kind == "passing" || kind == "station-sheet" || kind == "orders" || kind == "trains-list")
		{
			// a second track along a line past a village (T5): the plan; --built: laid
			var opt = OS.GetCmdlineUserArgs(); var at = SidingSpots().flat; World.Money.Cash = 3e5; var n = World.Net;
			// the stretch near the village with the least bridge and tunnel (dry: both crossovers fit)
			Plan pl = null; float Cost(Plan q) => q.Bridge + q.Tunnel;
			for (int a = 0; a < 16; a++) foreach (float ox in new[] { -120f, -60, 0, 60, 120 }) foreach (float oz in new[] { -120f, -60, 0, 60, 120 })
			{
				float h = a * Mathf.Pi / 8, X = at.X + ox, Z = at.Y + oz; if (pl != null && Cost(pl) == 0) break;
				var bs = new BuildStart { X = X, Z = Z, H = h, Y = TrackGeo.Ground0(X, Z) + TrackGeo.FormationDrop }; var p0 = new Piece { X0 = X, Z0 = Z, H0 = h, L = 110 }; var e0 = TrackGeo.Point(p0, 110); var p1 = new Piece { X0 = e0.x, Z0 = e0.z, H0 = e0.h, K = 1 / 320f, L = 90 }; var e1 = TrackGeo.Point(p1, 90); var p2 = new Piece { X0 = e1.x, Z0 = e1.z, H0 = e1.h, L = 90 };
				var q = Planner.Make(bs, new List<Piece> { p0, p1, p2 }, null, ProfileMode.Follow); if (q.Ok && (pl == null || Cost(q) < Cost(pl))) pl = q;
			}
			int k = n.Segs.Count; n.AddPieces(null, pl.Pieces); await Frames(10);
			if (kind == "orders") { await OrdersScene(n.Segs[k], n.Segs[k + 2]); return; }
			if (kind == "station-sheet") { await StationScene(n.Segs[k], n.Segs[k + 2]); return; }
			if (kind == "trains-list") { await TrainsScene(n.Segs[k], n.Segs[k + 2]); return; }
			b.SetTool(BuildTool.Mode.Parallel); var pm = TrackGeo.Point(pl.Pieces[1], 45); Cam.Goal = null; Cam.Target = new Vector3(pm.x, TrackGeo.Ground0(pm.x, pm.z), pm.z); Cam.Dist = 210; Cam.Pitch = 0.62f; await Frames(20);
			b.ParA = (n.Segs[k], 10); b.ParB = (n.Segs[k + 2], 80); b.ParSet = true; b.ParSide = 1; b.ParMake(); if (b.Plan?.Ok != true) b.ParFlip(); Log.Info($"parallel: {pl.Msg}; {b.Info}"); if (opt.Contains("--built") || kind == "passing") { b.Confirm(); await Frames(30); }
			if (kind == "passing")
			{
				// X1: two trains pass each other in the loop, the lamps show who may go
				CloseBuild(); var T = World.Trains; Log.Info(b.Info); T.Add(new Vector3(pm.x, 0, pm.z), 1);
				foreach (int sd in new[] { 1, -1 }) { if (T.List.Count == 2) break; float nx = pm.x - MathF.Sin(pm.h) * 4.5f * sd, nz = pm.z + MathF.Cos(pm.h) * 4.5f * sd; if (n.NearestOnTrack(nx, nz, 1) != null) T.Add(new Vector3(nx, 0, nz), 1); }
				if (T.List.Count == 2) { var (a, c) = (T.List[0], T.List[1]); c.Rev = a.Pose[0].Basis.X.Dot(c.Pose[0].Basis.X) > 0 ? -1 : 1; for (int i = 0; i < 70; i++) T.Step(0.1); }
				Log.Info("passing: " + string.Join(" | ", T.List.Select(t => $"{t.Name} {t.Status} {t.Kmh:0} km/h")) + $"; red: {n.Signals.Count(T.SignalRed)} of {n.Signals.Count}, posts moved {World.SignalsView.Moved}"); Clock.Speed = 0; Cam.Dist = 150; Cam.Pitch = 0.5f; await Frames(40);
				// --view=tool|turn|away|back: with the Signals tool out, the crosshair beside the line, on a signal, on it once more; back: the posts from behind
				// --view=waiting|way [--far]: the card of a train at a red, or of one that runs, with its way on the track
				var vw = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..];
				if (vw is "waiting" or "way")
				{
					var e2 = n.FreeEnds().OrderBy(q => q.X + q.Z).ToList(); foreach (var q in new[] { e2[0], e2[^1] }) { var sg = n.Linked(q.Id).First(); n.PlaceStation(new Station { Seg = sg.Id, T = sg.A == q.Id ? 40 : sg.L - 40, Len = 44 }); } if (vw == "way") T.List.RemoveRange(1, T.List.Count - 1); else foreach (var t in T.List) { t.Orders = new() { n.Stations[^1].Id }; t.Rev = T.List[0].Pose[0].Basis.X.Dot(t.Pose[0].Basis.X) > 0 == (t == T.List[0] || T.List[0].Rev > 0) ? 1 : -1; }
					var o = T.List[0]; foreach (var q in n.Stations) { if (T.List.Count < 2) T.AddAt(q, 2, null, out _); } Train w = null; for (int i = 0; i < 9000 && w == null; i++) { T.Step(0.1); if (vw == "waiting" && o.Auto && T.List.Count > 1 && !n.Junctions().Any(q => n.Junction(q.Id).Branches.Any(x => x.Id == o.Head.Sid)) && o.Kmh > 30) { o.Auto = false; o.Throttle = 0; o.Brake = 1; } w = T.List.Find(t => vw == "way" ? t.WaitFor == null && t.Kmh > 40 : t.WaitFor != null && t.RedT > 25); }
					w ??= o; ui.SelectTrain(w); await Frames(5); Cam.Follow = null; Cam.Dist = OS.GetCmdlineUserArgs().Contains("--far") ? 420 : 130; Cam.Pitch = 0.6f; await Frames(30); Log.Info($"waiting: {w.Status}; {ui.CardSays}; ring: {World.Ways.RingSays}; way {World.Ways.Way?.Sum(q => q.Len):0} m");
				}
				else if (vw == "advice")
				{   // a long line over the hills, one train far ahead on it: the ring where a signal would help
					World.Money.Free = true; T.List.Clear(); float ax = pm.x - 700, az = pm.z + 260, ay = 0; for (int i = 0; i <= 90; i++) ay = Math.Max(ay, TrackGeo.Ground0(ax + i * 10, az)); n.AddPieces(null, new List<Piece> { new() { X0 = ax, Z0 = az, L = 900, Y0 = ay + 4, Y1 = ay + 4 } }); var ls = n.Segs[^1];
					n.PlaceStation(new Station { Seg = ls.Id, T = 860, Len = 44 }); n.AddSignal(ls, 250); var a1 = T.Add(new Vector3(ax + 560, 0, az), 1); var a2 = T.Add(new Vector3(ax + 120, 0, az), 1); a1.Auto = false; a1.Rev = a1.Head.Dir > 0 ? 1 : -1; a2.Rev = a2.Head.Dir > 0 ? 1 : -1; a2.Orders = new() { n.Stations[^1].Id }; for (int i = 0; i < 900; i++) T.Step(0.1);
					ui.SelectTrain(a2); await Frames(5); Cam.Follow = null; Cam.Target = new Vector3(ax + 430, ay, az); Cam.Dist = 420; Cam.Pitch = 0.7f; await Frames(30); Log.Info($"waiting: {ui.CardSays}; ring: {World.Ways.RingSays}");
				}
				else if (vw != null)
				{
					if (OS.GetCmdlineUserArgs().Contains("--old")) { foreach (var g in n.Signals) g.Dir = 0; n.TouchSignals(); World.SignalsView.SetAspects(T.SignalRed); }
					var g0 = n.Signals[0]; var gp = TrackGeo.Point(n.SegById(g0.Seg), g0.T); Vector3 aim0 = new(gp.x, TrackGeo.Y(n.SegById(g0.Seg), g0.T), gp.z); Cam.Goal = null; Cam.Dist = 90; if (vw == "back") { Cam.Dist = 60; Cam.Pitch = 0.3f; Cam.Target = aim0; await Frames(20); }
					else { OpenBuild(); b.SetTool(BuildTool.Mode.Signal); Pad.Active = true; if (vw == "tool") aim0 += new Vector3(-MathF.Sin(gp.h), 0, MathF.Cos(gp.h)) * 4 + new Vector3(MathF.Cos(gp.h), 0, MathF.Sin(gp.h)) * 34; for (int kk = 0; kk < 4; kk++) { if (kk == 0) Cam.Target = aim0; else if (b.Pick(GetViewport().GetVisibleRect().Size / 2) is { } h) Cam.Target += new Vector3(aim0.X - h.X, 0, aim0.Z - h.Z); await Frames(10); } if (vw == "away") { b.Tap(GetViewport().GetVisibleRect().Size / 2); await Frames(10); } Log.Info($"signals: {b.AimNow}; {b.Info}; cash {World.Money.Cash:0}"); }
				}
			}
		}
		else if (kind == "lift")
		{
			// a junction raised (T4): the ghost with its label; --lower: down; --built: built
			var opt = OS.GetCmdlineUserArgs(); var at = SidingSpots().flat; float gy = TrackGeo.Ground0(at.X, at.Y) + TrackGeo.FormationDrop; World.Money.Cash = 3e5; var n = World.Net;
			var bs = new BuildStart { X = at.X - 130, Z = at.Y, H = 0, Y = TrackGeo.Ground0(at.X - 130, at.Y) + TrackGeo.FormationDrop }; n.AddPieces(null, Planner.Make(bs, new List<Piece> { Planner.PieceGeom(bs, 0, 260) }, null, ProfileMode.Follow).Pieces);
			var jn = n.Split(n.Segs.Last(), 130); var bj = new BuildStart { X = jn.X, Z = jn.Z, Y = jn.Y, H = 0, G = jn.G }; n.AddPieces(jn, Planner.Make(bj, new List<Piece> { new() { X0 = jn.X, Z0 = jn.Z, H0 = 0, K = 1 / 200f, L = 110 } }, null, ProfileMode.Follow).Pieces); await Frames(10);
			b.SetTool(BuildTool.Mode.Pieces); b.Cur = null; b.Refresh(); Cam.Goal = null; Cam.Dist = 190; Cam.Pitch = 0.42f; for (int i = 0; i < 3; i++) { Cam.Target = b.CentreOn(jn); await Frames(4); }
			for (int i = 0; i < 7; i++) b.LiftBy(jn, opt.Contains("--lower") ? -0.5f : 0.5f); if (opt.Contains("--built")) { b.Confirm(); await Frames(30); } Log.Info($"lift: {b.Info}");
		}
		else if (kind == "siding")
		{
			// a station on open ground with its own track (T3): the ghost; --built: built; --steep: refused
			var opt = OS.GetCmdlineUserArgs(); var sp = SidingSpots(); var at = opt.Contains("--steep") ? sp.steep : sp.flat; World.Money.Cash = 3e5;
			Cam.Target = new Vector3(at.X, TrackGeo.Ground0(at.X, at.Y), at.Y); Cam.Goal = null; Cam.Dist = 150; Cam.Pitch = 0.6f; await Frames(30); b.SetTool(BuildTool.Mode.Station); await Frames(2); b.Tap(mid); b.StationTurn(2); if (opt.Contains("--built")) { b.Confirm(); await Frames(30); } Log.Info($"siding: {b.Info}");
		}
		else if (kind == "depot")
		{
			// a depot on open ground with its own track (13F): the ghost; --built: built, with a train bought there; --sheet: its sheet; --service: a train in the shed; --station: a station's sheet beside it
			var opt = OS.GetCmdlineUserArgs(); var at = SidingSpots().flat; World.Money.Cash = 3e5; Cam.Target = new Vector3(at.X, TrackGeo.Ground0(at.X, at.Y), at.Y); Cam.Goal = null; Cam.Dist = 150; Cam.Pitch = 0.6f; await Frames(30);
			b.SetTool(BuildTool.Mode.Station); await Frames(2); b.Tap(mid); b.StationDepot(); b.StationTurn(2);
			if (opt.Contains("--built") || opt.Contains("--sheet"))
			{
				b.Confirm(); await Frames(20); b.Close(); await Frames(4); var dp = World.Net.Depots[0]; Clock.Speed = 0; if (opt.Contains("--built")) World.Trains.AddAtDepot(dp, 2, null, out _, "green"); else if (!opt.Contains("--service")) ui.ShowDepot(dp);
				if (opt.Contains("--service"))   // (13F2: an engine being looked after, the forge alight)
				{
					Trains.EngineWear = Settings.D.EngineWear = true; var t = World.Trains.List.FirstOrDefault() ?? World.Trains.AddAtDepot(dp, 2, null, out _, null); t.Wear = 0.62f; Clock.Speed = 1; string no = World.Trains.SendToDepot(t, dp);
					for (int i = 0; i < 3000 && t.ShopT < 4; i++) World.Trains.Step(0.1); Clock.Speed = opt.Contains("--sheet") ? 0 : 1; if (opt.Contains("--sheet")) ui.ShowDepot(dp); Log.Info($"service: {no ?? "sent"}, {t.Status}"); if (opt.Contains("--dusk")) Clock.TimeOfDay = 21.3f;
				}
				var f = World.Net.StationFrame(dp).Value; Cam.Target = f * new Vector3(1, 3, 3); Cam.Goal = null; Cam.Dist = 42; Cam.Pitch = 0.3f; var look = f.Basis * new Vector3(0.75f, 0, -1); Cam.Yaw = MathF.Atan2(look.X, look.Z); if (opt.Contains("--back")) Cam.Yaw += Mathf.Pi; await Frames(20);
			}
			Log.Info($"depot: {b.Info}");
		}
		else if (kind == "dearroute") Log.Info($"expensive route: {await DearRoute()}, {b.LabelFor(b.Plan)}");
		else if (kind == "routepeek")
		{
			// the route to where the mouse points, before a click (T1)
			var v = World.Villages.List.OrderBy(q => { float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 8, r = 120 + i % 3 * 130, g = TrackGeo.Ground0(q.X + MathF.Cos(a) * r, q.Z + MathF.Sin(a) * r); lo = Math.Min(lo, g); hi = Math.Max(hi, g); } return hi - lo; }).First();   // gentle land
			Cam.Target = new Vector3(v.X, TrackGeo.Ground0(v.X, v.Z), v.Z); Cam.Goal = null; Cam.Dist = 620; Cam.Pitch = 0.8f; await Frames(20); b.SetTool(BuildTool.Mode.Route); await Frames(2); b.Tap(mid * new Vector2(0.75f, 1.45f)); await Frames(4); Pad.Active = false;
			foreach (var f in new[] { new Vector2(0.58f, 0.36f), new Vector2(0.62f, 0.42f), new Vector2(0.12f, 0.5f), new Vector2(0.25f, 0.6f) })
			{
				b._UnhandledInput(new InputEventMouseMotion { Position = mid * 2 * f }); ulong t0 = Time.GetTicksMsec();
				while (!b.Peek && !b.PeekFailed && Time.GetTicksMsec() - t0 < 15000) await Frames(1);
				if (b.Peek && b.Plan.Ok) break;
			}
			Log.Info($"route preview: {b.Peek}, {b.Info}");
		}
		else if (kind == "route")
		{
			b.SetTool(BuildTool.Mode.Route); await Frames(2);
			var e = World.Net.FreeEnds().OrderBy(n => n.Id).Last();
			b.Tap(Cam.Unproject(new Vector3(e.X, e.Y, e.Z)));
			var dir = new Vector2(MathF.Cos(e.H), MathF.Sin(e.H)).Rotated(0.5f); var t = new Vector2(e.X, e.Z) + dir * 600;
			b.RtB = new Route.End { X = t.X, Z = t.Y, Y = TrackGeo.Ground0(t.X, t.Y) + TrackGeo.FormationDrop }; b.RunRoute();
			while (b.Busy) await Frames(5);
		}
		else if (kind == "station" || kind == "grand" || kind == "trains" || kind == "hillstation")
		{
			// flat land near the view (hillstation: a hillside, ~15 m across the footprint, to see the cutting and banks): a 140 m line there, a station on it
			var T = World.T; var c = Cam.Target; Vector2 best = default; float bh = 0, bs = 1e9f;
			bool hillK = kind == "hillstation";
			for (float r = 0; r < 2000 && bs > (hillK ? 1.5f : 2.5f); r += 40)
				for (int k = 0; k < Math.Max(1, (int)(r / 20)); k++)
				{
					float a = k * Mathf.Tau / Math.Max(1, (int)(r / 20)); var p = new Vector2(c.X, c.Z) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * r;
					for (int hi = 0; hi < 4; hi++)
					{
						float h = hi * Mathf.Pi / 4; var f = new Vector2(MathF.Cos(h), MathF.Sin(h)); var sd = new Vector2(-f.Y, f.X); float lo = 1e9f, up = -1e9f; bool wet = false;
						for (float u = -70; u <= 70; u += 14) foreach (float v in new[] { -18f, 0, 18 })
							{
								var w = p + f * u + sd * v; if (w.X < 100 || w.Y < 100 || w.X > T.W - 100 || w.Y > T.W - 100) { wet = true; continue; }
								float g = TrackGeo.Ground0(w.X, w.Y); lo = Math.Min(lo, g); up = Math.Max(up, g); if (TrackGeo.Water0(w.X, w.Y).presence > 0 || g < (T.Sea ?? -1e9f) + 2) wet = true;
							}
						float sc = hillK ? MathF.Abs(up - lo - 15) : up - lo; if (!wet && sc < bs) { bs = sc; best = p; bh = h; }
					}
				}
			var d0 = new Vector2(MathF.Cos(bh), MathF.Sin(bh)); var a0 = best - d0 * 70;
			var st0 = new BuildStart { X = a0.X, Z = a0.Y, Y = TrackGeo.Ground0(a0.X, a0.Y) + TrackGeo.FormationDrop, H = bh };
			var pl = Planner.Make(st0, new List<Piece> { Planner.PieceGeom(st0, 0, 140) }, null, ProfileMode.Follow);
			World.Net.AddPieces(null, pl.Pieces); var sg = World.Net.Segs.Last();
			Log.Info($"station scenario: flat place {bs:0.0} m, line {pl.Msg}");
			Cam.Goal = null; Cam.Target = new Vector3(best.X, TrackGeo.Ground0(best.X, best.Y), best.Y); await Frames(5);
			b.SetTool(BuildTool.Mode.Station); await Frames(2);
			var q = TrackGeo.Point(sg, sg.L * 0.5f); b.Tap(Cam.Unproject(new Vector3(q.x, TrackGeo.Y(sg, sg.L * 0.5f), q.z)));
			if (kind == "grand") b.StationGrand();
			Log.Info($"station ghost: {b.Info}"); b.Confirm(); await Frames(10);
			if (kind == "grand" && World.Net.Stations.Count > 0) { b.StationTwin(); Log.Info($"second track: {b.Info}"); await Frames(10); }
			if (World.Net.Stations.Count > 0)
			{
				var f = World.Net.StationFrame(World.Net.Stations.First()).Value; Cam.Target = f * new Vector3(kind == "grand" ? 4 : -2, 3, kind == "grand" ? 0 : 6);
				// --at=x,y,z: look at that point of the station frame instead (e.g. the roof)
				var at = OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--at="))?.Substring(5).Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
				if (at?.Length == 3) Cam.Target = f * new Vector3(at[0], at[1], at[2]);
				Cam.Yaw = MathF.Atan2(-f.Basis.Z.X, -f.Basis.Z.Z) + 0.6f;   // from the far side of the track, a little along it
				if (kind == "trains")
				{
					// a steam train arriving: put it on the line, let it run until it stands at the platform, look at the loco
					b.Close(); var s0 = World.Net.SegById(World.Net.Stations.First().Seg); var q0 = TrackGeo.Point(s0, 3);
					var tr = World.Trains.Add(new Vector3(q0.x, 0, q0.z), 3);
					for (int i = 0; i < 3000 && tr != null && !tr.Status.StartsWith("At "); i++) { World.Trains.Step(0.1); if (i % 100 == 0) Log.Info($"train scenario {i / 10} s: {tr.Status}, {tr.Kmh:0} km/h, rev {tr.Rev}, head {tr.Head.Sid}/{tr.Head.T:0}"); }
					for (int i = 0; i < 40 && tr != null; i++) World.Trains.Step(0.1);
					if (tr != null) { tr.Throttle = 0.6f; Cam.Target = tr.Pose[0].Origin + Vector3.Up * 2; Cam.Dist = 55; Cam.Pitch = 0.8f; Cam.Yaw = MathF.Atan2(-tr.Pose[0].Basis.Z.X, -tr.Pose[0].Basis.Z.Z) - 0.5f; Log.Info($"train scenario: {tr.Status}"); ui.ShowCard(tr); }
					Clock.Speed = 1; await Frames(60); Clock.Speed = 0;
				}
			}
			await Frames(30);
		}
		else if (kind == "crossing") await CrossingScene();
		else if (kind == "improve") await ImproveScene();
		else if (kind == "diamond") await DiamondScene();
		else if (kind == "levelcrossing") await LevelScene();
		else if (kind == "engineer") await EngineerScene();
		else if (kind == "fieldline") await FieldLineScene();
		else if (kind == "joints") await JointsScene();
		else if (kind == "flat") await FlatScene();
		else if (kind == "sheet") await SheetScene();
		else if (kind == "lean") await LeanScene();
		else if (kind == "ground") await GroundScene();
		else if (kind == "bridges")
		{
			// six level lines side by side, 10 m above the highest ground along them, one in each bridge style
			var e = World.Net.FreeEnds().OrderBy(n => n.Id).Last(); var f = new Vector2(MathF.Cos(e.H), MathF.Sin(e.H)); var side = new Vector2(-f.Y, f.X);
			var c0 = new Vector2(e.X, e.Z) + f * 60;
			for (int k = 0; k < 6; k++)
			{
				var c = c0 + side * (k - 2.5f) * 22; float y = 0; for (int i = 0; i <= 18; i++) { var w = c + f * i * 5; y = MathF.Max(y, TrackGeo.Ground0(w.X, w.Y) + 10); }
				var st = new BuildStart { X = c.X, Z = c.Y, Y = y, H = e.H };
				RailSettings.BridgeType = k;
				var pl = Planner.Make(st, new List<Piece> { Planner.PieceGeom(st, 0, 90) }, null, ProfileMode.Fixed, 0);
				World.Net.AddPieces(null, pl.Pieces); Log.Info($"bridge style {k}: {pl.Msg}");
			}
			RailSettings.BridgeType = 0; b.Discard(); await Frames(30);
			var cc = c0 + f * 45; Cam.Goal = null; Cam.Target = new Vector3(cc.X, TrackGeo.Ground0(cc.X, cc.Y) + 6, cc.Y);
		}
		else if (kind == "junction" || kind == "signals")
		{
			var s0 = World.Net.Segs[0]; var q = TrackGeo.Point(s0, s0.L * 0.6f); await Frames(2);
			b.ToggleBranch(); b.Tap(Cam.Unproject(new Vector3(q.x, TrackGeo.Y(s0, s0.L * 0.6f), q.z))); b.SetDir(-2);
			if (kind == "signals")
			{
				// build the branch, put a signal on each of the three tracks near the junction, throw the points to the branch
				b.Confirm(); await Frames(2);
				if (!World.Net.Junctions().Any())
				{   // the tapped branch was refused here: split the piece and branch off directly
					var net = World.Net; var jn0 = net.Split(s0, s0.L * 0.6f);
					var jp = Planner.Pieces(net, new BuildStart { Node = jn0, X = jn0.X, Z = jn0.Z, Y = jn0.Y, H = jn0.H, G = jn0.G }, 2, 30, ProfileMode.Follow, 0);
					net.AddPieces(jn0, jp.Pieces, jp.Snap);
				}
				b.SetTool(BuildTool.Mode.Signal);
				var jn = World.Net.Junctions().First(); var J = World.Net.Junction(jn.Id);
				Cam.Goal = null; Cam.Target = new Vector3(jn.X, jn.Y, jn.Z); Cam.Dist = 40; Cam.Pitch = 0.45f; await Frames(2);   // (the taps use this view; the picture is closer, below)
				foreach (var sg in new[] { J.Trunk, J.Branches[0], J.Branches[1] })
				{
					bool fromA = sg.A == jn.Id; var a = World.Net.Advance(sg, fromA ? 0 : sg.L, fromA ? 1 : -1, 22);
					var p = TrackGeo.Point(a.seg, a.t); b.SignalTap(new Vector3(p.x, TrackGeo.Y(a.seg, a.t), p.z));
				}
				if (World.Net.Junction(jn.Id).Branches[jn.Sw] == J.Branches[0]) b.SignalTap(new Vector3(jn.X, jn.Y, jn.Z));
				Log.Info($"signals scenario: {World.Net.Signals.Count} signals, {World.SignalsView.Count} drawn, points {jn.Sw}; {b.Info}");
				Cam.Yaw = MathF.Atan2(-MathF.Cos(J.Trunk.H0), -MathF.Sin(J.Trunk.H0)); Cam.Dist = 16; Cam.Pitch = 1.15f;
				{ var tb = J.Branches.OrderBy(x => TrackView.Turns(x, World.Net).Any(u => u.Div) ? 1 : 0).First(); int te = tb.A == jn.Id ? 0 : 1; var pc = TrackGeo.Point(tb, TrackView.AtD(tb, te, Math.Min(5, tb.L))); Cam.Target = new Vector3(pc.x, jn.Y, pc.z); }
			}
		}
		await Frames(20);
		Log.Info($"build scenario: {World.Net.Segs.Count} pieces ({string.Join(",", World.Net.Segs.Select(q => $"{q.Id}:{q.L:0}{(q.Spans != null ? "*" : "")}"))}), drawn {World.Rails.Shown} ({World.Rails.ShownIds}), jobs {Jobs.Pending}");
	}
}
