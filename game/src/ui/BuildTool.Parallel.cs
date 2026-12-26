using System;
using System.Linq;
using Godot;

namespace Trein;

// The Parallel tool: click a line where the second track should start, follow it (the plan goes along with the mouse, or with the
// crosshair) and click where it should end. O: the other side, [ ] how far apart, G: which ends run into the line.
public partial class BuildTool
{
	public static readonly float[] ParGaps = { 4.5f, 5, 6, 7.2f, 8.5f, 10, 12, 15 };
	public (Seg seg, float t)? ParA, ParB; public bool ParSet;   // ParSet: the end is chosen (else it follows the pointer)
	public TrackNet.Parallel Par; public int ParSide = 1, ParJoins = 3, ParGapI; Vector2 parAt = new(-1, -1); Vector3 parCam;
	public string ParJoinName => ParJoins switch { 3 => "Joins: both ends", 1 => "Joins: start", 2 => "Joins: end", _ => "Joins: none" };

	public void ParClear() { ParA = ParB = null; Par = null; ParSet = false; if (Tool == Mode.Parallel) Plan = null; }
	(Seg seg, float t, float d)? LineNear(Vector2 sp) { var h = Pick(sp); return h == null ? null : Net.NearestOnTrack(h.Value.X, h.Value.Z, Math.Max(12, Cam.Dist * 0.04f)); }

	void ParTap(Vector2 sp)
	{
		var q = LineNear(sp); if (q == null) { Nope(ParA == null ? "Click on the line that should get a second track" : "Click on the same line, where the second track should end"); return; }
		if (ParA == null) { ParA = (q.Value.seg, q.Value.t); ParSet = false; ParB = null; parAt = new(-1, -1); Show(); Hint(); return; }
		ParB = (q.Value.seg, q.Value.t); ParSet = true; ParMake();
	}

	public void ParMake()
	{
		if (ParA == null || ParB == null) return; if (!Net.Segs.Contains(ParA.Value.seg) || !Net.Segs.Contains(ParB.Value.seg)) { ParClear(); Show(); Hint(); return; }
		Par = Net.PlanParallel(ParA.Value.seg, ParA.Value.t, ParB.Value.seg, ParB.Value.t, ParSide, ParGaps[ParGapI], (ParJoins & 1) != 0, (ParJoins & 2) != 0); Plan = Par.Plan;
		// a loop that is too short for a train there is: it may be built, but it says so
		if (Plan?.Ok == true && Par.Fits >= 0 && main.World?.Trains?.List.OrderByDescending(t => t.Length).FirstOrDefault() is { } lt && lt.Length > Par.Fits) { Plan.Warn = true; Plan.Msg = $"Too short for {lt.Name} ({lt.Length:0} m) to pass another train: make it {MathF.Ceiling((lt.Length - Par.Fits) / 5) * 5 + 5:0} m longer. " + Plan.Msg; }
		string ok = Pad.Active ? Keymap.Tag("build.ok") : "✓";
		Info = Par.Bad != null ? Par.Bad + "." : Plan.Msg + (ParSet ? $". {ok} builds it; click elsewhere on the line to move the end." : $". Click where it should end; {ok} builds it.");
		Show();
	}
	public void ParFlip() { ParSide = -ParSide; ParMake(); Changed?.Invoke(); }
	public void ParStep(int d) { ParGapI = Math.Clamp(ParGapI + d, 0, ParGaps.Length - 1); ParMake(); Changed?.Invoke(); }
	public void ParJoin() { ParJoins = ParJoins switch { 3 => 0, 0 => 1, 1 => 2, _ => 3 }; ParMake(); Changed?.Invoke(); }

	/// the end follows the pointer along the line until it is clicked
	void ParFollow()
	{
		if (Tool != Mode.Parallel || ParA == null || ParSet || Remove || Branch || main.SheetOpen) return;
		var sp = Pad.Active ? GetViewport().GetVisibleRect().Size / 2 : mouseAt; if (sp.X < 0 || !Pad.Active && GetViewport().GuiGetHoveredControl() != null) return;
		var cp = Cam.GlobalPosition; if (sp == parAt && cp.DistanceTo(parCam) < 0.3f) return; parAt = sp; parCam = cp;
		var q = LineNear(sp); if (q == null || ParB != null && ParB.Value.seg == q.Value.seg && MathF.Abs(ParB.Value.t - q.Value.t) < 1) return;
		ParB = (q.Value.seg, q.Value.t); ParMake();
	}

	void ParBuild()
	{
		if (Par?.Plan == null) { Nope("First click where the second track starts and ends"); return; } if (!Par.Plan.Ok) { Nope("Cannot build: " + Par.Bad); return; }
		var p = Par; var laid = Net.BuildParallel(p); int sg = p.JoinA && p.JoinB ? Net.LoopSignals(laid) : 0; Fx(s => s.Place); ParClear(); Show();
		Info = p.JoinA && p.JoinB ? $"Second track built, with switches at both ends{(sg > 0 ? $" and {sg} signals: trains can pass each other here" : "")}." : p.JoinA || p.JoinB ? "Second track built. Its loose end has a gold ring." : "Second track built. Join its gold ends with Pieces or Route."; Changed?.Invoke();
	}
}
