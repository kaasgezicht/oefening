using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The map (plan step I4): M, R3, the button in the bar. It fills the screen, so the 3D view is not drawn meanwhile; the world goes on
// (only an aircraft waits in the air). A click says what something is, again (or X, G) goes there; at the wheel it becomes the objective of the
// compass. Layers by their buttons, 1 to 7, or LB RB and Y. The drawing: MapView.cs.
public partial class Ui
{
	double mapSoon; MapView map; readonly HashSet<string> mapOff = new(); float mapK; Mark mapMark; int mapHold = -1, chip; bool map3D; Control mapInfo, mapBar; readonly List<Button> chips = new(); Label mapClock;
	public MapView MapNow => map != null && IsInstanceValid(map) && sheet != null ? map : null; public Control MapInfo => mapInfo != null && IsInstanceValid(mapInfo) && !mapInfo.IsQueuedForDeletion() ? mapInfo : null; public Mark MapMark => mapMark;

	public bool ShowMap()
	{
		var W = main.World; if (!main.InGame || W?.T == null) return false; CloseSheet(); sheetTitle = "Map";
		sheet = new Control(); sheet.SetAnchorsPreset(Control.LayoutPreset.FullRect); root.AddChild(sheet); sheetBack = CloseMap; root.MoveChild(toast, -1);
		if (!GetViewport().Disable3D) { map3D = true; GetViewport().Disable3D = true; }
		if ((W.Plane?.On == true || W.Sub?.On == true) && main.Clock.Speed > 0) { mapHold = main.Clock.Speed; main.Clock.Speed = 0; }
		var at = W.Plane?.On == true ? new Vector2(W.Plane.P.X, W.Plane.P.Z) : W.Fishing?.Drv is { } b ? new Vector2(b.X, b.Z) : W.Sub is { On: true } sm ? new Vector2(sm.X, sm.Z) : new Vector2(main.Cam.Target.X, main.Cam.Target.Z); var vp = GetViewport().GetVisibleRect().Size;
		map = new MapView { Main = main, S = S, Off = mapOff, C = at, K = mapK > 0 ? mapK : vp.X / Math.Min(W.T.W * 1.4f, 9000), Picked = MapPicked, Go = MapGo, Covered = () => new[] { mapBar, MapInfo, ordersTr != null ? card : null }.Where(c => c != null && IsInstanceValid(c)).Select(c => c.GetGlobalRect()).ToList() };
		sheet.AddChild(map); map.Size = vp; map.Show(at, map.K); mapInfo = null;

		var bar = new PanelContainer(); bar.AddThemeStyleboxOverride("panel", Box(new Color(0.96f, 0.94f, 0.88f, 0.95f), 12, 10, 6)); mapBar = bar; sheet.AddChild(bar); bar.Position = new Vector2(10 * S, 8 * S) + SafeInsets().Position;
		var row = new HFlowContainer { CustomMinimumSize = new Vector2(Math.Min(vp.X - 40 * S, 900 * S), 0) }; row.AddThemeConstantOverride("h_separation", (int)(6 * S)); row.AddThemeConstantOverride("v_separation", (int)(4 * S)); bar.AddChild(row);
		Button B(string t, Action a, bool first = false, string key = null) { var x = Btn(t, a, small: true, wrap: false); SlimButton(x, first, key); x.FocusMode = Control.FocusModeEnum.None; row.AddChild(x); return x; }
		mapClock = Val("", 13); mapClock.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; mapClock.CustomMinimumSize = new Vector2(96 * S, 0); row.AddChild(mapClock); chips.Clear(); chip = 0;
		for (int i = 0; i < MapView.Layers.Length; i++) { int k = i; var x = B(MapView.Layers[i].name, () => MapLayer(k)); x.TooltipText = $"Show or hide ({i + 1})" + (MapView.Layers[i].id == "weather" ? ": rain, snow and storms on their way (with travelling weather)" : ""); x.Visible = ordersTr == null; chips.Add(x); }
		B("−", () => map.Zoom(1 / 1.6f, map.Size / 2)); B("+", () => map.Zoom(1.6f, map.Size / 2)); B("Whole world", () => MapKey(Key.H), false, Pad.Active ? null : "H"); B("Here", () => MapKey(Key.C), false, Pad.Active ? null : "C"); B("Close", CloseMap, true, Pad.Active ? "B" : "M");
		Chips(); MapTick(); if (ordersTr != null) { OrdersPanel(); MapStops(); } return true;
	}

