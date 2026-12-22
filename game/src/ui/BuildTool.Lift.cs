using System;
using System.Linq;
using Godot;

namespace Trein;

// Raising and lowering a gold ring or a junction (the web's regrade): PgUp / PgDn (Shift: five times as far), D-pad ▲▼ with the
// crosshair on it, or the bar's buttons. The new line is shown first, with its grades; Enter / X builds it, Esc / B leaves it as it is.
public partial class BuildTool
{
	public const float LiftStep = 0.5f;
	public TrackNet.LiftPlan Lift;   // what is on screen (null: nothing is being raised)
	double liftHeld;

	/// the ring or junction that ▲▼ would move: the one being moved, the one pointed at, or the end the next piece starts from
	public TNode LiftTarget()
	{
		if (Lift != null) return Lift.Node; if (!Active || Remove || Branch || Busy || stroke != null || Tool == Mode.Station || RtA != null || ParA != null || Plan != null && Tool != Mode.Pieces) return null;
		if (ghost.Hover != null) return ghost.Hover;
		var sp = Pad.Active ? GetViewport().GetVisibleRect().Size / 2 : mouseAt; var h = sp.X < 0 ? null : Pick(sp);
		if (h != null) { TNode best = null; float bd = 30 * S; foreach (var n in Net.Junctions()) { var w = new Vector3(n.X, n.Y, n.Z); if (Cam.Behind(w)) continue; float d = Cam.Unproject(w).DistanceTo(sp); if (d < bd) { bd = d; best = n; } } if (best != null) return best; }
		return Tool == Mode.Pieces ? Cur?.Node : null;
	}

	/// one step up or down (0: only choose it). False: nothing here to raise
	public bool LiftBy(TNode n, float dy)
	{
		if (n == null || !Net.Nodes.Contains(n)) return false;
		dy = Math.Clamp((Lift?.Node == n ? Lift.Dy : 0) + dy, -40, 40); if (MathF.Abs(dy) < 0.01f) dy = 0;
		Lift = Net.PlanLift(n, dy);
		if (Lift.Ok && dy != 0) foreach (var (o, _) in Lift.Change) if (main.World.Trains?.On(o.Id) is { } tr) { Lift.Ok = false; Lift.Msg = $"{tr.Name} is on the stretch that changes: move it first"; break; }
		if (Lift.Shape != null) Lift.Shape.Ok = Lift.Ok;
		string keys = Keymap.T("build.lift") + (Pad.Active ? "" : " (Shift: more)");
		Info = dy == 0 ? $"{keys} raises or lowers this {LiftName(n)}." : !Lift.Ok ? Lift.Msg + "." : $"{(dy > 0 ? "Raised" : "Lowered")} {MathF.Abs(dy):0.0} m: {Lift.Msg}. {(Keymap.Tag("build.ok"))} builds it, {(Keymap.Tag("build.cancel"))} leaves it as it is.";
		Show(); return true;
	}
	string LiftName(TNode n) => Net.Links(n.Id) > 1 ? "junction" : "track end";

	public string LiftLabel()
	{
		if (Lift == null) return ""; if (Lift.Dy == 0) return $"▲▼ raise or lower this {LiftName(Lift.Node)}"; string way = $"{(Lift.Dy > 0 ? "▲" : "▼")} {MathF.Abs(Lift.Dy):0.0} m";
		if (!Lift.Ok) return $"{way}: not possible\n{Lift.Msg}";
		var M = main.World?.Money; string price = M?.Free == true ? "Free" : Lift.Cost > 1 ? $"€ {Money.F(Lift.Cost)}" + (M != null && !M.Has(Lift.Cost) ? " (on loan)" : "") : "no extra cost";
		return $"{way} · {price}\n{Lift.Msg.Replace(", ", " · ")}";
	}

	void LiftBuild()
	{
		var l = Lift; if (l.Dy == 0) { LiftStop(); return; }
		LiftBy(l.Node, 0); l = Lift; if (!l.Ok) { Nope("Not possible: " + l.Msg); return; }   // (checked again: a train may have come)
		Net.ApplyLift(l); Fx(s => s.Place); var n = l.Node; Lift = null;
		if (Cur?.Node == n) Cur = BuildStart.Of(n); Refresh();
		Info = $"The {LiftName(n)} is {MathF.Abs(l.Dy):0.0} m {(l.Dy > 0 ? "higher" : "lower")}."; Changed?.Invoke();
	}
	/// leaves the line as it is. False: nothing was being raised
	public bool LiftStop() { if (Lift == null) return false; Lift = null; Refresh(); if (Tool != Mode.Pieces) Hint(); return true; }

	/// the D-pad held: goes on after a moment
	void LiftHold(double dt)
	{
		if (Lift != null && !Net.Nodes.Contains(Lift.Node)) LiftStop();
		int d = Lift == null || !Pad.Active || main.SheetOpen ? 0 : (Input.IsJoyButtonPressed(0, JoyButton.DpadUp) ? 1 : 0) - (Input.IsJoyButtonPressed(0, JoyButton.DpadDown) ? 1 : 0);
		if (d == 0) { liftHeld = 0; return; } liftHeld += dt; if (liftHeld > 0.5) { liftHeld -= 0.1; LiftBy(Lift.Node, d * LiftStep); }
	}
}
