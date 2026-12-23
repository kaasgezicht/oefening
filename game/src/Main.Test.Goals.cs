using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step I5, the goals: the scenario --build=goals (--view=hud|page|reached) and the self-test "goals".
public partial class Main
{
	async System.Threading.Tasks.Task GoalsScene()
	{
		var view = OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--view="))?[7..] ?? "hud"; CloseBuild(); MapLines(2); World.Fires?.List.Clear(); World.Goals.Switch(true); World.Money.Cash = 184250; ui.Visible = true; ui.ShowHud(true); Clock.Speed = 1;
		World.Ledger.Add("train:1", "Train 1", "train", "pax", view == "hud" ? 64 : 120); if (view == "page") { World.Ledger.Add("boat", "Fishing boat", "boat", "fish", 320); for (int i = 0; i < 30; i++) World.Goals.Step(1); World.Ledger.Add("train:1", "Train 1", "train", "cargo", 21); World.Ledger.Add("plane:stag", "Staggerwing", "plane", "km", 6.4); }
		var v = World.Villages.List[0]; Cam.Goal = null; Cam.Target = new Vector3(v.X, World.T.SampleH(v.X, v.Z), v.Z); Cam.Dist = 420; Cam.Pitch = 0.5f; await Frames(20); if (view == "page") ui.ShowCompany("goals"); if (view == "reached") for (int i = 0; i < 3; i++) World.Goals.Step(1); await Frames(10); Log.Info($"goals: {string.Join(", ", World.Goals.Active.Select(g => g.Name))}; pill \"{ui.GoalPill.Text}\"");
	}

	async System.Threading.Tasks.Task TestGoals(Action<bool, string> Check)
	{
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, guide0 = Guide, pad0 = Pad.Active; int speed0 = Clock.Speed; string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); var TR = World.Trains; var N = World.Net; var FI = World.Fishing; var cam0 = (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw); var V = World.Villages.List; var G = World.Goals; var M = World.Money; var LG = World.Ledger;
		win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; Settings.D.PayCoin = true; Clock.Speed = 0; Guide = false; Pad.Active = false; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet();
		var mon0 = (M.Cash, M.Loan, M.IncToday, M.ExpToday, M.Free, M.Recent.ToList()); var msg0 = ui.Messages.ToList(); var books0 = LG.Books.ToList(); LG.Books.Clear(); var had = TR.List.ToList(); var st0 = N.Stations.ToList(); TR.List.Clear(); N.Stations.Clear(); var sites0 = World.Farms.Sites.ToList(); World.Farms.Sites.Clear(); var strips0 = World.Air.List.ToList(); World.Air.List.Clear();
		var log0 = FI?.Log1; var known0 = FI?.Known.ToList(); if (FI != null) { FI.Log1 = new(); FI.Known.Clear(); } var lv0 = V.Select(v => (v.Level, v.Gp, v.Trans)).ToList(); foreach (var v in V) (v.Level, v.Gp, v.Trans) = (0, 0, 0); var saved0 = G.Save(); var undoLine = LineForTest(); var segs = N.Segs.ToList(); M.Free = false; M.Cash = 100000; M.Baseline(N, TR);
		async System.Threading.Tasks.Task Until(Func<bool> ok) { ulong t0 = Time.GetTicksMsec(); while (!ok() && Time.GetTicksMsec() - t0 < 3000) await Frames(1); }   // (the pill looks twice a second)
		void Reset() { G.Load(new Goals.Saved { On = false }); G.Switch(true); } void Seconds(int n) { for (int i = 0; i < n; i++) G.Step(1); }
		var line = N.Segs.OrderByDescending(q => q.L).First(); Station Put(Seg s, float t, bool town = false) { var st = new Station { Seg = s.Id, T = t, Len = 44, Town = town, Id = 880000 + N.Stations.Count, Name = "T" + N.Stations.Count }; N.Stations.Add(st); return st; }

