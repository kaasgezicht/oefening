using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// The self-test (--selftest[=section,section…]): every system checked on a generated world; prints SELFTEST OK or the failures.
// The world is the same every run (seed 7, --seed=N for another). Sections: see Want() names below.
public partial class Main
{
	async System.Threading.Tasks.Task SelfTest()
	{
		int fails = 0;
		void Check(bool ok, string what) { Log.Info((ok ? "ok   " : "FAIL ") + what); if (!ok) fails++; }
		// --selftest=plane,station…: only those sections (the world and its first checks always run); --selftest: all of them
		var only = OS.GetCmdlineUserArgs().FirstOrDefault(x => x.StartsWith("--selftest="))?[11..].Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
		// sections that need others first (a laid line, trains running): they come along
		var needs = new Dictionary<string, string[]> { ["trains"] = new[] { "save" }, ["villages"] = new[] { "save", "trains" }, ["building"] = new[] { "save" }, ["books"] = new[] { "save", "trains" }, ["farms"] = new[] { "airstrip" } };   // farms: the farm and sawmill find their flat plots on the ground the airstrips levelled (the full run's order)
		if (only != null) foreach (var k in only.ToList()) if (needs.TryGetValue(k, out var nd)) foreach (var x in nd) only.Add(x);
		bool Want(string section) { bool w = only == null || only.Contains(section); if (w && only != null) Log.Info("section " + section); return w; }
		try
		{
			if (only != null) await Frames(30);   // picked sections: let the world settle first (the full run's early sections give it this time)
			// worker threads hand results back to the main thread
			int got = 0; for (int i = 0; i < 20; i++) { int k = i; Jobs.Run(() => k * k, r => got += r); }
			for (int i = 0; i < 200 && got != 2470; i++) await Frames(1);
			Check(got == 2470, $"jobs: 20 results back on the main thread ({got})");
			foreach (var name in new[] { "cottage", "tree_oak", "tree_spruce", "tree_pine", "tree_birch", "bush", "rock", "cloud" })
			{
				var m = Models.Get(name);
				Check(m != null && m.Lods.Length >= 3, $"model {name}: {m?.Lods.Length} detail levels, radius {m?.Radius:0.0} m");
				for (int l = 0; m != null && l < m.Lods.Length; l++)
				{
					var arr = m.Lods[l].SurfaceGetArrays(0);
					var nr = arr[(int)Mesh.ArrayType.Normal].AsVector3Array(); var col = arr[(int)Mesh.ArrayType.Color].AsColorArray();
					int bad = 0; foreach (var v in nr) if (!v.IsFinite() || Mathf.Abs(v.Length() - 1) > 0.05f) bad++;
					var avg = new Color(0, 0, 0, 0); foreach (var c in col) avg += c; if (col.Length > 0) avg /= col.Length;
					Check(bad == 0 && col.Length == nr.Length, $"  level {l}: {m.Lods[l].GetSurfaceCount()} surfaces, {nr.Length} vertices, {bad} bad normals, {col.Length} colours, average {avg}");
				}
			}
			Check(Props.Count > 100, $"props placed: {Props.Count}");
			var T = World.T;
			Check(T.N == 512 && T.H.All(float.IsFinite), $"world {T.W} m, {T.N}² cells, heights finite");
			Check(T.Sea != null && T.H.Max() > T.Sea + 100, $"islands: sea at {T.Sea}, highest ground {T.H.Max():0} m, {T.Islands?.Count} islands");
			Check(T.Stats.GetValueOrDefault("lakes") + T.Stats.GetValueOrDefault("river cells") > 0, $"water: {T.Stats.GetValueOrDefault("lakes")} lakes, {T.Stats.GetValueOrDefault("river cells")} river cells, {T.Streams.Count} streams");
			Log.Info("generation times (ms, cumulative): " + string.Join(", ", T.Stats.Where(kv => kv.Key.EndsWith(" ms")).Select(kv => $"{kv.Key[..^3]} {kv.Value:0}")));

			if (Want("tris")) await TestTris(Check);   // (first: its budgets are for the world as it was made)
			if (Want("clock")) {
			// the clock: fixed steps, speed, pause, the day turning over
			var ck = new GameClock { Speed = 4, TimeOfDay = 23.99f }; int ticks = 0, days = 0; ck.Tick += _ => ticks++; ck.NewDay += () => days++;
			for (int i = 0; i < 10; i++) ck.Advance(0.1);
			Check(ticks == 40 && days == 1 && ck.Day == 1, $"clock: 1 s at 4× = {ticks} ticks, {days} new day (day {ck.Day + 1}, {ck.Text})");
			ck.Speed = 0; ticks = 0; ck.Advance(1); Check(ticks == 0, "clock: paused, no ticks");
			ck.Speed = 1; ticks = 0; ck.Advance(5); Check(ticks == 2 || ticks == 3, $"clock: a 5 s stall counts as at most 0.25 s ({ticks} ticks)");
			}

			if (Want("save")) {
			// saving: lay a line, save it, read it back, compare
			var c0 = Cam.Target; var isl = T.Islands?.OrderByDescending(q => q.H).FirstOrDefault();
			var top = isl != null ? new Vector2((float)isl.x, (float)isl.z) : new Vector2(T.W / 2, T.W / 2); var dd = (top - new Vector2(c0.X, c0.Z)).Normalized();
			bool laid = World.DemoLine(c0.X, c0.Z, c0.X - dd.Y * 700 + dd.X * 150, c0.Z + dd.X * 700 + dd.Y * 150);
			Check(laid && World.Net.Segs.Count > 0, $"track: demo line laid, {World.Net.Segs.Count} pieces, {World.Net.Length():0} m");
			Clock.Day = 3; Clock.TimeOfDay = 7.25f;
			Check(SaveGame("selftest"), "save: written");
			var back = Saves.Read("selftest");
			Check(back != null && back.World.seed == World.P.seed && back.Day == 3 && Math.Abs(back.TimeOfDay - 7.25f) < 1e-4f, $"save: read back (seed {back?.World.seed}, day {back?.Day + 1})");
			Check(back?.MinRadius == RailSettings.NewRadius && back.MaxGrade == RailSettings.NewGrade, $"save: a new game's track limits are kept ({RailSettings.LimitText})");
			TrackLimits(new SaveData()); Check(RailSettings.MinRadius == 20 && RailSettings.MaxGrade == 1, $"save: a game from before the limits stays free ({RailSettings.LimitText})");
			TrackLimits(back);
			float lenA = World.Net.Segs.Sum(s => s.L), lenB = back?.Segs.Sum(s => s.L) ?? -1;
			int spA = World.Net.Segs.Sum(s => s.Spans?.Count ?? 0), spB = back?.Segs.Sum(s => s.Spans?.Count ?? 0) ?? -1;
			Check(back != null && back.Segs.Count == World.Net.Segs.Count && Math.Abs(lenA - lenB) < 0.01f && spA == spB && back.Nodes.Count == World.Net.Nodes.Count,
				$"save: track the same ({back?.Segs.Count} pieces, {lenB:0.0} m, {spB} bridges/tunnels)");
			var p0 = back?.Segs.FirstOrDefault(); var p1 = World.Net.Segs.FirstOrDefault();
			Check(p0 != null && p0.X0 == p1.X0 && p0.K == p1.K && (p0.Prof?.Length ?? 0) == (p1.Prof?.Length ?? 0) && (p0.Spans?.FirstOrDefault()?.Type ?? ' ') == (p1.Spans?.FirstOrDefault()?.Type ?? ' '), "save: a piece's geometry, profile and spans survive");
			Check(Saves.List().Any(x => x.slot == "selftest"), "save: listed");
			Saves.Delete("selftest"); Check(!Saves.List().Any(x => x.slot == "selftest"), "save: deleted");
			}

			if (Want("trains")) {
			// trains: one on the demo line drives itself to a station, waits, leaves, turns back at the end; a red signal holds a second one
			{
				var net = World.Net; var TR = World.Trains; var s0 = net.Segs.OrderByDescending(q => q.L).First();
				int nSt = net.Stations.Count, nSig = net.Signals.Count;
				var sta = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.5f, Len = 88 });
				var q0 = TrackGeo.Point(net.Segs[0], 2); var tr = TR.Add(new Vector3(q0.x, 0, q0.z), 3);
				Check(tr != null && Math.Abs(tr.Length - (15.2f + 8 + 45 + 5 * Trains.Couple)) < 0.01f && tr.Pose.Length == 5, $"trains: added ({tr?.Veh.Count} vehicles, {tr?.Length:0.0} m)");
				int at = -1, left = -1, rev = -1; float vmax = 0; var x0 = tr?.Pose[0].Origin ?? Vector3.Zero;
				for (int i = 0; i < 12000 && tr != null; i++)
				{
					TR.Step(0.1); vmax = Math.Max(vmax, tr.Kmh);
					if (at < 0 && tr.Status.StartsWith("At ")) at = i;
					if (at >= 0 && left < 0 && tr.LastStation == sta.Id) left = i;
					if (rev < 0 && tr.Rev < 0) { rev = i; break; }
				}
				Check(at > 0 && left > at && rev > left && vmax > 30 && vmax < 48, $"trains: runs (top {vmax:0} km/h), stops at {sta.Name} after {at / 10} s, leaves after {(left - at) / 10} s, turns back at the end after {rev / 10} s");
				bool ok = true; foreach (var p in tr?.Pose ?? Array.Empty<Transform3D>()) { var nr = net.NearestOnTrack(p.Origin.X, p.Origin.Z, 3); ok &= nr != null && MathF.Abs(TrackGeo.Y(nr.Value.seg, nr.Value.t) - p.Origin.Y) < 0.6f; }
				Check(ok, "trains: every vehicle stands on the rails");
				// a terminus: a platform 25 m from the end of the line is under the train when it stops at the buffers; it still stops there
				var fe = net.FreeEnds().First(); var fs = net.Linked(fe.Id).First();
				var term = net.PlaceStation(new Station { Seg = fs.Id, T = fs.A == fe.Id ? Math.Min(25, fs.L / 2) : Math.Max(fs.L - 25, fs.L / 2), Len = 66 });
				int served = -1; for (int i = 0; i < 20000 && tr != null; i++) { TR.Step(0.1); if (tr.LastStation == term.Id) { served = i; break; } }
				Check(served > 0, $"trains: a terminus platform by the buffers is served ({(served > 0 ? served / 10 + " s" : "never")})");
				net.Stations.Remove(term);
				// a signal between two trains: the one behind waits at it
				TR.Remove(tr); net.Stations.Remove(sta); net.RaiseChanged();
				// a signal has a direction: red for a train in the track beyond it, not for one behind it
				var lone = TR.Add(new Vector3(q0.x, 0, q0.z), 1); if (lone != null) lone.Auto = false;
				var one = net.AddSignal(s0, s0.L * 0.75f - 60); TR.Step(0.1); bool green = !TR.SignalRed(one); net.TurnSignal(one, -1); TR.Step(0.1); bool red = TR.SignalRed(net.Signals[^1]);
				Check(lone != null && green && red, $"trains: a signal looks one way: green with a train behind it ({green}), turned round red ({red})");
				net.RemoveSignal(net.Signals[^1]); TR.Remove(lone);
				var front = TR.Add(new Vector3(TrackGeo.Point(s0, s0.L * 0.75f).x, 0, TrackGeo.Point(s0, s0.L * 0.75f).z), 1); if (front != null) front.Auto = false;
				var sig = net.AddSignal(s0, s0.L * 0.75f - 60);
				var behind = TR.Add(new Vector3(q0.x, 0, q0.z), 1);
				float sigD = 1e9f;
				for (int i = 0; i < 4000 && behind != null; i++) TR.Step(0.1);
				var bq = behind?.Pose[0].Origin ?? Vector3.Zero; var sp = TrackGeo.Point(s0, sig.T); sigD = new Vector2(bq.X - sp.x, bq.Z - sp.z).Length();
				Check(behind != null && front != null && behind.Status.Contains("red") && behind.Kmh < 0.5f && TR.SignalRed(sig) && sigD < 30, $"trains: the second train waits at the red signal ({behind?.Status}, {sigD:0} m from it)");
				TR.Remove(front); for (int i = 0; i < 30; i++) TR.Step(0.1);
				Check(behind != null && !TR.SignalRed(sig) && behind.Kmh > 1, $"trains: the block clears, the signal turns green and the train goes ({behind?.Kmh:0} km/h)");
				// saved and read behind with the game
				var sv = TR.Save(); TR.Load(sv);
				Check(TR.List.Count == 1 && TR.List[0].Veh.Count == 3 && TR.List[0].Pose[0].Origin.DistanceTo(bq) < 200, $"trains: saved and loaded ({TR.List.Count} train)");
				TR.List.Clear(); net.Signals.Remove(sig); net.RaiseChanged();
				Check(net.Stations.Count == nSt && net.Signals.Count == nSig, "trains: test track restored");
			}

			// passengers, goods, orders, consist changes, track wear, money, saving them, and the train card
			{
				var net = World.Net; var TR = World.Trains; var M = World.Money; var s0 = net.Segs.OrderByDescending(q => q.L).First(); int nSt = net.Stations.Count;
				var A = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.25f, Len = 44 }); var B = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.8f, Len = 44 });
				var q0 = TrackGeo.Point(net.Segs[0], 2); var start = new Vector3(q0.x, 0, q0.z);
				foreach (var st in new[] { A, B }) { TR.Waiting[st.Id] = 40; TR.Stock[st.Id] = new() { ["produce"] = 40, ["mail"] = 0 }; }
				double cash0 = M.Cash, inc0 = M.IncToday + M.IncYesterday;
				var tr = TR.Add(start, 0, true, new List<Veh> { Veh.Coach(0), Veh.Wagon("produce") }); tr.Orders = new() { A.Id, B.Id };
				int boarded = 0; float loaded = 0; int calls = 0, lastSeen = 0;
				for (int i = 0; i < 30000 && tr != null; i++)
				{
					TR.Step(0.1); boarded = Math.Max(boarded, tr.OnBoard); loaded = Math.Max(loaded, tr.Veh[3].Load);
					if (tr.LastStation != lastSeen && tr.LastStation != 0) { lastSeen = tr.LastStation; calls++; }
					if (calls >= 2 && tr.Earned > 0) break;
				}
				Check(tr != null && boarded > 0 && loaded > 0 && tr.Earned > 0, $"trains: passengers board ({boarded}) and pay at the next station, goods load ({loaded:0} t) and are paid: € {Money.F(tr?.Earned ?? 0)} earned in {calls} calls");
				Check(M.IncToday + M.IncYesterday >= inc0 + (tr?.Earned ?? 0) - 1, $"money: the fares reach the cash (€ {Money.F(M.Cash - cash0)} since the train was bought)");
				// orders: only the far station; the near one is passed
				TR.Remove(tr);
				Station Far(Station a, Station b) { var pa = TrackGeo.Point(s0, a.T); var pb = TrackGeo.Point(s0, b.T); return new Vector2(pa.x - q0.x, pa.z - q0.z).Length() > new Vector2(pb.x - q0.x, pb.z - q0.z).Length() ? a : b; }
				var far = Far(A, B); var near = far == A ? B : A;
				var t2 = TR.Add(start, 1); t2.Orders = new() { far.Id }; bool stoppedNear = false; int reached = -1;
				for (int i = 0; i < 20000; i++) { TR.Step(0.1); if (t2.Status == "At " + near.Name) stoppedNear = true; if (t2.Status.StartsWith("At " + far.Name)) { reached = i; break; } }
				Check(reached > 0 && !stoppedNear, $"trains: with orders it runs past {near.Name} to {far.Name} ({(reached > 0 ? reached / 10 + " s" : "never")}{(stoppedNear ? ", but stopped on the way" : "")})");
				// a timetable: leaves on the next whole quarter hour
				t2.Interval = 15; t2.Arrived = false; t2.LastStation = 0; for (int i = 0; i < 3; i++) TR.Step(0.1);
				Check(t2.DepAt >= 0 && t2.DepAt % 15 == 0 && t2.Status.Contains("departs"), $"trains: a timetable gives the departure ({t2.Status})");
				t2.Interval = 0;
				// vehicles: add a coach and take it off again (standing)
				double exp0 = M.ExpToday; int nv = t2.Veh.Count; var err = TR.AddCar(t2, Veh.Coach(0));
				Check(err == null && t2.Veh.Count == nv + 1 && M.ExpToday - exp0 >= Money.CarCost - 1, $"trains: a coach added ({err ?? "ok"}, € {Money.F(M.ExpToday - exp0)} spent)");
				err = TR.RemoveCar(t2); Check(err == null && t2.Veh.Count == nv, $"trains: the coach taken off again ({err ?? "ok"})");
				// money: borrowing, repaying, interest, a new train paid
				double l0 = M.Loan; M.Borrow(); bool bor = M.Loan == l0 + Money.Step; double c1 = M.Cash; M.NewDay(4); double interest = c1 - M.Cash; M.Repay();
				Check(bor && Math.Abs(interest - M.Loan * 0 - (l0 + Money.Step) * 0.05 / 4) < 1 && M.Loan == l0, $"money: borrowed, interest € {Money.F(interest)} a day, repaid (loan € {Money.F(M.Loan)})");
				{ double fc0 = M.Cash; M.Free = true; M.Spend(99999, "test"); bool keep = M.Cash == fc0, has = M.Has(1e12), can = M.CanBuild; M.Free = false;
				  Check(keep && has && can && !M.Has(1e12), $"money: free building costs nothing (cash kept: {keep}), and prices are back after"); }
				M.Baseline(net, TR); exp0 = M.ExpToday; var t3 = TR.Add(new Vector3(TrackGeo.Point(s0, s0.L * 0.55f).x, 0, TrackGeo.Point(s0, s0.L * 0.55f).z), 0); M.Check(net, TR);
				Check(t3 != null && Math.Abs(M.ExpToday - exp0 - Money.TrainPrice(2)) < 1, $"money: a new train is paid (€ {Money.F(M.ExpToday - exp0)})");
				if (t3 != null) TR.Sell(t3);
				// track wear: running wears the track, worn track slows trains, repairs cost money
				Trains.WearOn = true; foreach (var q in net.Segs) q.Wear = 0; t2.LastStation = far.Id; t2.Orders.Clear();
				for (int i = 0; i < 600; i++) TR.Step(0.1);
				float worn = net.Segs.Max(q => q.Wear); foreach (var q in net.Segs) q.Wear = 0.9f; TR.Step(0.1);
				Check(worn > 0 && t2.WearCap != null && MathF.Abs(t2.WearCap.Value * 3.6f - 40) < 0.5f, $"wear: running wears the track ({worn * 100:0.000} %), worn track caps the speed at {t2.WearCap * 3.6f:0} km/h");
				exp0 = M.ExpToday; float wc = TR.WornCost(); int fixedN = TR.RepairAll();
				Check(fixedN == net.Segs.Count && net.Segs.All(q => q.Wear == 0) && M.ExpToday - exp0 >= wc - 1, $"wear: {fixedN} pieces repaired for € {Money.F(wc)}");
				Trains.WearOn = Settings.D.TrackWear;
				// saving: orders, vehicles, loads, passengers
				t2.Auto = false; t2.V = 0; t2.Orders = new() { A.Id }; t2.Interval = 30; var addErr = TR.AddCar(t2, Veh.Wagon("mail")); t2.Auto = true; t2.Veh[^1].Load = 12; t2.Pax.Add(new Pax { From = A.Id, Dest = B.Id, N = 7 });
				var sv = Saves.FromJson(Saves.ToJson(new SaveData { Trains = TR.Save(), Stops = TR.SaveStops() }));
				TR.Load(sv.Trains); TR.LoadStops(sv.Stops); var t4 = TR.List.FirstOrDefault();
				Check(t4 != null && t4.Orders.SequenceEqual(new[] { A.Id }) && t4.Interval == 30 && t4.Veh[^1].Cargo == "mail" && t4.Veh[^1].Load == 12 && t4.OnBoard == 7 && TR.Waiting.ContainsKey(A.Id),
					$"trains: saved and loaded with orders, wagons, loads and passengers ({t4?.Veh.Count} vehicles, {t4?.OnBoard} aboard{(addErr != null ? ", " + addErr : "")})");
				// the card: tapping the train selects it; the cab view rides along
				if (t4 != null)
				{
					Cam.Follow = null; Cam.Target = t4.Pose[0].Origin; Cam.Dist = 45; Cam.Pitch = 0.6f; await Frames(2);
					var spt = Cam.Unproject(t4.Pose[0].Origin + t4.Pose[0].Basis.Y * 2); var picked = ui.PickTrain(spt); ui.ShowCard(t4);
					Check(picked == t4 && ui.Selected == t4, $"trains: tapping the train picks it and shows its card ({picked?.Name})");
					ui.EnterCab(t4); await Frames(2); float cd = Cam.World.DistanceTo(t4.Pose[0].Origin);
					Check(ui.InCab && cd < 8, $"trains: the cab view sits on the loco ({cd:0.0} m from its middle)");
					ui.Back(); Check(!ui.InCab, "trains: back leaves the cab"); ui.Back(); Check(ui.Selected == null, "trains: back closes the card");
				}
				var sfx = World.TrainsView.Sfx; Check(sfx.Chuff?.Data.Length > 1000 && sfx.Whistle?.Data.Length > 1000 && sfx.Clack?.Data.Length > 100, "sound: chuff, whistle and rail joint made");
				TR.List.Clear(); net.Stations.Remove(A); net.Stations.Remove(B); TR.Waiting.Clear(); TR.Stock.Clear(); net.RaiseChanged();
				Check(net.Stations.Count == nSt, "trains: second test track restored");
			}
			}

			if (Want("villages")) {
			// villages: laid out on the land, houses on level dry plots apart from each other, drawn; a village by the line gets passengers
			// to its station, grows when trains carry them (building sites, then houses, the next level), and its growth is saved
			{
				var VL = World.Villages; var net = World.Net; var TR = World.Trains;
				Check(VL.List.Count > 0 && VL.Houses.Count >= VL.List.Count * 4, $"villages: {VL.List.Count} laid out with {VL.Houses.Count} houses ({string.Join(", ", VL.List.Select(v => $"{v.Name} {v.Plan} {v.Houses.Count}"))})");
				float dev = 0, ins = MathF.Max(2, T.cs); bool apart = true, dry = true;
				foreach (var h in VL.Houses.Where(q => !q.Gone))
				{
					foreach (var c in new[] { h.Rect.W(h.Rect.X0 + ins, h.Rect.Z0 + ins), h.Rect.W(h.Rect.X1 - ins, h.Rect.Z0 + ins), h.Rect.W(h.Rect.X1 - ins, h.Rect.Z1 - ins), h.Rect.W(h.Rect.X0 + ins, h.Rect.Z1 - ins) }) dev = MathF.Max(dev, MathF.Abs(T.SampleH(c.X, c.Y) - h.Y));
					if (T.SampleWater(h.X, h.Z).presence > 0) dry = false;
					foreach (var o in VL.Houses) if (o != h && !o.Gone && MathF.Abs(o.X - h.X) < 45 && MathF.Abs(o.Z - h.Z) < 45 && VRect.Hit(h.Rect, o.Rect)) apart = false;
				}
				Check(dev < 0.3f && apart && dry, $"villages: plots level (worst point {ins:0} m inside a corner {dev * 100:0} cm), dry, none overlapping");
				Check(VL.List.Select(v => v.Name).Distinct().Count() == VL.List.Count, "villages: every name different");
				await Frames(2);
				Check(World.VillagesView.HouseCount == VL.Houses.Count(h => !h.Gone && h.Done), $"villages: {World.VillagesView.HouseCount} houses drawn as kit buildings");
				{
					var v0 = VL.List[0]; Cam.Follow = null; Cam.Target = new Vector3(v0.X, T.SampleH(v0.X, v0.Z), v0.Z); Cam.Dist = 200; Cam.Pitch = 0.6f; await Frames(2);
					var pv = ui.PickVillage(Cam.Unproject(new Vector3(v0.X, T.SampleH(v0.X, v0.Z) + 38, v0.Z))); if (pv != null) ui.ShowVillage(pv); bool open = ui.SheetOpen; ui.CloseSheet();
					Check(pv == v0 && open, $"villages: tapping {v0.Name}'s name shows the village");
				}
				// a village by the test line
				var s0 = net.Segs.OrderByDescending(q => q.L).First(); var mq = TrackGeo.Point(s0, s0.L * 0.5f); var side = new Vector2(-MathF.Sin(mq.h), MathF.Cos(mq.h));
				Village tv = null; string why = "";
				foreach (float off in new[] { 140f, -140f, 200f, -200f, 270f, -270f, 340f, -340f }) { var c = new Vector2(mq.x, mq.z) + side * off; if (T.SampleWater(c.X, c.Y).presence > 0) continue; tv = VL.Found(T, World.P, c.X, c.Y, 5); if (tv.Houses.Count >= 3) break; why += $" {off:0} m: {tv.Plan}, {tv.Ways.Count} ways, {tv.Houses.Count} houses;"; VL.Remove(tv); tv = null; }
				if (tv == null) Log.Warn("villages: no room by the line:" + why);
				var A = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.5f - 50, Len = 44 }); var B = net.PlaceStation(new Station { Seg = s0.Id, T = s0.L * 0.5f + 50, Len = 44 });
				var pa = TrackGeo.Point(s0, A.T); var av = VL.Nearest(pa.x, pa.z);   // the village the station serves
				var sup = TR.Supply(A);
				Check(tv != null && tv.Houses.Count >= 3 && MathF.Abs(sup.rate - 0.05f * World.P.people) < 1e-4f && sup.cap == 16, $"villages: {tv?.Name} by the line ({tv?.Houses.Count} houses), its station gets {sup.rate * 60:0.0} passengers a minute, up to {sup.cap:0}");
				{ // the town badge follows the settings: smaller than before, a line with what is switched on
				  var bv = VL.List.FirstOrDefault(v => World.VillagesView.BadgeOf(v) != null); var SD = Settings.D; bool g0 = SD.TownShowGrowth, h0 = SD.TownShowHouses;
				  SD.TownShowGrowth = true; SD.TownShowHouses = true; var bb = bv == null ? null : World.VillagesView.BadgeOf(bv); SD.TownShowGrowth = g0; SD.TownShowHouses = h0;
				  Check(bb != null && bb.Value.name == bv.Name && bb.Value.info.Contains("growth") && bb.Value.info.Contains("houses") && bb.Value.px < 0.0012f, $"town badge: '{bb?.name}' / '{bb?.info}' at {bb?.px * 1e4:0.0}e-4 px"); }
				TR.Waiting[A.Id] = 40; TR.Waiting[B.Id] = 40; float gp0 = av?.Gp ?? 0; int tr0 = av?.Trans ?? 0;
				// village life: lamps along the streets, people on the street graph, a crowd on the platform that boards the train
				var PP = World.People; var night0 = PP.Night; PP.Night = () => 0; PP.List.Clear();
				await Frames(2); for (ulong tl = Time.GetTicksMsec(); World.VillagesView.LampCount != VL.List.Sum(v => VL.Lamps(v).Count) && Time.GetTicksMsec() - tl < 5000;) await Frames(1);   // the view draws the new villages in slices of a few ms: on a busy computer that takes more frames
				{
					var lp = VL.List.SelectMany(v => VL.Lamps(v).Select(q => (v, q))).ToList();
					bool offPlots = lp.All(l => !l.v.Houses.Any(h => !h.Gone && h.Rect.In(l.q.X, l.q.Z, 1.0f)));
					Check(World.VillagesView.LampCount > 0 && World.VillagesView.LampCount == lp.Count && offPlots, $"people: {World.VillagesView.LampCount} street lamps drawn of {lp.Count}, none on a plot ({offPlots})");
					var hs = tv?.Houses.Where(h => !h.Gone && h.Done).ToList() ?? new();
					var path = hs.Count >= 2 ? PP.Path(tv, hs[0].Front, hs[^1].Front) : null;
					bool onStreet = path != null && path.Skip(1).SkipLast(1).All(p => tv.Ways.Any(W => W.P.Zip(W.P.Skip(1), (a, b) => DistSeg(p, new Vector4(a.X, a.Y, b.X, b.Y))).Min() < 1.5f) || tv.Houses.Any(h => h.Front.DistanceTo(p) < 0.5f) || (tv.Plaza is Vector3 pz && new Vector2(pz.X, pz.Y).DistanceTo(p) < 0.5f));
					Check(path != null && path.Count >= 3 && onStreet, $"people: a way along {tv?.Name}'s streets and paths from gate to gate ({path?.Count} points)");
					var ss = PP.Stations.Find(q => q.Id == A.Id);
					for (int i = 0; i < 1800; i++) PP.Step(0.1f);
					int strollers = PP.Count(WState.Stroll); bool inVil = PP.List.Where(w => w.S == WState.Stroll).All(w => new Vector2(w.X - w.V.X, w.Z - w.V.Z).Length() < w.V.R + 60);
					var waiting = PP.List.Where(w => w.St == A.Id && w.S == WState.Wait).ToList();
					bool onPlat = ss != null && waiting.All(w => { var l = ss.F.AffineInverse() * new Vector3(w.X, w.Y ?? -9, w.Z); return MathF.Abs(l.Y - TrackNet.PlatY) < 0.05f && l.Z > 1.9f && l.Z < 5.6f && MathF.Abs(l.X) <= ss.Half; });
					Check(strollers > 0 && inVil && waiting.Count >= 5 && onPlat && PP.AtStation(A.Id) <= People.CrowdMax,
						$"people: {strollers} strolling in their villages, {waiting.Count} waiting on {A.Name}'s platform ({PP.AtStation(A.Id)} with those on the way)");
				}
				var q0 = TrackGeo.Point(net.Segs[0], 2); var tr = TR.Add(new Vector3(q0.x, 0, q0.z), 2);
				for (int i = 0; i < 20000 && tr != null && (av?.Gp ?? 0) <= gp0 + 5; i++) { TR.Step(0.1); PP.Step(0.1f); }
				for (int i = 0; i < 300; i++) PP.Step(0.1f);
				Check(PP.NBoarded > 0 && PP.NAlighted > 0 && !PP.List.Any(w => w.S == WState.Board && w.Bp == null), $"people: {PP.NBoarded} stepped onto the train, {PP.NAlighted} got off and walk home");
				{ int day = PP.Count(WState.Stroll); PP.Night = () => 1; for (int i = 0; i < 1200; i++) PP.Step(0.1f); int nt = PP.Count(WState.Stroll); PP.Night = night0;
				  Check(nt < day * 0.5f, $"people: at night most go home ({day} → {nt} strolling)"); }
				Check(av != null && av.Gp > gp0 + 5 && av.Trans > tr0, $"villages: the trains carry {av?.Trans - tr0} people of {av?.Name}, growth {gp0:0} → {av?.Gp:0}");
				TR.List.Clear(); net.Stations.Remove(A); net.Stations.Remove(B); net.RaiseChanged();
				// growth: more points, building sites, houses, a level
				tv = VL.List.Where(v => v != tv).OrderByDescending(v => v.Houses.Count(h => !h.Gone)).First();   // the biggest village grows
				if (tv != null)
				{
					int n0 = tv.Houses.Count(h => !h.Gone); VL.AddGrowth(tv, 120); bool sawSite = false;
					for (int i = 0; i < 40000 && (tv.Houses.Count(h => !h.Gone) < n0 + 3 || VL.Building.Count > 0); i++) { VL.Step(0.1); if (VL.Building.Count > 0 && !sawSite) { await Frames(2); sawSite = World.VillagesView.SiteCount > 0; } }
					int n1 = tv.Houses.Count(h => !h.Gone);
					Check(n1 >= n0 + 3 && tv.Level == 1 && sawSite && VL.Building.Count == 0, $"villages: growth points build houses ({n0} → {n1}, a building site drawn first), {tv.Name} is a {Villages.Levels[tv.Level].name.ToLower()}");
					// saved: the growth replays on the laid-out village
					var sv = Saves.FromJson(Saves.ToJson(new SaveData { Villages = VL.Save() })).Villages;
					foreach (var h in tv.Houses.Skip(tv.GenHouses)) VL.Houses.Remove(h);
					tv.Houses.RemoveRange(tv.GenHouses, tv.Houses.Count - tv.GenHouses); tv.Ways.RemoveRange(tv.GenWays, tv.Ways.Count - tv.GenWays); tv.Log.Clear(); tv.Gp = 0;
					VL.Load(sv);
					Check(tv.Houses.Count(h => !h.Gone) == n1 && tv.Level == 1, $"villages: growth saved and replayed ({tv.Houses.Count(h => !h.Gone)} houses)");
				}
			}
			}

			if (Want("building")) {
			// building: pieces, joining, a junction, drawing, undo
			{
				World.Money.Cash = Math.Max(World.Money.Cash, 1e8);   // (each piece is paid at once: this section builds a lot)
				var net = World.Net; int segs0 = net.Segs.Count, undo0 = net.UndoCount;
				var e0 = net.FreeEnds().Last(); var st = BuildStart.Of(e0);
				var pl = Planner.Pieces(net, st, 0, 30, ProfileMode.Follow, 0);
				Check(pl.Ok && pl.Pieces.Count == 1 && Math.Abs(pl.Length - 30) < 0.01f, $"build: a 30 m straight piece from the line's end ({pl.Msg})");
				var e1 = net.AddPieces(e0, pl.Pieces, pl.Snap);
				var pr = Planner.Pieces(net, BuildStart.Of(e1), 1, 30, ProfileMode.Fixed, 0.02f);
				Check(pr.Ok && pr.Pieces[0].K > 0 && Math.Abs(pr.Pieces[0].K * pr.Pieces[0].L - Planner.Turn) < 1e-3f && Math.Abs(TrackGeo.Grade(pr.Pieces[0], 0) - e1.G) < 0.008f && Enumerable.Range(0, 11).All(i => Math.Abs(TrackGeo.Grade(pr.Pieces[0], pr.Length * (0.5f + i * 0.05f)) - 0.02f) < 0.0005f) && Math.Abs((pr.Pieces[0].Y1 - TrackGeo.Y(pr.Pieces[0], pr.Length / 2)) / (pr.Length / 2) - 0.02f) < 0.0005f,
					$"build: a gentle right curve turns 22.5°, leaves at the {e1.G * 100:0.0} % of the track before it and climbs 2 % all along its second half ({pr.Msg})");
				// the ghost label: price (the same as what building it costs), length, curve radius and grade; a bad plan says why
				{
					string lab = Builder.LabelFor(pr); double pc = Money.PlanCost(pr), segC = pr.Pieces.Sum(q => Money.Cost(q.L, q.Spans));
					Check(lab.Contains("€ " + Money.F(pc)) || lab.StartsWith("Free"), $"build label: shows the price ({lab.Replace("\n", " | ")})");
					Check(lab.Contains($"{pr.Length:0} m") && lab.Contains("radius") && lab.Contains("%") && Math.Abs(pc - segC) < 1 && pc >= 30 * 110, $"build label: length, curve, grade; price € {pc:0}");
					Check(pr.MinR < 1e8f && pr.Steep > 0.015f, $"build label: plan stats (R {pr.MinR:0} m, {pr.Steep * 100:0.0} %)");
					var badSt = new BuildStart { X = 2, Z = 2, Y = 0, H = 0 }; var bad = Planner.Pieces(net, badSt, 0, 30, ProfileMode.Follow, 0);
					Check(!bad.Ok && Builder.LabelFor(bad).StartsWith("Cannot build"), $"build label: a plan off the world's edge says why ({Builder.LabelFor(bad).Replace("\n", " | ")})");
				}
				// the limits: every way to plan keeps to them, also a climb right after a descent, a wild stroke and a cliff of a height difference
				{
					float gm = RailSettings.MaxGrade, rm = RailSettings.MinRadius; bool In(Plan p) => p != null && p.Ok && p.Steep <= gm * 1.01f && p.MinR >= rm * 0.979f;
					var dn = BuildStart.Of(e1); dn.G = -gm; var up = Planner.Pieces(net, dn, 0, 60, ProfileMode.Fixed, 1f);
					Check(In(up) && up.Pieces[0].Y1 > dn.Y, $"limits: up after down stays within {gm * 100:0.#} % ({up.Msg})");
					var sharp = Planner.Pieces(net, BuildStart.Of(e1), 2, 30, ProfileMode.Follow, 0); Check(In(sharp), $"limits: the sharpest piece ({sharp.Msg})");
					var zig = new List<Vector2>(); var zs = new Vector2(e1.X, e1.Z); var zd = new Vector2(MathF.Cos(e1.H), MathF.Sin(e1.H));
					for (int i = 0; i <= 80; i++) zig.Add(zs + zd * i * 5 + zd.Orthogonal() * 40 * MathF.Sin(i * 0.25f));
					var zp = Planner.Draw(net, BuildStart.Of(e1), zig, null, ProfileMode.Follow); Check(In(zp), $"limits: a wild stroke is drawn with gentle curves ({zp?.Msg})");
					var hi = new TNode { X = e1.X + zd.X * 200, Z = e1.Z + zd.Y * 200, Y = e1.Y + 30, H = e1.H + Mathf.Pi };
					var cl = Planner.Make(BuildStart.Of(e1), new List<Piece> { Planner.PieceGeom(BuildStart.Of(e1), 0, 200) }, hi, ProfileMode.Follow); Check(!cl.Ok && cl.Msg.Contains("%"), $"limits: 30 m up over 200 m is refused ({cl.Msg})");
					string no = BuildTool.NoRoute(new Route.End { X = e1.X, Z = e1.Z, Y = e1.Y }, new Route.End { Node = hi, X = hi.X, Z = hi.Z }, Route.Prefer.Scenic); Check(no.Contains("30 m higher") && no.Contains("750 m of track"), $"limits: no route says why ({no})");
					// a platform on a climb: the line beside it stays within the limit (it was up to 7.7 % on a 4 % climb); no room for that: refused
					{
						(Station st, string msg, float worst, float dev, float moved) Climb(float up, float flat)
						{
							var ps = new List<Piece>(); float y = 300, x = 200; foreach (var (l, g) in new[] { (flat, 0f), (up, gm), (flat, 0f) }) { if (l <= 0) continue; ps.Add(new Piece { X0 = x, Z0 = 900, L = l, Y0 = y, Y1 = y + g * l, G0 = g, G1 = g }); x += l; y += g * l; }
							int k0 = net.Segs.Count; net.AddPieces(null, ps); var sg = net.Segs[k0 + (flat > 0 ? 1 : 0)]; var gs = new Station { Seg = sg.Id, T = sg.L / 2, Side = 1, Len = 44 }; var old = net.Segs.Skip(k0).ToList();
							string m = net.WhyNotLevel(gs); if (m != null) { net.Undo(); return (null, m, 0, 0, 0); }
							var st2 = net.PlaceStation(gs); var segs = net.Segs.Skip(k0).ToList(); float w = segs.Max(q => { float b = 0; for (float t = 1; t < q.L; t += 2) b = Math.Max(b, MathF.Abs(TrackGeo.Y(q, t + 1) - TrackGeo.Y(q, t - 1)) / 2); return b; }), hh2 = TrackNet.PlatformHalf(st2), d = 0, f = net.StationFrame(st2).Value.Origin.Y;
							foreach (float u in new[] { -hh2, -hh2 / 2, 0, hh2 / 2, hh2 }) d = Math.Max(d, MathF.Abs(net.PlatformFrame(st2, u).Value.Origin.Y - f)); float mv = MathF.Abs(TrackGeo.Y(segs[0], 0) - TrackGeo.Y(old[0], 0)); net.Undo(); net.Undo(); return (st2, "", w, d, mv);
						}
						var c1 = Climb(160, 400); var c2 = Climb(700, 0); var c3 = Climb(2200, 0);
						Check(c1.st != null && c1.worst <= gm * 1.02f && c1.dev < 0.02f && c1.moved < 0.01f, $"station on a {gm * 100:0.#} % climb: level to {c1.dev * 100:0.0} cm, the line beside it at most {c1.worst * 100:0.00} %, its far end stays ({c1.moved:0.00} m) {c1.msg}");
						Check(c2.st != null && c2.worst <= gm * 1.02f && c2.dev < 0.02f && c2.moved is > 0.3f and < 3, $"station on a line that climbs to its free ends: at most {c2.worst * 100:0.00} %, the end moves {c2.moved:0.0} m {c2.msg}");
						Check(c3.st == null && c3.msg.Contains("flatter"), $"station on an endless climb is refused: {c3.msg}");
					}
					// a very expensive plan says so, in amber
					{
						var dearP = new Plan { Ok = true, Msg = "2000 m", Tunnel = 1200, Pieces = new List<Piece> { new() { L = 2000, Spans = new List<Span> { new() { T0 = 0, T1 = 1200, Type = 't' } } } } }; var cheapP = new Plan { Ok = true, Msg = "2000 m", Pieces = new List<Piece> { new() { L = 2000 } } };
						string dl = Builder.LabelFor(dearP), cl2 = Builder.LabelFor(cheapP); Check(dl.Contains("Very expensive: 1.2 km of tunnel") && !cl2.Contains("expensive"), $"expensive line: {dl.Replace("\n", " | ")}; an ordinary one: {cl2.Replace("\n", " | ")}");
					}
					Check($"{11.3f:0.0} %" == "11.3 %" && Money.F(19282) == "19.282", "numbers: a point in percentages, Dutch thousands in money");
				}
				var e2 = net.AddPieces(e1, pr.Pieces, pr.Snap);
				// a second line off to the side, its free end facing back: draw an S-curve over to it, it must join up
				var outDir = new Vector2(MathF.Cos(e2.H), MathF.Sin(e2.H)); var side = new Vector2(-outDir.Y, outDir.X);
				var a0 = new Vector2(e2.X, e2.Z); var q0 = a0 + outDir * 380 + side * 110;
				var sb = new BuildStart { X = q0.X, Z = q0.Y, Y = e2.Y + 6, H = e2.H };   // near the first line's height: the ground there may be out of reach at 4 %
				var lb = Planner.Pieces(net, sb, 0, 40, ProfileMode.Fixed, 0); net.AddPieces(null, lb.Pieces);
				var other = net.Nodes.OrderBy(n => new Vector2(n.X, n.Z).DistanceTo(q0)).First();
				var trail = new List<Vector2>();
				for (int i = 0; i <= 60; i++) { float u = i / 60f; trail.Add((1 - u) * (1 - u) * (1 - u) * a0 + 3 * (1 - u) * (1 - u) * u * (a0 + outDir * 150) + 3 * (1 - u) * u * u * (q0 - outDir * 150) + u * u * u * q0); }
				var dp = Planner.Draw(net, BuildStart.Of(e2), trail, other, ProfileMode.Follow);
				Check(dp != null && dp.Pieces.Count >= 2 && dp.Length > 350, $"build: a drawn line follows the stroke ({dp?.Pieces.Count} pieces, {dp?.Length:0} m: {dp?.Msg})");
				Check(dp?.Snap == other && dp.Ok, $"build: the drawn line joins the other line's end ring ({(dp?.Snap != null ? "joined" : "not joined")}, ok {dp?.Ok})");
				if (dp != null && dp.Ok && dp.Snap != null) { net.AddPieces(e2, dp.Pieces, dp.Snap); Check(net.Links(other.Id) == 2, "build: the two lines are one now"); }
				// a junction: split a piece, branch off it
				var mid = net.Segs.OrderByDescending(q => q.L).First(); int nSeg = net.Segs.Count;
				var jn = net.Split(mid, mid.L / 2);
				Check(net.Segs.Count == nSeg + 1 && net.Links(jn.Id) == 2, $"build: a piece split for a junction ({mid.L:0} m into two)");
				var jp = Planner.Pieces(net, new BuildStart { Node = jn, X = jn.X, Z = jn.Z, Y = jn.Y, H = jn.H, G = jn.G }, 2, 20, ProfileMode.Follow, 0);
				net.AddPieces(jn, jp.Pieces, jp.Snap); Check(net.Links(jn.Id) == 3, $"build: the branch leaves the junction (3 pieces meet, {jp.Msg})");
				// points, signals, blocks and routing at that junction
				{
					var J = net.Junction(jn.Id);
					Check(J != null && J.Trunk != J.Branches[0] && J.Trunk != J.Branches[1] && J.Branches[0] != J.Branches[1], $"points: the junction has a trunk ({J?.Trunk.Id}) and two branches ({J?.Branches[0].Id}, {J?.Branches[1].Id})");
					jn.Sw = 0; var n0 = net.Next(J.Trunk, jn.Id, false); net.Flip(jn); var n1 = net.Next(J.Trunk, jn.Id, false);
					net.Next(J.Branches[0], jn.Id, true);
					Check(n0 == J.Branches[0] && n1 == J.Branches[1] && jn.Sw == 0 && net.Next(J.Branches[1], jn.Id, false) == J.Trunk, "points: from the trunk the train follows the points, flipping changes them, trailing through sets them back");
					int b0 = net.BlockCount(); var gs = J.Trunk; var g = net.AddSignal(gs, gs.L * 0.5f); int b1 = net.BlockCount();
					bool split = net.BlockAt(gs.Id, gs.L * 0.25f) != net.BlockAt(gs.Id, gs.L * 0.75f);
					await Frames(2);
					Check(b1 == b0 + 1 && split && World.SignalsView.Count == net.Signals.Count && World.SignalsView.Arrows == net.Junctions().Count(), $"signals: one signal splits a block ({b0} → {b1} blocks), {World.SignalsView.Count} drawn, {World.SignalsView.Arrows} points arrows");
					var tus = J.Branches.Select(x => TrackView.Turns(x, net).Find(u => u.End == (x.A == jn.Id ? 0 : 1))).ToList();
					Check(tus.All(u => u != null) && tus.Count(u => u.Div) == 1 && tus.All(u => u.Lz > 3) && World.SignalsView.Blades == 2 * net.Junctions().Count(),
						$"points: a turnout (one through and one diverging track, turns {string.Join(" ", tus.Select(u => u == null ? "-" : $"div {u.Div} inner {u.Inner} lz {u.Lz:0.0}"))}), {World.SignalsView.Blades} switch blades drawn");
					var sst = new Station { Id = 99999, Seg = gs.Id, T = gs.L * 0.5f }; var br = J.Branches[1]; int toJ = br.A == jn.Id ? -1 : 1;
					float? dj = net.DistTo(sst, br, br.L * 0.5f, toJ), dAway = net.DistTo(sst, br, br.L * 0.5f, -toJ);
					float expect = br.L * 0.5f + (gs.A == jn.Id ? gs.L * 0.5f : gs.L * 0.5f);
					Check(dj != null && MathF.Abs(dj.Value - expect) < 1 && dAway != null && dAway > dj, $"routing: from a branch to a station on the trunk {dj:0} m (expected {expect:0}), the other way round {dAway:0} m");
					// a train on the trunk heading for a station on the other branch sets the points for it
					{
						var TR = World.Trains; var tgtSt = new Station { Id = 99998, Seg = br.Id, T = br.L * 0.5f, Name = "Test" }; net.Stations.Add(tgtSt);
						var at = TrackGeo.Point(gs, gs.L * 0.5f); string said = null; Action<string> hear = m => said = m; TR.Say += hear; var rt = TR.Add(new Vector3(at.x, 0, at.z), 0); TR.Say -= hear; bool set = false;
						if (rt != null) { rt.Orders = new() { tgtSt.Id }; foreach (int rv in new[] { 1, -1 }) { jn.Sw = 0; rt.Rev = rv; TR.SetPointsAhead(rt); if (jn.Sw == 1) { set = true; break; } } }
						Check(set, $"routing: a train heading for a station beyond the points sets them ({(rt == null ? "no train: " + said : "points " + jn.Sw + $", trunk {gs.L:0} m")})");
						TR.List.Clear(); net.Stations.Remove(tgtSt); jn.Sw = 0;
					}
					net.Undo(); Check(net.Signals.Count == 0 && net.Links(jn.Id) == 3, "signals: undo takes the signal away again");
				}
				// the route planner: from the line's end to a spot ~1 km off on land, a real search
				{
					var ra = net.FreeEnds().First(); var dir = new Vector2(MathF.Cos(ra.H), MathF.Sin(ra.H));
					Vector2 tgt = new(ra.X, ra.Z); for (int i = 0; i < 40; i++) { var c2 = new Vector2(ra.X, ra.Z) + dir.Rotated(i * 0.4f) * 900; if (c2.X > 100 && c2.Y > 100 && c2.X < T.W - 100 && c2.Y < T.W - 100 && TrackGeo.Water0(c2.X, c2.Y).presence <= 0 && T.SampleH(c2.X, c2.Y) > (T.Sea ?? -1e9f) + 5 && MathF.Abs(T.SampleH(c2.X, c2.Y) - ra.Y) < 900 * RailSettings.MaxGrade) { tgt = c2; break; } }
					var tr0 = Time.GetTicksMsec();
					var res = Route.Plan(new Route.End { Node = ra, X = ra.X, Z = ra.Z, Y = ra.Y, H = ra.H }, new Route.End { X = tgt.X, Z = tgt.Y, Y = TrackGeo.Ground0(tgt.X, tgt.Y) + TrackGeo.FormationDrop }, Route.Prefer.Scenic, () => false);
					var rp = res == null ? null : Planner.Make(BuildStart.Of(ra), res.Pieces, null, ProfileMode.Follow, target: res.Target);
					float endGap = rp == null ? -1 : new Vector2(rp.End.X - tgt.X, rp.End.Z - tgt.Y).Length();
					Check(rp != null && rp.Ok && endGap < 2 && rp.Steep <= RailSettings.MaxGrade * 1.01f && rp.MinR >= RailSettings.MinRadius * 0.979f, $"route: found in {Time.GetTicksMsec() - tr0} ms ({res?.Steps} steps, rung {res?.Steep}), {rp?.Length:0} m for {new Vector2(ra.X - tgt.X, ra.Z - tgt.Y).Length():0} m, ends {endGap:0.0} m from the target: {rp?.Msg}");
				}
				// a station: on a straight line laid level-ish, the platform made level, kept through a split, and removed by undo
				{
					var se0 = net.FreeEnds().First(); var sst = BuildStart.Of(se0);
					var sp0 = Planner.Make(sst, new List<Piece> { Planner.PieceGeom(sst, 0, 160) }, null, ProfileMode.Follow);
					var se = net.AddPieces(se0, sp0.Pieces); var sseg = net.Segs.Last();
					var g = new Station { Seg = sseg.Id, T = sseg.L / 2, Side = 1, Len = 44 }; net.FitPlatform(g);
					var chk = net.CheckStation(g); int u0 = net.UndoCount;
					var sta = net.PlaceStation(g); var f0 = net.StationFrame(sta).Value.Origin; float hh = TrackNet.PlatformHalf(sta), dev = 0;
					foreach (float x in new[] { -hh, -hh / 2, 0, hh / 2, hh }) { var pf = net.PlatformFrame(sta, x); if (pf != null) dev = Math.Max(dev, MathF.Abs(pf.Value.Origin.Y - f0.Y)); }
					Check(net.Stations.Count == 1 && dev < 0.05f, $"station: built ({chk.msg}{(chk.ok ? "ok here" : "")}), platform level to {dev * 100:0.0} cm over {2 * hh:0} m, {World.StationsView.Count} drawn");
					net.Split(net.SegById(sta.Seg), sta.T - 10); var f1 = net.StationFrame(sta).Value.Origin;
					Check(f1.DistanceTo(f0) < 0.05f, $"station: still in place after its piece is split ({f1.DistanceTo(f0) * 100:0.0} cm)");
					var pfar = net.PlatformFrame(sta, hh); Check(pfar != null, "station: platform pieces follow the track over a joint");
					// the grand station's second track: parallel 7.2 m out, on the side away from the building, its platform opposite
					sta.Town = true; sta.Len = 60; net.FitPlatform(sta); var (stw, tmsg) = net.AddTwin(sta);
					if (stw != null)
					{
						var fm = net.StationFrame(sta).Value; var ft = net.StationFrame(stw).Value; var lt = fm.AffineInverse() * ft.Origin;
						Check(MathF.Abs(lt.Z + TrackNet.TwinGap) < 0.1f && MathF.Abs(lt.X) < 0.1f && ft.Basis.Z.Dot(fm.Basis.Z) < -0.99f,
							$"second track: its platform {lt.Z:0.00} m across, {lt.X:0.00} m along, facing out; {net.FreeEnds().Count()} free ends");
					}
					else Check(false, "second track: " + tmsg);
					while (net.UndoCount > u0) net.Undo();
					Check(net.Stations.Count == 0, "station: undo removes it");
					// on a hillside (more than the old 8 m limit across the footprint): accepted, the ground dug level, banks without cliffs
					{
						Station hill = null; float rise = 0;
						foreach (var hs in net.Segs.ToList()) for (float ht = 30; ht < hs.L - 30 && hill == null; ht += 15) foreach (int hsd in new[] { 1, -1 })
							{
								var hg = new Station { Seg = hs.Id, T = ht, Side = hsd, Len = 44 }; net.FitPlatform(hg); if (!net.CheckStation(hg).ok) continue;
								var hf = net.StationFrame(hg).Value; float hlo = 1e9f, hhi = -1e9f; float hl2 = TrackNet.PlatformHalf(hg);
								foreach (float a2 in new[] { -hl2, 0, hl2 }) foreach (float b2 in new[] { 0f, 8, 15 }) { var w2 = hf * new Vector3(a2, 0, b2); float gy = TrackGeo.Ground0(w2.X, w2.Z); hlo = Math.Min(hlo, gy); hhi = Math.Max(hhi, gy); }
								if (hhi - hlo > 8.5f) { hill = hg; rise = hhi - hlo; break; }
							}
						if (hill == null) Check(true, "station on a hillside: no steep enough place along this line (skipped)");
						else
						{
							int u1 = net.UndoCount; var hst = net.PlaceStation(hill); var hf = net.StationFrame(hst).Value; float yG = hf.Origin.Y - 0.25f, flat = 0, cliff = 0;
							for (float a2 = -15; a2 <= 15; a2 += 3) for (float b2 = 4; b2 <= 12; b2 += 2) { var w2 = hf * new Vector3(a2, 0, b2); flat = Math.Max(flat, MathF.Abs(T.SampleH(w2.X, w2.Z) - yG)); }
							for (float a2 = -15; a2 <= 15; a2 += 5) { float prev = float.NaN; for (float b2 = 16; b2 <= 70; b2 += 4) { var w2 = hf * new Vector3(a2, 0, b2); float h2 = T.SampleH(w2.X, w2.Z); if (!float.IsNaN(prev)) cliff = Math.Max(cliff, MathF.Abs(h2 - prev) / 4); prev = h2; } }
							Check(flat < 0.9f && cliff < 1.5f, $"station on a hillside ({rise:0} m across its footprint): built, the ground under it level to {flat:0.00} m, the steepest bank behind {cliff:0.00} m/m");
							while (net.UndoCount > u1) net.Undo();
						}
					}
				}
				// cuttings only as wide as the line: ground cells beyond the bed and one cell from any track keep their height (it used to bank back up to 70 m)
				{
					float worst = 0; int cuts = 0; float far = TrackNet.FormationWidth / 2 + T.G.cs * 2.05f + 0.8f;   // the bed (half width + 1.05 cells) and one cell more: 11.5 m on 4 m cells, 19.7 m on 8 m
					foreach (var cs0 in net.Segs) for (float t = 2; t < cs0.L - 2; t += 6)
						{
							if (TrackGeo.SpanAt(cs0.Spans, t) != null) continue; var q = TrackGeo.Point(cs0, t); float yb = TrackGeo.Y(cs0, t) - TrackGeo.FormationDrop;
							if (net.Stations.Any(st => net.StationFrame(st) is Transform3D sf && new Vector2(sf.Origin.X - q.x, sf.Origin.Z - q.z).Length() < 90)) continue;   // stations dig wide banks on purpose
							if (TrackGeo.Ground0(q.x, q.z) - yb < 2.5f) continue; cuts++;
							// the cells round it (their centres: the sample there is the cell's own height) farther than the bed and one cell from any track
							float cz = T.G.cs; int ci = (int)(q.x / cz), cj = (int)(q.z / cz);
							for (int dj = -6; dj <= 6; dj++) for (int di = -6; di <= 6; di++)
								{
									float cx = (ci + di + 0.5f) * cz, cy = (cj + dj + 0.5f) * cz; if (net.NearestOnTrack(cx, cy, far) != null) continue;
									worst = Math.Max(worst, T.G.Sample0(cx, cy) - T.SampleH(cx, cy));
								}
						}
					Check(cuts == 0 || worst < 1.0f, cuts == 0 ? "cuttings: none deep enough on these lines (skipped)" : $"cuttings: {cuts} points over 2.5 m deep; cells beyond {far:0.0} m from the track ({T.G.cs:0} m cells) lowered at most {worst:0.00} m");
				}
				// undo all of it
				while (net.UndoCount > undo0) net.Undo();
				Check(net.Segs.Count == segs0, $"build: undo takes it all back ({net.Segs.Count} pieces)");
			}

			{   // how fast the ground is read (pages made on first touch, then cached)
				var GG = World.T.G; var sw = System.Diagnostics.Stopwatch.StartNew(); int pg0 = GG.Count; float acc = 0; var rr = new Random(5);
				for (int q = 0; q < 200000; q++) acc += World.T.SampleH((float)rr.NextDouble() * World.T.W, (float)rr.NextDouble() * World.T.W);
				double t1 = sw.Elapsed.TotalMilliseconds; sw.Restart(); for (int q = 0; q < 200000; q++) acc += World.T.SampleH((float)rr.NextDouble() * World.T.W, (float)rr.NextDouble() * World.T.W);
				Log.Info($"ground read: 200k samples {t1:0} ms with {GG.Count - pg0} new pages, again {sw.Elapsed.TotalMilliseconds:0} ms ({GG.Count} pages, fine {GG.cs} m, coarse {World.T.cs} m) {acc:0}");
			}
			}
			if (Want("cache")) {
			// the world cache: write, read back, the same world
			var tw = Time.GetTicksMsec(); WorldCache.Write(World.P, T, T.H); var wms = Time.GetTicksMsec() - tw;
			var cT = WorldCache.Read(World.P);
			bool same = cT != null && cT.N == T.N && cT.H.SequenceEqual(T.H) && cT.Water.SequenceEqual(T.Water) && cT.Data.SequenceEqual(T.Data) && cT.Mm.SequenceEqual(T.Mm)
				&& cT.Sea == T.Sea && cT.Islands?.Count == T.Islands?.Count && cT.Streams.Count == T.Streams.Count ;
			Check(same, $"world cache: written in {wms} ms, read back in {cT?.Stats.GetValueOrDefault("cache read ms"):0} ms, the same world (generating took {T.Stats.GetValueOrDefault("total ms"):0} ms)");
			WorldCache.Delete(World.P);
			}

			if (Want("newgame")) {
			// the new-game picture
			var pp = new WorldParams(); WorldParams.Presets[1].set(pp); pp.seed = 1234;
			var t0 = Time.GetTicksMsec(); var img = WorldGen.Preview(pp, 128); var pt = Time.GetTicksMsec() - t0;
			int seaPx = 0, landPx = 0; for (int j = 0; j < 128; j += 4) for (int i = 0; i < 128; i += 4) { var c = img.GetPixel(i, j); if (c.B > c.G && c.B > c.R) seaPx++; else landPx++; }
			Check(seaPx > 20 && landPx > 20, $"new-game picture: {landPx} land and {seaPx} sea samples, {pt} ms");
			await TestNewGame(Check);
			}

			if (Want("ui")) {
			// settings: every preset applies; sheets open and close
			foreach (var q in Settings.Qualities) { Settings.Preset(q); ApplySettings(); }
			Check(Math.Abs(GetViewport().Scaling3DScale - Settings.D.RenderScale) < 1e-3f && Sky.Sun.DirectionalShadowMaxDistance == Settings.D.ShadowDistance, $"settings: presets apply (now {Settings.D.Quality})");
			Check(Settings.D.Quality == "ultra" && Settings.D.Lighting == 3 && Settings.D.BestLight && Sky.Ultra == Settings.ForwardPlus && Settings.NeedsRestart == !Settings.ForwardPlus,
				$"settings: ultra asks for ultra lighting; on only with Forward+ (renderer {RenderingServer.GetCurrentRenderingMethod()}, restart needed: {Settings.NeedsRestart})");
			Settings.Preset("medium"); Check(!Settings.D.BestLight && Settings.D.Lighting == 1, "settings: medium lighting needs no Forward+");
			Settings.Load(); ApplySettings();
			ui.ShowGameMenu(); await Frames(2); ui.ShowSettings(null); await Frames(2); ui.ShowLoad(null); await Frames(2); ui.ShowNewGame(); await Frames(2); ui.ShowMainMenu(); await Frames(2); ui.CloseSheet();
			Check(!ui.SheetOpen, "ui: menu, settings, load, new game and main menu sheets open and close");
			Check(PerfLine().Contains("fps"), "performance line: " + PerfLine());
			// Android's back gesture: closes the open sheet first; the interface scale never makes the short side narrower than 340 units
			{ ui.ShowGameMenu(); await Frames(1); bool wentBack = ui.Back(); await Frames(1); var vs = GetViewport().GetVisibleRect().Size;
			  Check(wentBack && !ui.SheetOpen && ui.S <= Math.Max(1f, Math.Min(vs.X, vs.Y) / 340f) + 1e-3f, $"ui: back closes the menu; scale {ui.S:0.00} fits a {vs.X:0}×{vs.Y:0} screen"); }
			}
			if (Want("webmodels")) {
			// the web version's models (tools/export-models.js): a kit building at all four levels, a loco with glass on its own surface, a tree
			{
				var lv = Enumerable.Range(0, 4).Select(l => WebModels.Get("cottage@" + l)).ToArray(); var lo = WebModels.Get("loco01"); var tr = WebModels.Get("t0n");
				Check(lv.All(m => m != null) && lv[0].Tris > lv[1].Tris && lv[1].Tris >= lv[2].Tris && lv[2].Tris > lv[3].Tris && lo != null && lo.Mesh.GetSurfaceCount() >= 1 && tr != null,
					$"web models: cottage {string.Join("/", lv.Select(m => m?.Tris ?? 0))} triangles, loco01 {lo?.Tris} ({lo?.Mesh.GetSurfaceCount()} surfaces), tree {tr?.Tris}");
				// names that differ only in case get different files (macOS disks ignore case): the village farmhouse and the farm's house
				var fa = WebModels.Get("farmhouse@0"); var fb = WebModels.Get("farmHouse@0");
				Check(WebModels.FileOf("farmHouse@0") != WebModels.FileOf("farmhouse@0").ToLowerInvariant() && fa != null && fb != null && fa.Tris != fb.Tris,
					$"web models: case-safe files {WebModels.FileOf("farmHouse@0")}, farmhouse {fa?.Tris} vs farmHouse {fb?.Tris} triangles");
			}
			}

			if (Want("weather")) {
			// clouds up to the horizon: every corner of the box they are drawn on lies before the camera's far end; mountains hide them by the depth test
			// itself. Water comes before everything else that is see-through (rain, steam, spray, names)
			{
				var C = World.Clouds; bool v0 = C.Volumetric; C.Volumetric = true; await Frames(2); var box = C.CloudBox; float worst = 0; for (int k = 0; k < 8 && box != null; k++) worst = MathF.Max(worst, (box.GlobalTransform * box.Mesh.GetAabb().GetEndpoint(k) - Cam.GlobalPosition).Length()); C.Volumetric = v0;
				var code = ((box?.MaterialOverride as ShaderMaterial)?.Shader.Code ?? "").Replace("#include \"res://shaders/clouds.gdshaderinc\"", FileAccess.GetFileAsString("res://shaders/clouds.gdshaderinc")).Split("render_mode")[^1]; bool test = !code.Split(';')[0].Contains("depth_test_disabled") && code.Contains("DEPTH = ");
				int w1 = World.Water.InlandMat.RenderPriority, w2 = World.Water.SeaMat.RenderPriority; int rain = World.GetChildren().OfType<WeatherView>().First().GetChildren().OfType<GpuParticles3D>().Min(p => (p.DrawPass1 as QuadMesh)?.Material.RenderPriority ?? -9);
				Check(worst > 5000 && worst < Cam.Far && test && w1 < 0 && w2 < 0 && rain >= 0, $"clouds: drawn up to {worst / 1000:0.0} km, the camera sees {Cam.Far / 1000:0} km; hidden by what stands in front {test}; water ({w1}, {w2}) drawn before the rain ({rain})");
			}
			// the weather: blends into rain (it falls, the ground gets wet), a storm brings lightning and thunder, saved; the sounds load and follow it
			{
				var WX = World.Weather; var A = Audio; var saved = WX.Save();
				WX.Mode = "rain"; for (int i = 0; i < 1200; i++) WX.Step(0.1f); await Frames(3);
				Check(WX.Cur.Rain > 0.8f && World.WeatherView.RainShown > 0.5f && WX.Wet > 0.5f && Sky.Overcast > 0.8f, $"weather: rain {WX.Cur.Rain:0.00} falls ({World.WeatherView.RainShown:0.00}), ground wet {WX.Wet:0.00}, overcast {Sky.Overcast:0.00}");
				int strikes = 0; void S(bool b, float d) => strikes++; WX.Strike += S; WX.Mode = "storm"; for (int i = 0; i < 1200; i++) WX.Step(0.1f); WX.Strike -= S;
				Check(strikes >= 5 && WX.Cur.Storm > 0.9f, $"weather: a storm strikes lightning ({strikes} in 2 minutes)");
				var gw = World.WeatherView.WeatherSent;
				Check(gw.Z > 0.5f && gw.X > 0.5f, $"weather: the shaders see it (rain {gw.X:0.00}, wet ground {gw.Z:0.00})");
				{ int si = 3; for (int i = 0; i < 4; i++) WX.SeasonW[i] = i == si ? 1 : 0; WX.SnowCover = 0.9f; await Frames(2);
				  var gs = World.WeatherView.SeasonSent; var gw2 = World.WeatherView.WeatherSent;
				  Check(gs.W > 0.9f && gw2.W > 0.8f && Props.CountDeciduous() > 0, $"seasons: winter reaches the shaders (snow cover {gw2.W:0.00}), {Props.CountDeciduous()} broad-leaved trees and bushes lose their leaves"); }
				var sv = WX.Save(); var w2 = new Weather(); w2.Load(sv);
				Check(w2.Mode == "storm" && w2.Name == "storm" && MathF.Abs(w2.Wet - WX.Wet) < 1e-4f, "weather: saved and loaded");
				for (int i = 0; i < 90; i++) await Frames(1);   // the ambience fades in over a second or two
				Check(A.Level("rain") > 0.01f && A.Level("storm_wind") > 0.01f && ResourceLoader.Exists("res://audio/music/night_nocturne_op9_2.ogg") && Audio.Whistle != null,
					$"sound: rain {A.Level("rain"):0.000}, storm wind {A.Level("storm_wind"):0.000}, music and the whistle load");
				{ var keepSun = WX.SunY; WX.SunY = () => 0.3f; WX.Mode = "rain"; for (int i = 0; i < 600; i++) WX.Step(0.1f); WX.Mode = "clear"; for (int i = 0; i < 1500 && WX.Rainbow < 0.5f; i++) WX.Step(0.1f);
				  await Frames(2); Check(WX.Rainbow > 0.5f && Sky.Rainbow > 0.5f, $"weather: a rainbow after the shower with the sun low ({WX.Rainbow:0.00})"); WX.SunY = keepSun; }
				WX.Load(saved); WX.SetNow("fair"); WX.Mode = "auto";
			}
			}
			if (Want("grass")) {
			// tall grass: none on water or the track, some in the meadows; the same tufts every time a tile is made
			{
				var GV = World.Grass; var Tt = World.T; float onWater = 0, onTrack = 0, any = 0, bx = 0, bz = 0; int nw = 0, ntr = 0; var rng = new Random(3);
				for (int i = 0; i < 6000; i++)
				{
					float x = (float)rng.NextDouble() * Tt.W, z = (float)rng.NextDouble() * Tt.W; int k = Math.Clamp((int)(z / Tt.cs), 0, Tt.N - 1) * Tt.N + Math.Clamp((int)(x / Tt.cs), 0, Tt.N - 1);
					float d = GV.Dens(x, z); if (d > any) { any = d; bx = x; bz = z; }
					if (Tt.Water[k * 4 + 3] > 0 && Tt.Water[k * 4] > Tt.H[k] + 0.2f) { onWater = Math.Max(onWater, d); nw++; }
					if (Tt.G.MaskAt(x, z) > 0) { onTrack = Math.Max(onTrack, d); ntr++; }
				}
				int ti = (int)(bx / 16), tj = (int)(bz / 16); int n1 = GV.TileCount(ti, tj); GV.Reset(); int n2 = GV.TileCount(ti, tj);
				Check(any > 0.8f && onWater == 0 && onTrack == 0 && n1 > 0 && n1 == n2, $"grass: meadows up to {any:0.00}, none on {nw} water and {ntr} track samples, a tile the same twice ({n1} tufts)");
			}
			}
			if (Want("wild")) {
			// wildlife: placed in the woods (none in water), a deer runs from a train coming close and settles again later
			{
				var WL = World.Wild; bool dry = WL.L.All(q => { var w = World.T.SampleWater(q.X, q.Z); return !(w.presence > 0 && w.surface > World.T.SampleH(q.X, q.Z) - 0.3f); });
				var deer = WL.L.FirstOrDefault(q => q.K == "deer"); string st0 = deer?.St; var keepTh = WL.Threats;
				if (deer != null) { var dp = new Vector2(deer.X + 10, deer.Z); WL.Threats = () => new() { dp }; WL.Step(0.1f, new Vector3(deer.X, 0, deer.Z)); }
				bool fled = deer?.St == "flee"; WL.Threats = () => new();
				for (int i = 0; i < 300 && deer != null; i++) WL.Step(0.1f, new Vector3(deer.X, 0, deer.Z));
				WL.Threats = keepTh;
				Check(WL.L.Count > 20 && WL.Flocks.Count > 0 && dry && fled && deer.St != "flee", $"wildlife: {WL.L.Count} animals and {WL.Flocks.Count} crow flocks, none in water ({dry}); a deer ({st0}) flees from a train ({fled}) and settles ({deer?.St})");
			}
			}
			if (Want("coast")) {
			// the coast: lighthouses and fishing harbours placed on this island map, boats floating on the swell, whales surfacing and diving
			if (World.Coast?.On == true)
			{
				var CO = World.Coast; CO.Step(0.1f); var b0 = CO.H.SelectMany(h => h.Boats).FirstOrDefault();
				for (int i = 0; i < 100 && b0 != null; i++) World.Fishing?.Step(0.05f, new Vector3(b0.X, 0, b0.Z));   // the boats settle on the swell
				double now = Coast.ShaderTime; bool afloat = CO.H.SelectMany(h => h.Boats).All(b => MathF.Abs(b.Y - CO.Height(b.X, b.Z, now)) < 0.8f) && b0 != null;
				var states = new HashSet<string>(); for (int i = 0; i < 6000; i++) { CO.Step(0.1f); foreach (var w in CO.Whales) states.Add(w.St); }
				Check(CO.L.Count + CO.H.Count > 0 && afloat && states.Contains("surface") && states.Contains("dive") && states.Contains("under") && CO.Gulls.Count > 0,
					$"coast: {CO.L.Count} lighthouses, {CO.H.Count} harbours with {CO.H.Sum(h => h.Boats.Count)} boats afloat, {CO.Gulls.Count} gulls; whales {string.Join("/", states)}");
			}
			}
			if (Want("sea")) {
			// the sea: the swell the shader draws and the one boats float on have the same five waves, it grows in a storm and dies on the beach;
			// the wave mesh has 1.25 m quads near the camera and no slit between its rings
			if (World.Coast?.On == true)
			{
				var CO = World.Coast; var sh = FileAccess.GetFileAsString("res://shaders/water.gdshaderinc"); string F(float v) => v.ToString("0.0###", System.Globalization.CultureInfo.InvariantCulture);
				bool same = Coast.SW.All(w => sh.Contains(F(w.len)) && sh.Contains(F(w.sh)) && sh.Contains(F(w.da)));
				var wind = CO.Wind; float sw0 = CO.Swell; var cam0 = CO.Cam; CO.Wind = null; CO.Cam = new Vector3(-900, 0, 0);
				float Span(float s) { CO.Swell = s; float a = 1e9f, b = -1e9f; for (int i = 0; i < 400; i++) { float h = CO.Height(-600 - i * 3.1f, i * 1.7f, 100 + i * 0.1); a = MathF.Min(a, h); b = MathF.Max(b, h); } return b - a; }
				float calm = Span(Coast.Amp(4, 0.4f, 0)), storm = Span(Coast.Amp(4, 0.8f, 1)); CO.Wind = wind; CO.Swell = sw0; CO.Cam = cam0;
				float lo = 0, hi = 0; for (int i = 0; i < 400; i++) { float y = World.Water.WaveAt(i * 1.3f, i * 0.7f).Y; lo = MathF.Min(lo, y); hi = MathF.Max(hi, y); }
				Check(same && calm > 1.5f && calm < 5 && storm > calm * 1.5f && storm < 11 && hi - lo > 0.4f, $"sea: swell {calm:0.0} m in fair weather, {storm:0.0} m in a storm, wind waves {hi - lo:0.0} m, shader and boats {(same ? "agree" : "DIFFER")}");
				// beaches: a plain that rises 0.3 % through the sea's level gets a sloping beach (a 0.6 m tide moves the waterline metres, not half the
				// plain), a cliff stays; new worlds have hardly any level coast, a save from before keeps its land; waves die before the waterline
				{
					Terrain Flat() { int n = 96; var q = new Terrain { N = n, W = n * 8, cs = 8, H = new float[n * n], Sea = 40 }; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { float d = (i - 48) * 8; q.H[j * n + i] = i < 2 ? 10 : j > 60 ? (i < 48 ? 20 : 70) : 40 + d * 0.003f + 0.15f * MathF.Sin(i * 1.7f + j * 2.3f); } return q; }
					float Reach(Terrain q) { int a = 0; for (int i = 0; i < q.N; i++) for (int j = 20; j < 40; j++) if (MathF.Abs(q.H[j * q.N + i] - 40) < 0.6f) a++; return a / 20f * 8; }   // width of the strip a tide of +-0.6 m wets and dries
					var q0 = Flat(); var q1 = Flat(); WorldGen.ShapeBeaches(q1); float r0 = Reach(q0), r1 = Reach(q1); bool cliff = q1.H[80 * 96 + 60] == 70 && q1.H[80 * 96 + 30] == 20;
					var old = Saves.FromJson(Saves.ToJson(Capture()).Replace("\"shoreGen\":1", "\"other\":1")); bool kept = World.P.shoreGen == 1 && old.World.shoreGen == null; float level = WorldGen.FlatCoast(World.T);
					Check(r0 > 250 && r1 < 45 && cliff && level < 0.01f && kept && Coast.Shallow(0.08f) == 0 && Coast.Shallow(2.5f) == 1, $"beaches: a +-0.6 m tide reaches over {r1:0} m of a flat plain (was {r0:0} m), cliffs stay ({cliff}), {level:P1} of this world's coast is nearly level, old saves keep their land ({kept})");
				}
				// whitecaps: hardly any in a breeze, a good part of the sea in a gale; the streaks only in the gale
				float Caps(float u) { var w = new Waves { Chop = 1.1f, FoamTh = 0.62f }; w.Init(u, 40000, 1, 1.7f); int L = Waves.NC * Waves.N * Waves.N * 4; var d = new float[L]; var dv = new float[L]; for (int i = 0; i < 60; i++) w.Step(i / 30.0, 1 / 30f, d, dv); int n = 0; for (int o = 3; o < Waves.N * Waves.N * 4; o += 4) if (d[o] > 0.3f) n++; return n / (float)(Waves.N * Waves.N); }
				float c0 = Caps(3.5f), c1 = Caps(12); float u0 = World.Water.WindSpeed; World.Water.SetWind(6); float g0 = (float)World.Water.SeaMat.GetShaderParameter("gale"); World.Water.SetWind(16); float g1 = (float)World.Water.SeaMat.GetShaderParameter("gale"); World.Water.SetWind(u0);
				Check(c1 > c0 + 0.02f && c0 < 0.03f && c1 < 0.5f && g0 == 0 && g1 == 1, $"sea foam: whitecaps on {c0:P1} of the water at 3.5 m/s, {c1:P1} at 12 m/s; streaks {g0} / {g1}");
				// a wake: a boat runs north, turns east; the foam lies on its real path, is gone from where it never was, and fades
				{
					var W = new WakeMap(); var mv = new WakeMap.Mover { Id = "t", Bow = 5.2f, Stern = 6.3f, Beam = 3.6f, V = 8 }; float bx = 1000, bz = 1000;
					for (int i = 0; i < 160; i++) { bool north = i < 80; mv.Hd = north ? -MathF.PI / 2 : 0; if (north) bz -= 0.4f; else bx += 0.4f; mv.X = bx; mv.Z = bz; W.Step(0.05f, bx, bz, new[] { mv }); }
					float onN = W.WashAt(1000, 985), onE = W.WashAt(bx - 12, bz), off = W.WashAt(1015, 990), arms = MathF.Max(W.ArmAt(bx - 4, bz - 3), MathF.Max(W.ArmAt(bx - 4, bz - 4), W.ArmAt(bx - 4, bz - 5)));
					for (int i = 0; i < 900; i++) W.Step(0.05f, bx, bz, Array.Empty<WakeMap.Mover>());
					Check(onN > 0.1f && onE > onN && off < 0.03f && arms > 0.1f && W.WashAt(bx - 12, bz) < 0.03f, $"wake: {onN:0.00} on the old leg, {onE:0.00} close astern, {off:0.00} beside it, bow wave {arms:0.00}, gone after 45 s");
					var b1 = CO.H.SelectMany(h => h.Boats).FirstOrDefault();
					if (b1 != null)
					{
						var B = CoastView.BoatBasis(new Coast.Boat { Hd = 0.7f, Pitch = 0.2f, Roll = 0.1f }); bool frame = (-B.Z).Y > 0.1f && B.X.Y > 0.05f && MathF.Abs(MathF.Atan2(-B.Z.Z, -B.Z.X) - 0.7f) < 0.03f;
						World.Water.SetBoats(new Vector3(b1.X, 5, b1.Z), new[] { (b1, 5f) }, null, null); var hp = (Vector4[])World.Water.SeaMat.GetShaderParameter("hull_p");
						var was = (b1.X, b1.Z, b1.Hd); var waits = World.Fishing.S.Values.Select(q => q.Wait).ToArray(); foreach (var q in World.Fishing.S.Values) q.Wait += 1e6f;   // the other boats stay in
						 int spray = 0; void Count(float x, float y, float z, float s) => spray++; World.Fishing.BowSpray += Count; float s0 = CO.Swell; CO.Swell = 7;
						World.Fishing.Take(CO.H.First(h => h.Boats.Contains(b1)), b1); b1.X = -700; b1.Z = -300; b1.Hd = MathF.PI / 3 + MathF.PI; World.Fishing.InThr = 1; int bad = 0;
						for (int i = 0; i < 1200; i++) { World.Fishing.Step(0.05f, new Vector3(b1.X, 5, b1.Z)); if (i % 20 == 0) await Frames(1); if (MathF.Abs(b1.Y - CO.Height(b1.X, b1.Z, Coast.ShaderTime)) > 2.5f) bad++; }
						World.Fishing.BowSpray -= Count; CO.Swell = s0; World.Fishing.Leave(); (b1.X, b1.Z, b1.Hd) = was; { var st = World.Fishing.Of(b1); int k = 0; foreach (var q in World.Fishing.S.Values) q.Wait = waits[k++]; st.St = "moor"; st.V = 0; st.Py = float.NaN; st.Hd0 = float.NaN; }
						Check(frame && hp.Length == 4 && hp[0].W == 1 && MathF.Abs(hp[0].X - b1.X) < 0.1f && spray > 0 && bad < 60, $"boat in a storm: hull cut out of the water, off the surface {bad} of 1200 steps, {spray} times spray over the bow");
					}
				}
				var (gv, gi) = WaterView.SeaGrid(); var edges = new Dictionary<(int, int), int>(); double area = 0;
				for (int i = 0; i < gi.Length; i += 3)
				{
					Vector3 a = gv[gi[i]], b = gv[gi[i + 1]], c = gv[gi[i + 2]]; area += ((double)(b.X - a.X) * (c.Z - a.Z) - (double)(b.Z - a.Z) * (c.X - a.X)) / 2;
					for (int e = 0; e < 3; e++) { int p = gi[i + e], q = gi[i + (e + 1) % 3]; var key = (Math.Min(p, q), Math.Max(p, q)); edges[key] = edges.GetValueOrDefault(key) + 1; }
				}
				float R = gv.Max(v => v.X); int open = edges.Count(e => e.Value == 1 && MathF.Max(MathF.Abs(gv[e.Key.Item1].X), MathF.Abs(gv[e.Key.Item1].Z)) < R - 1);
				Check(open == 0 && Math.Abs(area / (4.0 * R * R) - 1) < 1e-6 && gi.Length / 3 < 100000, $"sea mesh: {gi.Length / 3} triangles to {R / 1000:0} km, {open} open edges inside");
			}
			}
			if (Want("compass")) {
			// the compass: bearings, the layout (the objective always, no two markers over each other, edges), what it points at in the boat and in the air
			{
				Ui.Mark M(float x, float z, object id) => new() { X = x, Z = z, Id = id, Kind = "fish", Name = "m" + id };
				bool deg = MathF.Abs(Ui.Deg(0, -1)) < 0.01f && MathF.Abs(Ui.Deg(1, 0) - 90) < 0.01f && MathF.Abs(Ui.Deg(0, 1) - 180) < 0.01f && MathF.Abs(Ui.Turn(350 - 10) + 20) < 0.01f;
				var rnd = new Random(5); var ms = Enumerable.Range(0, 14).Select(i => M((float)rnd.NextDouble() * 4000 - 2000, (float)rnd.NextDouble() * 4000 - 2000, i)).ToList(); var goal = ms[7]; bool clear = true, has = true, inside = true;
				for (int hd = 0; hd < 360; hd += 7) { var q = Ui.CompassTape.Layout(ms, goal, Vector2.Zero, hd, 560); has &= q.Any(k => k.goal); inside &= q.All(k => k.x > 10 && k.x < 550); for (int i = 0; i < q.Count; i++) for (int j = 0; j < i; j++) clear &= MathF.Abs(q[i].x - q[j].x) > 26; }
				var far = M(-1500, 100, 1); var near = M(-120, 0, 2); has &= Ui.CompassTape.Layout(new[] { far, near }, far, Vector2.Zero, 90, 560).Count == 2;   // both behind to the same side: both shown
				var ahead = Ui.CompassTape.Layout(new[] { M(1000, 0, 1) }, null, Vector2.Zero, 90, 560)[0]; Check(deg && clear && has && inside && MathF.Abs(ahead.x - 280) < 0.5f && !ahead.edge, $"compass tape: bearings {deg}, the objective always shown {has}, no overlaps {clear}, inside {inside}");
				var FI = World.Fishing; var hb = World.Coast?.H.FirstOrDefault(h => h.Boats.Any(b => FI.Of(b)?.St == "moor"));
				if (hb != null && World.Plane != null)
				{
					ui.TakeBoat(hb); await Frames(3); var g0 = ui.Goal; var st = FI.Of(FI.Drv); bool ground = g0?.Kind == "fish"; ui.NextGoal(1); await Frames(2); bool other = ui.Goal != null && !Equals(ui.Goal.Id, g0?.Id);
					FI.Leave(); await Frames(2); bool off = ui.Goal == null; ui.TakeBoat(hb, hb.Boats.First(b => FI.Of(b) == st)); FI.Put(st, "cod", FI.HoldKg, 30); await Frames(3); bool home = ui.Goal?.Kind == "anchor"; st.Lots.Clear(); FI.Leave(); st.St = "moor"; st.Wait = 1e4f; await Frames(2);
					var PL = World.Plane; var RS = World.Rescue; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Heli); var was = RS.M; RS.M = new Rescue.Mission { Type = "sea", X = PL.P.X + 500, Z = PL.P.Z, Need = 1, Pad = PL.P + new Vector3(0, 0, 900) }; var a = ui.CompassMarks().First(m => m.Auto); RS.M.AboardN = 1; var a2 = ui.CompassMarks().First(m => m.Auto); RS.M = was; PL.On = false; PL.K = Plane.Stag; await Frames(2);
					Check(ground && other && off && home && a.Label == "SOS" && MathF.Abs(a2.Z - PL.P.Z - 900) < 1, $"compass: a boat is shown fish ({ground}), then the harbour when full ({home}); N picks another ({other}); a rescue shows SOS, then the helipad");
				}
			}
			}
			if (Want("boatui")) {
			// the boat's controls: telegraph steps by keys, pad and clicks; the net sets itself once slow; at a quay the main button sells
			{
				var FI = World.Fishing; var hb = World.Coast?.H.FirstOrDefault(h => FI.G.Any(g => g.H == h) && h.Boats.Any(b => FI.Of(b)?.St == "moor"));
				if (hb != null)
				{
					ui.TakeBoat(hb); await Frames(2); var b = FI.Drv; var st = FI.Of(b); var pos = (b.X, b.Z, b.Hd); double cash = World.Money.Cash; ui.Visible = true;
					void Press(Key k) { foreach (bool d in new[] { true, false }) ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = d }); }
					Press(Key.W); Press(Key.W); int up = FI.Order; ui.BoatPad(JoyButton.DpadDown); int dn = FI.Order; for (int i = 0; i < 6; i++) Press(Key.S); int astern = FI.Order; ui.BoatPad(JoyButton.B); int stop = FI.Order; bool click = Ui.BoatPanel.StepAt(20) == -1 && Ui.BoatPanel.StepAt(12 + 55 * 4) == 3 && Ui.BoatPanel.StepAt(400) == -9;
					string sell0 = ui.BoatAction().text; FI.Put(st, "cod", 100, 20); { var mk = FI.MarketOf(FI.NearestH(b.X, b.Z).Value.h); mk.Dem["cod"] = 1; mk.O = null; mk.Next = 1e9; } string sell1 = ui.BoatAction().text; st.V = 2; Press(Key.Space); for (int i = 0; i < 60 && st.Kg > 0; i++) FI.Step(0.1f, new Vector3(b.X, 0, b.Z)); double gotE = World.Money.Cash - cash;
					var g = FI.G.First(q => q.H == hb); b.X = g.X; b.Z = g.Z; st.V = 7; FI.SetOrder(3); Press(Key.Space); bool waits = st.NetSt == null && st.NetWant && FI.Order == 1; for (int i = 0; i < 100; i++) FI.Step(0.1f, new Vector3(b.X, 0, b.Z)); bool nets = st.NetSt == "out"; string haul = ui.BoatAction().text;
					Press(Key.Backspace); bool still = FI.Drv != null; Press(Key.Backspace); bool left = FI.Drv == null; await Frames(2);
					(b.X, b.Z, b.Hd) = pos; st.St = "moor"; st.Wait = 1e4f; st.V = 0; st.Py = float.NaN; st.Lots.Clear(); st.Fill = 0; st.Snag = false; st.Strain = 0;
					Check(up == 2 && dn == 1 && astern == -1 && stop == 0 && click, $"boat engine: W W → {up}, D-pad down → {dn}, S… → {astern}, B → {stop}, clicks {click}");
					Check(sell0 == "Set the net" && sell1.StartsWith("Sell 100 kg") && gotE == 2000 && waits && nets && haul == "Haul the net" && still && left, $"boat button: \"{sell0}\", with fish at the quay \"{sell1}\" → € {gotE:0}; at speed it slows first ({waits}), then the net goes out ({nets}): \"{haul}\"; leaving asks twice ({still && left})");
				}
			}
			}
			if (Want("fishtrip")) {
			// the fishing trip: a first trip with the basic boat, sailed by a simple skipper; the choices each count; the log, markets and holds are saved
			if (World.Fishing != null && World.Coast?.H.Any(h => World.Fishing.G.Any(g => g.H == h)) == true)
			{
				var FI = World.Fishing; var hb = World.Coast.H.First(h => FI.G.Any(g => g.H == h) && h.Boats.Count > 0); var b = hb.Boats[0]; var st = FI.Of(b); var pos = (b.X, b.Z, b.Hd); var was = FI.Save(); var rough = FI.Rough; FI.Rough = () => 0.1f; double cash = World.Money.Cash;
				foreach (var g0 in FI.G) g0.Stock = 0.8f; FI.Load(null); var mk = FI.MarketOf(hb); foreach (var k in Fishing.Kinds) mk.Dem[k.name] = 1; mk.O = null; mk.Next = 1e9; FI.Take(hb, b); int hint0 = FI.Log1.Hint;
				var g = FI.G.First(q => q.H == hb); float c = MathF.Cos(hb.Rot), s = MathF.Sin(hb.Rot), t = 45; b.X = hb.X + c * 60; b.Z = hb.Z + s * 60; b.Hd = hb.Rot; int hauls = 0; bool back = false, home = false; string was1 = null;
				for (; t < 1500 && !home; t += 0.1f)
				{
					if (was1 == "haul" && st.NetSt == null) { hauls++; back = hauls == 3; } was1 = st.NetSt;
					var q = FI.Shoal(g); float tx = back ? hb.X + c * 60 : q.X, tz = back ? hb.Z + s * 60 : q.Z, d = new Vector2(tx - b.X, tz - b.Z).Length(), da = MathF.Atan2(tz - b.Z, tx - b.X) - b.Hd; while (da > MathF.PI) da -= MathF.Tau; while (da < -MathF.PI) da += MathF.Tau;
					FI.InSteer = Math.Clamp(da * 2, -1, 1); st.NetD = q.Y < 0.35f ? 0 : q.Y < 0.68f ? 1 : 2;
					if (back) { FI.SetOrder(3); home = d < 25; } else if (st.NetSt == null && !st.NetWant) { if (d < 45) FI.NetButton(); else FI.SetOrder(d < 110 ? 2 : 3); } else if (st.NetSt == "out" && st.Strain > 0.68f) FI.NetButton();
					FI.Step(0.1f, new Vector3(b.X, 0, b.Z));
				}
				t += 45; b.X = pos.X; b.Z = pos.Z; st.V = 0; float kg = st.Kg, fresh = Fishing.Fresh(st); int hint1 = FI.Log1.Hint; FI.Sell(); double pay = World.Money.Cash - cash;
				Check(home && pay >= 5000 && pay <= 10000 && t > 360 && t < 840 && hint0 == 1 && hint1 == 3 && FI.Log1.Torn == 0, $"fishing trip: {hauls} hauls, {kg:0} kg, {fresh:P0} fresh, € {pay:0} in {t / 60:0.0} minutes; hints {hint0} → {hint1}");
				// the choices: depth, speed, wreck, freshness, demand and orders
				float ok = FI.Rate(g, 1, 1, 1.8f), fast = FI.Rate(g, 1, 1, 4.5f), still = FI.Rate(g, 1, 1, 0); double cod0 = FI.Quote(hb, new() { new() { Fish = "plaice", Kg = 100, Price = 20 } }); mk.O = new Fishing.Wish { Fish = "plaice", Kg = 80, Until = 1e9 }; double cod1 = FI.Quote(hb, new() { new() { Fish = "plaice", Kg = 100, Price = 20 } }), old = FI.Quote(hb, new() { new() { Fish = "plaice", Kg = 100, Price = 20, Age = 780 } });
				bool pays = Math.Abs(cod1 - cod0 - 640) < 11 && Math.Abs(old - cod1 / 2) < 11; float dem0 = mk.Dem["plaice"]; FI.Put(st, "plaice", 100, 20); FI.Sell(); bool filled = FI.Log1.Orders == 1 && mk.O == null && mk.Dem["plaice"] < dem0 - 0.09f;
				b.X = g.X + 300; b.Z = g.Z; st.NetSt = "out"; st.Net = 1; st.Fill = 175; st.V = 4.5f; FI.SetOrder(2); FI.InSteer = 0; for (int i = 0; i < 100 && FI.Log1.Torn == 0; i++) { st.V = 4.5f; FI.Step(0.1f, new Vector3(b.X, 0, b.Z)); } bool torn = FI.Log1.Torn == 1 && st.Fill < 60; for (int i = 0; i < 170; i++) FI.Step(0.1f, new Vector3(b.X, 0, b.Z)); bool mends = st.Mend > 0; FI.NetButton(); mends &= st.NetSt == null;
				bool snag = true; var wr = FI.G.FirstOrDefault(FI.IsWreck); if (wr != null) { b.X = wr.X; b.Z = wr.Z; st.Mend = 0; st.NetSt = "out"; st.Net = 1; st.NetD = 2; st.NetY = 0.85f; st.V = 1; st.SnagT = 0; FI.SetOrder(1); FI.Step(0.1f, new Vector3(b.X, 0, b.Z)); snag = st.Snag; FI.SetOrder(0); for (int i = 0; i < 60 && st.Snag; i++) FI.Step(0.1f, new Vector3(b.X, 0, b.Z)); snag &= !st.Snag; }
				Check(ok > fast * 1.8f && ok > still * 1.8f && pays && filled && torn && mends && snag, $"fishing choices: {ok:0.0} kg/s at 3.5 knots, {fast:0.0} too fast, {still:0.0} lying still; pay by freshness and order {pays}, order filled {filled}; a full net at speed tears ({torn}) and is mended ({mends}); a deep net at a wreck snags and comes free ({snag})");
				ui.ShowBoatCard(); ui._UnhandledKeyInput(new InputEventKey { Keycode = Key.F, Pressed = true }); int nd = st.NetD; ui.BoatPad(JoyButton.RightStick); bool keys = nd == (wr != null ? 0 : st.NetD - 1) && Ui.BoatPanel.LaneAt(650, 20) == 0 && Ui.BoatPanel.LaneAt(650, 48) == 2 && Ui.BoatPanel.LaneAt(500, 20) == -1; ui._UnhandledKeyInput(new InputEventKey { Keycode = Key.M, Pressed = true }); keys &= ui.SheetOpen; ui.CloseSheet();
				st.Lots.Clear(); FI.Put(st, "herring", 55, 18); var js = Saves.FromJson(Saves.ToJson(Capture())); int trips = FI.Log1.Trips; st.Lots.Clear(); FI.Load(js.Fishing); bool saved = FI.Log1.Trips == trips && st.Lots.Count == 1 && st.Kg == 55 && FI.Markets.ContainsKey(hb) && FI.Markets[hb].Dem["plaice"] < 1; st.Lots.Clear(); FI.Load(null); saved &= FI.Log1.Trips == 0;
				Check(keys && saved, $"fishing: net depth and prices by key, pad and click ({keys}); log, markets and fish on board saved, older saves start fresh ({saved})");
				FI.Leave(); (b.X, b.Z, b.Hd) = pos; st.St = "moor"; st.Wait = 1e4f; st.V = 0; st.Py = float.NaN; st.NetSt = null; st.Net = 0; st.Mend = 0; st.Fill = 0; st.Snag = false; FI.Rough = rough; FI.Load(was); ui.CloseBoatCard(); await Frames(2);
			}
			}
			if (Want("fishing")) {
			// fishing: a boat goes out to a ground, fishes, hauls and comes home over the water only; your boat nets fish there and sells them
			if (World.Fishing != null && World.Coast?.H.Count > 0 && World.Fishing.G.Count > 0)
			{
				var FI = World.Fishing; var hb = World.Coast.H.Where(h => FI.G.Any(g => g.H == h)).OrderByDescending(h => h.Boats.Count > 1).First(); var bt = hb.Boats[0]; var st = FI.Of(bt); st.Wait = 0;
				var seen = new HashSet<string>(); bool dry = true; float sl = World.T.Sea.Value;
				for (int i = 0; i < 40000 && !(seen.Contains("haul") && st.St == "moor"); i++)
				{
					FI.Step(0.1f, new Vector3(bt.X, 0, bt.Z)); seen.Add(st.St);
					if (st.St != "moor" && World.T.SampleH(bt.X, bt.Z) > sl + 0.3f) dry = false;
				}
				Check(seen.Contains("out") && seen.Contains("fish") && seen.Contains("haul") && st.St == "moor" && dry, $"fishing: a boat of {hb.V?.Name} went {string.Join(" → ", seen)} and back over the water ({(dry ? "never on land" : "ran over land")})");
				// clicking a moored boat takes it; a boat out at work can be taken over where it is, and goes home when left
				{
					var mb = hb.Boats.Last(); float my = float.IsNaN(FI.Of(mb).Py) ? mb.Y : FI.Of(mb).Py;
					Cam.Follow = null; Cam.Target = new Vector3(mb.X, my, mb.Z); Cam.Dist = 50; Cam.Pitch = 0.6f; await Frames(2);
					bool clicked = ui.PickBoat(Cam.Unproject(new Vector3(mb.X, my + 2, mb.Z))); var took = FI.Drv; string tst = took != null ? FI.Of(took).St : "-"; FI.Leave(); ui.Visible = true;
					st.Wait = 0; for (int i = 0; i < 4000 && st.St != "fish"; i++) FI.Step(0.1f, new Vector3(bt.X, 0, bt.Z));
					float x0 = bt.X, z0 = bt.Z; bool atSea = st.St == "fish"; FI.Take(hb, bt); bool over = FI.Drv == bt && st.St == "player" && bt.X == x0 && bt.Z == z0; FI.Leave();
					Check(clicked && took == mb && tst == "player" && atSea && over && st.St == "back", $"fishing: a click on a moored boat takes it ({tst}, clicked {clicked}, same boat {took == mb}); a boat at work ({atSea}) taken over where it was ({over}), sent home when left ({st.St})");
				}
				var gr = FI.G.First(g => g.H == hb); foreach (var hq in hb.Boats) if (FI.Of(hq) is { St: "back" } bk) { bk.St = "moor"; bk.Wait = 1e9f; }   // both home again (a harbour of two has none left to take otherwise)
				st.Wait = 1e9f; FI.Take(hb); var me = FI.Drv; var ms = FI.Of(me);
				if (me != null)
				{
					{ var sp = FI.Shoal(gr); me.X = sp.X; me.Z = sp.Z; ms.NetD = Array.FindIndex(Fishing.NetAt, q => MathF.Abs(q - sp.Y) <= 0.18f); } FI.SetOrder(1); FI.InSteer = 1; ms.V = 0; FI.NetButton(); for (int i = 0; i < 1200 && ms.Strain < 0.7f; i++) FI.Step(0.1f, new Vector3(me.X, 0, me.Z)); FI.SetOrder(0); FI.InSteer = 0; FI.NetButton(); for (int i = 0; i < 300; i++) FI.Step(0.1f, new Vector3(me.X, 0, me.Z));
					float kg = ms.Kg; double cash0 = World.Money.Cash; me.X = hb.X + MathF.Cos(hb.Rot) * 20; me.Z = hb.Z + MathF.Sin(hb.Rot) * 20; ms.V = 0; FI.Sell();
					Check(kg > 50 && World.Money.Cash > cash0 && ms.Kg == 0, $"fishing: your boat netted {kg:0} kg of {ms.FishName} and sold it for € {Money.F(World.Money.Cash - cash0)}");
					// upgrades at the quay (free money for the test) and the sonar's depth grid round the boat; kept with the store in the save
					bool free0 = World.Money.Free; World.Money.Free = true;
					string early = FI.UpgradeBlock("nets2"); bool okB = FI.BuyUpgrade("nets1") && FI.BuyUpgrade("nets2") && FI.BuyUpgrade("engine1") && FI.BuyUpgrade("sonar");
					Check(early == "needs the first level" && okB && FI.HoldKg == 1200 && FI.NetMul > 2 && FI.SpeedMax == 12, $"fishing upgrades: nets2 first refused ({early}), bought at the quay → hold {FI.HoldKg:0} kg, nets ×{FI.NetMul}, {FI.SpeedMax} m/s");
					FI.SonarOn = true; FI.Step(0.1f, new Vector3(me.X, 0, me.Z)); int N = Fishing.SonarN; float dc = FI.SonarDepth[N / 2 * N + N / 2];
					float want = sl - World.T.SampleH(FI.SonarX + 0.5f * Fishing.SonarStep, FI.SonarZ + 0.5f * Fishing.SonarStep); int wet = FI.SonarDepth.Count(d => d > 0.4f), land = FI.SonarDepth.Count(d => d < 0);
					bool saved = Saves.FromJson(Saves.ToJson(Capture())).Owned?.Contains("sonar") == true;
					Check(FI.SonarVer > 0 && MathF.Abs(dc - want) < 0.05f && wet > 100 && saved, $"sonar: {wet} seabed points, {land} on land round the quay; centre {dc:0.0} m deep (ground says {want:0.0}); gear saved: {saved}");
					me.X += 400; Check(FI.UpgradeBlock("engine2") == "stop beside a quay", $"fishing upgrades: away from the quay → {FI.UpgradeBlock("engine2")}");
					{
						// the same points in the water round the boat: a setting, off unless chosen (old settings files too); the screen's depths go on without it
						bool w0 = Settings.D.SonarWater, def = new SettingsData().SonarWater || System.Text.Json.JsonSerializer.Deserialize<SettingsData>("{}").SonarWater; var SV = World.SonarView; Settings.D.SonarWater = false; SV._Process(0.1); bool off = !SV.InWater && FI.SonarShown && SV.Shown == FI.SonarVer; Settings.D.SonarWater = true; SV._Process(0.1); bool on = SV.InWater; Settings.D.SonarWater = w0; SV._Process(0.1);
						Check(off && on && !def, $"sonar: no points in the water unless the setting is on ({off}, {on}), off by default ({!def}); the screen has the newest depths either way");
					}
					// the little screen: seen from the side (deeper is lower, not only darker), all of it inside its frame at every angle, it moves by itself
					{
						var sc = World.SonarView.Scope(); ui.AddChild(sc); sc.Size = new Vector2(290, 290 * SonarScope.Aspect); World.SonarView._Process(0.1); bool inside = true; float drop = 0, turned = 0, tilt = 0; Vector2 p0 = default;
						for (int i = 0; i < 240; i++)
						{
							sc.Step(0.1); if (i == 0) p0 = sc.At(100, 0, 0); turned = Math.Max(turned, sc.At(100, 0, 0).DistanceTo(p0));
							float lo = 1e9f, hi = -1e9f; for (int k = 0; k < 36; k++) { float a = k * Mathf.Tau / 36, x = MathF.Cos(a) * Fishing.SonarR, z = MathF.Sin(a) * Fishing.SonarR; var q = sc.At(x, z, 0); lo = Math.Min(lo, q.Y); hi = Math.Max(hi, q.Y); foreach (var w in new[] { q, sc.At(x, z, sc.DepthScale) }) inside &= new Rect2(Vector2.Zero, sc.Size).HasPoint(w); }
							tilt = (hi - lo) / (2 * 0.47f * sc.Size.X);
						}
						drop = sc.At(0, 0, sc.DepthScale).Y - sc.At(0, 0, 0).Y; float deepest = FI.SonarDepth.Max();
						Check(inside && turned > 15 && drop > 40 && tilt > 0.4f && tilt < 0.7f && sc.DepthScale >= deepest && sc.Points == N * N + 150, $"sonar screen: {sc.Points} points, tilted (a circle is {tilt:0.00} high), the deepest water ({sc.DepthScale:0} m scale, {deepest:0} m here) {drop:0} px below the surface, sways {turned:0} px, inside its frame {inside}"); sc.QueueFree();
					}
					foreach (var u in Fishing.Upgrades) World.Store.Owned.Remove(u.id); FI.SonarOn = false; World.Money.Free = free0;
					FI.Leave();
				}
			}
			}
			if (Want("plane")) {
			// the plane: from a field at full throttle it lifts off and climbs; started in the air with the assists it keeps flying
			if (World.Plane != null)
			{
				// a take-off from the field it finds itself, in the direction it stands. A mountain world may have none: a meadow is laid on the land
				// for this check and taken away again; every field found from 16 places must work, and the same place must give the same field
				var PL = World.Plane; var G4 = World.T.G; float W4 = World.T.W, top4 = 0; for (float x = 50; x < W4; x += 50) for (float z = 50; z < W4; z += 50) top4 = Math.Max(top4, World.T.SampleH(x, z));
				var old4 = new List<(int i, int j, float h)>(); int ci = (int)(W4 / 2 / G4.cs), cj = ci; for (int j = cj - (int)(200 / G4.cs); j < cj + 200 / G4.cs; j++) for (int i = ci - (int)(600 / G4.cs); i < ci + 600 / G4.cs; i++) { old4.Add((i, j, G4.Sample((i + 0.5f) * G4.cs, (j + 0.5f) * G4.cs))); }
				foreach (var (i, j, _) in old4) G4.SetH(i, j, top4 + 1);
				int fields = 0, bad = 0; float vr = 0, low = 1e9f; ulong slowest = 0; string why = ""; bool same = true, meadow = false;
				for (int q = 0; q < 17; q++)
				{
					float qx = q == 16 ? W4 / 2 : W4 * (0.2f + q % 4 * 0.2f), qz = q == 16 ? W4 / 2 : W4 * (0.2f + q / 4 * 0.2f); var t0 = Time.GetTicksMsec(); PL.Spawn(qx, qz, 0, Plane.Stag); slowest = Math.Max(slowest, Time.GetTicksMsec() - t0); if (PL.V.Length() > 1) continue;
					fields++; var at = PL.P; var q1 = PL.Q; meadow |= MathF.Abs(World.T.SampleH(at.X, at.Z) - top4 - 1) < 0.1f; PL.Spawn(qx, qz, 0, Plane.Stag); same &= at.DistanceTo(PL.P) < 0.01f && q1.IsEqualApprox(PL.Q); PL.Thr = 1; float top = 0, v = 0;
					for (int i = 0; i < 4000 && !PL.Crashed; i++) { PL.Pitch = PL.Speed > 34 ? 0.35f : 0; PL.Update(0.01f); float alt = PL.P.Y - PL.Ground(PL.P.X, PL.P.Z); top = Math.Max(top, alt); if (v == 0 && PL.OnG == 0 && alt > 3) v = PL.Speed * 3.6f; }
					low = Math.Min(low, top); vr = Math.Max(vr, v); if (PL.Crashed || top < 30) { bad++; why += $" ({at.X:0}, {at.Z:0}): {PL.Why}, {top:0} m high, {at.DistanceTo(PL.P):0} m on;"; }
				}
				foreach (var (i, j, h) in old4) G4.SetH(i, j, h);
				Check(fields > 0 && meadow && bad == 0 && same, $"plane: from a field at full throttle it lifts off ({fields} of 17 starts on a field, {bad} fail{why}; lift-off at up to {vr:0} km/h, at least {low:0} m high; the same place gives the same field {same}; found in at most {slowest} ms)");
				PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Stag); PL.Q = new Quaternion(Vector3.Up, 0.3f); PL.P = new Vector3(PL.P.X, PL.Ground(PL.P.X, PL.P.Z) + 400, PL.P.Z); PL.V = PL.Q * new Vector3(60, 0, 0); PL.Gear = 0; PL.GearPos = 0; PL.Brake = 0; PL.ParkBrake = false;
				PL.Thr = 0.7f; PL.Pitch = 0; PL.Roll = 0; for (int i = 0; i < 6000 && !PL.Crashed; i++) PL.Update(0.01f);
				Check(!PL.Crashed && PL.P.Y - PL.Ground(PL.P.X, PL.P.Z) > 50 && PL.Speed > 30, $"plane: hands off with the assists it keeps flying ({PL.Speed * 3.6f:0} km/h, {PL.P.Y - PL.Ground(PL.P.X, PL.P.Z):0} m up after a minute)");
				// rudder: 1.5 s of full right rudder, then let go; the nose settles without swinging back and forth
				PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Stag); PL.Q = new Quaternion(Vector3.Up, 0.3f); PL.P = new Vector3(PL.P.X, PL.Ground(PL.P.X, PL.P.Z) + 400, PL.P.Z); PL.V = PL.Q * new Vector3(60, 0, 0); PL.Gear = 0; PL.GearPos = 0; PL.Brake = 0; PL.ParkBrake = false;
				PL.Thr = 0.7f; PL.Pitch = 0; PL.Roll = 0; PL.Yaw = 1; for (int i = 0; i < 150; i++) PL.Update(0.01f);
				float yr0 = PL.W.Y; PL.Yaw = 0; int flips = 0; float lastBig = 0, swing = 0;
				for (int i = 0; i < 800 && !PL.Crashed; i++) { PL.Update(0.01f); float w = PL.W.Y; if (MathF.Abs(w) > 0.02f) { if (lastBig != 0 && MathF.Sign(w) != MathF.Sign(lastBig)) { flips++; swing = Math.Max(swing, MathF.Abs(w)); } lastBig = w; } }
				Check(!PL.Crashed && yr0 < -0.05f && flips <= 1 && swing < 0.12f, $"plane: rudder turns it ({yr0:0.00} rad/s) and after letting go the nose settles ({flips} swings, largest back-swing {swing:0.00} rad/s)");
				PL.Yaw = 0; PL.On = false;
			}
			}
			if (Want("beaver")) {
			// the Beaver: floats at rest on open water, then takes off from it
			if (World.Plane != null && World.T.Sea != null)
			{
				var PL = World.Plane; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Beaver); bool onWater = PL.K == Plane.Beaver && PL.WaterY(PL.P.X, PL.P.Z) != null;
				{   // face the longest stretch of open water (a take-off run toward the hills was a coin toss)
					float best = -1, ba = 0; for (int q = 0; q < 24; q++) { float an = q / 24f * MathF.Tau; int run = 0; for (float d = 20; d < 2000; d += 20) { if (PL.WaterY(PL.P.X + MathF.Cos(an) * d, PL.P.Z + MathF.Sin(an) * d) == null) break; run++; } if (run > best) { best = run; ba = an; } }
					PL.Q = new Quaternion(Vector3.Up, -ba);
				}
				float y0 = PL.P.Y; for (int i = 0; i < 1000 && !PL.Crashed; i++) PL.Update(0.01f); bool floats = !PL.Crashed && PL.OnWater && MathF.Abs(PL.P.Y - y0) < 1.0f;
				PL.Thr = 1; float maxAlt = 0, vr = 0; for (int i = 0; i < 6000 && !PL.Crashed; i++) { PL.Pitch = PL.Speed > 30 ? 0.3f : 0.12f; PL.Update(0.01f); float alt = PL.P.Y - PL.Ground(PL.P.X, PL.P.Z); maxAlt = Math.Max(maxAlt, alt); if (vr == 0 && !PL.OnWater && alt > 5) vr = PL.Speed * 3.6f; }
				Check(onWater && floats && !PL.Crashed && maxAlt > 25, $"beaver: floats on the water ({(floats ? "steady" : "unsteady")}), took off at {vr:0} km/h and climbed to {maxAlt:0} m ({(PL.Crashed ? PL.Why : "no crash")})");
				PL.On = false; PL.K = Plane.Stag;
			}
			}
			if (Want("fire")) {
			// the CL-415: scoops water skimming the sea; a forest fire grows when left alone and goes out under three full loads (paid)
			if (World.Plane != null && World.T.Sea != null)
			{
				var PL = World.Plane; var FI = World.Fires; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.CL415); bool water0 = PL.WaterY(PL.P.X, PL.P.Z) != null;
				PL.Thr = 1; float maxKg = 0; for (int i = 0; i < 4000 && !PL.Crashed && PL.WaterKg < 520; i++) { PL.Pitch = 0; PL.Update(0.01f); maxKg = Math.Max(maxKg, PL.WaterKg); }
				bool scooped = !PL.Crashed && PL.WaterKg > 500;
				var f = FI.Start(null); float h0 = f?.H ?? 0; int fc0 = f?.Cells.Count ?? 0; for (int i = 0; i < 60; i++) FI.Step(1); bool grew = f != null && f.H > h0 && f.Cells.Count > fc0;
				double fcash0 = World.Money.Cash; int drops = 0;
				if (f != null) for (int k = 0; k < 4 && !f.Done; k++)
					{
						var hot = f.Cells.Values.Where(c => c.St == "burn").OrderByDescending(c => c.Int).FirstOrDefault(); if (hot == null) break;
						float hx = (hot.I + 0.5f) * Fires.Cs, hz = (hot.J + 0.5f) * Fires.Cs; PL.WaterKg = Plane.CL415.WaterCap; PL.OnG = 0;
						var vv = new Vector3(40, 0, 0); float tf = MathF.Sqrt(2 * 40 / 9.81f), rx = hx - vv.X * tf * 0.6f; PL.P = new Vector3(rx, PL.Ground(rx, hz) + 40, hz); PL.V = vv;   // 40 m above the ground below the plane: on a slope it flew 40 m too high or low and missed
						FI.Splash(PL.P, PL.V, Plane.CL415.WaterCap, 1); drops++; FI.Step(0.1f);
					}
				Check(water0 && scooped && grew && f != null && f.Done && World.Money.Cash > fcash0, $"fires: the CL-415 scooped {maxKg:0} L skimming the sea; a fire above {f?.Place} grew ({h0:0.00} → strength, {fc0} → {f?.Cells.Count} cells) and went out after {drops} drops, paid € {Money.F(World.Money.Cash - fcash0)}");
				// any fire can be won: 40 fires in this world, each 1 minute old, a full load 40 m above the ground on the hottest flames (flown over slopes too)
				{
					int fires = 0, dark = 0; string bad = ""; var led = Ledger.Current; Ledger.Current = null;
					for (int q = 0; q < 40; q++)
					{
						var F2 = new Fires { T = World.T, Veg = World.Veg, Vil = World.Villages, Air = World.Air, Water = PL.Water, Ground = PL.Ground, Seed = 100 + q }; var f2 = F2.Start(null); if (f2 == null) continue; fires++; int d2 = 0;
						for (int i = 0; i < 60; i++) { F2.Step(1); if (!f2.Done && f2.Cells.Values.All(c => c.St != "burn")) dark++; }
						for (; d2 < 4 && !f2.Done; d2++)
						{
							var hot = f2.Cells.Values.Where(c => c.St == "burn").OrderByDescending(c => c.Int).FirstOrDefault(); if (hot == null) break; float hz = (hot.J + 0.5f) * Fires.Cs, px = (hot.I + 0.5f) * Fires.Cs - 40 * MathF.Sqrt(2 * 40 / 9.81f) * 0.6f;
							F2.Splash(new Vector3(px, PL.Ground(px, hz) + 40, hz), new Vector3(40, 0, 0), Plane.CL415.WaterCap, 1); F2.Step(0.1f);
						}
						if (!f2.Done || f2.L >= 1) bad += $" {f2.Place} at {f2.X:0},{f2.Z:0} (strength {f2.H:0.00}, {d2} drops)";
					}
					// a wood of 5 × 5 squares: with more trees 80 m further on the sparks jump there; with nothing else around it the fire ends by itself
					string small = ""; bool okS = true;
					foreach (bool more in new[] { true, false })
					{
						var F3 = new Fires { T = World.T, Veg = World.Veg, Vil = World.Villages, Air = World.Air, Water = PL.Water, Ground = PL.Ground, Seed = 7 }; var f3 = F3.Start(null); if (f3 == null) { okS = false; continue; } int ci = (int)(f3.X / Fires.Cs), cj = (int)(f3.Z / Fires.Cs);
						for (int a = -30; a <= 30; a++) for (int b = -30; b <= 30; b++) if (Math.Max(Math.Abs(a), Math.Abs(b)) is var r3 && r3 > 2 && (r3 < 7 || !more)) F3.Burnt.Add((long)(ci + a) * 65536 + cj + b);
						int dark3 = 0, t3 = 0; for (; t3 < 200 && !f3.Done; t3++) { F3.Step(1); if (!f3.Done && f3.Cells.Values.All(c => c.St != "burn")) dark3++; } okS &= dark3 == 0 && f3.Done != more; small += more ? $"jumped to the next wood ({f3.Cells.Count} squares)" : $", alone it was over after {t3} s"; okS &= !more || f3.Cells.Count > 40;
					}
					Check(okS, $"fires: a small wood burnt up: {small}");
					Ledger.Current = led; Check(fires >= 30 && bad == "" && dark == 0, $"fires: {fires} of 40 woods caught fire and each went out under 4 loads, always with flames to aim at ({dark} s without){bad}");
				}
				PL.On = false; PL.K = Plane.Stag; PL.WaterKg = 0;
			}
			}
			if (Want("heli")) {
			// the helicopter: spins up and lifts off on the collective, holds its height at the middle, comes down gently
			if (World.Plane != null)
			{
				var PL = World.Plane; PL.Spawn(World.T.W / 2, World.T.W / 2, 0, Plane.Heli); float Alt() => PL.P.Y - Plane.HeliCg - PL.Ground(PL.P.X, PL.P.Z);
				PL.Thr = 0.8f; for (int i = 0; i < 1500 && !PL.Crashed; i++) PL.Update(0.01f); float up = Alt();
				PL.Thr = 0.5f; for (int i = 0; i < 400; i++) PL.Update(0.01f); float h0 = Alt(); for (int i = 0; i < 500 && !PL.Crashed; i++) PL.Update(0.01f); float drift = MathF.Abs(Alt() - h0);
				PL.Thr = 0.2f; for (int i = 0; i < 6000 && !PL.Crashed && PL.OnG == 0; i++) PL.Update(0.01f); for (int i = 0; i < 200; i++) PL.Update(0.01f);
				Check(up > 15 && drift < 1.5f && !PL.Crashed && PL.OnG > 0, $"helicopter: lifted to {up:0} m, held its height within {drift:0.0} m, landed gently ({(PL.Crashed ? PL.Why : $"touchdown {PL.TouchV:0.0} m/s")})");
				PL.On = false; PL.K = Plane.Stag;
			}
			}
			if (Want("airstrip")) {
			// airstrips: two built near villages (ground graded level along the runway), the plane starts on one, cargo loaded there is paid at the other
			if (World.Air != null && World.Villages.List.Count >= 2)
			{
				var AI = World.Air; World.Money.Cash += 200000; var built = new List<string>();
				foreach (var v in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { if (AI.List.Count >= 2) break; var err = AI.Build(v); if (err == null) built.Add(v.Name); }
				if (AI.List.Count >= 2)
				{
					var s1 = AI.List[0]; var s2 = AI.List[1]; float dev = 0;
					for (float u = -280; u <= 280; u += 20) { float x = s1.X + MathF.Cos(s1.H) * u, z = s1.Z + MathF.Sin(s1.H) * u; dev = Math.Max(dev, MathF.Abs(World.T.SampleH(x, z) - (s1.C + s1.M * u))); }
					var PL = World.Plane; PL.Spawn(s1.X, s1.Z, 0); bool onStrip = AI.At(PL.P.X, PL.P.Z) == s1;
					PL.Thr = 0; for (int i = 0; i < 700; i++) { PL.Update(0.01f); AI.Step(PL, 0.01f); }
					bool loaded = AI.Cargo?.from == s1;
					PL.P = new Vector3(s2.X, 0, s2.Z); PL.Q = new Quaternion(Vector3.Up, -s2.H) * new Quaternion(Vector3.Back, 0.19f); PL.Settle(); double cash0 = World.Money.Cash;
					for (int i = 0; i < 700; i++) { PL.Update(0.01f); AI.Step(PL, 0.01f); }
					Check(dev < 0.6f && onStrip && loaded && World.Money.Cash > cash0, $"airstrips: built at {string.Join(", ", built)} (runway within {dev:0.00} m of its line), the plane starts on strip 1, cargo loaded there paid € {Money.F(World.Money.Cash - cash0)} at strip 2");
					// rescue: from the helipad, a supply mission: hook the crate with the winch, fly it to the ring, set it down there (paid)
					var RS = World.Rescue; PL.Spawn(s1.X, s1.Z, 0, Plane.Heli); var pd = PL.Pad(PL.P).Value; var pv = new Vector3(pd.x, World.T.SampleH(pd.x, pd.z), pd.z);
					var offers = RS.Offer(pv); int nOff = offers.Count; string kinds = string.Join(", ", offers.Select(m => m.Type)); var sup = offers.FirstOrDefault(m => m.Type == "supply"); bool hooked = false, paid = false; double rc0 = World.Money.Cash;
					if (sup != null)
					{
						RS.Accept(sup, pv, pd.h); var cr = sup.T.First(t => t.Crate); PL.RotorUp = 1; PL.Thr = 0.5f; PL.P = new Vector3(cr.X, PL.Ground(cr.X, cr.Z) + 12, cr.Z) - PL.Q * Rescue.Hoist + PL.Q * Rescue.Hoist * 0; PL.V = Vector3.Zero; PL.AnDoor = 1;
						RS.WinchDir = -1; for (int i = 0; i < 800 && RS.Load == null; i++) { PL.P = new Vector3(cr.X, PL.P.Y, cr.Z) - (PL.Q * Rescue.Hoist with { Y = 0 }); PL.Update(0.01f); RS.Step(0.01f); }
						hooked = RS.Load == cr; RS.WinchDir = 1; for (int i = 0; i < 200; i++) { PL.Update(0.01f); RS.Step(0.01f); } RS.WinchDir = 0;
						PL.P = new Vector3(sup.X, PL.Ground(sup.X, sup.Z) + 14, sup.Z) - (PL.Q * Rescue.Hoist with { Y = 0 }); PL.V = Vector3.Zero; RS.Hook = PL.P + PL.Q * Rescue.Hoist + Vector3.Down * (RS.WL + 0.45f); RS.HV = Vector3.Zero;
						RS.WinchDir = -1; for (int i = 0; i < 1500 && RS.M != null; i++) { PL.P = new Vector3(sup.X, PL.P.Y, sup.Z) - (PL.Q * Rescue.Hoist with { Y = 0 }); PL.Update(0.01f); RS.Step(0.01f); } RS.WinchDir = 0;
						paid = RS.M == null && World.Money.Cash > rc0;
					}
					Check(nOff >= 2 && hooked && paid, $"rescue: {nOff} missions on offer ({kinds}); the crate hooked {hooked}, set down in the ring at {sup?.Place} and paid € {Money.F(World.Money.Cash - rc0)}");
					PL.On = false; PL.K = Plane.Stag;
					PL.On = false;
				}
				else Check(false, $"airstrips: room for only {AI.List.Count} on this world ({string.Join(", ", built)})");
			}
			}
			if (Want("waves")) {
			// FFT wind waves: stepped on a worker into the water's texture arrays (the web's lake waves)
			{ var af = World.Water.Afloat; World.Water.Afloat = () => true; for (int i = 0; i < 600 && Jobs.Pending > 1; i++) await Frames(1); int w0 = World.Water.WaveSteps; await Frames(20); World.Water.Afloat = af; Check(World.Water.WaveSteps > w0, $"water: FFT waves stepping ({World.Water.WaveSteps - w0} steps in 20 frames)"); }   // (when they rest: section idle)
			}
			if (Want("books")) {
			// the books and the store: trains' earnings booked, the company's flows and a sample a minute; buying; saved and loaded
			{
				var L = World.Ledger; var tb = L.Books.Values.FirstOrDefault(q => q.Kind == "train" && q.Tot.GetValueOrDefault("inc") > 0); var co = L.Books.GetValueOrDefault("company");
				int n0 = co?.Ser.Count ?? 0; L.Tick(61, Clock.Day + 0.1); bool sampled = co != null && co.Ser.Count == n0 + 1 && co.Ser[^1].ContainsKey("cash");
				var st = World.Store; st.Owned.Clear(); World.Money.Cash += 500000; bool bought = st.Buy("beaver") && !st.Buy("beaver") && st.Has("beaver");
				var d = Saves.FromJson(Saves.ToJson(Capture())); var L2 = new Ledger(); L2.Load(d.Ledger); var st2 = new Store(); st2.Load(d.Owned);
				Check(tb != null && co != null && co.Tot.GetValueOrDefault("inc") > 0 && co.Tot.GetValueOrDefault("exp") > 0 && sampled && bought && st2.Has("beaver") && L2.Books.Count == L.Books.Count,
					$"books: {tb?.Name} earned € {Money.F(tb?.Tot.GetValueOrDefault("inc") ?? 0)} carrying {tb?.Tot.GetValueOrDefault("pax"):0} passengers; company € {Money.F(co?.Tot.GetValueOrDefault("inc") ?? 0)} in, € {Money.F(co?.Tot.GetValueOrDefault("exp") ?? 0)} out; {L.Books.Count} books saved; the Beaver bought once");
			}
			}
			if (Want("dressing")) {
			// ground levelled beside a railway (an airstrip, a farm): its cuttings and banks are made again at once, not only with the next piece of track
			{
				var net = World.Net; var G = World.T.G; int u0 = net.UndoCount; var L = new NetLab(World.T, 9) { N = net }; Vector2? at = null; for (int i = 0; i < 400 && at == null; i++) at = L.Land(null, 0, 0.12f);
				if (at is { } p)
				{
					var st = new BuildStart { X = p.X, Z = p.Y, Y = TrackGeo.Ground0(p.X, p.Y) + TrackGeo.FormationDrop + 1 }; net.AddPieces(null, new List<Piece> { new() { X0 = st.X, Z0 = st.Z, L = 40, Y0 = st.Y, Y1 = st.Y } }); int i0 = G.Cell(p.X), i1 = G.Cell(p.X + 40), j0 = G.Cell(p.Y - 16), j1 = G.Cell(p.Y + 16); var had = new List<(int, int, float)>();
					for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) { had.Add((i, j, G.H0(i, j))); G.SetH0(i, j, G.H0(i, j) + 2); } var r = new Rect2I(i0, j0, i1 - i0 + 1, j1 - j0 + 1); float Off() { float w = 0; var now = had.Select(q => G.H(q.Item1, q.Item2)).ToList(); net.Carve(World.T); for (int k = 0; k < had.Count; k++) w = Math.Max(w, MathF.Abs(now[k] - G.H(had[k].Item1, had[k].Item2))); return w; }
					World.Air.Levelled(r); float air = Off(); foreach (var (i, j, h) in had) G.SetH0(i, j, h); World.Farms.Levelled(r); float farm = Off(); while (net.UndoCount > u0) net.Undo(); Check(air < 0.02f && farm < 0.02f, $"dressing: ground levelled beside a railway leaves its earthworks {air:0.00} m off (an airstrip), {farm:0.00} m (a farm)");
				}
				else Check(false, "dressing: no level ground for the earthworks check");
			}
			// rocks and bushes round tunnel mouths and on the slopes: some at every mouth, none in the way of a train or floating, the same again after undo and redo, none left without the track
			{
				var net = World.Net; var D = World.Dress; int u0 = net.UndoCount; var cash = World.Money.Cash; World.Money.Cash = 1e9; async System.Threading.Tasks.Task Grown() { await Frames(3); for (int i = 0; i < 900 && D.Busy; i++) await Frames(1); } await Grown(); int before = D.Spots.Count; var L = new NetLab(World.T, 5) { N = net }; Plan plan = null;
				for (int i = 0; i < 40 && plan == null; i++) { if (L.Land() is not { } a || L.Land(a, 1500) is not { } b || a.DistanceTo(b) < 600) continue; var p = L.RouteTo(new BuildStart { X = a.X, Z = a.Y, Y = TrackGeo.Ground0(a.X, a.Y) + TrackGeo.FormationDrop }, b, null, Route.Prefer.Scenic); if (p?.Ok == true && p.Tunnel > 60) plan = p; }
				int inWay = 0, floating = 0, least = 99, all = 0, tris = 0, left = -1; float area = 0; bool same = false;
				if (plan != null)
				{
					net.BuildPlan(plan); await Grown(); var l = D.Spots; all = l.Count; foreach (var p in net.Portals) least = Math.Min(least, l.Count(o => new Vector2(o.X - p.X, o.Z - p.Z).Length() < 18)); if (net.Portals.Count == 0) least = 0;
					foreach (var o in l)
					{
						bool roof = net.Portals.Any(p => { var (la, f) = p.Local(o.X, o.Z); return f < 0 && f > -p.Back && la > -p.WL && la < p.WR; }); if (!roof && MathF.Abs(o.Y - World.T.SampleH(o.X, o.Z)) > 0.5f) floating++;
						foreach (var g in net.Segs) { var (t, d) = TrackGeo.Nearest(g, o.X, o.Z); if (t < 0 || t > g.L || TrackGeo.SpanAt(g.Spans, t)?.Type == 't') continue; if (d - o.Size * 0.8f < 2.4f && o.Y < TrackGeo.Y(g, t) + 5 && o.Y + o.Size * 1.2f > TrackGeo.Y(g, t)) inWay++; }
					}
					foreach (var (n, k) in new[] { ("bush", l.Count(o => !o.Rock)), ("rock", l.Count(o => o.Rock)) }) { var m = Models.Get(n).Lods[2]; for (int i = 0; i < m.GetSurfaceCount(); i++) { var ix = m.SurfaceGetArrays(i)[(int)Mesh.ArrayType.Index].AsInt32Array(); tris += ix.Length / 3 * k; } }
					area = l.Sum(o => { var b = Models.Get(o.Rock ? "rock" : "bush").Box.Size; float q = o.Size / (o.Rock ? 0.9f : 1.1f); return b.X * b.Z * q * q; });   // (the budget of repeated pieces: 300 a square metre)
					string Print(List<DressView.Spot> q) => string.Join(";", q.Select(o => $"{o.X:0.0},{o.Z:0.0},{o.Size:0.00}").OrderBy(q => q)); string first = Print(l);
					while (net.UndoCount > u0) net.Undo(); await Grown(); left = D.Spots.Count; net.BuildPlan(plan); await Grown(); same = Print(D.Spots) == first; while (net.UndoCount > u0) net.Undo(); await Grown();
				}
				World.Money.Cash = cash; Check(plan != null && all > 0 && least >= 5 && inWay == 0 && floating == 0 && left == before && same && tris < area * 300, $"dressing: {all} rocks and bushes ({tris} triangles from 90 m on, {tris / Math.Max(area, 1):0} a m²) along {plan?.Pieces.Sum(q => q.L) ?? 0:0} m with {plan?.Tunnel ?? 0:0} m of tunnel, {least} or more at each mouth; {inWay} in the way of a train, {floating} off the ground; without the track {left} (was {before}), built again {(same ? "the same" : "different")}");
			}
			}
			if (Want("farms")) {
			// fields lie on the ground, also after a railway in a cutting or on a bank has been laid through one: there is no crop on its bed
			{
				var FA = World.Farms; var FV = World.FarmView; var net = World.Net; async System.Threading.Tasks.Task Laid() { await Frames(3); for (int i = 0; i < 900 && FV.Coming > 0; i++) await Frames(1); } await Laid(); var had = FA.Fields.Select(q => FV.Lies(q)).ToList(); int bad = had.Count(q => q.over > 0.15f || q.tris == 0); float worst = had.Max(q => q.over); int u0 = net.UndoCount; int tris = had.Sum(q => q.tris);
				string through = ""; bool good = true; int done = 0; foreach (float dy in new[] { 2.5f, -2.5f })
				{
					var (f, pl) = FieldLine(dy);
					if (pl == null) continue; done++; net.BuildPlan(pl); await Laid(); var now = FV.Lies(f); int was = had[FA.Fields.IndexOf(f)].tris; good &= now.over < 0.15f && now.onRail == 0 && now.tris > 0 && now.tris != was; through += $"; {(dy > 0 ? "on a bank" : "in a cutting")}: {now.over:0.00} m over it, {now.onRail} of {now.tris} triangles on the railway"; while (net.UndoCount > u0) net.Undo(); await Laid(); good &= FV.Lies(f).tris == was;
				}
				Check(bad == 0 && good && done == 2, $"farms: {FA.Fields.Count} fields of {tris} triangles ({string.Join(" ", had.Select((q, i) => $"{FA.Fields[i].X:0},{FA.Fields[i].Z:0},{FA.Fields[i].HX:0}:{q.over:0.0}/{q.tris}"))}) lie on the ground, which stands {worst:0.00} m above them at most ({bad} worse than 0.15){through}");
			}
			// farmland: fields round the villages; a farm and a sawmill bought; what the stations beside them gather and take; saved and loaded
			{
				var FA = World.Farms; string e1 = "no village", e2 = e1; Village v = null;
				foreach (var q in World.Villages.List.OrderByDescending(q => q.Houses.Count)) { q.Level = Math.Max(q.Level, 1); q.Trans = Math.Max(q.Trans, 100); e1 = FA.FarmOf(q) == null ? FA.Build(q, "farm") : null; if (e1 == null) { v = q; break; } }
				v ??= World.Villages.List[0]; e2 = FA.SawmillOf(v) == null ? FA.Build(v, "sawmill") : null; var fm = FA.FarmOf(v); var sm = FA.SawmillOf(v);
				var gs = fm != null ? FA.Supply(new Vector2(fm.X + 30, fm.Z)) : new(); var ws = sm != null ? FA.Supply(new Vector2(sm.X + 30, sm.Z)) : new();
				var d = Saves.FromJson(Saves.ToJson(Capture())); bool again = FA.Build(v, "farm") != null;
				Check(FA.Fields.Count > 0 && fm != null && sm != null && gs.GetValueOrDefault("grain") > 0 && ws.GetValueOrDefault("wood") > 0 && again && d.Farms?.Count == FA.Sites.Count && FA.Accepts(new Vector2(v.X, v.Z), "produce"),
					$"farms: {FA.Fields.Count} fields, {FA.Animals.Count} animals; farm for {v.Name} ({e1 ?? "built"}), sawmill ({e2 ?? "built"}); grain {gs.GetValueOrDefault("grain"):0.00}/s, timber {ws.GetValueOrDefault("wood"):0.00}/s at their stations; {d.Farms?.Count} sites saved");
			}
			}
			if (Want("lastpiece")) {
			// T2: on a gold ring Backspace (pad: B) takes up the last piece, again for the next; elsewhere it stays Undo (B: back)
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); ui.CloseSheet(); Pad.Active = false; OpenBuild(); await Frames(3); var b = Builder; var net = World.Net; int u0 = net.UndoCount, segs0 = net.Segs.Count; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch);
				// gentle land: beside the village on the flattest ground (the island has no flat spot in the open)
				float Rough(float x, float z) { float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 24; i++) { float a = i * Mathf.Tau / 8, r = 120 + i % 3 * 130, g = TrackGeo.Ground0(x + MathF.Cos(a) * r, z + MathF.Sin(a) * r); lo = Math.Min(lo, g); hi = Math.Max(hi, g); } return hi - lo; }
				var vf = World.Villages.List.OrderBy(q => Rough(q.X, q.Z)).First(); var at = new Vector2(vf.X - 150, vf.Z + 60);
				var bs = new BuildStart { X = at.X, Z = at.Y, Y = TrackGeo.Ground0(at.X, at.Y) + TrackGeo.FormationDrop, H = 1.2f }; TNode n0 = null, n = null;
				for (int i = 0; i < 4; i++) { var pl = Planner.Pieces(net, bs, i % 2 * 2, 40, ProfileMode.Follow, 0); n = net.AddPieces(n, pl.Pieces); n0 ??= net.Nodes[^2]; bs = BuildStart.Of(n); }
				void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true }); Vector2 Sp(TNode q) => Cam.Unproject(new Vector3(q.X, q.Y, q.Z)); void Move(Vector2 p) => b._UnhandledInput(new InputEventMouseMotion { Position = p });
				async System.Threading.Tasks.Task Look(TNode q) { Cam.Goal = null; Cam.Follow = null; for (int i = 0; i < 3; i++) { var g = b.CentreOn(q); Cam.Target = new Vector3(g.X, Cam.Target.Y, g.Z); await Frames(20); } }
				Cam.Dist = 220; Cam.Pitch = 1.0f; b.SetTool(BuildTool.Mode.Pieces); await Look(n); var sg = net.Segs.ToList().GetRange(segs0, 4);
				Move(new Vector2(200, 300)); await Frames(2); bool none = b.LastSeg == null; Move(Sp(n)); await Frames(2); bool red = b.LastSeg == sg[3] && ui.BuildBarText.Contains("red piece");
				K(Key.Backspace); await Frames(3); bool one = net.Segs.Count == segs0 + 3 && !net.Segs.Contains(sg[3]) && b.LastSeg == sg[2] && b.Cur?.Node != null && b.Plan?.Ok == true && Math.Abs(TrackGeo.WrapPi(b.Cur.H - TrackGeo.Point(sg[2], sg[2].L).h)) < 0.01f;
				Move(Sp(n) + new Vector2(3, 2)); K(Key.Backspace); await Frames(3); bool two = net.Segs.Count == segs0 + 2 && b.LastSeg == sg[1];
				Move(new Vector2(200, 300)); await Frames(2); K(Key.Backspace); await Frames(2); bool undo = net.Segs.Count == segs0 + 3; K(Key.Backspace); await Frames(2); undo &= net.Segs.Count == segs0 + 4;
				// from the start of the line: the new end looks out of the track, so the next piece goes on outward
				var sA = net.Nodes.Find(q => q.Id == n0.Id); await Look(sA); Move(new Vector2(200, 300)); Move(Sp(sA)); await Frames(2); K(Key.Backspace); await Frames(3); var fe = b.Cur; bool outward = fe != null && net.Segs.Count == segs0 + 3 && Math.Abs(TrackGeo.WrapPi(fe.H - TrackGeo.Point(sg[1], 0).h - Mathf.Pi)) < 0.01f; K(Key.Y); b.UndoLast(); await Frames(2);
				Check(none && red && one && two && undo && outward, $"last piece: red only on a ring {none}/{red}, Backspace takes it and the next {one}/{two}, elsewhere it is Undo {undo}, at the line's start the new end looks outward {outward}");
				// the pad, a station, a train
				void PadB(JoyButton jb) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = jb, Pressed = true, Device = 0 }); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = jb, Pressed = false, Device = 0 }); }
				Pad.Active = true; var end = net.Nodes.Find(q => q.Id == n.Id); await Look(end); bool pr = b.LastSeg?.Id == sg[3].Id; int c0 = net.Segs.Count; PadB(JoyButton.B); await Frames(4); bool p1 = b.Active && net.Segs.Count == c0 - 1; PadB(JoyButton.B); await Frames(4); p1 &= net.Segs.Count == c0 - 2;
				Cam.Goal = null; Cam.Target += new Vector3(-90, 0, 90); await Frames(10); bool away = b.LastSeg == null; PadB(JoyButton.B); await Frames(4); away &= !b.Active && net.Segs.Count == c0 - 2; OpenBuild(); b.UndoLast(); b.UndoLast();
				end = net.Nodes.Find(q => q.Id == n.Id); await Look(end); var tr = new Train { Id = 99999, Name = "Test", Head = new TPos { Sid = sg[3].Id, T = 20, Dir = 1 } }; World.Trains.List.Add(tr); PadB(JoyButton.B); await Frames(3); bool guarded = b.Active && net.Segs.Count == c0; World.Trains.List.Remove(tr);
				Check(pr && p1 && away && guarded, $"last piece on the pad: red at the crosshair {pr}, B twice takes two {p1}, away from a ring B leaves building {away}; a piece with a train on it stays {guarded}");
				Pad.Active = false; CloseBuild(); while (net.UndoCount > u0) net.Undo(); (Cam.Target, Cam.Dist, Cam.Pitch) = cam0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("derail")) {
			// R2: too fast through a curve by hand (only with the setting on): off the rails, holding its block, kept in a save, put back by mouse, key or pad; the driver slows down in time
			{
				var net = World.Net; var TR = World.Trains; ui.CloseSheet(); CloseBuild(); int u0 = net.UndoCount; double cash0 = World.Money.Cash; World.Money.Cash = 5e7; var had = TR.List.ToList(); TR.List.Clear(); bool on0 = Trains.DerailOn; float ac0 = Trains.DerailAccel; Trains.DerailAccel = 3;
				float W6 = World.T.W, y6 = 0; for (float x = 50; x < W6; x += 25) for (float z = 50; z < W6; z += 25) y6 = Math.Max(y6, TrackGeo.Ground0(x, z)); y6 += 12; float mx = W6 / 2, mz = W6 / 2;
				var p1 = new Piece { X0 = mx - 380, Z0 = mz, L = 380, Y0 = y6, Y1 = y6 }; var p2 = new Piece { X0 = mx, Z0 = mz, K = 1 / 90f, L = 140, Y0 = y6, Y1 = y6 }; var q2 = TrackGeo.Point(p2, 140); int k0 = net.Segs.Count; net.AddPieces(null, new List<Piece> { p1, p2, new() { X0 = q2.x, Z0 = q2.z, H0 = q2.h, L = 200, Y0 = y6, Y1 = y6 } }); var L = net.Segs.Skip(k0).ToList(); float lim = MathF.Sqrt(3 * 90) * 3.6f;
				Train Put(bool auto, float x) { var t = TR.Add(new Vector3(x, y6, mz), 2, auto); t.Head.Dir = 1; TR.Place(t); Array.Copy(t.Pose, t.Prev, t.Pose.Length); t.Rev = 1; return t; }
				// off: the same dash does nothing; on: over it goes
				(bool off, float at, float len) Dash(float v0) { var t = Put(false, mx - 150); t.V = v0 / 3.6f; t.Throttle = 0; t.Brake = 0; float at = 0, x0 = 0; for (int i = 0; i < 400; i++) { TR.Step(0.1); if (t.Derailed != 0 && at == 0) { at = t.Kmh; x0 = t.Dist; } if (t.Derailed != 0 && t.V == 0) break; if (t.Derailed == 0 && TrackGeo.Nearest(L[2], t.Pose[^1].Origin.X, t.Pose[^1].Origin.Z).t > 5) break; } var r = (t.Derailed != 0, at, t.Dist - x0); TR.List.Remove(t); return r; }
				Trains.DerailOn = false; var a = Dash(100); Trains.DerailOn = true; var slow = Dash(lim - 6); var b = Dash(100); Trains.DerailAccel = 8; var tol = Dash(80); Trains.DerailAccel = 3;
				Check(!a.off && !slow.off && b.off && !tol.off && b.at > lim, $"derail: at 100 km/h in a 90 m curve: setting off {a.off}, on {b.off} (still {b.at:0} km/h, stops after {b.len:0} m); at {lim - 6:0} km/h {slow.off}; 80 km/h with tolerance 8 m/s² {tol.off}");
				// the driver: 120 km/h asked for, slows for the curve in time, both ways, and gets on with it
				{
					float Worst(bool on, out bool through) { Trains.DerailOn = on; var t = Put(true, mx - 250); t.AutoKmh = 120; float w = 0; through = false; int turns = 0; int rev = t.Rev; for (int i = 0; i < 6000; i++) { TR.Step(0.1); w = Math.Max(w, MathF.Abs(t.V) / Trains.CurveSpeed(t.K)); if (t.Derailed != 0) { w = 99; break; } if (t.Rev != rev) { rev = t.Rev; if (++turns == 2) { through = true; break; } } } TR.List.Remove(t); return w; }
					float wOn = Worst(true, out bool th), wOff = Worst(false, out _); Trains.DerailOn = true; Check(th && wOn < 0.97f && wOff > 1.02f, $"derail: the driver at 120 km/h takes the curve at {wOn * 100:0} % of its limit, there and back {th} (with the setting off {wOff * 100:0} %)");
				}
				// lying there: the block stays red, another train waits; saved and loaded; the rails are off limits to nothing else
				{
					var sg = net.AddSignal(L[0], 250); var t = Put(false, mx - 40); t.V = 28; for (int i = 0; i < 200; i++) TR.Step(0.1); bool lies = t.Derailed != 0 && t.V == 0 && t.Status == "Derailed"; var up = t.Pose[0].Basis.Y; t.Throttle = 1; for (int i = 0; i < 50; i++) TR.Step(0.1); lies &= t.V == 0; float outward = -t.Pose[0].Origin.Z + new Func<float>(() => { var (tt, _) = TrackGeo.Nearest(L[1], t.Pose[0].Origin.X, t.Pose[0].Origin.Z); return TrackGeo.Point(L[1], tt).z; })();
					var w = TR.Add(new Vector3(mx - 330, y6, mz), 0, true); if (w.Head.Dir < 0) w.Rev = -1; for (int i = 0; i < 900; i++) TR.Step(0.1); bool waits = w.Kmh < 0.5f && TR.SignalRed(sg) && w.Derailed == 0; TR.List.Remove(w);
					string js = System.Text.Json.JsonSerializer.Serialize(TR.Save(), Saves.Opt); var keep = TR.List.ToList(); TR.Load(System.Text.Json.JsonSerializer.Deserialize<List<Trains.Saved>>(js, Saves.Opt)); var l = TR.List.FirstOrDefault(); bool saved = l != null && l.Derailed == t.Derailed && l.Pose[0].Origin.DistanceTo(t.Pose[0].Origin) < 0.05f && l.Pose[0].Basis.Y.Y < 0.9f; for (int i = 0; i < 30; i++) TR.Step(0.1); saved &= l.Derailed != 0; TR.Load(System.Text.Json.JsonSerializer.Deserialize<List<Trains.Saved>>(js.Replace($",\"Derailed\":{t.Derailed}", ""), Saves.Opt)); bool old = TR.List.Count == 1 && TR.List[0].Derailed == 0; TR.List.Clear(); TR.List.AddRange(keep);
					Check(lies && up.Y < 0.85f && outward > 0 && waits && saved && old, $"derail: lies on its side ({Mathf.RadToDeg(MathF.Acos(up.Y)):0}°, to the outside {outward:0.0} m), stays put {lies}, the next train waits at red {waits}, kept in a save {saved}, a save from before loads {old}");
					// Rerail: the card's button, Enter, pad X; also from the list
					void Down() { t.Derailed = -1; t.DerailT = 1; TR.Place(t); } bool Up() { var y = t.Pose[0].Basis.Y; return t.Derailed == 0 && y.Y > 0.98f && t.V == 0; }
					ui.ShowCard(t); await Frames(2); Button Card(string s) => ui.CardNode?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text.StartsWith(s)); var cb = Card("Rerail"); bool mouse = cb != null; cb?.EmitSignal(BaseButton.SignalName.Pressed); mouse &= Up(); await Frames(2); mouse &= Card("Rerail") == null;
					Down(); ui._UnhandledKeyInput(new InputEventKey { Keycode = Key.Enter, Pressed = true }); bool key = Up(); ui.CloseCard();
					Down(); foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.X, Pressed = d, Device = 0 }); await Frames(2); } bool pad = Up(); Pad.Active = false;
					Down(); ui.ShowTrains(); await Frames(1); var lb = ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.Text == "Rerail"); lb?.EmitSignal(BaseButton.SignalName.Pressed); bool list = lb != null && Up(); ui.CloseSheet();
					t.Rev = 1; t.Brake = 0; t.Throttle = 0.5f; float d0 = t.Dist; for (int i = 0; i < 100; i++) TR.Step(0.1); bool runs = t.Dist > d0 + 2 && t.Derailed == 0; Check(mouse && key && pad && list && runs && !ui.RerailNow(), $"derail: Rerail by the card {mouse}, Enter {key}, pad X {pad}, the list {list}; it drives on {runs}");
					// the warning at the throttle
					TR.List.Remove(t); var c = Put(false, mx - 200); c.V = 25; string warn = $"{TR.CurveWarning(c):0}"; c.Auto = true; Check(warn == $"{lim:0}" && TR.CurveWarning(c) == null, $"derail: the card warns of the curve ahead ({warn} km/h), not when the driver drives"); TR.List.Remove(c);
				}
				TR.List.Clear(); TR.List.AddRange(had); Trains.DerailOn = on0; Trains.DerailAccel = ac0; while (net.UndoCount > u0) net.Undo(); World.Money.Cash = cash0; Pad.Active = false; await Frames(3);
			}
			}
			if (Want("steam")) {
			// R5: steam from the drain cocks while starting, a puff with every whistle; none standing, at speed or while the game is paused
			{
				var net = World.Net; var TR = World.Trains; var TV = World.TrainsView; ui.CloseSheet(); var sp0 = Clock.Speed; var s0 = net.Segs.OrderByDescending(q => q.L).First(); var q0 = TrackGeo.Point(s0, s0.L / 2);
				var tr = TR.Add(new Vector3(q0.x, 0, q0.z), 1, false); tr.Brake = 1; Clock.Speed = 1; await Frames(4); var still = TV.SteamOf(tr);
				tr.Brake = 0; tr.Throttle = 0.4f; await Frames(3); var start = TV.SteamOf(tr); Clock.Speed = 0; await Frames(3); var paused = TV.SteamOf(tr); Clock.Speed = 1; tr.V = 9; await Frames(3); var fast = TV.SteamOf(tr);
				tr.V = 0; tr.Throttle = 0; tr.Brake = 1; ui.ShowCard(tr); await Frames(2); var wb = ui.CardNode.FindChildren("*", "Button", true, false).OfType<Button>().First(q => q.Text == "Whistle"); wb.EmitSignal(BaseButton.SignalName.Pressed); await Frames(2); var blow = TV.SteamOf(tr); double t0 = Time.GetTicksMsec(); while (TV.SteamOf(tr).whistle && Time.GetTicksMsec() - t0 < 6000) await Frames(1); double len = (Time.GetTicksMsec() - t0) / 1000;
				Check(!still.drain && !still.whistle && start.drain && !start.whistle && !paused.drain && !fast.drain && blow.whistle && !blow.drain && !TV.SteamOf(tr).whistle, $"steam: standing {still.drain}, starting {start.drain}, paused {paused.drain}, at 32 km/h {fast.drain}; the whistle puffs {blow.whistle} and stops after {len:0.0} s");
				tr.Veh.Add(Veh.Coach(0)); await Frames(3); tr.Brake = 0; tr.Throttle = 0.4f; await Frames(3); Check(TV.SteamOf(tr).drain, "steam: still there after a coach was added"); ui.CloseCard(); TR.Remove(tr); Clock.Speed = sp0; await Frames(2);
			}
			}
			if (Want("aim")) {
			// T6 + F1: the heights of drawn and routed track (along the ground / even), and what a click or A would take lit up in every tool
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); await Frames(3); ui.CloseSheet(); Pad.Active = false; OpenBuild(); var b = Builder; var net = World.Net; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch); double cash0 = World.Money.Cash; World.Money.Cash = 5e7; int u0 = net.UndoCount; bool even0 = Settings.D.EvenTrack; b.SetFollow(true);
				void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true });
				// rolling meadow: hills of 2.5 m every 200 m along x
				var G5 = World.T.G; float W5 = World.T.W, y5 = 0; for (float x = 50; x < W5; x += 50) for (float z = 50; z < W5; z += 50) y5 = Math.Max(y5, TrackGeo.Ground0(x, z)); y5 += 6; var old5 = new List<(int i, int j, float h)>(); float mx = W5 / 2, mz = W5 / 2;
				for (int j = (int)((mz - 160) / G5.cs); j < (mz + 160) / G5.cs; j++) for (int i = (int)((mx - 330) / G5.cs); i < (mx + 330) / G5.cs; i++) old5.Add((i, j, G5.Sample0((i + 0.5f) * G5.cs, (j + 0.5f) * G5.cs))); foreach (var (i, j, _) in old5) G5.SetH0(i, j, y5 + 2.5f * MathF.Sin(((i + 0.5f) * G5.cs - mx) * Mathf.Tau / 200));
				(float bend, float off) Shape(Plan p) { float bend = 0, off = 0, L = p.Pieces.Sum(q => q.L), a = p.Pieces[0].Y0, e = p.End.Y, s = 0; foreach (var q in p.Pieces) { for (float t = 0; t <= q.L; t += 4) { var w = TrackGeo.Point(q, t); float y = TrackGeo.Y(q, t); bend = Math.Max(bend, MathF.Abs(y - (a + (e - a) * (s + t) / L))); off = Math.Max(off, MathF.Abs(y - TrackGeo.Ground0(w.x, w.z) - TrackGeo.FormationDrop)); } s += q.L; } return (bend, off); }
				{
					b.SetTool(BuildTool.Mode.Draw); var pts = new List<Vector2>(); for (float x = -200; x <= 200; x += 5) pts.Add(new Vector2(mx + x, mz)); b.TestStroke(pts); await Frames(2); var f = Shape(b.Plan); bool okF = b.Plan.Ok; string bar0 = string.Join(" ", ui.BuildFlow.GetChildren().OfType<Button>().Select(q => q.Text));
					K(Key.G); await Frames(2); var e = Shape(b.Plan); string bar1 = string.Join(" ", ui.BuildFlow.GetChildren().OfType<Button>().Select(q => q.Text)); bool kept = Settings.D.EvenTrack && !RailSettings.FollowProfile; ApplySettings(); kept &= !RailSettings.FollowProfile;
					Check(okF && b.Plan.Ok && f.off < 1.5f && f.bend > 1.5f && e.bend < 0.1f && e.off > 1.5f && kept && bar0.Contains("Heights: ground") && bar1.Contains("Heights: even"), $"heights: a drawn line along the ground stays within {f.off:0.0} m of it (bends {f.bend:0.0} m), after G it is even (bends {e.bend:0.00} m, up to {e.off:0.0} m from the ground), remembered {kept}, in the bar {bar1.Contains("Heights: even")}");
					// even through a line on a hilltop: refused, along the ground is the way out
					net.AddPieces(null, new List<Piece> { new() { X0 = mx + 50, Z0 = mz - 60, H0 = Mathf.Pi / 2, L = 120, Y0 = y5 + 3, Y1 = y5 + 3 } }); b.TestStroke(pts); string why = b.Plan.Msg; bool no = !b.Plan.Ok; net.Undo(); b.TestStroke(pts); Check(no && why.Contains("other track") && b.Plan.Ok, $"heights: an even line does not run through other track ({why})"); b.Discard();
				}
				{
					// a route: the same way at other heights, without a new search
					b.SetFollow(true); b.SetTool(BuildTool.Mode.Route); b.RtA = new Route.End { X = mx - 220, Z = mz, Y = TrackGeo.Ground0(mx - 220, mz) + TrackGeo.FormationDrop }; b.RtB = new Route.End { X = mx + 220, Z = mz + 20, Y = TrackGeo.Ground0(mx + 220, mz + 20) + TrackGeo.FormationDrop }; b.RunRoute(); for (int i = 0; i < 1500 && b.Busy; i++) await Frames(1);
					var p0 = b.Plan; float l0 = p0?.Length ?? 0; var f = p0 == null ? default : Shape(p0); Pad.Active = true; ui.BuildPad(1); bool now = !b.Busy && b.Plan != p0; var e = b.Plan == null ? default : Shape(b.Plan); float l1 = b.Plan?.Length ?? 0; ui.BuildPad(-1); var back = b.Plan == null ? default : Shape(b.Plan); Pad.Active = false;
					Check(p0?.Ok == true && now && MathF.Abs(l1 - l0) < 0.5f && f.bend > e.bend + 0.5f && e.bend < 0.1f && MathF.Abs(back.bend - f.bend) < 0.01f, $"heights: a route on the pad (D-pad): {l0:0} m bending {f.bend:0.0} m → {e.bend:0.00} m at once, and back {back.bend:0.0} m"); b.RouteClear(); b.SetFollow(true);
				}
				// a line with a junction, a station and a signal; the crosshair on each thing in each tool: lit is what A takes
				{
					float yt = y5 + TrackGeo.FormationDrop; foreach (var (i, j, _) in old5) G5.SetH0(i, j, y5); Seg A(Piece p) { net.AddPieces(null, new List<Piece> { p }); return net.Segs.Last(); }
					var s1 = A(new Piece { X0 = mx - 250, Z0 = mz, L = 480, Y0 = yt, Y1 = yt }); var jn = net.Split(s1, 330); net.AddPieces(jn, new List<Piece> { new() { X0 = jn.X, Z0 = jn.Z, H0 = 0, K = 1 / 160f, L = 100, Y0 = yt, Y1 = yt } }); var sA = net.Segs.First(q => q.B == jn.Id); var end = net.FreeEnds().OrderBy(q => q.X).First(q => q.X > mx - 260 && MathF.Abs(q.Z - mz) < 1);
					var st = net.PlaceStation(new Station { Seg = sA.Id, T = 120, Side = 1, Len = 44 }); var sg = net.AddSignal(sA, 220); await Frames(3);
					Pad.Active = true; Cam.Follow = null; Cam.Dist = 200; Cam.Pitch = 0.9f; ulong us = 0; int looks = 0; var bad = new List<string>(); int good = 0;
					async System.Threading.Tasks.Task<BuildTool.Aim?> Look(float x, float z) { Cam.Goal = null; Cam.Target = new Vector3(x, y5, z); await Frames(2); for (int k = 0; k < 3; k++) { var h = b.Pick(GetViewport().GetVisibleRect().Size / 2); if (h == null) break; Cam.Target += new Vector3(x - h.Value.X, 0, z - h.Value.Z); await Frames(12); } var t0 = Time.GetTicksUsec(); b.AimAt(GetViewport().GetVisibleRect().Size / 2); us += Time.GetTicksUsec() - t0; looks++; return b.AimNow; }
					async System.Threading.Tasks.Task See(string what, float x, float z, string kind, bool red = false) { var a = await Look(x, z); bool ok = (a?.Kind ?? "nothing") == kind && (a == null || a.Value.Bad == red && (kind == "piece" || new Vector2(a.Value.P.X - x, a.Value.P.Z - z).Length() < 9)) && (a != null ? b.AimLit : !b.AimLit); if (ok) good++; else bad.Add($"{what}: {a?.Kind ?? "nothing"} {a?.Bad} lit {b.AimLit}, wanted {kind} {red}"); }
					float lx = mx - 60, up = mz - 70; void Use(BuildTool.Mode m) { b.SetTool(m); }
					Use(BuildTool.Mode.Pieces); await See("Pieces, ring", end.X, end.Z, "ring"); await See("Pieces, junction", jn.X, jn.Z, "switch"); b.ToggleNewLine(); await See("New line, ground", lx, up, "ground"); b.ToggleNewLine();
					b.ToggleBranch(); await See("Junction, line", lx, mz, "line"); await See("Junction, too near an end", jn.X - 2, mz, "line", true); await See("Junction, ground", lx, up, "nothing"); b.ToggleBranch();
					b.ToggleRemove(); await See("Remove, line", lx, mz, "piece", true); await See("Remove, ground", lx, up, "nothing"); b.ToggleRemove();
					Use(BuildTool.Mode.Draw); await See("Draw, ring", end.X, end.Z, "ring"); await See("Draw, line", lx, mz, "line"); await See("Draw, ground", lx, up, "ground");
					Use(BuildTool.Mode.Route); await See("Route, ring", end.X, end.Z, "ring"); await See("Route, line", lx, mz, "line"); await See("Route, ground", lx, up, "ground");
					Use(BuildTool.Mode.Station); await See("Station, line", lx, mz, "line"); await See("Station, ground", lx, up, "ground"); b.ToggleRemove(); if (b.Tool == BuildTool.Mode.Station) await See("Station, remove", mx - 130, mz + 6, "station", true); else bad.Add("remove leaves the station tool");
					Use(BuildTool.Mode.Signal); await See("Signals, signal", mx - 30, mz, "signal"); await See("Signals, line", lx - 10, mz, "line"); await See("Signals, junction", jn.X, jn.Z, "switch"); Use(BuildTool.Mode.Parallel); await See("Parallel, line", lx, mz, "line"); await See("Parallel, ground", lx, up, "nothing");
					Check(bad.Count == 0, $"aim: {good} of {good + bad.Count} places lit as A takes them, {us / 1000f / looks:0.00} ms a look{(bad.Count > 0 ? ": " + string.Join("; ", bad) : "")}");
					// and the click does take what was lit
					{
						Use(BuildTool.Mode.Signal); await Look(mx - 30, mz); int n1 = net.Signals.Count, d0 = net.Signals[^1].Dir; var says = b.AimNow.Value; b.Tap(GetViewport().GetVisibleRect().Size / 2); bool turned = net.Signals.Count == n1 && net.Signals[^1].Dir == -d0; await Look(mx - 30, mz); var says2 = b.AimNow.Value;
						Check(!says.Bad && says.Way == -d0 && turned && says2.Bad && says2.Way == -d0 && b.Ghost.AimWayShown, $"aim: the highlight on a signal tells what the tap does: turn it (white, arrow {d0} -> {says.Way}), then take it away (red {says2.Bad})"); b.Tap(GetViewport().GetVisibleRect().Size / 2); bool gone = turned && net.Signals.Count == n1 - 1; await Look(lx - 10, mz); var w = b.AimNow.Value.P; b.Tap(GetViewport().GetVisibleRect().Size / 2); var ns = net.Signals.Last(); var np = TrackGeo.Point(net.SegById(ns.Seg), ns.T); bool put = new Vector2(np.x - w.X, np.z - w.Z).Length() < 0.5f;
						{   // the side of the track you point at is the side it stands on, and the arrow shows it before the tap; every signal has its arrow, only with this tool
							var stood = new List<string>(); bool sides = true; int u1 = net.UndoCount; foreach (int sd in new[] { 1, -1 }) { await Look(lx - 60 - sd * 25, mz + sd * 5); var w1 = b.AimNow; b.Tap(GetViewport().GetVisibleRect().Size / 2); await Frames(2); var g = net.Signals[^1]; var f = SignalView.At(net.SegById(g.Seg), g.T, g.Dir < 0, 0, 0); float post = (f.Basis.Z * -1).Z; sides &= w1?.Kind == "line" && w1.Value.Way == g.Dir && MathF.Sign(post) == sd; stood.Add($"{sd}: arrow {w1?.Way}, stands {post:0}"); }
							{ var lg = net.Signals[^1]; var lp = TrackGeo.Point(net.SegById(lg.Seg), lg.T); await Look(lp.x, lp.z); }   // (it may stand further on than the tap: beside a platform)
							int ways = b.Ghost.WaysShown, sn = net.Signals.Count; await Look(lx, up); int all = b.Ghost.WaysShown; Use(BuildTool.Mode.Pieces); await Frames(2); int none = b.Ghost.WaysShown; while (net.UndoCount > u1) net.Undo();
							Check(sides && all == sn && ways == sn - 1 && none == 0, $"aim: a signal comes on the side you point at ({string.Join("; ", stood)}); {all} arrows for {sn} signals, {none} with another tool");
						}
						Use(BuildTool.Mode.Pieces); b.ToggleRemove(); await Look(lx, mz); var seg = b.AimNow.Value.Seg; b.Tap(GetViewport().GetVisibleRect().Size / 2); bool took = !net.Segs.Contains(seg); await Frames(2); bool dark = b.AimNow?.Seg != seg; b.ToggleRemove();
						ui.ShowGameMenu(); await Frames(2); bool off = !b.AimLit; ui.CloseSheet(); CloseBuild(); await Frames(2); off &= !b.AimLit; Check(gone && put && took && dark && off, $"aim: the red signal goes {gone}, a new one stands on the ring {put}, the red piece goes {took} and is no longer lit {dark}, nothing lit under a menu or outside building {off}"); OpenBuild();
					}
					// the mouse too
					float ex = mx + 170; await Look(ex, mz); Pad.Active = false; Use(BuildTool.Mode.Signal); b._UnhandledInput(new InputEventMouseMotion { Position = new Vector2(640, 400) }); await Frames(3); var ma = b.AimNow; b._UnhandledInput(new InputEventMouseMotion { Position = new Vector2(640, 250) }); await Frames(3); Check(ma?.Kind == "line" && new Vector2(ma.Value.P.X - ex, ma.Value.P.Z - mz).Length() < 9 && b.AimNow == null && !b.AimLit, $"aim: the mouse lights the line too ({ma?.Kind}), and nothing beside it ({b.AimNow?.Kind ?? "nothing"})");
				}
				while (net.UndoCount > u0) net.Undo(); foreach (var (i, j, h) in old5) G5.SetH0(i, j, h); World.Money.Cash = cash0; b.SetFollow(!even0); CloseBuild(); (Cam.Target, Cam.Dist, Cam.Pitch) = cam0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("passing")) TestPassing(Check);
			if (Want("ground"))
			{
				// two edits in one frame: the ground under the camera is made again for the first one too
				var gr = World.Ground; float gx = World.T.W * 0.5f, gz = World.T.W * 0.5f; Cam.Follow = null; Cam.Target = new Vector3(gx, World.T.SampleH(gx, gz), gz); Cam.Dist = 120; for (int i = 0; i < 400 && (i < 20 || Jobs.Pending > 1); i++) await Frames(1);
				var (m0, n0) = gr.MadeAt(gx, gz); gr.Rebuild(new Rect2(gx - 20, gz - 20, 40, 40)); gr.Rebuild(new Rect2(300, 300, 40, 40)); long m1 = m0; for (int i = 0; i < 300 && m1 <= n0; i++) { await Frames(1); m1 = gr.MadeAt(gx, gz).made; }
				// an edit while the node is being made: once more
				gr.Rebuild(new Rect2(gx - 20, gz - 20, 40, 40)); gr.Update(new Vector3(gx, Cam.Target.Y + 60, gz)); long n1 = gr.MadeAt(gx, gz).now; gr.Rebuild(new Rect2(gx - 20, gz - 20, 40, 40)); int times = 0; long seen = m1; for (int i = 0; i < 300 && times < 2; i++) { await Frames(1); long m = gr.MadeAt(gx, gz).made; if (m > seen) { seen = m; times++; } }
				Check(m0 >= 0 && m1 > n0 && times == 2, $"ground: two edits in one frame, the ground at the first is made again (frame {m0} → {m1}); an edit while it is being made: made {times} times");
			}
			if (Want("idle")) await TestIdle(Check);
			if (Want("stalls")) await TestStalls(Check);
			if (Want("speed")) await TestSpeed(Check);
			if (Want("sheets")) await TestSheets(Check);
			if (Want("deep")) await TestDeep(Check);
			if (Want("under")) await TestUnder(Check);
			if (Want("sub")) await TestSub(Check);
			if (Want("salvage")) await TestSalvage(Check);
			if (Want("workshop")) await TestWorkshop(Check);
			if (Want("loco")) await TestLoco(Check);
			if (Want("rolling")) await TestRolling(Check);
			if (Want("motion")) await TestMotion(Check);
			if (Want("trainsound")) await TestTrainSound(Check);
			if (Want("linesound")) await TestLineSound(Check);
			if (Want("clouds")) await TestClouds(Check);
			if (Want("travelweather")) await TestTravelWeather(Check);
			if (Want("lowcloud")) await TestLowCloud(Check);
			if (Want("mist")) await TestMist(Check);
			if (Want("forecast")) await TestForecast(Check);
			if (Want("rough")) await TestRough(Check);
			if (Want("update")) await TestUpdate(Check);
			if (Want("music")) await TestMusic(Check);
			if (Want("motors")) await TestMotors(Check);
			if (Want("standsound")) await TestStandSound(Check);
			if (Want("service")) await TestService(Check);
			if (Want("depot")) await TestDepot(Check);
			if (Want("museum")) await TestMuseum(Check);
			if (Want("monsters")) await TestMonsters(Check);
			if (Want("charts")) await TestCharts(Check);
			if (Want("ferry")) await TestFerry(Check);
			if (Want("contracts")) await TestContracts(Check);
			if (Want("dives")) await TestDives(Check);
			if (Want("fishmonsters")) await TestFishMonsters(Check);
			if (Want("clear")) await TestClear(Check);
			if (Want("joints")) await TestJoints(Check);
			if (Want("earthworks")) await TestEarthworks(Check);
			if (Want("pairs")) await TestPairs(Check);
			if (Want("drive")) await TestDrive(Check);
			if (Want("network")) await TestNetwork(Check);
			if (Want("engineer")) TestEngineer(Check);
			if (Want("traffic")) await TestTraffic(Check);
			if (Want("waiting")) await TestWaiting(Check);
			if (Want("orders")) await TestOrders(Check);
			if (Want("lines")) await TestLines(Check);
			if (Want("conditions")) await TestConditions(Check);
			if (Want("improve")) TestImprove(Check);
			if (Want("crossings")) await TestCrossings(Check);
			if (Want("player")) await TestPlayer(Check);
			if (Want("land")) TestLand(Check);
			if (Want("bigland")) TestBigLand(Check);
			if (Want("diamond")) await TestDiamond(Check);
			if (Want("routes")) await TestRoutes(Check);
			if (Want("riddles")) await TestRiddles(Check);
			if (Want("station-sheet")) await TestStations(Check);
			if (Want("alerts")) await TestAlerts(Check);
			if (Want("map")) await TestMap(Check);
			if (Want("goals")) await TestGoals(Check);
			if (Want("parallel")) {
			// T5: a second track beside a stretch of line, at a chosen side and distance, with crossovers at the ends, clear of what stands there
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); await Frames(3); ui.CloseSheet(); Pad.Active = false; OpenBuild(); var b = Builder; var net = World.Net; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch); double cash0 = World.Money.Cash; World.Money.Cash = 5e7; int u0 = net.UndoCount; float Rm = Math.Max(20, RailSettings.MinRadius);
				// a meadow for the time of the check (the test world has no flat 600 m)
				var G4 = World.T.G; float W4 = World.T.W, y4 = 0; for (float x = 50; x < W4; x += 50) for (float z = 50; z < W4; z += 50) y4 = Math.Max(y4, TrackGeo.Ground0(x, z)); y4 += 2; var old4 = new List<(int i, int j, float h)>(); float mx = W4 / 2, mz = W4 / 2;
				for (int j = (int)((mz - 160) / G4.cs); j < (mz + 160) / G4.cs; j++) for (int i = (int)((mx - 330) / G4.cs); i < (mx + 330) / G4.cs; i++) old4.Add((i, j, G4.Sample0((i + 0.5f) * G4.cs, (j + 0.5f) * G4.cs))); foreach (var (i, j, _) in old4) G4.SetH0(i, j, y4);
				float yt = y4 + TrackGeo.FormationDrop; var p1 = new Piece { X0 = mx - 280, Z0 = mz, H0 = 0, L = 230, Y0 = yt, Y1 = yt }; var q1 = TrackGeo.Point(p1, p1.L); var p2 = new Piece { X0 = q1.x, Z0 = q1.z, H0 = q1.h, K = 1 / 400f, L = 90, Y0 = yt, Y1 = yt }; var q2 = TrackGeo.Point(p2, p2.L); var p3 = new Piece { X0 = q2.x, Z0 = q2.z, H0 = q2.h, L = 220, Y0 = yt, Y1 = yt };
				int k0 = net.Segs.Count; net.AddPieces(null, new List<Piece> { p1, p2, p3 }); var L3 = net.Segs.Skip(k0).ToList(); var (s1, s2, s3) = (L3[0], L3[1], L3[2]);
				float Off(List<Seg> line, float x, float z) => line.Min(q => { var (t, d) = TrackGeo.Nearest(q, x, z); return t < -0.1f || t > q.L + 0.1f ? 1e9f : d; });
				// joined at both ends, either side: apart, level with the line, within the curve limit, no kinks, one undo
				string res = ""; bool good = true; List<Seg> laid = null; float loopFits = -1;
				foreach (int side in new[] { 1, -1 })
				{
					var P = net.PlanParallel(s1, 30, s3, 110, side, 4.5f, true, true); if (P.Plan?.Ok != true) { good = false; res += $" {side}: {P.Bad};"; continue; }
					int uu = net.UndoCount, js = net.Junctions().Count(); laid = net.BuildParallel(P); loopFits = P.Fits; var rest = net.Segs.Skip(0).Where(q => !laid.Contains(q) && Off(L3, TrackGeo.Point(q, q.L / 2).x, TrackGeo.Point(q, q.L / 2).z) < 0.1f).ToList();
					float len = laid.Sum(q => q.L), lo = 1e9f, hi = 0, dy = 0, rmin = laid.Min(q => q.K == 0 ? 1e9f : 1 / MathF.Abs(q.K)), kink = 0, at = 0; for (int i = 0; i < laid.Count; i++) { var q = laid[i]; for (float t = 0; t <= q.L; t += 5) { var w = TrackGeo.Point(q, t); float d = Off(L3, w.x, w.z); dy = Math.Max(dy, MathF.Abs(TrackGeo.Y(q, t) - yt)); if (at + t > 90 && at + t < len - 90) { lo = Math.Min(lo, d); hi = Math.Max(hi, d); } } at += q.L; if (i > 0) { var e = TrackGeo.Point(laid[i - 1], laid[i - 1].L); kink = Math.Max(kink, MathF.Abs(TrackGeo.WrapPi(e.h - q.H0)) + new Vector2(e.x - q.X0, e.z - q.Z0).Length()); } }
					var ja = net.Junction(laid[0].A); var jb = net.Junction(laid[^1].B); float turn = Math.Max(MathF.Abs(TrackGeo.WrapPi(TrackNet.LeaveDir(laid[0], laid[0].A))), 0); bool sw = ja != null && jb != null && ja.Branches.Contains(laid[0]) && jb.Branches.Contains(laid[^1]) && net.Junctions().Count() == js + 2; int undos = net.UndoCount - uu;
					good &= lo > 4.45f && hi < 4.55f && dy < 0.02f && rmin >= Rm * 0.975f && kink < 0.02f && sw && undos == 1; res += $" side {side}: {P.Plan.Msg}; {lo:0.00}–{hi:0.00} m apart, heights within {dy * 100:0} cm, tightest {rmin:0} m, kinks {kink:0.000}, two switches {sw}, undo steps {undos};";
					if (side == 1) { net.Undo(); good &= net.Segs.Contains(s1) && net.Segs.Contains(s3) && net.Junctions().Count() == js; }
				}
				Check(good, $"parallel:{res}");
				// a train takes the second track when the points say so, and comes back onto the line; a signal can stand on it
				{
					var na = net.Node(laid[0].A); if (net.Junction(na.Id).Branches[na.Sw] != laid[0]) net.Flip(na); var tr = World.Trains.Add(new Vector3(mx - 275, yt, mz), 1, false); bool over = false, back = false; string where = ""; var ids = laid.Select(q => q.Id).ToHashSet();
					int nsig = net.Signals.Count; var mid = laid.OrderByDescending(q => q.L).First(); string B(float t) => net.BlockAt(mid.Id, t); bool one = B(2) == B(mid.L / 2); net.AddSignal(mid, 20); net.AddSignal(mid, mid.L - 20); bool sig = one && net.Signals.Count == nsig + 2 && B(2) != B(mid.L / 2) && B(mid.L - 2) != B(mid.L / 2); net.Undo(); net.Undo();   // two: round a loop one signal divides nothing
					if (tr != null) { tr.Rev = tr.Head.Dir; for (int i = 0; i < 4000 && !back; i++)   // Rev: away from the loose end, whichever way the engine faces
					 { tr.Throttle = tr.Kmh < 45 ? 0.6f : 0; tr.Brake = 0; World.Trains.Step(0.05); bool All(bool on) => tr.Pose.All(w => (laid.Min(q => { var (t, d) = TrackGeo.Nearest(q, w.Origin.X, w.Origin.Z); return t < 0 || t > q.L ? 99 : d; }) < 0.6f) == on); if (!over) over = ids.Contains(tr.Head.Sid) && All(true); else if (!ids.Contains(tr.Head.Sid) && All(false)) back = true; } var hp = tr.Pose[0].Origin; where = $"{tr.Veh.Sum(v => v.Len):0} m long, at x {hp.X - mx:0}, {tr.Kmh:0} km/h, {tr.Status}"; World.Trains.List.Remove(tr); }
					Check(tr != null && over && back && sig, $"parallel: a train goes over it {over} and back onto the line {back} ({where}); two signals on it make a block of their own {sig}");
				}
				// the loop gets its signals: one at each end of both tracks, clear of the points, posts not in the other train's way; the same undo takes them
				{
					int g0 = net.Signals.Count, uu = net.UndoCount, k = net.LoopSignals(laid); var ids = laid.Select(q => q.Id).ToHashSet(); var gs = net.Signals.Skip(g0).ToList(); await Frames(2);
					bool clear = gs.All(g => { var q = TrackGeo.Point(net.SegById(g.Seg), g.T); return net.Segs.Where(o => o.Id != g.Seg && ids.Contains(o.Id) != ids.Contains(g.Seg)).Min(o => { var (t, d) = TrackGeo.Nearest(o, q.x, q.z); return t < -0.5f || t > o.L + 0.5f ? 99 : d; }) > 4.1f; });
					bool Out(Signal g) { if (g.Dir == 0) return false; var s = net.SegById(g.Seg); float d = g.Dir > 0 ? s.L - g.T : g.T; int nd = g.Dir > 0 ? s.B : s.A; while (d < 100 && net.Junction(nd) == null && net.Next(s, nd, false) is { } n) { d += n.L; nd = n.A == nd ? n.B : n.A; s = n; } return d < 100 && net.Junction(nd) != null; }   // its trains come to the points next
					{ var on = gs.Where(g => ids.Contains(g.Seg)).Select(g => { float d = 0; foreach (var q in laid) { if (q.Id == g.Seg) return d + g.T; d += q.L; } return d; }).OrderBy(d => d).ToList(); float room = on.Count == 2 ? on[1] - on[0] : -1; Check(room > 0 && MathF.Abs(room - loopFits) < 5, $"parallel: the label says trains up to {loopFits:0} m pass here; {room:0} m between the signals"); }
					int again = net.LoopSignals(laid), blocks = net.BlockCount(); Check(k == 4 && gs.Count(g => ids.Contains(g.Seg)) == 2 && clear && again == 0 && net.UndoCount == uu && World.SignalsView.Moved == 2 && gs.All(Out), $"parallel: the loop gets {k} signals, two on the new track, clear of the points {clear}, {World.SignalsView.Moved} posts on the outer side, all for trains leaving the loop {gs.All(Out)}, {blocks} blocks; not twice ({again})");
				}
				net.Undo(); while (net.Segs.Any(q => q.Id == laid[0].Id)) net.Undo();
				// what stands beside the line
				{
					(Seg, float) At(float x) { var q = net.NearestOnTrack(x, mz, 5).Value; return (q.seg, q.t); } TrackNet.Parallel Pl(int side, float gap, bool j = true) { var (a1, t1) = At(mx - 265); return net.PlanParallel(a1, t1, net.Segs.First(q => q.Id == s3.Id), 190, side, gap, j, j); }
					var st = net.PlaceStation(new Station { Seg = s1.Id, T = 150, Side = 1, Len = 44 }); var same = Pl(1, 4.5f); var other = Pl(-1, 4.5f); net.Undo();
					Check(same.Bad?.Contains(st.Name) == true && other.Plan?.Ok == true && MathF.Abs(other.Gap - 7.2f) < 0.01f && other.Plan.Msg.Contains(st.Name), $"parallel: on the building's side of a station refused ({same.Bad}), on the other side 7.2 m away ({other.Plan?.Msg})");
					net.AddPieces(null, new List<Piece> { new() { X0 = mx - 100, Z0 = mz + 2.5f, H0 = Mathf.Pi / 2, L = 80, Y0 = yt, Y1 = yt } }); var hit = Pl(1, 4.5f); var free = Pl(-1, 4.5f); net.Undo();
					net.AddPieces(null, new List<Piece> { new() { X0 = mx - 100, Z0 = mz - 40, H0 = Mathf.Pi / 2, L = 80, Y0 = yt + 8, Y1 = yt + 8 } }); var under = Pl(1, 4.5f); net.Undo();
					Check(hit.Bad?.Contains("Other track") == true && free.Plan?.Ok == true && under.Plan?.Ok == true, $"parallel: other track in the way ({hit.Bad}), the free side is fine {free.Plan?.Ok}, under a line 8 m up is fine {under.Plan?.Ok}");
					var keep = (s1.Spans, s2.Spans); s2.Spans = new List<Span> { new() { T0 = 20, T1 = 60, Type = 't' } }; var tun = Pl(1, 4.5f, false); s2.Spans = new List<Span> { new() { T0 = 20, T1 = 60, Type = 'b' } }; var bri = Pl(1, 4.5f, false); s2.Spans = keep.Item2;
					net.AddPieces(null, new List<Piece> { new() { X0 = mx - 200, Z0 = mz + 60, H0 = 0, K = 1 / Rm, L = 200, Y0 = yt, Y1 = yt } }); var tight = net.Segs.Last(); var cu = net.PlanParallel(tight, 10, tight, 190, 1, 4.5f, true, true); var cl = net.PlanParallel(tight, 10, tight, 190, 1, 4.5f, false, false); var ci = net.PlanParallel(tight, 10, tight, 190, 1, 40, false, false); net.Undo();
					Check(tun.Gap == 8.5f && bri.Gap == 6 && cu.Bad?.Contains("crossover") == true && cl.Plan?.Ok == true && ci.Bad?.Contains("too tight") == true, $"parallel: {tun.Gap} m beside a tunnel, {bri.Gap} m beside a bridge; no crossover on the tightest curve ({cu.Bad}), loose ends are fine {cl.Plan?.Ok}, 40 m inside it not ({ci.Bad})");
				}
				// by hand: click, the plan follows the mouse, O, ], G, click, Enter; the pad: A, D-pad, A, X
				{
					void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true }); void Move(Vector2 p) => b._UnhandledInput(new InputEventMouseMotion { Position = p }); Vector2 Sp(Seg q, float t) { var w = TrackGeo.Point(q, t); return Cam.Unproject(new Vector3(w.x, TrackGeo.Y(q, t), w.z)); }
					async System.Threading.Tasks.Task Click(Vector2 p) { Move(p); foreach (bool d in new[] { true, false }) { b._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p }); await Frames(1); } }
					s1 = net.Segs.First(q => q.Id == s1.Id); s3 = net.Segs.First(q => q.Id == s3.Id); Cam.Follow = null; Cam.Goal = null; Cam.Target = new Vector3(mx, y4, mz + 20); Cam.Dist = 520; Cam.Pitch = 1.1f; await Frames(40); K(Key.Key6); bool tool = b.Tool == BuildTool.Mode.Parallel; int n0 = net.Segs.Count, u1 = net.UndoCount;
					b.ParGapI = 0; b.ParJoins = 3; await Click(Sp(s1, 40)); bool first = b.ParA != null && b.Plan == null; Move(Sp(s3, 60)); await Frames(3); float len1 = b.Plan?.Length ?? 0; Move(Sp(s3, 150)); await Frames(3); float len2 = b.Plan?.Length ?? 0; bool follows = len1 > 200 && len2 > len1 + 60 && !b.ParSet && b.GhostLabel.Contains("4.5 m apart");
					int sd = b.ParSide; K(Key.O); K(Key.Bracketright); K(Key.G); bool keys = b.ParSide == -sd && b.Par.Gap == 5 && !b.Par.JoinA && !b.Par.JoinB && b.Plan.Ok; K(Key.G); K(Key.G); K(Key.G); await Click(Sp(s3, 120)); bool set = b.ParSet && b.Plan.Ok; string msg = b.Plan.Msg; Move(new Vector2(300, 500)); await Frames(3); set &= b.Plan?.Msg == msg;
					K(Key.Enter); await Frames(2); bool made = net.Segs.Count > n0 + 3 && b.ParA == null && net.UndoCount == u1 + 1; b.UndoLast(); made &= net.Segs.Count == n0; await Click(Sp(s1, 40)); K(Key.Escape); bool esc = b.Active && b.ParA == null;
					Check(tool && first && follows && keys && set && made && esc, $"parallel by mouse: tool {tool}, start {first}, follows the mouse {follows} ({len1:0} → {len2:0} m), O ] G {keys}, a click fixes the end {set} ({msg}), Enter builds and one undo {made}, Esc {esc}");
					async System.Threading.Tasks.Task PadB(JoyButton j) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(2); } }
					async System.Threading.Tasks.Task Over(Seg q, float t) { var w = TrackGeo.Point(q, t); Cam.Goal = null; Cam.Target = new Vector3(w.x, y4, w.z); await Frames(30); }
					s1 = net.Segs.First(q => q.Id == s1.Id); s3 = net.Segs.First(q => q.Id == s3.Id); Pad.Active = true; await Over(s1, 60); await PadB(JoyButton.A); bool pa = b.ParA != null; await Over(s3, 100); await Frames(4); bool pf = b.Plan?.Ok == true; await PadB(JoyButton.DpadRight); float pg = b.Par?.Gap ?? 0; await PadB(JoyButton.A); bool ps = b.ParSet; await PadB(JoyButton.X); bool pb = net.Segs.Count > n0 + 3; b.UndoLast(); Pad.Active = false;
					Check(pa && pf && pg == 6 && ps && pb, $"parallel by pad: A starts {pa}, follows the crosshair {pf}, D-pad {pg} m, A fixes {ps}, X builds {pb}"); b.ParGapI = 0;
				}
				if (Want("diamond") || Want("parallel")) { while (net.UndoCount > u0) net.Undo(); await PlayDouble(Check, new Vector3(mx, yt, mz)); } while (net.UndoCount > u0) net.Undo(); await PlayImprove(Check, new Vector3(mx, yt, mz));
				while (net.UndoCount > u0) net.Undo(); foreach (var (i, j, h) in old4) G4.SetH0(i, j, h); World.Money.Cash = cash0; CloseBuild(); (Cam.Target, Cam.Dist, Cam.Pitch) = cam0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("lift")) {
			// T4: raise or lower a track end or a junction: every line from it follows and is back at its old height further on, within the limit
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); await Frames(3); ui.CloseSheet(); Pad.Active = false; OpenBuild(); var b = Builder; var net = World.Net; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch); double cash0 = World.Money.Cash; World.Money.Cash = 5e7; float gm = RailSettings.MaxGrade;
				var before = net.Segs.ToList(); int u0 = net.UndoCount;
				Piece Pc(float x, float z, float h, float l, float y) => new() { X0 = x, Z0 = z, H0 = h, L = l, Y0 = y, Y1 = y };
				float Worst(IEnumerable<Seg> q) => q.Max(g => { float w = 0; for (float t = 1; t < g.L; t += 2) w = Math.Max(w, MathF.Abs(TrackGeo.Y(g, Math.Min(g.L, t + 1)) - TrackGeo.Y(g, t - 1)) / 2); return w; });
				float Gap() { float w = 0; foreach (var g in net.Segs) { if (before.Contains(g)) continue; w = Math.Max(w, Math.Max(MathF.Abs(TrackGeo.Y(g, 0) - net.Node(g.A).Y), MathF.Abs(TrackGeo.Y(g, g.L) - net.Node(g.B).Y))); } return w; }
				// a junction with three lines of 250–300 m, high over the ground
				net.AddPieces(null, new List<Piece> { Pc(600, 700, 0, 500, 300) }); var jn = net.Split(net.Segs.Last(), 250); net.AddPieces(jn, new List<Piece> { Pc(850, 700, 0.3f, 300, 300) }); var mine = net.Segs.Except(before).ToList(); var tips = net.FreeEnds().Where(n => net.LastPiece(n) is { } lp && mine.Contains(lp)).ToList(); int u1 = net.UndoCount;
				string res = ""; bool good = true;
				foreach (float dy in new[] { 1f, -4f, 9f })
				{
					var lp = net.PlanLift(jn, dy); bool untouched = net.Segs.Except(before).SequenceEqual(mine) && jn.Y == 300; if (!lp.Ok) { good = false; res += $" {dy}: {lp.Msg};"; continue; }
					net.ApplyLift(lp); var now = net.Segs.Except(before).ToList(); float w = Worst(now), gap = Gap(), tip = tips.Max(n => MathF.Abs(net.Node(n.Id).Y - 300)), ny = net.Node(jn.Id).Y - 300; net.Undo(); jn = net.Node(jn.Id); bool back = net.Segs.Except(before).SequenceEqual(mine) && jn.Y == 300;
					good &= untouched && back && lp.Change.Count == 3 && w <= gm * 1.02f && gap < 0.01f && tip < 0.02f && MathF.Abs(ny - dy) < 0.01f; res += $" {dy:0} m: {w * 100:0.0} %, gaps {gap * 100:0.0} cm, far ends {tip:0.00} m, undo {back};";
				}
				Check(good, $"lift: a junction and its three lines:{res}");
				// a line that already climbs at the limit up to its loose end: the end goes along
				{
					net.AddPieces(null, new List<Piece> { new() { X0 = 600, Z0 = 1500, H0 = 0, L = 200, Y0 = 300, Y1 = 300 + 200 * gm, G0 = gm, G1 = gm } }); var e9 = net.Nodes[^2]; var lp = net.PlanLift(e9, -3); float w = lp.Ok ? Worst(lp.Change.Select(c => c.neu)) : 9; net.Undo(); jn = net.Node(jn.Id);
					Check(lp.Ok && w <= gm * 1.02f && lp.Ends > 0.5f && lp.Msg.Contains("loose end"), $"lift: on a climb at the limit the loose end goes along ({lp.Msg}; {w * 100:0.0} %)");
				}
				// a line underneath keeps its room; a platform close by keeps its height; a train on the stretch
				net.AddPieces(null, new List<Piece> { Pc(880, 600, Mathf.Pi / 2, 200, 292) }); var low = net.PlanLift(jn, -4); var up = net.PlanLift(jn, 2); net.Undo(); jn = net.Node(jn.Id);
				var sl = net.Segs.First(q => q.B == jn.Id); var sta = net.PlaceStation(new Station { Seg = sl.Id, T = sl.L - 45, Side = 1, Len = 44 }); var near = net.PlanLift(jn, 5); net.Undo(); jn = net.Node(jn.Id);
				Check(!low.Ok && low.Msg.Contains("underneath") && up.Ok && !near.Ok && near.Msg.Contains(sta.Name), $"lift: refused over another line ({low.Msg}), up is fine {up.Ok}, refused beside a platform ({near.Msg})");
				while (net.UndoCount > u0) net.Undo(); await Frames(2);
				// with the keys and the pad on real track: a siding's gold end (its platform is 12 m on), then a plain line's end and its junction
				void K(Key k, bool shift = false) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true, ShiftPressed = shift }); Vector2 Sp(TNode q) => Cam.Unproject(new Vector3(q.X, q.Y, q.Z)); void Move(Vector2 p) => b._UnhandledInput(new InputEventMouseMotion { Position = p });
				async System.Threading.Tasks.Task Look(TNode q) { Cam.Goal = null; Cam.Follow = null; for (int i = 0; i < 3; i++) { var g = b.CentreOn(q); Cam.Target = new Vector3(g.X, Cam.Target.Y, g.Z); await Frames(20); } }
				async System.Threading.Tasks.Task PadB(JoyButton j) { foreach (bool d in new[] { true, false }) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(3); }
				var at = SidingSpots().flat; float gy = TrackGeo.Ground0(at.X, at.Y) + TrackGeo.FormationDrop; var e = net.AddPieces(null, new List<Piece> { Pc(at.X - 100, at.Y, 0, 200, gy) }); var line = net.Segs.Last(); Cam.Dist = 200; Cam.Pitch = 1f; b.SetTool(BuildTool.Mode.Pieces); b.Cur = null; b.Refresh(); await Look(e);
				Move(Sp(e)); await Frames(2); K(Key.Pageup); K(Key.Pageup, true); bool shown = b.Lift?.Node == e && MathF.Abs(b.Lift.Dy - 3) < 0.01f && b.Lift.Ok && b.GhostLabel == b.LiftLabel() && b.GhostLabel.Contains("3.0 m") && b.GhostLabel.Contains("%") && net.Segs.Last() == line; string lab = b.GhostLabel; string bar = ui.BuildBarText;
				K(Key.Escape); bool left = b.Active && b.Lift == null && net.Segs.Last() == line; Move(Sp(e) + Vector2.One); await Frames(2); K(Key.Pageup, true); K(Key.Pagedown); int u2 = net.UndoCount; K(Key.Enter); await Frames(2); bool built = b.Lift == null && MathF.Abs(net.Node(e.Id).Y - gy - 2) < 0.01f && net.UndoCount == u2 + 1; b.UndoLast(); built &= MathF.Abs(net.Node(e.Id).Y - gy) < 0.001f;
				Check(shown && left && built, $"lift: PgUp on a gold ring shows it first {shown} ({lab.Replace("\n", " | ")}), Esc leaves it {left}, Enter builds and one undo brings it back {built}; {bar}");
				var tr = World.Trains.Add(new Vector3(at.X + 60, gy, at.Y), 1); await Look(net.Node(e.Id)); Move(Sp(net.Node(e.Id))); await Frames(2); K(Key.Pageup); bool train = tr != null && b.Lift?.Ok == false && b.Lift.Msg.Contains(tr.Name); string tmsg = b.Lift?.Msg; K(Key.Enter); train &= net.Segs.Any(q => q == line) || MathF.Abs(net.Node(e.Id).Y - gy) < 0.001f; K(Key.Escape); if (tr != null) World.Trains.List.Remove(tr);
				// the pad: a junction under the crosshair, ▲ ▲ ▼, X
				var j2 = net.Split(net.Segs.First(q => q.Id == line.Id), 100); var sb = net.Segs.First(q => q.A == j2.Id); net.AddPieces(j2, new List<Piece> { new() { X0 = j2.X, Z0 = j2.Z, H0 = 0, K = 1 / 200f, L = 90, Y0 = gy, Y1 = gy } }); await Frames(2); b.Cur = null; b.Refresh(); await Look(j2); Pad.Active = true; await Frames(3);
				await PadB(JoyButton.DpadUp); await PadB(JoyButton.DpadUp); await PadB(JoyButton.DpadUp); await PadB(JoyButton.DpadDown); bool padOn = b.Lift?.Node == j2 && MathF.Abs(b.Lift.Dy - 1) < 0.01f && b.Lift.Ok; string pmsg = b.Lift?.Msg; await PadB(JoyButton.X); bool padB = b.Lift == null && MathF.Abs(net.Node(j2.Id).Y - gy - 1) < 0.01f; await PadB(JoyButton.DpadUp); await PadB(JoyButton.B); bool padOff = b.Active && b.Lift == null && !ui.SheetOpen;
				Pad.Active = false; Check(train && padOn && padB && padOff, $"lift: a train on it is in the way {train} ({tmsg}); pad on a junction {padOn} ({pmsg}), X builds {padB}, B leaves {padOff}");
				while (net.UndoCount > u0) net.Undo(); World.Money.Cash = cash0; CloseBuild(); (Cam.Target, Cam.Dist, Cam.Pitch) = cam0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("siding")) {
			// T3: a station on open ground brings 70 m of level track; turned with keys and pad, dragged, priced together, one undo for both
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); await Frames(3); ui.CloseSheet(); Pad.Active = false; OpenBuild(); var b = Builder; var net = World.Net; var W0 = World.T; var vs = GetViewport().GetVisibleRect().Size; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch); double cash0 = World.Money.Cash; World.Money.Cash = 5e6;
				var (flat, steep, wet) = SidingSpots();
				async System.Threading.Tasks.Task Look(Vector2 at) { Cam.Target = new Vector3(at.X, W0.SampleH(at.X, at.Y), at.Y); Cam.Goal = null; Cam.Dist = 170; Cam.Pitch = 0.9f; await Frames(30); }
				void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true });
				await Look(flat); b.SetTool(BuildTool.Mode.Station); await Frames(2); int s0 = net.Segs.Count, n0 = net.Stations.Count, f0 = net.FreeEnds().Count(); b.Tap(vs / 2); await Frames(2);
				string lab = b.StationLabel(); bool ghost = b.SidingFree && b.SGOk && net.Segs.Count == s0 && net.Stations.Count == n0 && b.GhostLabel == lab, both = lab.Contains("€ " + Money.F(25000 + 70 * 110)) && lab.Contains("70 m of level track");
				float h0 = net.Siding?.H0 ?? 0; K(Key.Bracketright); float h1 = net.Siding.H0; K(Key.Bracketleft); K(Key.Bracketleft); float h2 = net.Siding.H0;
				async System.Threading.Tasks.Task PadD(JoyButton j) { foreach (bool d in new[] { true, false }) Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 }); await Frames(3); }
				await PadD(JoyButton.DpadRight); float h3 = net.Siding.H0; Pad.Active = false; bool turns = MathF.Abs(TrackGeo.WrapPi(h1 - h0) - BuildTool.SidingTurn) < 0.001f && MathF.Abs(TrackGeo.WrapPi(h2 - h0) + BuildTool.SidingTurn) < 0.001f && MathF.Abs(TrackGeo.WrapPi(h3 - h0)) < 0.001f;
				Check(ghost && both && turns, $"siding: a ghost with its own track on open ground {ghost}, one price {both} ({lab.Replace("\n", " | ")}), keys and D-pad turn it {turns} ({b.Info})");
				// drag it with the mouse, a longer platform gets a longer siding, the other side
				var hp = Cam.Unproject(net.StationFrame(b.SG).Value * new Vector3(0, 2, 4)); var x0 = net.Siding.X0; void M(InputEvent e) => b._UnhandledInput(e);
				M(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = hp }); M(new InputEventMouseMotion { Position = hp + new Vector2(30, 20) }); M(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = hp + new Vector2(30, 20) });
				bool dragged = b.SidingFree && MathF.Abs(net.Siding.X0 - x0) > 1; for (int i = 0; i < 4; i++) K(Key.L); float longL = net.Siding.L; int sd = b.SG.Side; K(Key.O); bool flip = b.SG.Side == -sd; for (int i = 0; i < 4; i++) K(Key.K);
				Check(dragged && longL > 2 * TrackNet.PlatformHalf(new Station { Len = 108 }) + 20 && flip && net.Siding.L == 70, $"siding: dragged {dragged}, {longL:0} m for a 108 m platform, other side {flip}");
				b.Tap(vs / 2); double c0 = World.Money.Cash; int u0 = net.UndoCount; World.Money.Check(net, World.Trains); c0 = World.Money.Cash; b.Confirm(); await Frames(2); World.Money.Check(net, World.Trains); double paid = c0 - World.Money.Cash; var sg = net.Segs.Last(); var st = net.Stations.LastOrDefault(); bool built = net.Segs.Count == s0 + 1 && net.Stations.Count == n0 + 1 && st?.Seg == sg.Id && sg.L == 70 && net.Siding == null && b.SG == null;
				float dev = 0; for (float t = 0; t <= sg.L; t += 5) dev = Math.Max(dev, MathF.Abs(TrackGeo.Y(sg, t) - sg.Y0)); int ends = net.FreeEnds().Count() - f0; int steps = net.UndoCount - u0; bool grounded = MathF.Abs(W0.SampleH(st == null ? 0 : net.StationFrame(st).Value.Origin.X, st == null ? 0 : net.StationFrame(st).Value.Origin.Z) + TrackGeo.FormationDrop - sg.Y0) < 0.5f;
				// its gold end is an ordinary end: a piece can be built on from it
				var e0 = net.FreeEnds().Last(); var ext = Planner.Pieces(net, BuildStart.Of(e0), 0, 30, ProfileMode.Follow, 0); bool joins = ext.Ok && MathF.Abs(TrackGeo.WrapPi(ext.EndH - e0.H)) < 0.01f;
				b.UndoLast(); bool undone = net.Segs.Count == s0 && net.Stations.Count == n0;
				Check(built && dev < 0.01f && ends == 2 && steps == 1 && Math.Abs(paid - 32700) < 1 && grounded && joins && undone, $"siding: built {built}, level to {dev * 100:0.0} cm, {ends} gold rings, € {paid:0} paid, on the ground {grounded}, its end can be built on {joins}, one undo ({steps}) removes both {undone}");
				await Look(steep); b.Tap(vs / 2);
				{ float Rise() { var q = net.Siding; var p0 = TrackGeo.Point(q, 0); var p1 = TrackGeo.Point(q, q.L); return MathF.Abs(TrackGeo.Ground0(p0.x, p0.z) - TrackGeo.Ground0(p1.x, p1.z)); } int bk = 0; float br = 0; for (int i = 0; i < 24; i++) { if (Rise() > br) { br = Rise(); bk = i; } K(Key.Bracketright); } for (int i = 0; i < 24 + bk; i++) K(Key.Bracketright); }   // straight up the slope (along it, it may lie)
				string why1 = b.StationLabel(); b.Confirm(); bool no1 = !b.SGOk && net.Segs.Count == s0; b.Discard(); await Look(wet); b.Tap(vs / 2); string why2 = b.StationLabel(); b.Confirm(); bool no2 = !b.SGOk && net.Segs.Count == s0; b.Discard();
				Check(no1 && why1.Contains("steep") && no2 && why2.Contains("water"), $"siding: refused on a slope ({why1.Replace("\n", " | ")}) and on water ({why2.Replace("\n", " | ")})");
				// near a line the station stands on the line, as before; dragged off it, it brings its own track
				await Look(flat); b.Tap(vs / 2); b.Confirm(); await Frames(2); var q0 = TrackGeo.Point(net.Segs.Last(), 5); b.Tap(Cam.Unproject(new Vector3(q0.x, net.Segs.Last().Y0, q0.z))); bool onLine = b.SG != null && !b.SidingFree; b.Discard(); b.UndoLast();
				Check(onLine && net.Siding == null, $"siding: near a line the station stands on the line {onLine}");
				World.Money.Cash = cash0; CloseBuild(); (Cam.Target, Cam.Dist, Cam.Pitch) = cam0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("routepeek")) {
			// T1: the route follows the mouse after a rest, a click keeps it; pad: hold A. The camera stays, the search runs on a worker
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); await Frames(3);   // (headless starts at 64 × 64: the bar would cover the crosshair)
				ui.CloseSheet(); Pad.Active = false; OpenBuild(); var b = Builder; var vs = GetViewport().GetVisibleRect().Size; int segs0 = World.Net.Segs.Count; double cash = World.Money.Cash; World.Money.Cash = 5e7; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch);
				async System.Threading.Tasks.Task<bool> Until(Func<bool> f, int ms) { ulong t = Time.GetTicksMsec(); while (!f() && Time.GetTicksMsec() - t < (ulong)ms) await Frames(1); return f(); }
				void Move(Vector2 p) => b._UnhandledInput(new InputEventMouseMotion { Position = p });
				async System.Threading.Tasks.Task Click(Vector2 p) { foreach (bool d in new[] { true, false }) { b._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p }); await Frames(1); } }
				// a start on dry, fairly level ground; the view over it
				Vector2 at = default; float flat = 1e9f; var W0 = World.T;
				for (float x = 500; x < W0.W - 500; x += 150) for (float z = 500; z < W0.W - 500; z += 150)
					{ float lo = 1e9f, hi = -1e9f; for (int i = 0; i < 24; i++) { float r = 60 + i % 3 * 90, a = i * Mathf.Tau / 8; float g = TrackGeo.Ground0(x + MathF.Cos(a) * r, z + MathF.Sin(a) * r); if (g < (W0.Sea ?? -1e9f) + 2) hi = 1e9f; lo = Math.Min(lo, g); hi = Math.Max(hi, g); } if (hi - lo < flat && World.Net.NearestOnTrack(x, z, 300) == null) { flat = hi - lo; at = new Vector2(x, z); } }
				Cam.Target = new Vector3(at.X, TrackGeo.Ground0(at.X, at.Y), at.Y); Cam.Goal = null; Cam.Dist = 420; Cam.Pitch = 1.1f; float yaw0 = Cam.Yaw; Cam.Yaw = 0.6f; await Rest(Cam.Target);   // (settled, and looking the same way whatever came before: the places found are the same on every machine)
				b.SetTool(BuildTool.Mode.Route); await Frames(2); await Click(vs * new Vector2(0.5f, 0.55f)); bool started = b.RtA != null && b.RtB == null;
				// two places in view that a route reaches (the ground decides which)
				var ok2 = new List<Vector2>(); foreach (var f in new[] { new Vector2(0.72f, 0.4f), new Vector2(0.3f, 0.4f), new Vector2(0.8f, 0.6f), new Vector2(0.2f, 0.6f), new Vector2(0.5f, 0.25f), new Vector2(0.88f, 0.3f), new Vector2(0.12f, 0.3f) })
				{ if (ok2.Count == 2) break; Move(vs * f); await Until(() => b.Hunting, 2000); await Until(() => !b.Hunting, 20000); if (b.Peek && b.Plan.Ok) ok2.Add(vs * f); }
				if (ok2.Count < 2) { Check(false, $"route to the cursor: only {ok2.Count} reachable places round ({at.X:0}, {at.Y:0})"); return; }
				var A = ok2[0]; var B2 = ok2[1]; var ct = Cam.GlobalTransform; var wA = b.Pick(A).Value; var wB = b.Pick(B2).Value; var sA = b.RtA; b.RouteClear(); b.RtA = sA;
				Move(A + new Vector2(0, 30)); Move(A); await Frames(2); bool waits = !b.Hunting && !b.Peek; double worst = 0; ulong f0 = Time.GetTicksUsec();
				await Until(() => { ulong n = Time.GetTicksUsec(); worst = Math.Max(worst, (n - f0) / 1000.0); f0 = n; return b.Peek || b.PeekFailed; }, 20000); var p1 = b.Plan; bool shown = b.Peek && p1?.Ok == true && b.RtB == null && !b.Busy;
				bool aims(Plan p, Vector2 s) => p != null && b.Pick(s) is { } w && new Vector2(p.End.X - w.X, p.End.Z - w.Z).Length() < 6; bool there = aims(p1, A);
				Move(B2); await Until(() => b.Peek && b.Plan != p1 || b.PeekFailed, 20000); var p2 = b.Plan; bool follows = aims(p2, B2) && p2 != p1, still = Cam.GlobalTransform.Origin.DistanceTo(ct.Origin) < 0.2f && Cam.GlobalTransform.Basis.IsEqualApprox(ct.Basis) && World.Net.Segs.Count == segs0;
				await Click(B2); bool kept = b.RtB != null && !b.Peek && !b.Busy && b.Plan == p2; Move(A); await Until(() => b.Hunting, 700); kept &= b.Plan == p2 && !b.Hunting;
				b.Discard(); bool again = b.RtA != null && b.RtB == null && b.Plan == null; Move(A + Vector2.One * 3); await Until(() => b.Hunting || b.Peek, 3000); await Click(A + Vector2.One * 3); await Until(() => !b.Busy, 20000); again &= b.Plan?.Ok == true && !b.Peek && b.RtB != null && aims(b.Plan, A + Vector2.One * 3);
				b.Confirm(); bool built = World.Net.Segs.Count > segs0 && b.RtA == null && b.Plan == null; b.UndoLast(); built &= World.Net.Segs.Count == segs0;
				Check(started && waits && shown && there && follows && still && kept && again && built, $"route to the cursor: starts {started}, waits for a rest {waits}, shown {shown} at the mouse {there}, follows {follows}, camera and track untouched {still}, click keeps it {kept}, another place or a click while looking {again}, built and undone {built}; longest frame {worst:0} ms; {b.Info}");
				// the Deck: hold A at the crosshair, move on, let go
				async System.Threading.Tasks.Task PadA(bool d) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.A, Pressed = d, Device = 0 }); await Frames(3); }
				b.RouteClear(); // (the camera settles on the ground height by itself, slower or faster with the frame rate: every place is looked at settled, so start and end are the same on every machine)
				async System.Threading.Tasks.Task<Vector3> Rest(Vector3 at) { Cam.Target = at; float y = 1e9f; int still = 0; ulong t = Time.GetTicksMsec(); while (still < 10 && Time.GetTicksMsec() - t < 8000) { await Frames(1); still = MathF.Abs(Cam.Target.Y - y) < 1e-4f ? still + 1 : 0; y = Cam.Target.Y; } return Cam.Target; }
				var cB = await Rest(wB); var cA = await Rest(wA); await Rest(new Vector3(sA.X, TrackGeo.Ground0(sA.X, sA.Z), sA.Z)); await PadA(true);   // (the start the mouse part used)
				 await PadA(false); bool st = b.RtA != null; Cam.Target = cA; await Until(() => b.Hunting || b.Peek, 900); bool quiet = !b.Hunting && !b.Peek;
				await PadA(true); await Until(() => b.Holding, 2000); await Until(() => b.Peek && !b.Hunting && aims(b.Plan, vs / 2), 20000); var p3 = b.Plan; string why = $"end {p3?.End} at {b.Pick(vs / 2)} wanted {wA} start {b.RtA?.X:0},{b.RtA?.Z:0} holding {b.Holding} hunting {b.Hunting} failed {b.PeekFailed}"; bool held = b.Holding && b.Peek && aims(p3, vs / 2);
				Cam.Target = cB; await Until(() => b.Peek && b.Plan != p3 && !b.Hunting && aims(b.Plan, vs / 2), 20000); var p4 = b.Plan; held &= p4 != p3 && aims(p4, vs / 2); why += $"; then end {p4?.End} at {b.Pick(vs / 2)} wanted {wB}, new {p4 != p3}, looking {b.Hunting}, failed {b.PeekFailed}, {b.Info}"; Cam.Yaw = yaw0; await PadA(false); bool let = b.RtB != null && !b.Peek && b.Plan == p4;
				Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.B, Pressed = true, Device = 0 }); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = JoyButton.B, Pressed = false, Device = 0 }); await Frames(3); bool off = b.Active && b.RtA == null && b.Plan == null;
				Check(st && quiet && held && let && off, $"route on the pad: A starts {st}, nothing without holding {quiet}, holding A follows the crosshair {held}, letting go keeps it {let}, B cancels {off}; {why}");
				// through a mountain by tunnel: over € 1 million or a kilometre of tunnel, said in amber, with the price of the cheaper way once that is found
				b.RouteClear(); bool dearOk = await DearRoute(); string dl = b.LabelFor(b.Plan); var mt = System.Text.RegularExpressions.Regex.Match(dl, "Cheaper: (\\w+), € ([0-9.]+)");
				bool named = mt.Success && double.Parse(mt.Groups[2].Value.Replace(".", "")) < Money.PlanCost(b.Plan) || dl.Contains("No cheaper way");
				Check(dearOk && BuildTool.Dear(b.Plan) && b.Plan.Warn && named && (b.Plan.Tunnel < BuildTool.WhyFrom || dl.Contains("\nThe tunnel saves ") || dl.Contains("\nNo way round") || dl.Contains("\nSurface needs no") || dl.Contains("\nNeeds the tunnel")), $"expensive route: {dearOk}, {dl.Replace("\n", " | ")}"); b.RouteClear();
				Pad.Active = false; World.Money.Cash = cash; CloseBuild(); (Cam.Target, Cam.Dist, Cam.Pitch) = cam0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("tides") && World.Coast?.On == true) {
			// tides (Settings > Tides): off = every height as before; on = water, boats, ground and sonar agree at high and low water, in fair weather
			// and a storm; river mouths have no step, lakes stay; no boat on the bottom at a quay; no field, track or house gets wet
			{
				var CO = World.Coast; var TE = World.T; var FI = World.Fishing; float sl = TE.Sea.Value, tod = Clock.TimeOfDay, sw0 = CO.Swell; bool on0 = Settings.D.Tides; var cam0 = CO.Cam; var wind0 = CO.Wind; Coast.TideFixed = null;
				void Settle() { for (int i = 0; i < 200; i++) World.StepTide(0.1f); }
				float U(string n) => (float)World.Water.InlandMat.GetShaderParameter(n);
				Settings.D.Tides = false; Settle(); bool off = CO.Tide == 0 && CO.TideMix == 0 && CO.Ebb == 0 && CO.Level == sl && !new SettingsData().Tides;
				// off: the same sum as before the tides, written out here once more, at 300 places in a swell
				CO.Wind = null; CO.Cam = new Vector3(-900, 0, 0); CO.Swell = 3; var hs = new List<float>(); double tt = 500;
				for (int i = 0; i < 300; i++) hs.Add(CO.Height(-600 - i * 7, i * 9, tt)); float mean = hs.Average(); var pl = World.Plane; var g0 = new List<float>(); for (int i = 0; i < 400; i++) g0.Add(pl.Ground(i * TE.W / 400, (i * 37 % 400) * TE.W / 400));
				bool plain = true; for (int i = 0; i < 400; i++) { float x = i * TE.W / 400, z = (i * 37 % 400) * TE.W / 400, g = TE.SampleH(x, z); var w = TE.SampleWater(x, z); if (g0[i] != (w.presence > 0 ? Math.Max(g, w.surface) : g)) plain = false; }
				int Low() { int c = 0; Props.RemoveWhere(new Rect2(0, 0, TE.W, TE.W), q => { if (q.Y + 0.15f < sl + CO.TideAmp) c++; return false; }, q => !q.StartsWith("rock")); return c; }
				int low0 = Low(); Settings.D.Tides = true; World.StepTide(0.1f); int low1 = Low(); float first = MathF.Abs(CO.Tide); int secs = 0; Clock.TimeOfDay = Coast.TideHigh; for (; secs < 300 && MathF.Abs(CO.Tide - CO.TideAmp) > 0.001f; secs++) World.StepTide(0.1f);
				bool glide = first < 0.05f && secs > 20 && secs < 90; float amp = CO.TideAmp;
				bool open = true; for (int i = 0; i < 300; i++) if (MathF.Abs(CO.Height(-600 - i * 7, i * 9, tt) - hs[i] - amp) > 0.002f) open = false;
				Check(off && plain && glide && open && amp == (World.P.shoreGen >= 1 ? 0.6f : 0.15f) && MathF.Abs(mean - sl) < 1.5f, $"tides: off leaves every height as it was ({off}, {plain}); switched on, the sea glides {amp:0.00} m up in {secs / 10f:0.0} s");
				Check(low0 > 0 && low1 == 0, $"tides: {low0} trees and bushes stood under high water, {low1} with tides on");
				// the clock: two high waters a day, and the text says when
				int highs = 0; for (int m = 0; m < 1440; m++) { float a = Coast.TideWave((m - 1) / 60.0), b = Coast.TideWave(m / 60.0), c = Coast.TideWave((m + 1) / 60.0); if (b > a && b >= c) highs++; }
				Check(highs == 2 && Coast.TideText(10.5) == "▲ Tide rising, high water 14:20" && Coast.TideText(15.5) == "▼ Tide falling, low water 20:20" && Coast.TideText(23) == "▲ Tide rising, high water 2:20", $"tides: {highs} high waters a day; at 10:30 \"{Coast.TideText(10.5)}\"");
				CO.Wind = wind0; var h0 = CO.H.FirstOrDefault();
				foreach (int lv in new[] { 1, -1 }) foreach (float swell in new[] { Coast.Amp(4, 0.4f, 0), Coast.Amp(4, 0.8f, 1) })
				{
					Clock.TimeOfDay = lv > 0 ? Coast.TideHigh : Coast.TideHigh + 6; Settle(); CO.Swell = swell; await Frames(2); float want = sl + lv * amp;
					bool level = MathF.Abs(CO.Level - want) < 0.002f && MathF.Abs(U("tide") - lv * amp) < 0.002f && MathF.Abs(World.Water.SeaY - want) < 0.002f && MathF.Abs(World.Ground.TideSent - lv * amp) < 0.002f;
					// the boats at the quays: they float on the drawn water, over the bottom
					float Hull(Coast.Boat b) => Fishing.Hull.Average(p => CO.Height(b.X + MathF.Cos(b.Hd) * p.u - MathF.Sin(b.Hd) * p.v, b.Z + MathF.Sin(b.Hd) * p.u + MathF.Cos(b.Hd) * p.v, Coast.ShaderTime));   // the water along the hull: a single wave under its middle says little
					int nb = 0, bad = 0; float under = 99, dev = 0, over = 99;
					foreach (var h in CO.H.Take(12)) foreach (var b in h.Boats)
					{
						var st = FI.Of(b); if (st.St != "moor") continue; float wt = st.Wait; st.Wait = 1e6f; nb++; float s1 = 0; for (int i = 0; i < 400; i++) { FI.Step(0.05f, new Vector3(b.X, 5, b.Z)); if (i >= 200) s1 += b.Y - Hull(b); }
						st.Wait = wt; s1 /= 200; dev = MathF.Max(dev, MathF.Abs(s1)); if (MathF.Abs(s1) > 0.15f) bad++;
						foreach (float u in new[] { -5f, 0, 5 }) under = MathF.Min(under, CO.Level - TE.SampleH(b.X + MathF.Cos(b.Hd) * u, b.Z + MathF.Sin(b.Hd) * u));
						over = MathF.Min(over, MathF.Abs(-(b.X - h.X) * MathF.Sin(h.Rot) + (b.Z - h.Z) * MathF.Cos(h.Rot)) - 2.5f - 2.2f);
					}
					Check(level && nb > 0 && bad == 0 && under > 1.3f && over > 0.1f, $"tides: {(lv > 0 ? "high" : "low")} water, swell {swell:0.0} m: sea, ground and river mouths at {lv * amp:+0.00;-0.00} m ({level}); {nb} moored boats within {dev:0.00} m of the water, {under:0.0} m of it under them, {over:0.00} m from the quay's wall");
				}
				// low water: from every berth there is a way out to open water with the bottom under the keel (a flood fill over 4 m cells, a boat wide)
				{
					Clock.TimeOfDay = Coast.TideHigh + 6; Settle(); int n1 = 0, shut = 0, silted = 0;   // (silted: too shallow at the mean level already, with or without tides)
				 string who = "";
					foreach (var h in CO.H.Take(40)) foreach (var b in h.Boats)
					{
						var m = FI.Berth(h, b); n1++; float best = -9; foreach (float need in new[] { 1.9f, 1.6f, 1.3f, 1.0f, 0.6f }) { if (Out(m, need)) { best = need; break; } } if (best < Fishing.Keel) { silted++; continue; } if (best < Fishing.Keel + amp - 0.01f) { shut++; who += $" {h.V.Name} {b.Side}/{b.At:0}: {best:0.0}"; }
					}
					bool Out(Vector2 a, float need)
					{
						const int M = 90; var seen = new bool[(2 * M + 1) * (2 * M + 1)]; var q = new Queue<(int, int)>(); q.Enqueue((0, 0)); seen[M * (2 * M + 1) + M] = true;
						while (q.TryDequeue(out var c)) { if (Math.Abs(c.Item1) == M || Math.Abs(c.Item2) == M) return true; foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int x = c.Item1 + dx, z = c.Item2 + dz, k = (z + M) * (2 * M + 1) + x + M; if (seen[k]) continue; seen[k] = true; float wx = a.X + x * 4, wz = a.Y + z * 4; bool deep = true; foreach (var (ex, ez) in new[] { (0f, 0f), (3f, 0f), (-3f, 0f), (0f, 3f), (0f, -3f) }) { float px = wx + ex, pz = wz + ez; if (px > 0 && pz > 0 && px < TE.W && pz < TE.W && sl - TE.SampleH(px, pz) < need) { deep = false; break; } } if (deep) q.Enqueue((x, z)); } }
						return false;
					}
					Check(shut == 0 && n1 > silted, $"tides: a way out to sea at low water from {n1 - shut - silted} of {n1} berths, {silted} silted up without tides too{who}");
				}
				// the player's boat at low water: 90 m out from a berth with water under the keel all the way, then at the shore: it stops with its keel free and backs off
				{
					CO.Swell = 0.5f; (Coast.Harbour h, Coast.Boat b, float hd)? pick = null;
					foreach (var h in CO.H) foreach (var q in h.Boats) for (int k = 0; k < 24 && pick == null; k++) { var m = FI.Berth(h, q); float a = h.Rot + (k % 2 == 0 ? 1 : -1) * k * 0.06f; bool deep = true; for (float d = 0; d <= 110 && deep; d += 3) foreach (float v in new[] { -3f, 0, 3 }) { float x = m.X + MathF.Cos(a) * d - MathF.Sin(a) * v, z = m.Y + MathF.Sin(a) * d + MathF.Cos(a) * v; if (x > 0 && z > 0 && x < TE.W && z < TE.W && sl - TE.SampleH(x, z) < Fishing.Keel + amp) deep = false; } if (deep) pick = (h, q, a); }
					if (pick is { } pk)
					{
						var b = pk.b; var st = FI.Of(b); var was = (b.X, b.Z, b.Hd); var waits = FI.S.Values.Select(q => q.Wait).ToArray(); foreach (var q in FI.S.Values) q.Wait += 1e6f; st.St = "moor"; st.Py = float.NaN; float min = 99; void Run(int n) { for (int i = 0; i < n; i++) { FI.Step(0.05f, new Vector3(b.X, 5, b.Z)); min = MathF.Min(min, CO.Level - TE.SampleH(b.X, b.Z) - Fishing.Keel); } }
						FI.Step(0.05f, new Vector3(pk.h.X, 5, pk.h.Z)); FI.Take(pk.h, b); b.Hd = pk.hd; FI.InThr = 1; float x0 = b.X, z0 = b.Z; for (int i = 0; i < 60 && new Vector2(b.X - x0, b.Z - z0).Length() < 90; i++) Run(10); float gone = new Vector2(b.X - x0, b.Z - z0).Length(), min1 = min;
						b.Hd = MathF.Atan2(pk.h.Z - MathF.Sin(pk.h.Rot) * 40 - b.Z, pk.h.X - MathF.Cos(pk.h.Rot) * 40 - b.X) + 0.35f; min = 99; Run(1200); bool stopped = MathF.Abs(st.V) < 0.5f; float min2 = min, ax = b.X, az = b.Z; FI.InThr = -1; Run(200); float back = new Vector2(b.X - ax, b.Z - az).Length();
						FI.Leave(); (b.X, b.Z, b.Hd) = was; { int k = 0; foreach (var q in FI.S.Values) q.Wait = waits[k++]; } st.St = "moor"; st.V = 0; st.Py = float.NaN; st.Hd0 = float.NaN;
						Check(gone > 80 && min1 > -0.05f && stopped && min2 > -0.3f && back > 5, $"tides: at low water your boat sails {gone:0} m out with {min1:0.0} m or more under the keel; run at the shore it stops ({stopped}) with {min2:0.0} m and backs off {back:0} m");
					}
					else Check(false, "tides: no harbour whose boat can sail straight out at low water");
				}
				// at low water the rivers run on over the bare sand, down to the sea; at the mean level and above there is no such water
				{
					Clock.TimeOfDay = Coast.TideHigh + 6; Settle(); for (int i = 0; i < 100 && World.Water.StreamCells == 0; i++) await Frames(1); await Frames(2); var str = TE.TideStreams(); bool low = World.Water.StreamsShown; int mouths = 0, reach = 0; int n = TE.N;
					bool SeaC(int k) => TE.Water[k * 4 + 3] > 0 && MathF.Abs(TE.Water[k * 4] - sl) < 0.6f; var seen = new HashSet<int>();
					foreach (int k0 in str.Keys) { if (!seen.Add(k0)) continue; var q = new Queue<int>(); q.Enqueue(k0); bool river = false, deep = false; while (q.TryDequeue(out int k)) { if (!SeaC(k)) river = true; if (TE.H[k] < sl - amp - 0.1f) deep = true; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int m = k + b * n + a; if (str.ContainsKey(m) && seen.Add(m)) q.Enqueue(m); } } if (river) { mouths++; if (deep) reach++; } }
					Clock.TimeOfDay = Coast.TideHigh; Settle(); await Frames(2); bool high = World.Water.StreamsShown;
					Check(low && !high && mouths > 0 && reach >= mouths * 0.8f, $"tides: at low water {reach} of {mouths} rivers run on over the sand to the sea ({World.Water.StreamCells} cells; shown at low water {low}, at high water {high})");
				}
				// what flies, scoops and measures uses the same water; the harbour's sheet and the settings show it
				{
					var hv = CO.H[0]; var hb = FI.Berth(hv, hv.Boats[0]); float gx = hb.X, gz = hb.Y, bed = TE.SampleH(gx, gz); bool same = true; foreach (int lv in new[] { 1, -1 })
					{
						Clock.TimeOfDay = lv > 0 ? Coast.TideHigh : Coast.TideHigh + 6; Settle(); CO.Swell = 0; CO.Wind = null; float want = sl + lv * amp;
						if (MathF.Abs(pl.Ground(gx, gz) - MathF.Max(bed, TE.SampleWater(gx, gz).surface + lv * amp)) > 0.01f || MathF.Abs((pl.WaterY(gx, gz) ?? 0) - want) > 0.01f || MathF.Abs(FI.SeaDepth(gx, gz) - MathF.Max(1, want - bed)) > 0.01f) { same = false; Log.Info($"tides: {lv}: ground {pl.Ground(gx, gz)}, water {pl.WaterY(gx, gz)}, want {want}, depth {FI.SeaDepth(gx, gz)}, bed {bed}, map {TE.SampleWater(gx, gz)}"); } CO.Wind = wind0;
					}
					List<string> Texts() => ui.SheetNode.FindChildren("*", "Control", true, false).Select(q => q is Label l ? l.Text : q is Button bt ? bt.Text : "").Where(q => q.Length > 0).ToList();
					Clock.TimeOfDay = 10.5f; ui.ShowVillage(hv.V); bool said = Texts().Any(q => q == "▲ Tide rising, high water 14:20"); Settings.D.Tides = false; ui.ShowVillage(hv.V); bool hush = !Texts().Any(q => q.Contains("Tide ")); ui.ShowSettings(null, "play"); bool box = Texts().Any(q => q.StartsWith("Tides (")); ui.CloseSheet(); Settings.D.Tides = true;
					int? gen = World.P.shoreGen; World.P.shoreGen = null; var c2 = new Coast(); c2.Init(TE, World.Villages, World.P, 1); World.P.shoreGen = gen;
					Check(same && said && hush && box && c2.TideAmp == 0.15f, $"tides: plane, scooping and sonar use the same water ({same}); the harbour's sheet tells the tide ({said}, silent without: {hush}), a box in the settings ({box}); in a game from before the beaches {c2.TideAmp:0.00} m");
				}
				// the river mouths: from the sea up the water never steps down or stands under the sea at either tide; lakes and high rivers stay
				{
					int n = TE.N, cells = 0, lakes = 0; float worst = 0; bool still = true; var W = TE.Water; bool Sea(int k) => W[k * 4 + 3] > 0 && MathF.Abs(W[k * 4] - sl) < 0.6f;
					for (int j = 1; j < n - 1; j++) for (int i = 1; i < n - 1; i++)
						{
							int k = j * n + i; if (W[k * 4 + 3] <= 0 || Sea(k)) continue; float sh = TE.TideShare(k); if (W[k * 4] > sl + Terrain.TideReach + 0.01f && sh != 0) still = false; if (sh > 0) cells++; else if (W[k * 4] < sl + 2) lakes++;
							foreach (int m in new[] { k - 1, k + 1, k - n, k + n }) { if (W[m * 4 + 3] <= 0) continue; float d0 = W[k * 4] - W[m * 4], ds = Sea(m) ? 1 : TE.TideShare(m); foreach (int lv in new[] { -1, 1 }) { float d1 = W[k * 4] + lv * amp * sh - W[m * 4] - lv * amp * ds; worst = MathF.Max(worst, MathF.Max(-MathF.Sign(d0) * d1, MathF.Abs(d1 - d0) - 0.45f * MathF.Abs(d0) - 0.02f)); } }
						}
					Check(cells > 0 && still && worst < 0.12f, $"tides: {cells} river cells at the mouths follow the sea, the worst new step between two of them {worst:0.00} m; {lakes} low cells inland stay");
				}
				// high water: no village site, house, field or track gets wet
				{
					Clock.TimeOfDay = Coast.TideHigh; Settle(); float top = CO.Level, h1 = 99, h2 = 99, h3 = 99; bool Near(float x, float z) { for (int q = 0; q < 8; q++) { var d = Vector2.FromAngle(q * MathF.PI / 4) * 24; var w = TE.SampleWater(Math.Clamp(x + d.X, 0, TE.W), Math.Clamp(z + d.Y, 0, TE.W)); if (w.presence > 0 && MathF.Abs(w.surface - sl) < 0.6f) return true; } return false; }
					foreach (var v in World.Villages.List) foreach (var b in v.Houses) h1 = MathF.Min(h1, TE.SampleH(b.X, b.Z) - top);
					foreach (var q in World.Farms.Fields) h2 = MathF.Min(h2, TE.SampleH(q.X, q.Z) - top);
					foreach (var sg in World.Net.Segs) for (float t = 0; t <= sg.L; t += 10) h3 = MathF.Min(h3, TrackGeo.Y(sg, t) - top);
					for (int j = 2; j < TE.N - 2; j += 2) for (int i = 2; i < TE.N - 2; i += 2) { float x = (i + 0.5f) * TE.cs, z = (j + 0.5f) * TE.cs; if (TE.H[j * TE.N + i] > sl + 2 || TE.SampleWater(x, z).presence > 0) continue; h3 = MathF.Min(h3, TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop - top); }   // (and where a line could be laid: on the lowest dry ground)
					Check(h1 > 0 && h2 > 0 && h3 > 0, $"tides: at high water the lowest house stands {h1:0.0} m, field {h2:0.0} m, rail {h3:0.0} m over the sea");
				}
				Clock.TimeOfDay = 9; Settle(); Clock.TimeOfDay = 13; CO.SnapTide(); World.StepTide(0); bool snap = MathF.Abs(CO.Tide - amp * Coast.TideWave(13)) < 1e-4f && CO.Tide > 0.3f;   // a loaded game: at once
				CO.Swell = sw0; CO.Cam = cam0; CO.Wind = wind0; Settings.D.Tides = false; Settle(); Settings.D.Tides = on0; Clock.TimeOfDay = tod; World.StepTide(0);
				Check(CO.Tide == 0 && snap, "tides: a loaded game has the water of its hour at once; switched off again, the sea is back at its mean level");
			}
			}
			if (Want("help")) {
			// U1: the help is the table of keys (Keymap). Every key and button is pressed in every situation: what does something is in the table, what is in the table does something
			{
				var win = GetWindow().Size; GetWindow().Size = new Vector2I(1280, 800); await Frames(3); ui.Visible = true; ui.ShowHud(true); ui.CloseSheet(); CloseBuild(); Pad.Active = false; var net = World.Net; var TR = World.Trains; var PL = World.Plane; var FI = World.Fishing; bool g0 = Guide, seen0 = Settings.D.GuideSeen, foll0 = Settings.D.EvenTrack; string hints0 = Settings.D.HintsSeen; int sp0 = Clock.Speed; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); double cash0 = World.Money.Cash; World.Money.Cash = 5e7; Settings.D.HintsSeen = "boat,plane,heli";
				var keep = (net.Nodes.ToList(), net.Segs.ToList(), net.NextId, net.Stations.ToList(), net.Signals.ToList()); var had = TR.List.ToList(); TR.List.Clear(); var owned = World.Store.Owned.ToList(); if (!World.Store.Owned.Contains("sonar")) World.Store.Owned.Add("sonar");
				var universe = Enumerable.Range((int)Key.A, 26).Concat(Enumerable.Range((int)Key.Key0, 10)).Select(i => (Key)i).Concat(new[] { Key.Enter, Key.F11, Key.KpEnter, Key.Backspace, Key.Escape, Key.Tab, Key.Space, Key.Bracketleft, Key.Bracketright, Key.Pageup, Key.Pagedown, Key.Comma, Key.Period, Key.Slash, Key.Semicolon, Key.Apostrophe, Key.Minus, Key.Equal, Key.Insert, Key.Delete, Key.Home, Key.End, Key.Left, Key.Right, Key.Up, Key.Down, Key.F1, Key.Mediaplay, Key.Mediastop, Key.Medianext, Key.Mediaprevious }).ToList(); var buttons = Enumerable.Range(0, 15).Select(i => (JoyButton)i).Where(j => j != JoyButton.Guide).ToList();
				bool Held(Keymap.Row r) => r.Id.StartsWith("cam.") || r.Id.StartsWith("dive.") || r.Id is "sub.helm" or "sub.rise" or "sub.blow" || r.Id == "boat.helm" || r.Id.StartsWith("fly.") && r.Id != "fly.leave" || r.Id is "sheet.move" or "sheet.press" or "chart.pan" or "chart.zoom";   // read every frame (checked below), or Godot's own
				var bad = new List<string>(); int pressed = 0;
				async System.Threading.Tasks.Task Both(string name, string[] sits, Func<System.Threading.Tasks.Task>[] states)
				{
					var gotK = new HashSet<Key>(); var gotP = new HashSet<JoyButton>();
					foreach (var st in states)
					{
						foreach (var k in universe) { await st(); pressed++; if (ui.OnKey(new InputEventKey { Keycode = k, Pressed = true })) gotK.Add(k); }
						foreach (var j in buttons) { await st(); pressed++; if (pad.Press(j)) gotP.Add(j); if (j == JoyButton.A) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = false, Device = 0 }); await Frames(1); Pad.Active = false; } }
					}
					ui.CloseSheet(); var rows = Keymap.All.Where(r => !Held(r) && r.Sit.Any(sits.Contains)).ToList(); var wk = rows.SelectMany(r => r.K.Concat(r.Alt)).ToHashSet(); var wp = rows.SelectMany(r => r.P).ToHashSet();
					foreach (var k in gotK.Except(wk)) bad.Add($"{name}: {k} works but is not in the help"); foreach (var k in wk.Except(gotK)) bad.Add($"{name}: {k} is in the help but does nothing");
					foreach (var j in gotP.Except(wp)) bad.Add($"{name}: pad {j} works but is not in the help"); foreach (var j in wp.Except(gotP)) bad.Add($"{name}: pad {j} is in the help but does nothing");
				}
				// on the map: a derailed train lies there, the first steps are on
				var at = SidingSpots().flat; float gy = World.T.SampleH(at.X, at.Y) + 60; void Lay() { TR.List.Clear(); (net.Nodes, net.Segs, net.NextId, net.Stations, net.Signals) = (keep.Item1.ToList(), keep.Item2.ToList(), keep.Item3, keep.Item4.ToList(), keep.Item5.ToList()); net.AddPieces(null, new List<Piece> { new() { X0 = at.X + 300, Z0 = at.Y, L = 200, Y0 = gy, Y1 = gy } }); }
				Lay(); Train Fallen() { TR.List.Clear(); var t = TR.Add(new Vector3(at.X + 400, gy, at.Y), 1, false); if (t != null) { t.Derailed = 1; t.DerailT = 1; t.V = 0; } return t; }
				Guide = true; await Frames(60);
				await Both("map", new[] { "map", "train" }, new Func<System.Threading.Tasks.Task>[] { async () => { if (Builder.Active) CloseBuild(); ui.CloseSheet(); ui.DismissCard(); Cam.ComeUp(); Fallen(); if (ui.GuideCard == null) await Frames(3); }, async () => { ui.CloseSheet(); ui.CloseCard(); if (Builder.Active) CloseBuild(); Cam.ComeUp(); var t = Fallen(); t.Derailed = 0; ui.ShowCard(t); if (ui.GuideCard == null) await Frames(3); } });
				await Both("orders", new[] { "orders" }, new Func<System.Threading.Tasks.Task>[] { async () => { if (Builder.Active) CloseBuild(); ui.CloseSheet(); var t = Fallen(); t.Derailed = 0; ui.StartOrders(t); if (ui.GuideCard == null) await Frames(1); } });
				await Both("orders on the map", new[] { "orders", "chart" }, new Func<System.Threading.Tasks.Task>[] { () => { if (Builder.Active) CloseBuild(); ui.CloseSheet(); var t = Fallen(); t.Derailed = 0; ui.StartOrders(t); ui.ShowMap(); return System.Threading.Tasks.Task.CompletedTask; }, () => { ui.CloseCard(); ui.ShowMap(); return System.Threading.Tasks.Task.CompletedTask; } }); ui.CloseCard();
				if (World.Coast?.On == true) { var sp = SeaSpot(12); await Both("under water", new[] { "map", "dive" }, new Func<System.Threading.Tasks.Task>[] { async () => { if (Builder.Active) CloseBuild(); ui.CloseSheet(); ui.DismissCard(); TR.List.Clear(); if (!Cam.Under) { Cam.Follow = null; Cam.Goal = null; Cam.Target = new Vector3(sp.X, World.T.Sea.Value, sp.Y); Cam.Dive(); await Frames(1); } if (ui.GuideCard == null) await Frames(3); } }); Cam.ComeUp(); }
				TR.List.Clear();
				// building: each tool, with something to work on
				Func<System.Threading.Tasks.Task> Tool(BuildTool.Mode m, bool siding = false) => async () =>
				{
					ui.CloseSheet(); if (!Builder.Active) OpenBuild(); if (net.Segs.Count != keep.Item2.Count + 1) Lay(); for (int i = 0; i < 3; i++) net.PushUndo(); Builder.SetTool(m); if (m == BuildTool.Mode.Pieces) Builder.SetDir(0);
					if (m == BuildTool.Mode.Station) { var s = net.Segs.Last(); if (siding) { Cam.Goal = null; Cam.Target = new Vector3(at.X, World.T.SampleH(at.X, at.Y), at.Y); Cam.Dist = 170; Cam.Pitch = 0.9f; await Frames(1); Builder.Tap(GetViewport().GetVisibleRect().Size / 2); } else Builder.SG = new Station { Seg = s.Id, T = s.L / 2, Len = 76 }; }
				};
				await Both("building", new[] { "map", "build" }, Enum.GetValues<BuildTool.Mode>().Select(m => Tool(m)).Append(Tool(BuildTool.Mode.Station, true)).Append(async () => { await Tool(BuildTool.Mode.Pieces)(); Fallen(); }).ToArray());
				CloseBuild(); Lay(); Guide = false;
				// the pad reaches every tool with its stick buttons
				OpenBuild(); Builder.SetTool(BuildTool.Mode.Pieces); var tools = new HashSet<string>(); for (int i = 0; i < 8; i++) { pad.Press(JoyButton.RightStick); tools.Add(Builder.Remove ? "remove" : Builder.Branch ? "junction" : Builder.Tool.ToString()); } bool round = Builder.Tool == BuildTool.Mode.Pieces && !Builder.Remove && !Builder.Branch; pad.Press(JoyButton.LeftStick); bool backw = Builder.Remove; CloseBuild();
				Check(tools.Count == 8 && round && backw, $"help: R3 goes through all {tools.Count} tools and round ({round}), L3 back ({backw})");
				// the boat at its quay, aircraft, sheets
				var hb = World.Coast?.H.FirstOrDefault(h => h.Boats.Any(b => FI.Of(b)?.St == "moor")); Coast.Boat bt = null; (float, float, float) pos = default;
				if (hb != null)
				{
					Func<System.Threading.Tasks.Task> Boat() => async () => { ui.CloseSheet(); if (FI.Drv == null) { ui.TakeBoat(hb, bt); bt = FI.Drv; pos = (bt.X, bt.Z, bt.Hd); await Frames(3); } if (ui.Goal == null) await Frames(3); };
					await Both("boat", new[] { "boat" }, new[] { Boat() });
				}
				foreach (var (kind, name) in new[] { (Plane.CL415, "plane"), (Plane.Heli, "heli") })
				{
					if (FI.Drv != null) { ui.LeaveBoat(); await Frames(2); }
					await Both(name, new[] { name }, new Func<System.Threading.Tasks.Task>[] { async () => { ui.CloseSheet(); if (!PL.On) { ui.Fly(kind); await Frames(2); } } });
				}
				if (PL.On) ui.LeavePlane(); await Frames(2); var SM = World.Sub; bool hadSub = World.Store.Owned.Contains("sub"); World.Store.Owned.Add("sub");
				if (SM.Near(Cam.Target.X, Cam.Target.Z) is { } sh) { await Both("submarine", new[] { "sub" }, new Func<System.Threading.Tasks.Task>[] { async () => { ui.CloseSheet(); if (!SM.On) { ui.TakeSub(sh); await Frames(2); } SM.Hull = 0.8f; if (ui.Goal == null) await Frames(3); } }); if (SM.On) ui.LeaveSub(true); SM.Hull = 1; }
				await Both("the map", new[] { "chart" }, new Func<System.Threading.Tasks.Task>[] { () => { ui.ShowMap(); return System.Threading.Tasks.Task.CompletedTask; } });
				await Both("sheet", new[] { "sheet" }, new Func<System.Threading.Tasks.Task>[] { () => { ui.ShowHelp("map"); return System.Threading.Tasks.Task.CompletedTask; } });
				Check(bad.Count == 0, $"help: {pressed} presses in 9 situations agree with the table of {Keymap.All.Length} rows{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(12)) : "")}");

				// the keys that are held: each of them moves what its row says, and lets go
				bad.Clear(); int held = 0; void Key1(Key k, bool d) => Input.ParseInputEvent(new InputEventKey { Keycode = k, PhysicalKeycode = k, Pressed = d }); void Pad1(JoyButton j, bool d) => Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = j, Pressed = d, Device = 0 });
				async System.Threading.Tasks.Task Hold(string id, Func<float> v, Action reset, bool sign = true)
				{
					var r = Keymap.Of(id); async System.Threading.Tasks.Task One(string n, int i, Action<bool> set) { reset(); await Frames(1); float a = v(); set(true); await Frames(4); float b = v(); set(false); await Frames(2); held++; if (MathF.Abs(b - a) < 1e-5f || sign && (b > a) != (i % 2 == 1)) bad.Add($"{id} {n}: {a:0.000} → {b:0.000}"); }
					for (int i = 0; i < r.K.Length; i++) { var k = r.K[i]; await One(k.ToString(), i, d => Key1(k, d)); } for (int i = 0; i < r.Alt.Length; i++) { var k = r.Alt[i]; await One(k.ToString(), i, d => Key1(k, d)); } for (int i = 0; i < r.P.Length; i++) { var j = r.P[i]; await One("pad " + j, i, d => Pad1(j, d)); }
				}
				void Cam0() { Cam.Goal = null; Cam.Follow = null; Cam.Target = new Vector3(World.T.W / 2, 0, World.T.W / 2); Cam.Dist = 300; Cam.Yaw = 1; Cam.Pitch = 0.8f; }
				await Hold("cam.pan", () => { var d = new Vector2(Cam.Target.X - World.T.W / 2, Cam.Target.Z - World.T.W / 2); return d.Length(); }, Cam0, false); await Hold("cam.turn", () => -Cam.Yaw, Cam0); await Hold("cam.zoom", () => Cam.Dist, Cam0);
				if (World.Coast?.On == true) { var sp = SeaSpot(30); Vector3 e0 = default; void Down() { if (!Cam.Under) { Cam.Follow = null; Cam.Goal = null; Cam.Target = new Vector3(sp.X, World.T.Sea.Value, sp.Y); Cam.Dive(15); } e0 = new Vector3(sp.X, World.T.Sea.Value - 15, sp.Y); Cam.PutEye(e0, 1, 0); } await Hold("dive.swim", () => new Vector2(Cam.Eye.X - e0.X, Cam.Eye.Z - e0.Z).Length(), Down, false); await Hold("dive.look", () => -Cam.Yaw, Down); await Hold("dive.rise", () => -Cam.Eye.Y, Down); Cam.ComeUp(); }
				if (hb != null) { ui.TakeBoat(hb, bt); await Frames(3); await Hold("boat.helm", () => FI.InSteer, () => FI.InSteer = 0); ui.LeaveBoat(); await Frames(2); }
				void Air(Plane.Spec k) { if (!PL.On || PL.K != k) ui.Fly(k); PL.P = new Vector3(World.T.W / 2, 900, World.T.W / 2); PL.OnG = 0; PL.Thr = 0.5f; PL.Gear = 0; PL.Flaps = 0; PL.Brake = 0; PL.WaterKg = 3000; PL.DropT = 0; World.Rescue.WinchDir = 0; }
				foreach (var k in new[] { Plane.CL415, Plane.Heli })
				{
					void R() => Air(k); R(); await Frames(20); await Hold("fly.pitch", () => PL.Pitch, R); await Hold("fly.bank", () => PL.Roll, R); await Hold("fly.rudder", () => PL.Yaw, R); await Hold("fly.power", () => PL.Thr, R); await Hold("fly.brake", () => PL.Brake, R, false); float Cm() => ui.PlaneCam.Length; await Hold("fly.cam", Cm, R, false);
					if (k == Plane.Heli) { await Hold("fly.winch", () => World.Rescue.WinchDir, R); continue; }
					await Hold("fly.gear", () => PL.Gear, R, false); await Hold("fly.flaps", () => PL.Flaps, R, false); await Hold("fly.drop", () => PL.DropT, R, false);
				}
				if (SM.Near(Cam.Target.X, Cam.Target.Z) is { } sh2)
				{
					if (PL.On) ui.LeavePlane(); ui.TakeSub(sh2); var sp = SeaSpot(30); void Deep() { SM.Put(sp.X, sp.Y, World.T.Sea.Value - 15, 1); SM.Batt = 1; } Deep(); await Frames(2); await Hold("sub.helm", () => SM.InSteer, Deep); await Hold("sub.rise", () => SM.InRise, Deep); await Hold("sub.blow", () => ui.SubBlowHold, Deep, false); ui.LeaveSub(true); await Frames(2);
				}
				if (!hadSub) World.Store.Owned.Remove("sub");
				// with a sheet open the aircraft is left alone: closing it with B or pressing its buttons with A
				Air(Plane.CL415); ui.ShowGameMenu(); await Frames(1); Pad1(JoyButton.B, true); Pad1(JoyButton.Y, true); await Frames(1); bool calm = PL.Flaps == 0; Pad1(JoyButton.B, false); Pad1(JoyButton.Y, false); await Frames(2); ui.CloseSheet(); PL.K = Plane.Stag; ui.LeavePlane(); await Frames(2); Pad.Active = false; await Frames(2);
				Check(bad.Count == 0 && calm, $"help: {held} held keys and buttons do what their row says; nothing flies behind an open sheet {calm}{(bad.Count > 0 ? ": " + string.Join("; ", bad.Take(10)) : "")}");

				// the screen: F1 and ? open it on the page of what you do, the pad's names while a controller is used, all pages inside the screen
				int over = ui.SheetOverflow; string Page() => string.Join("|", ui.SheetNode?.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text) ?? Array.Empty<string>()); bool F1() => ui.OnKey(new InputEventKey { Keycode = Key.F1, Pressed = true });
				Cam0(); F1(); await Frames(2); bool map = ui.HelpTab == "map" && Page().Contains("W A S D"); F1(); bool shut = !ui.SheetOpen; OpenBuild(); ui.OnKey(new InputEventKey { Keycode = Key.Slash, ShiftPressed = true, Unicode = '?', Pressed = true }); await Frames(2); bool bld = ui.HelpTab == "build" && Page().Contains("PgUp|PgDn");
				Pad.Active = true; await Frames(4); string pg = Page(); bool pads = ui.HelpOpen && ui.HelpTab == "build" && pg.Contains("✚▲|✚▼") && !pg.Contains("PgUp"); pad.Press(JoyButton.RightShoulder); bool next = ui.HelpTab == "train"; Pad.Active = false; await Frames(4); bool keysBack = Page().Contains("⏎");
				float tallest = 0; var vsz = GetViewport().GetVisibleRect().Size; foreach (bool p in new[] { false, true }) foreach (var (id, _) in Keymap.Situations) { Pad.Active = p; ui.ShowHelp(id); await Frames(4); tallest = Math.Max(tallest, ui.SheetNode.GetChildren().OfType<PanelContainer>().First().Size.Y); }
				Pad.Active = false; await Frames(2); ui.ShowGameMenu(); await Frames(1); var hb2 = ui.SheetNode.FindChildren("*", "Button", true, false).OfType<Button>().First(x => x.Text.StartsWith("Help")); hb2.EmitSignal(BaseButton.SignalName.Pressed); bool viaMenu = ui.HelpOpen && ui.HelpTab == "build"; ui.Back(); bool toMenu = ui.SheetOpen && !ui.HelpOpen; ui.CloseSheet(); CloseBuild();
				Check(map && shut && bld && pads && next && keysBack && viaMenu && toMenu && ui.SheetOverflow == over && tallest <= vsz.Y, $"help: F1 {map}/{shut}, ? while building {bld}, pad names {pads} and keys again {keysBack}, RB the next page {next}, from the menu and back {viaMenu}/{toMenu}, tallest page {tallest:0} of {vsz.Y:0}");

				// one hint at the first boat and the first aircraft, never again
				Settings.D.HintsSeen = ""; int Said(string s) => ui.Messages.Count(m => m.Item2.Contains(s)); int h0 = Said("a step at a time"), h1 = Said("full power");
				if (hb != null) { for (int n = 0; n < 2; n++) { ui.TakeBoat(hb, bt); await Frames(2); ui.HintSoon(); await Frames(3); ui.LeaveBoat(); await Frames(2); } } for (int n = 0; n < 2; n++) { ui.Fly(Plane.Stag); await Frames(2); ui.HintSoon(); await Frames(3); ui.LeavePlane(); await Frames(2); }
				Check((hb == null || Said("a step at a time") == h0 + 1) && Said("full power") == h1 + 1 && Settings.D.HintsSeen.Contains("plane"), $"help: a hint at the first boat and aircraft only (seen: {Settings.D.HintsSeen})");

				// U2 the first steps: each is noticed by itself, in a new game only, kept in the save, put away for good
				if (hb != null && bt != null) { var st = FI.Of(bt); (bt.X, bt.Z, bt.Hd) = pos; st.St = "moor"; st.Wait = 1e4f; st.V = 0; st.Py = float.NaN; st.NetSt = null; st.NetWant = false; st.Lots.Clear(); st.Fill = 0; }
				(net.Nodes, net.Segs, net.Stations, net.Signals) = (new(), new(), new(), new()); net.RaiseChanged(); TR.List.Clear(); Guide = true; async System.Threading.Tasks.Task<int> Step() { ui.GuideSoon(); await Frames(3); return ui.GuideStep; }
				int s0 = await Step(); for (ulong tw = Time.GetTicksMsec(); ui.GuideVillages == null && Time.GetTicksMsec() - tw < 40000;) await Frames(3); await Step(); var pr = ui.GuideVillages; bool names = pr != null && ui.GuideText.Contains(pr.Value.a.Name) && ui.GuideText.Contains(pr.Value.b.Name); Cam0(); bool shown = ui.GuideShow() && MathF.Abs(Cam.Target.X - (pr.Value.a.X + pr.Value.b.X) / 2) < 1; await Frames(2);
				var vs2 = GetViewport().GetVisibleRect().Size; bool both = pr is { } pq && new[] { pq.a, pq.b }.All(v => new Rect2(Vector2.Zero, vs2).HasPoint(Cam.Unproject(new Vector3(v.X, World.T.SampleH(v.X, v.Z), v.Z))));
				var (va, vb) = pr.Value; float ang = MathF.Atan2(vb.Z - va.Z, vb.X - va.X), len = new Vector2(vb.X - va.X, vb.Z - va.Z).Length(), hy = 0; for (int i = 0; i <= 20; i++) hy = Math.Max(hy, TrackGeo.Ground0(va.X + (vb.X - va.X) * i / 20, va.Z + (vb.Z - va.Z) * i / 20)); hy += 8;
				Piece Bit(float a, float b) => new() { X0 = va.X + MathF.Cos(ang) * a, Z0 = va.Z + MathF.Sin(ang) * a, H0 = ang, L = b - a, Y0 = hy, Y1 = hy };
				net.AddPieces(null, new List<Piece> { Bit(0, len * 0.3f) }); int half = await Step(); net.AddPieces(net.Nodes.Last(), new List<Piece> { Bit(len * 0.3f, len) }); int s1 = await Step();
				net.PlaceStation(new Station { Seg = net.Segs[0].Id, T = 100, Len = 60 }); int one = await Step(); net.PlaceStation(new Station { Seg = net.Segs.Last().Id, T = net.Segs.Last().L - 100, Len = 60 }); int s2 = await Step();
				var tg = TR.Add(new Vector3(va.X, hy, va.Z), 2); int s3 = await Step(); bool mid = SaveJson(d => d.Guide); foreach (var s in net.Stations) TR.Waiting[s.Id] = 20; int calls = 0; for (int i = 0; i < 20000 && tg.Earned == 0; i++) { TR.Step(0.1); calls = i; } int s4 = await Step(); string done = ui.GuideText;
				Check(s0 == 0 && half == 0 && s1 == 1 && one == 1 && s2 == 2 && s3 == 3 && s4 == 4 && names && shown && both, $"first steps: nothing {s0}, half a line {half}, line {s1}, one station {one}, two {s2}, train {s3}, first passengers {s4} (after {calls / 10} s); names the villages {names}, shows them {shown}, both in view {both}");
				bool SaveJson(Func<SaveData, bool> f) => f(Saves.FromJson(Saves.ToJson(Capture()))); var old = System.Text.Json.Nodes.JsonNode.Parse(Saves.ToJson(Capture())).AsObject(); old.Remove("Guide"); bool oldOff = !Saves.FromJson(old.ToJsonString()).Guide;
				Guide = false; await Step(); bool gone = ui.GuideCard == null; Guide = true; await Step(); Settings.D.GuideSeen = false; var skip = ui.GuideCard.FindChildren("*", "Button", true, false).OfType<Button>().Last(); skip.EmitSignal(BaseButton.SignalName.Pressed); await Step(); bool off = !Guide && ui.GuideCard == null && Settings.D.GuideSeen && !SaveJson(d => d.Guide);
				Check(mid && oldOff && gone && off, $"first steps: kept in a save {mid}, never in an old one {oldOff}, put away {gone}/{off}");
				TR.List.Clear(); TR.List.AddRange(had); (net.Nodes, net.Segs, net.NextId, net.Stations, net.Signals) = keep; net.RaiseChanged(); World.Money.Cash = cash0; Guide = g0; Settings.D.GuideSeen = seen0; Settings.D.HintsSeen = hints0; if (Settings.D.EvenTrack != foll0) { Settings.D.EvenTrack = foll0; ApplySettings(); } Settings.Save(); World.Store.Owned.Clear(); foreach (var o in owned) World.Store.Owned.Add(o); Clock.Speed = sp0; ui.RefreshSpeed(); (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; Cam.Goal = null; Cam.Follow = null; RailSettings.BridgeType = 0; GetWindow().Size = win; await Frames(3);
			}
			}
			if (Want("pad")) {
			// the gamepad (Steam Deck): Start opens the menu, B closes it, View opens the build tool and back, the left stick pans, a sheet's first control takes the focus
			{
				void PadB(JoyButton jb) { Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = jb, Pressed = true, Device = 0 }); Input.ParseInputEvent(new InputEventJoypadButton { ButtonIndex = jb, Pressed = false, Device = 0 }); }
				ui.CloseSheet(); if (Builder.Active) CloseBuild(); var sp0 = Clock.Speed; await Frames(2);
				// the build bar: low buttons with their keys, at most two rows on a 1100 × 700 window at 1.3× and on the Deck; the keys work
				{
					Pad.Active = false; OpenBuild(); Builder.SetTool(BuildTool.Mode.Pieces); await Frames(3);
					void K(Key k) => ui._UnhandledKeyInput(new InputEventKey { Keycode = k, Pressed = true });
					int Rows(float w) { float x = 0; int n = 1; foreach (var c in ui.BuildFlow.GetChildren().OfType<Control>()) { float cw = c.GetCombinedMinimumSize().X / ui.S; if (x > 0 && x + cw > w) { n++; x = 0; } x += cw + 4; } return n; }
					string Tags() => string.Join(" ", ui.BuildFlow.FindChildren("Key*", "Label", true, false).OfType<Label>().Select(l => l.Text));
					var tall = ui.BuildFlow.GetChildren().OfType<Button>().Max(x => x.GetCombinedMinimumSize().Y / ui.S);
					string keys = Tags(); int rw = Rows(1100 / 1.3f - 32), rd = Rows(1280 / 1.25f - 32);
					Check(rw <= 2 && rd <= 2 && tall <= 36, $"build bar: {rw} rows in a 1100 px window, {rd} on the Deck, buttons {tall:0} high");
					Check(keys.StartsWith("1 2 3 4 5 6 J X") && keys.Contains("["), $"build bar: the keys are in the buttons ({keys})");
					Builder.SetDir(0); K(Key.Bracketright); bool right = Builder.Dir == 1; K(Key.Bracketleft); float l0 = Builder.Len; K(Key.L); bool longer = Builder.Dir == 0 && Builder.Len == l0 + 10; K(Key.K);
					string s0 = Builder.Slope; K(Key.G); bool slope = Builder.Slope != s0; Builder.SetSlope(s0); K(Key.X); bool rem = Builder.Remove; K(Key.X); K(Key.J); bool br = Builder.Branch; K(Key.J); K(Key.Key3); bool route = Builder.Tool == BuildTool.Mode.Route; K(Key.Key1);
					Check(right && longer && slope && rem && br && route, $"build keys: ] curve {right}, L longer {longer}, G slope {slope}, X remove {rem}, J junction {br}, 3 route {route}");
					Builder.SetDir(0); PadB(JoyButton.DpadRight); await Frames(3); Check(Builder.Dir == 1 && Tags().Contains("Y"), $"build bar: with the pad the D-pad turns the piece and the pad's buttons are shown ({Tags()})");
					Builder.ToggleRemove(); PadB(JoyButton.B); await Frames(3); Check(Builder.Active && !Builder.Remove, "build bar: B on the pad cancels the step first, building stays open");
					Builder.SetDir(0); CloseBuild(); await Frames(2);
				}
				PadB(JoyButton.Start); await Frames(3); bool menu = ui.SheetOpen; bool focus = GetViewport().GuiGetFocusOwner() != null;
				PadB(JoyButton.B); await Frames(3); bool closed = !ui.SheetOpen;
				PadB(JoyButton.Back); await Frames(3); bool build = Builder.Active; PadB(JoyButton.Back); await Frames(3); bool unbuilt = !Builder.Active;
				var t0p = Cam.Target; Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 1, Device = 0 }); await Frames(20);
				Input.ParseInputEvent(new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 0, Device = 0 }); float moved = new Vector2(Cam.Target.X - t0p.X, Cam.Target.Z - t0p.Z).Length();
				Clock.Speed = sp0; Pad.Active = false;
				Check(menu && focus && closed && build && unbuilt && moved > 1, $"pad: Start opens the menu (focus {focus}), B closes it {closed}, View opens and closes building {build}/{unbuilt}, the left stick panned {moved:0} m");
			}
			}
			if (Want("dev")) {
			// the developer tools (on the Mac): a problem marked in the middle of the screen makes a report with the game, the spot and a note
			if (Dev != null)
			{
				Cam.Target = new Vector3(World.T.W / 2, World.T.SampleH(World.T.W / 2, World.T.W / 2), World.T.W / 2); Cam.Dist = 120; Cam.Pitch = 0.6f; await Frames(3);
				var vs = GetViewport().GetVisibleRect().Size; string rd = Dev.ScriptedMark(vs / 2, "self-test mark");
				var mk = FileAccess.GetFileAsString(rd + "/mark.json"); bool ok = FileAccess.FileExists(rd + "/save.json") && FileAccess.FileExists(rd + "/note.md") && mk.Contains("self-test mark") && !mk.Contains("\"point\": null");
				Check(ok, $"dev tools: a marked problem makes a report ({rd.Split('/').Last()})");
				if (ok) { foreach (var f in DirAccess.GetFilesAt(rd)) DirAccess.RemoveAbsolute(rd + "/" + f); DirAccess.RemoveAbsolute(rd); }
			}
			}
			await Frames(5);
			GD.Print(fails == 0 ? "SELFTEST OK" : $"SELFTEST FAILED: {fails} checks");
			Quit(fails == 0 ? 0 : 1);
		}
		catch (Exception e) { GD.PrintErr("SELFTEST FAILED: " + e); Quit(1); }
	}
}
