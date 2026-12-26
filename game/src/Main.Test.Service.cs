using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13F2: engines wear, and are made as new at the depot (self-test "service"; pictures: --build=depot --service)
public partial class Main
{
	async System.Threading.Tasks.Task TestService(Action<bool, string> Check)
	{
		bool on0 = Trains.EngineWear, auto0 = Trains.DepotAuto; Trains.EngineWear = true; Trains.DepotAuto = false;
		// a line of 2.4 km with a passing loop; the depot stands on the loop's own track
		(TrackNet n, Trains T, Station dp) W1(float at = 1200) { var (n, T) = PassingLine(2400, new[] { (1000f, 1400f) }, new[] { 60f, 2300f }); T.Money = new Money { Cash = 1e6 }; var w = n.NearestOnTrack(at, 5, 1).Value; var dp = new Station { Id = n.NextId++, Seg = w.seg.Id, T = w.t, Len = TrackNet.DepotLen, Name = "Depot", Depot = true }; n.Depots.Add(dp); n.ClearRouting(); return (n, T, dp); }
		Train New(Trains T, float x, int coaches, TrackNet n) { var t = T.Add(new Vector3(x, 0, 0), coaches); T.AddStop(t, n.Stations[0]); T.AddStop(t, n.Stations[1]); t.AutoKmh = 80; return t; }
		bool Until(Trains T, Func<bool> ok, float secs, Action each = null) { for (int i = 0; i < secs * 10; i++) { T.Step(0.1); each?.Invoke(); if (ok()) return true; } return false; }
		// ---- wear
		{
			(float w, float km) Wear(int coaches, bool on) { Trains.EngineWear = on; var (n, T, _) = W1(); var t = New(T, 300, coaches, n); float d0 = t.Dist, way = 0, last = d0; Until(T, () => false, 400, () => { way += MathF.Abs(t.Dist - last); last = t.Dist; }); Trains.EngineWear = true; return (t.Wear, way / 1000); }
			var light = Wear(1, true); var heavy = Wear(8, true); var off = Wear(1, false); Check(light.w > 0.02f && heavy.w / heavy.km > 1.1f * light.w / light.km && off.w == 0, $"service: an engine wears {light.w / light.km * 100:0.0} % a km with one coach, {heavy.w / heavy.km * 100:0.0} % with eight; with the setting off {off.w * 100:0}");
			float Top(float wear, bool on) { Trains.EngineWear = on; var (n, T, _) = W1(); var t = New(T, 300, 3, n); float top = 0; Until(T, () => { t.Wear = wear; top = MathF.Max(top, t.Kmh); return false; }, 90); Trains.EngineWear = true; return top; }
			float a = Top(0, true), b = Top(1, true), c = Top(0.2f, true), e = Top(1, false); Check(MathF.Abs(a - c) < 0.1f && b < 0.9f * a && b > 0.84f * a && MathF.Abs(a - e) < 0.1f && Trains.Fit(new Train { Wear = 1 }) > 0.849f, $"service: it does {a:0} km/h as new, {b:0} worn out, {c:0} a little worn; with the setting off {e:0}");
		}
		// ---- sent there: it finds the shed, stands with the engine under the roof, is made as new, pays and goes on to the stop it was going to; another train passes meanwhile
		foreach (bool back in new[] { false, true })
		{
			var (n, T, dp) = W1(); var t = New(T, back ? 1800 : 500, 3, n); if (back) t.Rev = -1; t.Wear = 0.6f; Until(T, () => t.Kmh > 20, 60); int goal = T.Goal(t).Id; bool stops = false; string why = T.SendToDepot(t); double cash = T.Money.Cash; bool there = Until(T, () => t.ShopT >= 0, 900, () => stops |= t.Arrived); var f = n.StationFrame(dp).Value; float off = t.Pose.Length == 0 ? 999 : ((t.Pose[0].Origin + t.Pose[1].Origin) / 2 - f.Origin).Length(), v = 0, w = t.Wear;
			int goal2 = T.Goal(t).Id; bool done = Until(T, () => t.Shop == 0, 60, () => { if (t.Shop != 0 && t.ShopT > 0.5f) v = MathF.Max(v, t.Kmh); }); double paid = cash - T.Money.Cash; bool fresh = t.Wear == 0; bool on = Until(T, () => t.Arrived && t.NextStation?.Id == goal2, 900);
			Check(why == null && there && off < 6 && v < 0.1f && w >= 0.6f && done && fresh && Math.Abs(paid - 2900) < 60 && on && (stops || goal == goal2), $"service: sent from {(back ? "the east, engine behind" : "the west")}: there ({there}{(why == null ? "" : ": " + why)}), the engine {off:0.0} m from the middle of the shed, {(fresh ? "as new" : "still worn")} for € {Money.F(paid)}, then on to its stop ({on})");
		}
		{
			var (n, T, dp) = W1(); var t = New(T, 500, 3, n); t.Wear = 0.5f; T.SendToDepot(t); Until(T, () => t.ShopT >= 0, 600); var o = New(T, 700, 1, n); o.LastStation = n.Stations[0].Id; o.OrderIdx = 1; bool past = Until(T, () => o.Pose[0].Origin.X > 1420, 90, () => { if (t.ShopT > 40) t.ShopT = 10; }); Check(past && t.ShopT >= 0, $"service: another train passes while one stands in the shed ({past}, {o.Status})");
			// two for one shed: the second waits its turn on its rounds
			t.Wear = 0; T.CallBack(t); (n, T, dp) = W1(); var a = New(T, 500, 2, n); var b = New(T, 1800, 2, n); b.OrderIdx = 0; b.LastStation = n.Stations[1].Id; a.Wear = b.Wear = 0.5f; T.SendToDepot(a); T.Step(0.1); T.SendToDepot(b); bool both = false; float bw = 1; bool ran = false; bool all = Until(T, () => a.Wear < 0.3f && b.Wear < 0.3f && a.Shop == 0 && b.Shop == 0, 2400, () => { both |= a.ShopT >= 0 && b.ShopT >= 0; ran |= a.ShopT < 0 && a.Shop != 0 && T.ToShop(b) == null && b.Kmh > 20; bw = b.Wear; });
			Check(all && !both && ran, $"service: two trains sent to one shed: both served ({all}), never at once ({!both}), the second runs on until it is free ({ran})");
		}
		// ---- a long train on a dead-end track: it sticks out, and comes back
		{
			var (n, T, _) = W1(); n.Depots.Clear(); n.AddPieces(null, new List<Piece> { new() { X0 = 0, Z0 = 400, L = 900, Y0 = 300, Y1 = 300 } }, pushUndo: false); var s = n.Segs[^1]; n.Depots.Add(new Station { Id = n.NextId++, Seg = s.Id, T = 880, Len = 28, Name = "Depot", Depot = true }); n.Stations.Add(new Station { Id = n.NextId++, Seg = s.Id, T = 100, Len = 66, Name = "Far" }); n.ClearRouting();
			var t = T.Add(new Vector3(450, 0, 400), 9); T.AddStop(t, n.Stations[^1]); t.Wear = 0.5f; string why = T.SendToDepot(t); bool there = Until(T, () => t.ShopT >= 0, 600), done = Until(T, () => t.Shop == 0, 60), on = Until(T, () => t.Arrived && t.NextStation?.Name == "Far", 600); Check(why == null && there && done && t.Wear < 0.1f && on, $"service: {t.Length:0} m of train at a shed 20 m from the end of its track: served ({there}, {done}) and back at its station ({on})");
			// ---- no way there
			var o = New(T, 500, 2, n); o.Wear = 0.9f; string no = T.SendToDepot(o); Check(no != null && no.StartsWith("No track") && o.Shop == 0, $"service: no way there: \"{no}\""); Trains.DepotAuto = true; float x0 = o.Dist; Until(T, () => false, 30); Check(o.Shop == 0 && o.Dist - x0 > 50, "service: and it drives on, however worn"); Trains.DepotAuto = false;
			o.Auto = false; Check(T.SendToDepot(o).Contains("yourself"), "service: a train you drive yourself isn't sent");
		}
		// ---- by itself; the shed taken away on the way there; called back
		{
			var (n, T, dp) = W1(); var t = New(T, 300, 2, n); t.Wear = 0.75f; Until(T, () => t.Shop != 0, 20); bool not = t.Shop == 0; Trains.DepotAuto = true; bool goes = Until(T, () => t.Shop != 0, 400), served = Until(T, () => t.Wear < 0.05f, 900); Trains.DepotAuto = false; Check(not && goes && served, $"service: well worn it goes by itself ({goes}, {served}), unless that is switched off ({not})");
			t.Wear = 0.5f; T.SendToDepot(t); Until(T, () => false, 5); bool to = T.Dest(t) == dp || t.StopRem != null || t.Arrived; n.Depots.Clear(); n.ClearRouting(); bool on = Until(T, () => t.Arrived, 600); Check(to && on && t.Shop == 0, $"service: the shed taken away on the way: it goes on with its orders ({on})");
			n.Depots.Add(dp); n.ClearRouting(); T.SendToDepot(t); T.CallBack(t); Until(T, () => false, 3); Check(T.Dest(t)?.Depot != true, "service: called back"); T.SendToDepot(t); t.Wear = 0.4f; var sv = T.Save(); var T2 = new Trains(n); T2.Load(sv); Check(MathF.Abs(T2.List[0].Wear - 0.4f) < 1e-4f && T2.List[0].Shop == dp.Id && System.Text.Json.JsonSerializer.Deserialize<Trains.Saved>("{}") is { Wear: 0, Shop: 0 }, "service: wear and the way to the shed are in the save; 0 in an old one");
		}
		// ---- to hear and see: hammer strokes, steam and the forge's light only in the shed
		{
			var TR = World.Trains; var N = World.Net; var SN = World.TrainsView.Sound; var had = TR.List.ToList(); TR.List.Clear(); int sp0 = Clock.Speed; Clock.Speed = 0; bool fx0 = Settings.D.SoundFx; Settings.D.SoundFx = true; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); var fo0 = (Cam.Follow, Cam.Goal); Cam.Follow = null; Cam.Goal = null; Cam.Dist = 40; await Frames(3); var c = Cam.Target;
			var t = Fleet(1, _ => new Vector3(c.X, 60, c.Z - 20), null, 3)[0]; t.V = 0; t.Auto = true; TR.List.Add(t); Clock.Speed = 1; int hits = 0; SN.Said = (_, w) => { if (w == "hammer") hits++; }; for (int i = 0; i < 400; i++) SN.Step(0.5f, 0.05f); int none = hits; t.ShopT = 0; bool steam = false; SN.Step(0.5f, 0.05f); for (int i = 0; i < 898; i++) { t.ShopT += 0.05f; SN.Step(0.5f, 0.05f); steam |= TrainView.Drains(t); }
			Check(none == 0 && hits is > 30 and <= 42 && steam, $"service: {hits} strokes of the hammer in the shed, {none} elsewhere; and steam ({steam})");
			var seg = N.Segs.FirstOrDefault(q => q.L > 60); Action undo = null; if (seg == null) { undo = LineForTest(); seg = N.Segs[0]; } var dp = new Station { Id = 990001, Seg = seg.Id, T = seg.L / 2, Len = 28, Name = "Depot", Depot = true }; N.Depots.Add(dp); World.StationsView.Sync(); if (!TR.List.Contains(t)) TR.List.Add(t); t.ShopT = 40; t.Shop = dp.Id; World.StationsView.Forge(TR, 1); int lit = World.StationsView.Burning; t.ShopT = -1; World.StationsView.Forge(TR, 1); Check(lit == 1 && World.StationsView.Burning == 0, $"service: the forge glows while an engine is in ({lit}), and not after"); N.Depots.Remove(dp); undo?.Invoke(); World.StationsView.Sync();
			SN.Said = null; Clock.Speed = 0; TR.List.Clear(); TR.List.AddRange(had); Settings.D.SoundFx = fx0; Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; (Cam.Follow, Cam.Goal) = fo0; await Frames(2);
		}
		Trains.EngineWear = on0; Trains.DepotAuto = auto0;
	}
}
