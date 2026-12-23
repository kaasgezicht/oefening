using Godot;
using System;
using System.Linq;

namespace Trein;

// Looking under water (plan step SUB1): U, X on the pad, or the small button that appears when the view is close over the sea. Down there a line at
// the bottom says how deep you are and how to swim, with the button up; Esc or B come up too. Time goes on, nothing can happen to you.
public partial class Ui
{
	Button divePill; PanelContainer underBar; Label underText; double underT; public Button DivePill => divePill; public string UnderSays => underBar?.Visible == true ? underText.Text : null;
	public Button UpButton => underBar?.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault();

	void MakeUnder(Container col)
	{
		var r = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; col.AddChild(r); divePill = Btn("", () => ToggleUnder(), small: true, wrap: false); divePill.AddThemeStyleboxOverride("normal", Box(new Color(0.72f, 0.90f, 0.94f, 0.9f), 20, 12)); divePill.FocusMode = Control.FocusModeEnum.None; divePill.Visible = false; r.AddChild(divePill);
		underBar = new PanelContainer { Visible = false }; underBar.AddThemeStyleboxOverride("panel", Box(new Color(0.03f, 0.13f, 0.18f, 0.72f), 18, 14, 8)); underBar.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); underBar.GrowHorizontal = Control.GrowDirection.Both; underBar.GrowVertical = Control.GrowDirection.Begin; underBar.OffsetTop = underBar.OffsetBottom = -14 * S; hud.AddChild(underBar);
		var h = new HBoxContainer(); h.AddThemeConstantOverride("separation", (int)(14 * S)); underBar.AddChild(h); underText = Lbl("", 14); underText.AutowrapMode = TextServer.AutowrapMode.Off; underText.VerticalAlignment = VerticalAlignment.Center; h.AddChild(underText); var up = Btn("Come up", () => ToggleUnder(), small: true, wrap: false); up.FocusMode = Control.FocusModeEnum.None; h.AddChild(up); underT = 0;
	}

	/// down, or up again. False: not now (at the wheel, in a cab, building goes on)
	public bool ToggleUnder()
	{
		var C = main.Cam; if (C.Under) { C.ComeUp(); underT = 0; return true; } if (!main.InGame || Steering || InCab || main.World?.T == null) return false;
		if (main.Builder?.Active == true) { Toast("Close building first, then look under water"); return true; }   // (never throws a drawn line away)
		if (main.World.T.Sea == null) { Toast("There is no sea in this world"); return true; }
		if (card != null) DismissCard(); if (!C.Dive()) Toast("Move the view over the sea first"); underT = 0; return true;
	}
	static readonly string[] ZoneSays = { "the shelf", "the slope", "the basin", "a trench" };
	void UnderTick(double dt)
	{
		if (divePill == null || !IsInstanceValid(divePill) || (underT -= dt) > 0) return; underT = 0.25; var C = main.Cam; bool on = C.Under;
		if (on && (Steering || InCab || main.Builder?.Active == true)) { C.ComeUp(); on = false; }
		if (underBar.Visible != on) underBar.Visible = on;
		if (on)
		{
			float bed = C.Bed(C.Eye.X, C.Eye.Z), sea = main.World.Coast.Level; bool p = Pad.Active; string k(string id) => p ? Keymap.Of(id).Pads : Keymap.Of(id).Keys;
			underText.Text = $"{Math.Max(0, sea - C.Eye.Y):0} m deep · {ZoneSays[WorldGen.Zone(sea - bed)]}, {sea - bed:0} m · {k("dive.swim")} swim · {k("dive.rise")} up, down"; UpButton.Text = "Come up  " + k("map.under");
		}
		bool show = !on && main.InGame && !Steering && !InCab && !main.Guide && main.Builder?.Active != true && main.World?.T?.Sea != null && C.Dist < 320 && C.Sea?.Invoke(C.Target.X, C.Target.Z) is float s && s - C.Bed(C.Target.X, C.Target.Z) > CameraRig.SwimMin;
		if (divePill.Visible != show) divePill.Visible = show; if (show) divePill.Text = "Look under water  " + (Pad.Active ? Keymap.Of("map.under").Pads : Keymap.Of("map.under").Keys);
	}
}
