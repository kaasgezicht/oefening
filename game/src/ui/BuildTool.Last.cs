using System;
using System.Linq;
using Godot;

namespace Trein;

// Taking up the last piece at a gold ring (the web's demolish): point at a ring and the piece that ends there turns red; Backspace
// (pad: B with the crosshair on the ring) takes it up and the ring moves back one piece, so pressing again takes the next. Without a
// red piece Backspace is Undo and B goes back, as before.
public partial class BuildTool
{
	TNode chain; Vector2 chainAt; Vector3 chainCam;      // the ring the last removal left: it stays the one until the mouse or the stick moves away
	public Seg LastSeg { get; private set; }   // the red piece

	/// the ring pointed at, and its last piece (every frame)
	void LastStep()
	{
		if (chain != null && !Net.Nodes.Contains(chain)) chain = null;
		if (Pad.Active)
		{
			var n = EndHere(GetViewport().GetVisibleRect().Size / 2, 30 * S);
			if (chain != null && Cam.Goal == null && n != chain && new Vector2(Cam.Target.X - chainCam.X, Cam.Target.Z - chainCam.Z).Length() > Cam.Dist * 0.06f) chain = null;   // (while the camera glides after it, it counts as pointed at)
			ghost.Hover = chain ?? n;
		}
		if (ghost.Hover != null && !Net.Nodes.Contains(ghost.Hover)) ghost.Hover = null;
		var seg = ghost.Hover != null && Takes ? Net.LastPiece(ghost.Hover) : null; if (seg?.Pend == true) seg = null;
		if (seg == LastSeg) return;
		LastSeg = seg; ghost.ShowLast(seg, Cam.Dist); Changed?.Invoke();
	}
	/// the tools where a ring means "build on from here"; not while something waits for a yes or no, or a destination is being chosen
	bool Takes => Lift == null && !Branch && !NewLine && !Busy && stroke == null && (Remove && Tool != Mode.Station || Tool == Mode.Pieces || Tool == Mode.Draw && Plan == null || Tool == Mode.Route && RtA == null && Plan == null);
	TNode EndHere(Vector2 sp, float reach) { var n = EndNear(sp); return n != null && Cam.Unproject(new Vector3(n.X, n.Y, n.Z)).DistanceTo(sp) < reach ? n : null; }

	/// where the camera must look to have this ring under the crosshair (a ring on a bridge is well above the ground it looks at)
	public Vector3 CentreOn(TNode n)
	{
		var c = GetViewport().GetVisibleRect().Size / 2; var o = Cam.RayFrom(c); var d = Cam.ProjectRayNormal(c); if (d.Y > -0.05f) return new Vector3(n.X, Cam.Target.Y, n.Z);
		var h = o + d * ((n.Y - o.Y) / d.Y); return new Vector3(Cam.Target.X + n.X - h.X, Cam.Target.Y, Cam.Target.Z + n.Z - h.Z);
	}

	/// what the bar says while a piece is red
	public string LastHint => LastSeg == null ? "" : $"{(Keymap.Tag("build.undo"))} takes up the red piece ({LastSeg.L:0} m{(Net.Stations.Any(q => q.Seg == LastSeg.Id) ? ", with its station" : "")}).";

	/// takes up the red piece. False: there is none
	public bool TakeLast()
	{
		LastStep(); if (LastSeg == null) return false;
		var seg = LastSeg; var end = ghost.Hover;
		if (main.World.Trains?.On(seg.Id) is { } tr) { Nope($"{tr.Name} is on this piece: move it first"); return true; }
		var other = Net.Nodes.Find(n => n.Id == (seg.A == end.Id ? seg.B : seg.A)); int st = Net.Stations.Count(q => q.Seg == seg.Id);
		Net.RemoveSeg(seg.Id); Fx(s => s.Undo);
		if (st > 0) main.Toast($"The station went with it ({(Pad.Active ? "Y" : "Undo")} brings it back)");
		var next = other != null && Net.Nodes.Contains(other) && Net.LastPiece(other) != null ? other : null;
		if (!StartStands()) RouteClear(false);
		if (Cur?.Node != null && Tool != Mode.Pieces && !Net.Nodes.Contains(Cur.Node)) Cur = null;
		if (Tool == Mode.Pieces) Cur = next != null ? BuildStart.Of(next) : null;
		chain = next; chainAt = mouseAt; ghost.Hover = next;
		if (Pad.Active && next != null) Cam.Goal = chainCam = CentreOn(next);   // the crosshair goes along
		Refresh(); if (Tool != Mode.Pieces || Cur == null || Remove) Hint(); LastStep();
		return true;
	}
}