		// how the game itself brings each one about: its own code, or where that takes long, its own numbers
		var hb = World.Coast?.H.FirstOrDefault(); int fk = 0; void Sell(float kg, string fish = null) { var s = new Fishing.BoatState(); FI.Put(s, fish ?? Fishing.Kinds[fk++ % Fishing.Kinds.Length].name, kg, 25); FI.SellAt(hb, s); }
		void Book(string kind, string k, double v) => LG.Add(kind + ":t", "test", kind, k, v);
		void Ride() { var a = Put(line, line.L * 0.3f); a.Id = 881000; var fw = N.Advance(line, a.T, 1, 260); if (fw.blocked) fw = N.Advance(line, a.T, 1, -200); var b = Put(fw.seg, fw.t); b.Id = 881001; var tr = TR.AddAt(a, 2, null, out _); for (int i = 0; i < 6000 && LG.Books.Values.Sum(q => q.Tot.GetValueOrDefault("pax")) == 0; i++) { TR.Waiting[a.Id] = 40; TR.Waiting[b.Id] = 40; TR.Step(0.1); } }
		void Crates() { var A = World.Air; if (A.List.Count < 2) foreach (var v in V.Take(2)) A.List.Add(new Air.Strip { X = v.X, Z = v.Z, N = A.List.Count + 1, V = v }); }
		var ways = new Dictionary<string, Action>
		{
			["rail-first"] = () => { Ride(); if (LG.Books.Values.Sum(q => q.Tot.GetValueOrDefault("pax")) > 0) Book("train", "pax", 100); }, ["rail-three"] = () => { while (TR.List.Count < 3) TR.List.Add(new Train { Id = 9100 + TR.List.Count, Name = "x", Head = new TPos { Sid = line.Id, T = 20 }, Veh = new() { Veh.Loco01() } }); }, ["rail-goods"] = () => Book("train", "cargo", 50), ["rail-long"] = () => N.Segs.Add(new Seg { Id = 990001, A = 990001, B = 990002, L = 15000 }), ["rail-grand"] = () => Put(line, 60, true), ["rail-many"] = () => Book("train", "pax", 5000),
			["village-three"] = () => { foreach (var v in V.Take(3)) { var s = new Seg { Id = 991000 + v.Id, X0 = v.X, Z0 = v.Z, L = 100, A = 992000 + v.Id * 2, B = 992001 + v.Id * 2 }; N.Segs.Add(s); Put(s, 10); } }, ["village-saw"] = () => World.Farms.Sites.Add(new Farms.Site { Kind = "sawmill", V = V[0] }), ["village-farm"] = () => World.Farms.Sites.Add(new Farms.Site { Kind = "farm", V = V[0] }), ["village-grow"] = () => V[0].Level = 1, ["village-town"] = () => V[0].Level = 2, ["village-isles"] = () => { foreach (var v in V) v.Level = 2; },
			["sea-first"] = () => Sell(220), ["sea-kinds"] = () => { for (int i = 0; i < 3; i++) Sell(20); }, ["sea-order"] = () => { for (int i = 0; i < 40 && FI.Log1.Orders == 0; i++) { var m = FI.MarketOf(hb); m.O = new Fishing.Wish { Fish = Fishing.Kinds[0].name, Kg = 50, Until = 1e9 }; Sell(60, Fishing.Kinds[0].name); } }, ["sea-wreck"] = () => FI.Known.Add(FI.G.First(FI.IsWreck)), ["sea-trip"] = () => { for (int i = 0; i < 12 && FI.Log1.BestTrip < 15000; i++) Sell(600); }, ["sea-many"] = () => { for (int i = 0; i < 12; i++) Sell(900); },
			["air-look"] = () => Book("plane", "km", 10), ["air-strips"] = Crates, ["air-cargo"] = () => Book("plane", "cargo", 24), ["air-life"] = () => { World.Rescue.M = new Rescue.Mission { Type = "hiker", Place = "x", Need = 1, Pay = 1 }; World.Rescue.Complete("Test."); }, ["air-fire"] = () => World.Fires.Finish(new Fires.Fire { Place = "x" }, true), ["air-lives"] = () => { for (int i = 0; i < 5; i++) { World.Rescue.M = new Rescue.Mission { Type = "sea", Place = "x", Need = 2, Pay = 1 }; World.Rescue.Complete("Test."); } },
		};
		{
			Reset(); var bad = new List<string>(); var order = new List<string>(); double sum = 0; int paid = 0; Action<Goals.Goal> on = g => { order.Add(g.Id); paid++; }; G.Reached += on; string first = string.Join(" ", G.Now); bool groups = G.Active.Select(g => g.Group).Distinct().Count() == 3; int can = G.All.Count(g => g.Can());
			for (int step = 0; step < 40 && G.Now.Count > 0; step++)
			{
				var g = G.Active.First(); int n0 = paid; Seconds(8); if (paid > n0) continue;   // (reached on the way with another)
				if (!ways.TryGetValue(g.Id, out var way)) { bad.Add(g.Id + ": no way"); break; } way(); double c0 = M.Cash; n0 = paid; for (int i = 0; i < 40 && !G.Done.Contains(g.Id); i++) Seconds(1); double got = M.Cash - c0; double due = order.Skip(n0).Sum(id => G.Of(id).Pay);
				if (!G.Done.Contains(g.Id)) { bad.Add($"{g.Id} not reached ({g.Now():0.#} of {g.Need():0.#})"); G.PutAway(g.Id); } else if (Math.Abs(got - due) > 0.5) bad.Add($"{g.Id} paid {got}"); sum += got;
			}
			double end = M.Cash; Seconds(60); G.Load(System.Text.Json.JsonSerializer.Deserialize<Goals.Saved>(System.Text.Json.JsonSerializer.Serialize(G.Save(), Saves.Opt), Saves.Opt)); Seconds(60); G.Switch(false); G.Switch(true); Seconds(60); bool once = M.Cash == end && order.Count == order.Distinct().Count(); G.Reached -= on;
			Check(bad.Count == 0 && groups && once && G.All.Count == 24 && order.Count == can && ways.Count == 24, $"goals: from {first} on, {order.Count} of {can} (of {G.All.Count}) reached with the game's own counts, each paid once {once}{(bad.Count > 0 ? ": BAD " + string.Join("; ", bad) : "")}");
		}
		// two at once: one at a time, five seconds apart; an old save has none; switched on there, what was reached before pays nothing
		{
			LG.Books.Clear(); foreach (var v in V) v.Level = 0; if (FI != null) { FI.Log1 = new(); FI.Known.Clear(); } World.Farms.Sites.Clear(); World.Air.List.Clear(); N.Segs = segs.ToList(); TR.List.Clear(); N.Stations.Clear(); Reset(); double c = M.Cash; Book("train", "pax", 100); Book("boat", "fish", 200); Book("plane", "km", 10); int at = 0; var secs = new List<int>(); Action<Goals.Goal> on = _ => secs.Add(at); G.Reached += on; for (; at < 20; at++) Seconds(1); G.Reached -= on; bool apart = secs.Count >= 2 && secs.Zip(secs.Skip(1)).All(q => q.Second - q.First >= 5);
			var d = Capture(); bool inSave = d.Goals?.On == true && d.Goals.Done.Count == secs.Count; string js = Saves.ToJson(d); var old = System.Text.Json.Nodes.JsonNode.Parse(js).AsObject(); old.Remove("Goals"); var od = Saves.FromJson(old.ToJsonString()); G.Load(od.Goals); c = M.Cash; Seconds(30); bool none = od.Goals == null && !G.On && G.Now.Count == 0 && M.Cash == c && G.Save() == null; await Until(() => !ui.GoalPill.Visible); none &= !ui.GoalPill.Visible;
			ui.ShowCompany("goals"); await Frames(3); var sw = ui.SheetNode.FindChildren("*", "CheckButton", true, false).OfType<CheckButton>().First(q => q.Text == "Goals"); sw.ButtonPressed = true; await Frames(3); Seconds(30); bool free = G.On && G.Done.Contains("rail-first") && !G.Now.Contains("rail-first") && G.Now.Count == 3 && M.Cash == c; ui.CloseSheet();
			Check(apart && inSave && none && free, $"goals: two at once come {string.Join(", ", secs)} s after each other {apart}; kept in the save {inSave}; an old save has none {none}; switched on there, what was reached before counts without pay {free}");
		}
		// a new player: the first steps end, the pill shows the nearest goal, a click tells what to do, its button helps, it is reached, seen and heard
		{
			LG.Books.Clear(); Reset(); var said = new List<string>(); await Until(() => ui.GoalPill.Visible); Guide = true; await Until(() => !ui.GoalPill.Visible); bool waits = !ui.GoalPill.Visible; Guide = false; await Until(() => ui.GoalPill.Visible); bool pill = ui.GoalPill.Visible && ui.GoalPill.Text.Contains("%"); string words = ui.GoalPill.Text; ui.GoalPill.EmitSignal(BaseButton.SignalName.Pressed); await Frames(4);
			List<Button> Bt() => ui.SheetNode?.FindChildren("*", "Button", true, false).OfType<Button>().ToList() ?? new(); Button Q(string t) => Bt().FirstOrDefault(b => b.Text == t && b.IsVisibleInTree()); bool page = ui.SheetTab == "goals" && Bt().Count(b => b.Text == "Not this one") == 3; string text = string.Join("|", ui.SheetNode.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text)); bool plain = !text.Contains('{') && G.Active.All(g => text.Contains(g.Name) && text.Contains(Ui.Fill(g.How)));
			var helpBad = new List<string>(); foreach (var g in G.All) { if (Ui.Fill(g.How).Contains('{') || g.How.Length > 150) helpBad.Add(g.Id); } foreach (var (id, w, ok) in new (string, string, Func<bool>)[] { ("rail-first", "Trains", () => ui.SheetTitle == "Trains"), ("rail-long", "Build", () => Builder.Active), ("air-look", "Vehicles", () => ui.SheetTitle == "Vehicles"), ("village-saw", "Map", () => ui.MapNow != null) }) { G.Load(new Goals.Saved { On = true, Now = new() { id }, Away = G.All.Where(g => g.Id != id).Select(g => g.Id).ToList() }); ui.ShowCompany("goals"); await Frames(3); var b = Q(w); b?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); if (b == null || !ok()) helpBad.Add(w); CloseBuild(); ui.CloseSheet(); }
			Reset(); ui.ShowCompany("goals"); await Frames(3); string gone = G.Now[0]; Q("Not this one").EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); bool away = !G.Now.Contains(gone) && G.Now.Count == 3; Bt().First(b => b.Text.StartsWith("Bring back")).EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); away &= G.Away.Count == 0; ui.CloseSheet();
			Reset(); int coins = ui.GoalCoins, m0 = ui.Messages.Count; Clock.Speed = 1; Book("train", "pax", 100); for (int i = 0; i < 400 && !G.Done.Contains("rail-first"); i++) await Frames(1); Clock.Speed = 0; await Frames(2); bool sign = G.Done.Contains("rail-first") && ui.Messages.Any(q => q.what.Contains("Goal reached: 100 passengers")) && ui.GoalCoins == coins + 1; ui.CloseSheet();
			// with the controller: D-pad up, RB to Goals, the switch and buttons are walked by the sheets test
			Pad.Active = true; var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First(); ui.ShowCompany("overview"); ui.CloseSheet(); pd.Press(JoyButton.DpadUp); await Frames(3); pd.Press(JoyButton.RightShoulder); await Frames(3); bool pad = ui.SheetTab == "goals" && GetViewport().GuiGetFocusOwner() != null; ui.CloseSheet(); Pad.Active = false;
			Check(waits && pill && page && plain && helpBad.Count == 0 && away && sign && pad, $"goals: hidden during the first steps {waits}, then \"{words}\" {pill}; a click opens them {page}, in plain words {plain}, each with a button that helps {(helpBad.Count == 0 ? "True" : "NOT " + string.Join(", ", helpBad))}; put away and back {away}; reached: a line, the money and a coin {sign}; by pad {pad}");
		}
		TR.List.Clear(); N.Stations.Clear(); N.Segs = segs.ToList(); undoLine(); N.Stations.AddRange(st0); N.ClearRouting(); TR.List.AddRange(had); World.Farms.Sites.Clear(); World.Farms.Sites.AddRange(sites0); World.Air.List.Clear(); World.Air.List.AddRange(strips0); World.Rescue.Offers.Clear();
		if (FI != null) { FI.Log1 = log0; FI.Known.Clear(); foreach (var g in known0) FI.Known.Add(g); FI.Markets.Clear(); } for (int i = 0; i < V.Count; i++) (V[i].Level, V[i].Gp, V[i].Trans) = lv0[i]; LG.Books.Clear(); foreach (var (k, b) in books0) LG.Books[k] = b; G.Load(saved0); ui.Messages.Clear(); ui.Messages.AddRange(msg0);
		(M.Cash, M.Loan, M.IncToday, M.ExpToday, M.Free) = (mon0.Cash, mon0.Loan, mon0.IncToday, mon0.ExpToday, mon0.Free); M.Recent.Clear(); M.Recent.AddRange(mon0.Item6); M.Baseline(N, TR); Settings.D = Settings.Parse(set0); win.Size = size0; Guide = guide0; Pad.Active = pad0; Clock.Speed = speed0; (Cam.Target, Cam.Dist, Cam.Pitch, Cam.Yaw) = cam0; Cam.Follow = null; Cam.Goal = null; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
