using Godot;
using System.Linq;

namespace Trein;

// The depot's sheet (plan step 13F): once one stands, this is where trains are bought. Until then they are bought at a station or on the line, as before
public partial class Ui
{
	/// the depot nearest a place (null: there is none)
	public Station DepotFor(Vector3 at) { var N = main.World.Net; return N.Depots.OrderBy(d => N.StationFrame(d) is { } f ? new Vector2(f.Origin.X - at.X, f.Origin.Z - at.Z).Length() : 1e9f).FirstOrDefault(); }

	/// to the depot (null: the nearest it can get to), or back to its orders
	void SendTrain(Train t, Station dp)
	{
		var T = main.World.Trains; if (t.Shop != 0) { T.CallBack(t); Toast($"{t.Name} goes on with its orders"); return; }
		if (T.SendToDepot(t, dp) is { } why) Toast(why); else Toast(T.ToShop(t) is { } to ? $"{t.Name} goes to {to.Name}" : $"{t.Name} goes to the shed when it is free");
	}

	public void ShowDepot(Station dp)
	{
		var W = main.World; var T = W.Trains; void Again() => ShowDepot(dp); var pt = W.Net.StationFrame(dp) is { } fr ? fr * new Vector3(0, 3, 4) : Vector3.Zero; var page = Sheet(dp.Name, wide: 900); sheetStation = dp; live.Clear(); var (b, a) = Cols(page);   // (b, the new train, comes first: that is what one is here for, and where the pad begins)
		// the trains there are
		a.AddChild(Text("Your trains", 15, true)); if (T.List.Count == 0) a.AddChild(Text("None yet: buy the first one here.", 13));
		Paged(a, "dtrains", T.List.ToList(), 5, t =>
		{
			var r = new HBoxContainer(); a.AddChild(r); var c = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; c.AddThemeConstantOverride("separation", 0); r.AddChild(c);
			c.AddChild(Text($"{t.Name}: {Consist(t)}", 14)); var w = Text("", 13); c.AddChild(w);
			live.Add(() => w.Text = (Trains.EngineWear ? $"Engine {Trains.WearWords(t.Wear)} ({t.Wear * 100:0} %) · " : "") + (t.Shop == dp.Id && T.ToShop(t) == null ? "next for the shed" : t.Status));
			if (Trains.EngineWear) r.AddChild(Btn(t.Shop != 0 ? "Call back" : $"Service (€ {Money.F(Trains.ServiceCost(t))})", () => { SendTrain(t, dp); Again(); }, small: true, wrap: false)); r.AddChild(Btn("Show", () => { CloseSheet(); SelectTrain(t); }, small: true, wrap: false));
		}, Again);
		var D = Settings.D; a.AddChild(Check("Engines wear and are made as new here", D.EngineWear, v => { D.EngineWear = v; Trains.EngineWear = v; Settings.Save(); Again(); }));
		if (D.EngineWear) a.AddChild(Check("Worn trains come by themselves", D.DepotAuto, v => { D.DepotAuto = v; Trains.DepotAuto = v; Settings.Save(); }));
		{
			var r = Flow(a);
			r.AddChild(Btn("Show the depot", () => { CloseSheet(); if (InCab) LeaveCab(); CloseCard(); main.Cam.Follow = null; main.Cam.Target = pt; main.Cam.Dist = 80; }, small: true, wrap: false));
			r.AddChild(Btn("Name", () => ShowName("Name of this depot", dp.Name, s => T.Rename(dp, s), null, Again), small: true, wrap: false));
		}
		// a new one
		b.AddChild(Text("A new train", 15, true)); b.AddChild(Text("It starts here and drives itself. A long train sticks out of the shed: that is fine.", 13));
		NewTrain(b, Again, (n, cars) => { var tr = T.AddAtDepot(dp, n, cars, out var why, newLoco); if (tr == null) Toast(why); return tr; });
		LiveTick();
	}
}