	/// the map put away; while a train's stops are chosen: back to their list in the world
	void CloseMap() { CloseSheet(); if (ordersTr != null) OrdersPanel(); }
	/// all the stations its train can reach in view, left of the list
	void MapStops()
	{
		var P = Homes.Where(s => Reach(ordersTr, s) || ordersTr.Orders.Contains(s.Id)).DefaultIfEmpty(Homes.FirstOrDefault()).Where(s => s != null).Select(AtStop).ToList(); if (ordersTr.Pose.Length > 0) P.Add(ordersTr.Pose[0].Origin); if (P.Count == 0) return; var vp = GetViewport().GetVisibleRect().Size;
		float x0 = P.Min(p => p.X), x1 = P.Max(p => p.X), z0 = P.Min(p => p.Z), z1 = P.Max(p => p.Z), k = Math.Clamp(Math.Min((vp.X - 540 * S) / Math.Max(1, x1 - x0), (vp.Y - 220 * S) / Math.Max(1, z1 - z0)), map.KMin, 0.6f * S);
		map.Show(new Vector2((x0 + x1) / 2 + 180 * S / k, (z0 + z1) / 2 - 30 * S / k), k); mapStill = map.C;
	}

	/// from CloseSheet: the 3D view is drawn again, a waiting aircraft flies on
	void MapClosed()
	{
		if (map != null && IsInstanceValid(map) && ordersTr == null) mapK = map.KTo; map = null; mapInfo = null; mapBar = null;
		if (map3D) { map3D = false; if (GetViewport() is { } v) v.Disable3D = false; }
		if (mapHold > 0) { if (main.Clock.Speed == 0) main.Clock.Speed = mapHold; mapHold = -1; RefreshSpeed(); }
	}

	void MapTick() { if (MapNow != null && mapClock != null && IsInstanceValid(mapClock)) mapClock.Text = clock.Text; }
	void Chips()
	{
		for (int i = 0; i < chips.Count; i++)
		{
			bool on = !mapOff.Contains(MapView.Layers[i].id); var x = chips[i]; foreach (var st in new[] { "normal", "hover", "pressed" }) { var bx = Box(on ? new Color(0.99f, 0.82f, 0.45f) : new Color(0.86f, 0.84f, 0.78f), 8, 8, 4); if (Pad.Active && i == chip) { bx.BorderColor = new Color(0.72f, 0.33f, 0.05f); bx.SetBorderWidthAll((int)(3 * S)); } x.AddThemeStyleboxOverride(st, bx); }
			x.AddThemeColorOverride("font_color", on ? new Color(0.16f, 0.14f, 0.12f) : new Color(0.45f, 0.42f, 0.38f));
		}
	}
	void MapLayer(int i) { if (ordersTr != null) return; var id = MapView.Layers[i].id; if (!mapOff.Remove(id)) mapOff.Add(id); chip = i; Chips(); map.Relayer(); }

	/// the map's own keys. False: not one of them
	public bool MapKey(Key k)
	{
		if (MapNow == null) return false; var c = main.Cam.Target;
		switch (k)
		{
			case Key.M: CloseMap(); return true;
			case >= Key.Key1 and <= Key.Key7: MapLayer((int)(k - Key.Key1)); return true;
			case Key.H: map.Show(Vector2.One * main.World.T.W / 2, 0); return true;
			case Key.C: { var P = main.World.Plane; var b = main.World.Fishing?.Drv; map.Show(P?.On == true ? new Vector2(P.P.X, P.P.Z) : main.World.Sub is { On: true } sm ? new Vector2(sm.X, sm.Z) : b != null ? new Vector2(b.X, b.Z) : new Vector2(c.X, c.Z), Math.Max(map.K, map.Size.X / 6000)); return true; }
			case Key.Enter: case Key.KpEnter: map.Click(map.Size / 2); return true;
			case Key.G: if (map.HasSel) MapGo(map.Sel, map.SelAt); else MapGo(null, map.C); return true;
		}
		return false;
	}
	public bool MapPad(JoyButton j)
	{
		if (MapNow == null) return false;
		switch (j)
		{
			case JoyButton.A: return MapKey(Key.Enter);
			case JoyButton.X: return MapKey(Key.G);
			case JoyButton.LeftShoulder: case JoyButton.RightShoulder: chip = (chip + (j == JoyButton.RightShoulder ? 1 : chips.Count - 1)) % chips.Count; Chips(); return true;
			case JoyButton.Y: MapLayer(chip); return true;
			case JoyButton.DpadUp: return MapKey(Key.H);
			case JoyButton.DpadDown: return MapKey(Key.C);
			case JoyButton.RightStick: CloseMap(); return true;
		}
		return false;
	}

