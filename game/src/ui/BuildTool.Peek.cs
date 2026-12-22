using System;
using System.Linq;
using Godot;

namespace Trein;

// Route tool, once the start is chosen: the route to the place you point at, before you choose it. Mouse: it follows after a short
// rest, a click keeps it. Pad (A) and finger: press and hold (the web's filling ring, holdBegin/holdRoute); while A is held the route
// follows the crosshair, letting go keeps it. The search is the ordinary one on a worker; a newer place cancels the older search.
public partial class BuildTool
{
	public const float RestS = 0.35f, HoldS = 0.55f;
	public bool Peek;         // Plan is a preview: not chosen yet
	public bool Hunting;      // a preview is being searched (the last one stays in view meanwhile)
	public bool PeekFailed;   // no route to peekB
	public bool Holding;      // A or a finger is held long enough: the route follows
	Route.End peekB;
	Vector2 mouseAt = new(-1, -1), pressAt; bool pressMoved; double rest; Transform3D camWas; HoldRing ring;

	void PeekStop() { routeRun++; Peek = Hunting = PeekFailed = Holding = false; peekB = null; rest = 0; }
	void MouseAt(Vector2 p)
	{
		if (p.DistanceTo(mouseAt) > 1) { mouseAt = p; rest = 0; }
		if (!Holding && downAt.Count > 0 && p.DistanceTo(pressAt) > 14 * S) pressMoved = true;
	}
	/// the start is still on the map (undo or remove can take it away)
	bool StartStands() => RtA == null || (RtA.Node == null || Net.Nodes.Contains(RtA.Node)) && (RtA.JuncSeg == null || Net.Segs.Contains(RtA.JuncSeg));

	void PeekStep(double delta = -1)
	{
		double dt = delta < 0 ? GetProcessDeltaTime() : delta; float fill = 0; Vector2 at = pressAt;
		if (Tool == Mode.Route && !Remove && !Branch && RtA != null && RtB == null && !Busy && !main.SheetOpen)
		{
			// the camera moved: another place is under the pointer (its slow settling on the ground height does not count)
			var ct = Cam.GlobalTransform; if (ct.Origin.DistanceTo(camWas.Origin) > Cam.Dist * 0.002f || (ct.Basis.Z - camWas.Basis.Z).Length() > 0.002f) { camWas = ct; rest = 0; } else rest += dt;
			bool down = downAt.Count == 1 && !pressMoved; double t = down ? (Time.GetTicksMsec() - downT[downAt.Keys.First()]) / 1000.0 : 0;
			if (down && !Holding) { fill = (float)Math.Clamp((t - 0.12) / (HoldS - 0.12), 0, 1); if (t >= HoldS) { Holding = true; rest = RestS; foreach (var id in Input.GetConnectedJoypads()) Input.StartJoyVibration(id, 0.2f, 0, 0.06f); } }
			bool hover = downAt.Count == 0 && !Pad.Active && mouseAt.X >= 0 && GetViewport().GuiGetHoveredControl() == null;   // over the bar: what is shown stays
			if ((Holding || hover) && rest >= RestS)
			{
				rest = double.NegativeInfinity;   // once for each place
				var sp = Holding ? pressAt : mouseAt; var h = Pick(sp);
				if (h != null)
				{
					var e = EndAt(sp, h.Value);
					if (!StartStands()) { RouteClear(); return; }
					if (new Vector2(e.X - RtA.X, e.Z - RtA.Z).Length() > 25 && !PeekFits(e)) { Search(e, true); Changed?.Invoke(); }
				}
			}
		}
		else Holding = false;
		// the ring: filling while held, turning at the destination while looking
		float spin = -1; if (Hunting && peekB != null) { var w = new Vector3(peekB.X, peekB.Y, peekB.Z); if (!Cam.Behind(w)) { at = Cam.Unproject(w); spin = (float)(Time.GetTicksMsec() / 1000.0 % 1); fill = 0; } }
		if (ring == null && (fill > 0 || spin >= 0)) { var l = new CanvasLayer { Layer = 80 }; AddChild(l); ring = new HoldRing { MouseFilter = Control.MouseFilterEnum.Ignore }; ring.SetAnchorsPreset(Control.LayoutPreset.FullRect); l.AddChild(ring); }
		ring?.Set(at, fill, spin, S);
	}

	/// the preview shown (or being searched) goes to this place
	bool PeekFits(Route.End e)
	{
		if (peekB == null) return false;
		if (e.Node != null || peekB.Node != null) return e.Node == peekB.Node;
		if ((e.JuncSeg != null) != (peekB.JuncSeg != null)) return false;
		return new Vector2(e.X - peekB.X, e.Z - peekB.Z).Length() < Math.Max(3, Cam.Dist * 0.012f);
	}

	/// the previewed destination is the one: its route stays, or comes as soon as it is found
	public void KeepPeek()
	{
		if (peekB == null) return;
		if (PeekFailed) { Nope(null); Show(); return; }
		RtB = peekB; Peek = false;
		if (Hunting) { Plan = null; Busy = true; } else Info = KeptInfo();
		Show();
	}
	void HoldEnd() { Holding = false; if (peekB != null) KeepPeek(); }

	string PeekInfo() => Plan.Msg + (Plan.Ok ? Holding ? ". Let go to keep it." : ". Click to keep it, ✓ builds it." : "");
	string KeptInfo() => Plan.Msg + (Plan.Ok ? ". ✓ builds it, ✕ tries another place." : "");
	string PeekHint() => Pad.Active ? "Put the crosshair on the destination and hold A: the route follows. Let go to keep it." :
		"Point at the destination: another ring to join up, or open ground. Rest the mouse to see the route (touch: hold), click to choose.";

	partial class HoldRing : Control
	{
		Vector2 at; float fill, spin = -1, s = 1; bool on;
		public void Set(Vector2 p, float f, float sp, float sc) { at = p; fill = f; spin = sp; s = sc; bool o = f > 0 || sp >= 0; if (o || on) QueueRedraw(); on = o; }
		public override void _Draw()
		{
			if (!on) return; float r = 26 * s; var gold = new Color("ffc24a");
			DrawArc(at, r, 0, Mathf.Tau, 48, new Color(0.05f, 0.1f, 0.12f, 0.45f), 7 * s, true);
			float a = spin >= 0 ? spin * Mathf.Tau : -Mathf.Pi / 2; DrawArc(at, r, a, a + Mathf.Tau * (spin >= 0 ? 0.28f : fill), 48, gold, 5 * s, true);
		}
	}
}