	/// what is it, in words
	public (string title, string text) MapWords(MapView.Item i, Vector2 at)
	{
		var W = main.World; var T = W.Trains;
		switch (i?.Ref)
		{
			case Village v: return (v.Name, $"{Villages.Levels[v.Level].name}, {Many(v.Houses.Count(h => !h.Gone && h.Done), "house")}{(W.Net.Stations.Count(s => s.TwinOf == 0 && W.Net.StationFrame(s) is { } f && W.Villages.Nearest(f.Origin.X, f.Origin.Z) == v) is > 0 and var n ? $" · {Many(n, "station")}" : " · no station yet")}");
			case Station { Depot: true } dpt: return (dpt.Name, "Depot · trains are bought here");
			case Station s: return (s.Name, $"Station · {WaitLine(s)}");
			case Train t: return (t.Name, W.Alerts.Of(t)?.Text is { } bad ? bad[(bad.StartsWith(t.Name + " ") ? t.Name.Length + 1 : 0)..] : $"{Consist(t)} · {Line(t)}{(T.Dest(t) is { } d ? $" · to {d.Name}" : "")}");
			case Coast.Harbour h: { var o = W.Fishing?.MarketOf(h).O; return (i.Name, $"{Many(h.Boats.Count, "boat")}{(o != null ? $" · wants {o.Kg:0} kg of {o.Fish}" : "")}"); }
			case Coast.Boat b: return (b == W.Fishing?.Drv ? "Your boat" : "Fishing boat", b == W.Fishing?.Drv ? "You are at the wheel" : "Out for fish");
			case Fishing.Ground: return (i.Name, "Fish gather here; mind your net");
			case Dive.Site ds: return (i.Name, $"{(ds.Open ? Many(ds.Items.Count, "find") + ", " : "")}{main.World.Coast.Level - ds.Y:0} m deep: {(ds.Ferry && ds.Raised != 3 ? $"{(ds.Raised == 0 ? "two royal coaches stand" : "a royal coach stands")} on its deck. Hold still above a roof and fill the air bags" + (main.World.Coast.Level - ds.Y > (TheSub?.MaxDepth ?? 0) + 4 ? "; needs a stronger hull" : "") : ds.Lost ? "fetch it with the submarine" : "go and see with the submarine")}");
			case Air.Strip a: return (i.Name, $"By {a.V?.Name}, {a.X / 1000:0.0} km east, {a.Z / 1000:0.0} km south");
			case Museum mu: return ("Sea museum", $"{mu.Shown.Count} of {Museum.All.Length} finds on show · {VisitLine()}");
			case Coast.Lighthouse: return ("Lighthouse", "It shows the boats the way home");
			case Rescue.Mission m: return (i.Name, Rescue.What(m));
			case Contracts.Job j: return (i.Name, $"{main.World.Coast.Level - (main.World.Contracts.Goal?.Y ?? j.Y):0} m deep. {Contracts.What(j)}");
			case Fires.Fire: return (i.Name, "The woods are burning: the Canadair can put it out");
			case Sub sb: return sb.On ? ("You", $"{(sb.Under ? $"{sb.Depth:0} m deep" : "At the surface")}; the submarine waits while you look") : ("Your submarine", "It waits in the harbour");
			case Plane: return ("You", "The aircraft waits while you look");
		}
		float g = W.T.SampleH(at.X, at.Y, W.T.H); var w = W.T.SampleWater(at.X, at.Y); bool salt = W.T.Sea is { } sea && g < sea;
		if (salt) return ("The sea", $"{W.T.Sea.Value - g:0} m deep"); if (w.presence > 0) return (w.surface - g > 0.8f ? "Water" : "A stream", $"{Math.Max(0, w.surface - (W.T.Sea ?? 0)):0} m up");
		int c = Math.Clamp((int)(at.Y / W.T.cs), 0, W.T.N - 1) * W.T.N + Math.Clamp((int)(at.X / W.T.cs), 0, W.T.N - 1); float wood = W.T.Data != null ? W.T.Data[c * 4 + 3] / 255f : 0, mt = W.T.Mm?[c] ?? 0;
		return (wood > 0.4f ? "Woods" : mt > 0.6f ? "Mountains" : W.T.Sea is { } s2 && g < s2 + 2.5f ? "Beach" : "Meadows", $"{g - (W.T.Sea ?? 0):0} m {(W.T.Sea != null ? "above the sea" : "up")}");
	}

	void MapPicked(MapView.Item i, Vector2 at)
	{
		MapInfo?.QueueFree(); var (title, text) = MapWords(i, at); float w = 330 * S; var p = new PanelContainer { CustomMinimumSize = new Vector2(w, 0) }; p.AddThemeStyleboxOverride("panel", Box(new Color(0.99f, 0.96f, 0.88f, 0.97f), 12, 12, 10)); mapInfo = p; sheet.AddChild(p);
		p.SetAnchorsPreset(Control.LayoutPreset.BottomLeft); p.GrowVertical = Control.GrowDirection.Begin; p.OffsetLeft = 10 * S; p.OffsetBottom = -10 * S; p.OffsetTop = p.OffsetBottom;
		var v = new VBoxContainer(); v.AddThemeConstantOverride("separation", (int)(5 * S)); p.AddChild(v); v.AddChild(Text(title, 16, true)); var t = Text(text, 13); t.CustomMinimumSize = new Vector2(w - 26 * S, 0); v.AddChild(t);
		var r = Flow(v); void B(string s, Action a, bool first = false, string key = null) { var b = Btn(s, a, small: true, wrap: false); SlimButton(b, first, key); b.FocusMode = Control.FocusModeEnum.None; r.AddChild(b); }
		bool own = i?.Ref is Plane || i?.Ref is Sub { On: true } || i?.Ref is Coast.Boat bt && bt == main.World.Fishing?.Drv; if (!own) B(Steering ? "Set as objective" : "Go there", () => MapGo(map.Sel, map.SelAt), true, Pad.Active ? "X" : "G");
		if (i?.Ref is Station st) B(st.Depot ? "Depot" : "Station", () => ShowStation(st)); if (i?.Ref is Village vl) B("Village", () => ShowVillage(vl));
	}

	/// the camera goes there; at the wheel or the stick: the compass leads there
	public void MapGo(MapView.Item i, Vector2 at)
	{
		if (Steering)
		{
			if (i?.Ref is Plane || i?.Ref is Sub { On: true } || i?.Ref is Coast.Boat b && b == main.World.Fishing?.Drv) return;
			mapMark = new Mark { X = at.X, Z = at.Y, Kind = "text", Label = "◎", Name = i != null ? i.Name : MapWords(null, at).title, Col = new Color("ffd27a"), Id = "map" }; CloseSheet(); marks = CompassMarks(); marks.Add(mapMark); SetGoal(mapMark); return;
		}
		CloseSheet(); if (i?.Ref is Train t && main.World.Trains.List.Contains(t)) { SelectTrain(t); return; }
		LookAt(at.X, at.Y, i?.Kind switch { "village" => 320, "station" => 150, "depot" => 100, "boat" => 110, "harbour" => 220, "strip" => 420, "light" => 180, "museum" => 90, "wreck" => 200, "sos" or "fire" => 260, _ => 380 });
	}
	/// the camera looks at a place on the ground, free of whatever it followed
	void LookAt(float x, float z, float dist) { if (InCab) LeaveCab(); CloseCard(); main.Cam.Goal = null; main.Cam.Follow = null; main.Cam.Target = new Vector3(x, main.World.T.LookH(x, z), z); main.Cam.Dist = dist; }
}
