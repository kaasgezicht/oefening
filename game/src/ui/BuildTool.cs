using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Building track, like the web version's Build: three ways to lay it.
//  Pieces — like model track: from a gold ring (a free end) or a new start, choose a piece (straight, gentle or sharp curve
//           left/right, 22.5° each) and a slope, and place it; the next piece follows on. Close to another ring the piece
//           becomes an S-curve that joins it.
//  Draw   — one finger draws the line over the map, from a ring or anywhere; ending on a ring joins it. Two fingers move the camera.
//           The line is shown as a ghost; ✓ builds it, ✕ throws it away.
//  Junction — tap a track: the new line branches off there (the piece is split when the first piece is built).
//  Station — tap a track: a see-through station appears there; drag it along the line, ⇅ puts the building on the other side,
//           − + change the platform length, ✓ builds it (the track under the platform is made level).
//  Remove — tap a piece to take it out (a station, in Station). Undo takes back the last change.
// Taps go to the tool; one-finger drags still turn the camera (except while drawing).
public partial class BuildTool : Node
{
	public enum Mode { Pieces, Draw, Route, Station, Signal, Parallel }
	readonly Main main;
	public bool Active { get; private set; }
	public Mode Tool = Mode.Pieces;
	public bool Remove, NewLine, Branch;
	public int Dir;                    // −2 … 2
	public string Slope = "auto";      // auto, level, up, down
	public float Len = 20;
	public BuildStart Cur;             // pieces: where the next piece starts
	public Plan Plan;                  // the ghost
	public string Info = "";
	public Action Changed;             // the bar redraws
	public Route.End RtA, RtB;         // route: start and destination
	public Route.Prefer Prefer = Route.Prefer.Scenic;
	public bool Busy;                  // the route search is running
	public Station SG;                 // station: the ghost (not yet built)
	string sgWhy = "";                 // why it cannot stand there
	public bool SGOk; bool sgSideSet; int sgFinger = -2; bool sgMouse;
	int routeRun;                      // a newer search (or leaving) makes the running one stop

	Ghost ghost; public Ghost GhostNow => ghost;
	public void Ghosts(Vector3 at) { if (ghost != null) ghost.Position = at; }   // the floating origin moved
	List<Vector2> stroke; BuildStart strokeStart; TNode strokeSnap; double lastMake; int strokeFinger = -1;
	readonly Dictionary<int, Vector2> downAt = new(); readonly Dictionary<int, ulong> downT = new(); int maxTouches;

	public BuildTool(Main m) { main = m; }
	TrackNet Net => main.World?.Net;
	CameraRig Cam => main.Cam;
	float S => main.UiScale;

	public Ghost Ghost => ghost;
	public override void _Ready() { ghost = new Ghost(); main.AddChild(ghost); }

	// ---- open / close

	public void Open()
	{
		if (Net == null) return;
		Active = true; Remove = false; Branch = false; NewLine = false; Plan = null;
		if (Cur == null || (Cur.Node != null && !Net.Nodes.Contains(Cur.Node))) Cur = null;
		if (Cur == null && Tool == Mode.Pieces) { var e = Net.FreeEnds().LastOrDefault(); if (e != null) Cur = BuildStart.Of(e); }
		Refresh(); Hint();
	}

	public void Close() { Active = false; Lift = null; Discard(); RouteClear(false); StationClear(); Cur = null; ghost.Clear(); AimNow = null; aimKey = default; Changed?.Invoke(); }

	// ---- route

	public void RouteClear(bool hint = true) { PeekStop(); Busy = false; RtA = RtB = null; if (Tool == Mode.Route) Plan = null; if (hint) { Show(); Hint(); } }
	public void SetPrefer(Route.Prefer p) { Prefer = p; if (RtA != null && RtB != null) RunRoute(); else { if (peekB != null) Search(peekB, true); Changed?.Invoke(); } }

	public Route.End EndAt(Vector2 sp, Vector3 h)
	{
		var n = EndNear(sp, RtA?.Node);
		if (n != null) return new Route.End { Node = n, X = n.X, Z = n.Z, Y = n.Y, H = n.H };
		// on a line (not near a free end): the route branches off there (a junction, as in Branch mode)
		var q = Net.NearestOnTrack(h.X, h.Z, Math.Max(6, Cam.Dist * 0.03f));
		if (q != null && TrackNet.JoinAt(q.Value.seg, q.Value.t) is { } t) { var seg = q.Value.seg; var p = TrackGeo.Point(seg, t); return new Route.End { JuncSeg = seg, JuncT = t, X = p.x, Z = p.z, Y = TrackGeo.Y(seg, t), H = p.h }; }
		return new Route.End { X = h.X, Z = h.Z, Y = TrackGeo.Ground0(h.X, h.Z) + TrackGeo.FormationDrop };
	}

	public void RunRoute()
	{
		if (RtA == null || RtB == null) return;
		PeekStop(); Busy = true; Plan = null; Info = "Looking for a route…"; Show(); Search(RtB, false);
	}
	/// the search itself, on a worker. peek: a preview for the place the mouse points at (BuildTool.Peek.cs); the camera stays where it is
	void Search(Route.End b, bool peek)
	{
		int run = ++routeRun; Route.Progress = 0; if (peek) { peekB = b; Hunting = true; PeekFailed = false; }
		var a = RtA; var prefer = Prefer; ulong t0 = Time.GetTicksMsec();
		var near = Net.NearFor(a, b); Jobs.Run(() => Route.Plan(a, b, prefer, () => run != routeRun, near), res =>
		{
			if (run != routeRun) return;
			Busy = Hunting = false; Peek = peek && RtB == null;   // (clicked while it was still looking: kept)
			if (res == null && !peek && wide != null) { if (!Wider(a, b)) NoBetter(); return; }
			if (res == null) { Plan = null; PeekFailed = Peek; Info = NoRoute(a, b, prefer); if (!Peek) Nope(null); Peek = false; Show(); return; }
			found = (res, a, b, prefer); Plan = PlanOf(res, a, b, prefer); LookCheaper(a, b, prefer, Plan);
			if (!peek && wide != null) { if (!Wins(Plan)) { Plan = null; if (!Wider(a, b)) NoBetter(); return; } wide = null; }
			if (peek) { Info = Peek ? PeekInfo() : KeptInfo(); Show(); return; }
			// show all of it
			float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f;
			foreach (var p in Plan.Pieces) for (float t = 0; t <= p.L; t += 8) { var q = TrackGeo.Point(p, t); x0 = Math.Min(x0, q.x); x1 = Math.Max(x1, q.x); z0 = Math.Min(z0, q.z); z1 = Math.Max(z1, q.z); }
			Cam.Goal = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2); Cam.Dist = Math.Clamp(new Vector2(x1 - x0, z1 - z0).Length() * 1.1f, 120, 2200); Cam.Pitch = Math.Max(Cam.Pitch, 0.9f);
			Info = Plan.Msg + (Plan.Ok ? $"{(Gain != "" ? ". " + Gain : "")}. Found in {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s. ✓ builds it, ✕ throws it away, or try another way." +
				RouteNote(res, Plan) + (res.Scrap ? ScrapText : "") : "");
			Show();
		});
		Changed?.Invoke();
	}

	/// what the player should know of a route that was found but is no easy one, and what to do about it
	public static string RouteNote(Route.Result res, Plan p)
	{
		if (res.SteepWarn) return " No line within railway grades was found: this one climbs steeply. Tap a point part-way to route it in legs, or try Tunnels.";
		float dy = MathF.Abs(p.End.Y - p.Start.Y), work = p.Bridge + p.Tunnel; bool steep = dy / RailSettings.MaxGrade > 0.8f * new Vector2(p.End.X - p.Start.X, p.End.Z - p.Start.Z).Length(); if (dy > 40 && steep && work > p.Length * 0.4f) return $" The land is steep here: {dy:0} m of height within {RailSettings.LimitText} takes long bridges or tunnels. A point part-way, or steeper limits in Settings, make it cheaper.";
		return res.Steep >= 2 ? " The easy lines were blocked, so this one takes more bridges and tunnels." : res.Steep == 1 ? " No line at the easy grade was found, so this one climbs a little more steeply." : "";
	}
	public const string ScrapText = " It needs a very short tunnel: no line keeps clear of it. An end a little further on may do without.";
	/// why the search found nothing: too much height for the grade limit, or no line round the obstacles; and what to do about it
	public static string NoRoute(Route.End a, Route.End b, Route.Prefer prefer)
	{
		float gy = b.Node != null ? b.Node.Y : TrackGeo.Ground0(b.X, b.Z) + TrackGeo.FormationDrop, dy = gy - a.Y, d = new Vector2(b.X - a.X, b.Z - a.Z).Length(), need = Math.Abs(dy) / RailSettings.MaxGrade;
		string s = $"No route within {RailSettings.LimitText}. ";
		if (need > d) s += $"The end is {Math.Abs(dy):0} m {(dy > 0 ? "higher" : "lower")}, which takes at least {need:0} m of track, and it is {d:0} m away. ";
		return s + $"Try {(prefer == Route.Prefer.Tunnel ? "another destination" : "Tunnels")}, go part-way first, or change the limits in Settings.";
	}

	public void SetTool(Mode m) { Lift = null; ParClear(); Tool = m; turnedId = 0; Remove = false; Branch = false; NewLine = false; Discard(); RouteClear(false); StationClear(); if (m == Mode.Pieces && Cur == null) { var e = Net.FreeEnds().LastOrDefault(); if (e != null) Cur = BuildStart.Of(e); } Refresh(); Hint(); }

	void Hint()
	{
		if (Remove) Info = Tool == Mode.Station ? "Tap a station to remove it." : "Tap a piece of track to remove it.";
		else if (Branch) Info = "Tap the track where the junction should be.";
		else if (Tool == Mode.Pieces) Info = Cur != null ? Info : NewLine ? "Tap the ground where the new line should start." :
			Net.Segs.Count > 0 ? "Tap a gold ring (a track end) to build from it, Junction to branch off, or New line." : "Tap New line, then tap the ground where your railway should start.";
		else if (Tool == Mode.Station) Info = SG != null ? Info : "Tap the track where the station should stand, or open ground: there it brings its own piece of track.";
		else if (Tool == Mode.Signal) Info = Net.Segs.Count == 0 ? "Build some track first." : "Tap beside the track to put a signal there: the arrow shows for which trains. Tap a signal to turn it round, again to take it away; tap a junction to switch its points. To let trains pass: a signal at the way out of both tracks, at both ends of a loop.";
		else if (Tool == Mode.Parallel) Info = ParA == null ? Net.Segs.Count == 0 ? "Build some track first." : "Click the line where its second track should start." : Plan != null ? Info : "Follow the line and click where the second track should end.";
		else if (Tool == Mode.Route) Info = Busy || Plan != null ? Info : RtA == null ? "Tap where the line should start: a gold ring, a line, or open ground." + (Net.Segs.Count > 0 && Slow.Count > 0 ? " Orange: trains lose time there; tap it for a better line." : "") : PeekHint();
		else Info = Plan != null ? Info : Net.Segs.Count > 0 ? "Draw with one finger, from a gold ring to extend the track, or anywhere for a new line. End on a ring to join up. Two fingers move the camera." :
			"Draw your railway with one finger on the map. Two fingers move the camera.";
		Changed?.Invoke();
	}

	// ---- station

	public void StationClear() { SG = null; SidePlan = null; sgH = null; sgWhy = ""; if (Net != null) Net.Siding = null; ghost?.ShowStation(null, default, true, null, 0); sgFinger = -2; sgMouse = false; main.World?.StationsView?.ShowGhost(null, false); }

	/// puts the ghost on the track near the ground point (keeps its side if the player chose one)
	void StationAt(Vector3 h)
	{
		var q = Net.NearestOnTrack(h.X, h.Z, Math.Max(12, Cam.Dist * 0.06f)); if (q == null) { SidingAt(h); return; }
		SidePlan = null; Net.Siding = null; sgH = null;
		var (seg, t, _) = q.Value;
		var g = SG ?? new Station { Len = 44 }; int keep = g.Side; g.Seg = seg.Id; g.T = t;
		int cs = TrackNet.CurveSide(seg);
		g.Side = cs != 0 ? cs : sgSideSet ? keep : g.Side == 0 ? 1 : g.Side;
		Net.FitPlatform(g); SG = g; StationCheck();
	}

	void StationCheck()
	{
		if (SG == null) return;
		var (ok, msg) = sideBad != null && SidePlan != null ? (false, sideBad) : Net.CheckStation(SG); SGOk = ok; sgWhy = msg;
		if (SidePlan != null) Info = ok ? $"A {(SG.Depot ? "depot" : "station")} with its own {SidePlan.Length:0} m of track: drag it, ⟲ ⟳ turn it, ⇅ puts the building on the other side. ✓ builds it; join its gold ends to your line later." : msg + ". Drag it somewhere else or turn it.";
		else Info = ok ? SG.Depot ? "This is where the depot will be: trains are bought there. Best beside a track of its own, off the main line. ⇅ puts the workshop on the other side. ✓ builds it." : "This is where the station will be. Drag it along the line, ⇅ puts the building on the other side, Grand makes it a town station. ✓ builds it." : msg + ". Drag it somewhere else.";
		main.World.StationsView.ShowGhost(SG, ok); Show();
	}

	public void StationFlip()
	{
		if (SG == null) return; var s = Net.SegById(SG.Seg); int cs = s == null ? 0 : TrackNet.CurveSide(s);
		if (cs != 0 && -SG.Side != cs) { Nope("The curve is too tight here for the building on the inside: it stays on the outside"); return; }
		SG.Side = -SG.Side; sgSideSet = true; Net.FitPlatform(SG); StationCheck();
	}

	/// a depot in place of a station: an engine shed, where trains are bought
	public void StationDepot() { if (SG == null) return; SG.Depot = !SG.Depot; SG.Town = false; SG.Len = SG.Depot ? TrackNet.DepotLen : 44; if (SidingFree) SidingMake(); else Net.FitPlatform(SG); StationCheck(); }

	public void StationLen(int d) { if (SG == null || SG.Depot) return; SG.Len = Math.Clamp(SG.Len + d * 16, SG.Town ? 60 : 44, 172); if (SidingFree) SidingMake(); else Net.FitPlatform(SG); StationCheck(); }

	/// the grand station: clock tower, an island platform across the line and a footbridge (its platform is at least 60 m)
	public void StationGrand() { if (SG == null) return; if (SG.Depot) StationDepot(); SG.Town = !SG.Town; if (SG.Town && SG.Len < 60) SG.Len = 60; if (SidingFree) SidingMake(); else Net.FitPlatform(SG); StationCheck(); }

	/// the grand station without a second track nearest the view's centre (or null)
	public Station TwinCandidate()
	{
		Station best = null; float bd = 1e9f;
		foreach (var o in Net.Stations)
		{
			if (!o.Town || o.Twin != 0) continue; var f = Net.StationFrame(o); if (f == null) continue;
			float d = new Vector2(f.Value.Origin.X - Cam.Target.X, f.Value.Origin.Z - Cam.Target.Z).Length(); if (d < bd) { bd = d; best = o; }
		}
		return best;
	}

	public void StationTwin()
	{
		var st = TwinCandidate(); if (st == null) return;
		var (tw, msg) = Net.AddTwin(st);
		if (tw == null) { Nope(msg); return; }
		Info = $"A second track and platform at {st.Name}. Join its two gold ends to your line with switches."; Changed?.Invoke();
	}

	void StationBuild()
	{
		if (SG == null) return;
		if (!SGOk) { Nope(Info); return; }
		bool own = SidingFree; var st = Net.PlaceStation(SG); StationClear(); Fx(s => s.Place);
		Info = st.Depot ? $"{st.Name} built{(own ? " with its own track: join its two gold ends to your line" : "")}. Close the build tool and click it to buy a train." : own ? $"Station {st.Name} built with its own track: join its two gold ends to your line (Route or Pieces)." : $"Station {st.Name} built. Build it near a village and people will come and ride."; Show();
	}

	/// the ghost's handle on screen (the building's front over the platform)
	Vector2? StationHandle()
	{
		if (SG == null) return null; var f = Net.StationFrame(SG); if (f == null) return null;
		var w = f.Value * new Vector3(0, 2, 4); if (Cam.Behind(w)) return null; return Cam.Unproject(w);
	}
	bool NearStationHandle(Vector2 sp) { var h = StationHandle(); return h != null && h.Value.DistanceTo(sp) < 90 * S; }

	// ---- pieces

	ProfileMode SlopeMode(out float g)
	{
		float m = Math.Min(RailSettings.BuildGrade, RailSettings.MaxGrade); g = 0;
		switch (Slope) { case "level": return ProfileMode.Fixed; case "up": g = m; return ProfileMode.Fixed; case "down": g = -m; return ProfileMode.Fixed; default: return ProfileMode.Follow; }
	}

	public void Refresh()
	{
		if (Tool != Mode.Pieces || Remove || Branch) { Show(); return; }
		if (Cur == null) { Plan = null; Show(); return; }
		var mode = SlopeMode(out float g);
		Plan = Planner.Pieces(Net, Cur, Dir, Len, mode, g);
		Info = (Plan.Snap != null ? "" : "Next piece: ") + Plan.Msg;
		Show();
	}

	/// the next bridge style for new track (also restyles the bridges of the plan on screen)
	public void NextBridge()
	{
		RailSettings.BridgeType = RailSettings.BridgeType + 1 < TrackView.BridgeNames.Length ? RailSettings.BridgeType + 1 : Viaduct.ByLand;
		if (Plan != null) Viaduct.Restyle(Plan.Pieces, RailSettings.BridgeType);
		Refresh();
	}
	public void SetDir(int d) { Dir = d; Refresh(); }
	public void SetSlope(string s) { Slope = s; Refresh(); }
	public void AddLen(float d) { Len = Math.Clamp(Len + d, 10, 120); Refresh(); }
	public void RotStart(int s) { if (Cur != null && !Cur.Fixed) { Cur.H = TrackGeo.WrapPi(Cur.H + s * Planner.Turn); Refresh(); } }
	public void ToggleNewLine() { NewLine = !NewLine; Branch = false; Remove = false; if (NewLine) { Cur = null; Plan = null; } Refresh(); Hint(); }
	public void ToggleBranch() { if (!Branch && Tool != Mode.Pieces) SetTool(Mode.Pieces); Lift = null; Branch = !Branch; NewLine = false; Remove = false; if (Branch) { Cur = null; Plan = null; } Refresh(); Hint(); }
	public void ToggleRemove() { Lift = null; Remove = !Remove; Branch = false; NewLine = false; Discard(); Refresh(); Hint(); }

	/// builds the ghost (pieces: and moves on to its end)
	public void Confirm()
	{
		if (!CanClose && !(Lift is { } lf && lf.Cost < 1) && TooDear(Lift != null ? Lift.Cost : Tool == Mode.Station ? (SG == null || !SGOk ? 0 : Money.Price(SG) + (SidePlan != null ? Money.PlanCost(SidePlan) : 0)) : Plan?.Ok == true ? Money.PlanCost(Plan) : 0)) return;
		if (Lift != null) { LiftBuild(); return; }
		if (Tool == Mode.Parallel) { ParBuild(); return; }
		if (Tool == Mode.Station) { StationBuild(); return; }
		if (Plan == null) { if (CanClose) CloseOld(); return; }
		if (!Plan.Ok) { Nope("Cannot build: " + Plan.Msg); return; }
		var st = Plan.Start; int id0 = Net.NextId; Old = null; Fx(s => s.Place); var end = Net.BuildPlan(Plan); if (end == null) { Discard(); return; }
		Log.Info($"track built: {Plan.Msg}, {Plan.Pieces.Count} pieces{(st.JuncSeg != null ? ", junction" : "")}");
		bool joined = Plan.Snap != null; var ep = Plan.End;
		Plan = null; PeekStop();
		if (Tool == Mode.Pieces)
		{
			Cur = joined ? null : BuildStart.Of(end);
			if (joined) Info = "Joined up. Tap a gold ring to go on building.";
			Follow(ep);
			Refresh();
		}
		else if (Tool == Mode.Route) { RtA = RtB = null; Info = joined ? "Built and joined up." : "Built. Tap its gold ring to route on from there."; AfterRoute(id0); Show(); }
		else { Info = joined ? "Built and joined up." : "Built. Draw on from its gold ring, or anywhere."; Show(); }
		Changed?.Invoke();
	}

	public void Discard() { ParClear(); if (Tool == Mode.Station) { StationClear(); Hint(); } Plan = null; if (Tool == Mode.Route) { PeekStop(); Busy = false; RtB = null; if (Active) Hint(); }   // (the start stays: try one destination after another)
		 stroke = null; strokeFinger = -1; if (ghost != null) { ghost.ShowTrail(null, null, 0); } Show(); }

	public void UndoLast()
	{
		if (LiftStop()) return;
		chain = null; Discard();
		if (!Net.Undo()) { Nope("Nothing to undo"); return; }
		Fx(s => s.Undo); if (!StartStands()) RouteClear();
		if (Cur?.Node != null && !Net.Nodes.Contains(Cur.Node)) Cur = null;
		if (Cur == null && Tool == Mode.Pieces) { var e = Net.FreeEnds().LastOrDefault(); if (e != null) Cur = BuildStart.Of(e); }
		Refresh(); Hint();
	}

	/// the camera comes along with the building when the end is near what it looks at
	void Follow(Vector3 p)
	{
		var t = Cam.Target; if (new Vector2(p.X - t.X, p.Z - t.Z).Length() < Math.Max(150, Cam.Dist * 1.4f)) Cam.Goal = new Vector3(p.X, t.Y, p.Z);
	}

	void Show()
	{
		if (ghost == null) return;
		if (!Active) { ghost.Clear(); return; }
		if (Dear(Plan) && main.World?.Money?.Free != true) Plan.Warn = true;   // amber
		SlowStep(); ghost.ShowPlan(Plan, Cam.Dist);
		ghost.ShowLabel(LabelFor(Plan), Plan);
		if (Lift != null) ghost.ShowStation(LiftLabel(), new Vector3(Lift.Node.X, Lift.Node.Y + Lift.Dy + 3, Lift.Node.Z), Lift.Ok, Lift.Shape, Cam.Dist);
		if (Tool == Mode.Station) { var sf = SG == null ? null : Net.StationFrame(SG); if (SidePlan != null) { SidePlan.Ok = SGOk; } ghost.ShowStation(sf == null ? null : StationLabel(), sf == null ? default : sf.Value * new Vector3(0, 11, 5), SGOk, SidePlan, Cam.Dist); }
		ghost.ShowRings(Net.FreeEnds(), Cam.Dist, MarkerAt());
		Changed?.Invoke();
	}

	double heldMs; ulong HeldMs => (ulong)heldMs;   // the clock for presses: a moment in which the game stands still counts for at most 0.1 s, or a quick click then is taken for a long press
	public override void _Process(double delta)
	{
		using var __prof = Prof.S("BuildTool");
		heldMs += Math.Min(delta, 0.1) * 1000;
		if (!Active) return;
		if (Busy) { var t = $"Looking for a route… {Route.Progress * 100:0} %"; if (t != Info) { Info = t; Changed?.Invoke(); } }
		PeekStep(); LastStep(); LiftHold(delta); SlowStep(); ParFollow(); AimStep();
		// rings scale with the zoom
		ghost.ShowRings(Net.FreeEnds(), Cam.Dist, MarkerAt()); ghost.ShowWays(Tool == Mode.Signal && !Remove ? Net : null, Cam.Dist, AimNow?.Id ?? 0);
	}

	// ---- feedback: the label at the ghost, sounds, the Deck's rumble

	/// what the ghost label says: the price and what the plan is, or why it cannot be built
	public string LabelFor(Plan p)
	{
		if (p?.Pieces == null || p.Pieces.Count == 0) return "";
		if (!p.Ok) return "Cannot build\n" + p.Msg;
		var M = main.World?.Money; double c = Money.PlanCost(p);
		string price = M?.Tag(c) ?? "€ " + Money.F(c); bool first = M != null && main.World.Trains?.List.Count == 0 && M.Short(c) == null && M.Short(c + 2 * Money.StationCost + Money.TrainPrice(3)) != null;
		return price + "\n" + p.Msg.Replace(", ", " · ") + (first ? "\nToo little left for two stations and a train" : "") + (GainSay(p) is { Length: > 0 } g ? "\n" + g : "") + WhyLine(p) + DearLine(p);
	}
	Sfx S_ => main.World?.TrainsView?.Sfx;
	void Fx(Func<Sfx, AudioStream> f) { var s = S_; if (s != null) s.PlayUi(f(s)); }
	/// more than there is, and than the bank lends: it says how much
	bool TooDear(double price) { if (main.World?.Money is not { } M || M.Short(price) is not { } why) return false; Nope(why + (M.CanBuild ? main.World.Trains?.List.Any(t => t.Earned > 0) == true ? ". Go part-way, or wait for what the trains earn." : Tool == Mode.Route ? ". Try Surface or Direct, or a nearer place." : ". Build something smaller." : ".")); return true; }
	/// a refusal: a low double buzz, a short rumble on the pad, and the reason
	void Nope(string why)
	{
		var s = S_; if (s != null) s.PlayUi(s.Reject, -10);
		foreach (var id in Input.GetConnectedJoypads()) Input.StartJoyVibration(id, 0.25f, 0.55f, 0.16f);
		if (!string.IsNullOrEmpty(why)) main.Toast(why);
	}
	/// the mouse over a gold ring: it lights up (Pieces: start there; Route: start or end there)
	void HoverAt(Vector2 sp)
	{
		if (chain != null) { if (sp.DistanceTo(chainAt) < 24 * S) return; chain = null; }
		TNode n = null;
		if (!Branch && (Remove && Tool != Mode.Station || Tool is Mode.Pieces or Mode.Draw || (Tool == Mode.Route && !Busy))) n = EndNear(sp, Tool == Mode.Route ? RtA?.Node : null);
		ghost.Hover = n;
	}

	Vector3? MarkerAt()
	{
		if (Remove || Branch) return null;
		if (Tool == Mode.Pieces && Cur != null) return new Vector3(Cur.X, Cur.Y, Cur.Z);
		if (Tool == Mode.Parallel && ParA != null && Net.Segs.Contains(ParA.Value.seg)) { var pq = TrackGeo.Point(ParA.Value.seg, ParA.Value.t); return new Vector3(pq.x, TrackGeo.Y(ParA.Value.seg, ParA.Value.t), pq.z); }
		if (Tool == Mode.Route && RtA != null && (Plan == null || Peek)) return new Vector3(RtA.X, RtA.Y, RtA.Z);
		return null;
	}

	// ---- the screen: taps, and one finger drawing

	public Vector3? Pick(Vector2 sp)
	{
		var T = main.World?.T; if (T == null) return null;
		var o = Cam.RayFrom(sp); var d = Cam.ProjectRayNormal(sp);
		float t = 0, step = 1f, prevT = 0;
		for (int i = 0; i < 4000 && t < 40000; i++)
		{
			var p = o + d * t;
			if (p.X < 0 || p.Z < 0 || p.X > T.W || p.Z > T.W) { if (d.Y >= 0) return null; }
			else if (p.Y <= T.Surface(p.X, p.Z))
			{
				float a = prevT, b = t;
				for (int k = 0; k < 24; k++) { float c = (a + b) / 2; var q = o + d * c; if (q.Y <= T.Surface(q.X, q.Z)) b = c; else a = c; }
				var r = o + d * b; return new Vector3(Math.Clamp(r.X, 0, T.W), r.Y, Math.Clamp(r.Z, 0, T.W));
			}
			prevT = t; step = Math.Max(0.5f, t * 0.01f); t += step;
		}
		return null;
	}

	/// the free end whose ring is under the screen point
	TNode EndNear(Vector2 sp, TNode except = null)
	{
		TNode best = null; float bd = 54 * S;
		foreach (var n in Net.FreeEnds())
		{
			if (except != null && n.Id == except.Id) continue;
			var w = new Vector3(n.X, n.Y, n.Z); if (Cam.Behind(w)) continue;
			float d = Cam.Unproject(w).DistanceTo(sp); if (d < bd) { bd = d; best = n; }
		}
		return best;
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (!Active || main.SheetOpen) return;
		switch (e)
		{
			case InputEventScreenTouch t:
				if (t.Pressed)
				{
					pressMoved = false; pressAt = t.Position;
					if (downAt.Count == 0) maxTouches = 0;
					downAt[t.Index] = t.Position; downT[t.Index] = HeldMs; maxTouches = Math.Max(maxTouches, downAt.Count);
					if (downAt.Count == 1 && Tool == Mode.Station && !Remove && NearStationHandle(t.Position)) { sgFinger = t.Index; GetViewport().SetInputAsHandled(); }
					else if (downAt.Count > 1) sgFinger = -2;
					if (downAt.Count == 1 && Tool == Mode.Draw && !Remove && !Branch && BeginStroke(t.Position)) { strokeFinger = t.Index; GetViewport().SetInputAsHandled(); }
					else if (downAt.Count > 1 && stroke != null) { stroke = null; strokeFinger = -1; ghost.ShowTrail(null, null, 0); }   // two fingers: the camera
				}
				else
				{
					if (t.Index == sgFinger) { sgFinger = -2; downAt.Remove(t.Index); GetViewport().SetInputAsHandled(); break; }
					bool wasStroke = t.Index == strokeFinger && stroke != null;
					if (downAt.TryGetValue(t.Index, out var p0))
					{
						bool tap = maxTouches == 1 && p0.DistanceTo(t.Position) < 14 * S && HeldMs - downT[t.Index] < 600;
						downAt.Remove(t.Index);
						if (Holding) { HoldEnd(); GetViewport().SetInputAsHandled(); break; }
						if (wasStroke) { EndStroke(); GetViewport().SetInputAsHandled(); }
						else if (tap) Tap(t.Position);
					}
				}
				break;
			case InputEventScreenDrag sd when sd.Index == sgFinger && SG != null:
				{ var h = Pick(sd.Position); if (h != null) StationAt(h.Value); GetViewport().SetInputAsHandled(); break; }
			case InputEventScreenDrag d when d.Index == strokeFinger && stroke != null:
				MoveStroke(d.Position); GetViewport().SetInputAsHandled(); break;
			// desktop: the mouse (touch screens also send copies of their touches as mouse events, with device −1: ignored)
			case InputEventMouseButton b when b.Device != -1 && b.ButtonIndex == MouseButton.Left:
				if (b.Pressed)
				{
					pressMoved = false; pressAt = mouseAt = b.Position;
					downAt[-1] = b.Position; downT[-1] = HeldMs; maxTouches = 1;
					if (Tool == Mode.Station && !Remove && NearStationHandle(b.Position)) { sgMouse = true; GetViewport().SetInputAsHandled(); }
					if (Tool == Mode.Draw && !Remove && !Branch && BeginStroke(b.Position)) { strokeFinger = -1; GetViewport().SetInputAsHandled(); mouseStroke = true; }
				}
				else if (sgMouse) { sgMouse = false; downAt.Remove(-1); GetViewport().SetInputAsHandled(); }
				else if (downAt.TryGetValue(-1, out var m0))
				{
					downAt.Remove(-1);
					if (Holding) { HoldEnd(); GetViewport().SetInputAsHandled(); break; }
					if (mouseStroke) { mouseStroke = false; EndStroke(); GetViewport().SetInputAsHandled(); }
					else if (m0.DistanceTo(b.Position) < 6 && HeldMs - downT[-1] < 600) Tap(b.Position);
				}
				break;
			case InputEventMouseMotion sm when sgMouse && sm.Device != -1:
				{ var h = Pick(sm.Position); if (h != null) StationAt(h.Value); GetViewport().SetInputAsHandled(); break; }
			case InputEventMouseMotion mm when mouseStroke && mm.Device != -1:
				MoveStroke(mm.Position); GetViewport().SetInputAsHandled(); break;
			case InputEventMouseMotion hm when hm.Device != -1:
				MouseAt(hm.Position); HoverAt(hm.Position); break;
			case InputEventScreenDrag fd when !Holding && fd.Position.DistanceTo(pressAt) > 14 * S:
				pressMoved = true; break;
		}
	}
	bool mouseStroke;

	/// Signals tool: a junction throws its points, a signal is taken away, anywhere else on the track gets a signal
	public void SignalTap(Vector3 h)
	{
		float reach = Math.Max(8, Cam.Dist * 0.03f);
		var j = Net.JunctionNear(h.X, h.Z, reach * 0.8f);
		if (j != null) { turnedId = 0; Net.Flip(j); Info = $"Points set to the {(j.Sw == 0 ? "left" : "right")} track."; Show(); return; }
		var g = SignalAt(h, reach);
		if (g != null)
		{
			// tap a signal: turn it round, tap again: take it away (the arrow under the crosshair shows which)
			if (Goes(g)) { Net.RemoveSignal(g); turnedId = 0; Info = $"Signal taken away. {Net.Signals.Count} on the network."; }
			else { bool both = g.Dir == 0, moved1 = Net.TurnSignalClear(g, NextWay(g)); turnedId = both ? 0 : g.Id; turnedAt = moved1 ? h : null; Info = moved1 ? "Signal turned, and a little further on: a train at the platform would have stood over it. Tap again to take it away." : both ? "The signal looks one way now, for trains that follow the arrow. Tap again to turn it round." : "Signal turned: for trains that follow the arrow. Tap again to take it away."; }
			Show(); return;
		}
		var q = Net.NearestOnTrack(h.X, h.Z, reach);
		if (q == null) { Nope("Tap closer to the track"); return; }
		var (ps, pt, pd) = Net.PastPlatform(q.Value.seg, q.Value.t, SideWay(q.Value.seg, q.Value.t, h)); bool moved = ps != q.Value.seg || MathF.Abs(pt - q.Value.t) > 0.5f; Net.AddSignal(ps, pt, pd); turnedId = 0;
		Info = moved ? "Signal placed a little further on: a train at the platform would have stood over it." : "Signal placed, for trains that follow the arrow. Tap it to turn it round."; Show();
	}

	public void Tap(Vector2 sp)
	{
		var h = Pick(sp);
		if (Tool == Mode.Station)
		{
			if (h == null) return;
			if (Remove) { if (!Net.RemoveStationNear(h.Value.X, h.Value.Z, Math.Max(25, Cam.Dist * 0.05f))) Nope("Tap a station to remove it"); return; }
			StationAt(h.Value); return;
		}
		if (Tool == Mode.Parallel && !Remove && !Branch) { ParTap(sp); return; }
		if (Tool == Mode.Signal && !Remove) { if (h != null) SignalTap(h.Value); return; }
		if (Remove)
		{
			if (h == null) return;
			var q = Net.NearestOnTrack(h.Value.X, h.Value.Z, Math.Max(6, Cam.Dist * 0.03f));
			if (q == null) { Nope("Tap on a track to remove it"); return; }
			Net.RemoveSeg(q.Value.seg.Id); Fx(s => s.Undo);
			if (Cur?.Node != null && !Net.Nodes.Contains(Cur.Node)) Cur = null;
			Refresh(); return;
		}
		if (Tool == Mode.Route)
		{
			if (h == null || Busy) return;
			if (SlowAt(sp) is { } slow) { TakeSlow(slow); return; } Old = null;
			if (RtA == null || (RtB != null && Plan == null)) { RtA = EndAt(sp, h.Value); RtB = null; Plan = null; Show(); Hint(); return; }
			wide = null; if (RtB == null) { var e = EndAt(sp, h.Value); if (PeekFits(e)) { KeepPeek(); return; } RtB = e; RunRoute(); return; }
			// a route is shown: a new tap starts again from there
			RtA = EndAt(sp, h.Value); RtB = null; Plan = null; Show(); Hint(); return;
		}
		if (Tool != Mode.Pieces) return;
		if (Lift != null) LiftStop();
		var ring = EndNear(sp);
		if (ring == null && !Branch && h != null && !NewLine && Net.JunctionNear(h.Value.X, h.Value.Z, Math.Max(8, Cam.Dist * 0.03f) * 0.8f) is { } jn) { Cur = null; Plan = null; LiftBy(jn, 0); return; }
		if (ring != null && !Branch) { Cur = BuildStart.Of(ring); NewLine = false; Refresh(); return; }
		if (h == null) return;
		if (Branch)
		{
			var q = Net.NearestOnTrack(h.Value.X, h.Value.Z, Math.Max(6, Cam.Dist * 0.03f));
			if (q == null) { Nope("Tap on a track to branch off it"); return; }
			var seg = q.Value.seg; if (TrackNet.JoinAt(seg, q.Value.t) is not { } t) { Nope("This piece is too short for a junction: tap a little further along"); return; }
			var p = TrackGeo.Point(seg, t); float hd = p.h;
			// the branch leaves in the direction the camera looks along the track
			var f = -Cam.GlobalTransform.Basis.Z; if (MathF.Cos(hd) * f.X + MathF.Sin(hd) * f.Z < 0) hd += Mathf.Pi;
			float g = TrackGeo.Grade(seg, t) * (hd == p.h ? 1 : -1);
			Cur = new BuildStart { JuncSeg = seg, JuncT = t, X = p.x, Z = p.z, Y = TrackGeo.Y(seg, t), H = TrackGeo.WrapPi(hd), G = g };
			if (Dir == 0) Dir = 1;
			Branch = false; Info = "Junction: choose a curve and tap Place."; Refresh(); return;
		}
		if (NewLine || Cur == null)
		{
			if (!NewLine && Net.Segs.Count > 0) { Hint(); return; }
			var f = -Cam.GlobalTransform.Basis.Z; float hd = MathF.Atan2(f.Z, f.X);
			hd = MathF.Round(hd / Planner.Turn) * Planner.Turn;   // square to the 22.5° pieces
			Cur = new BuildStart { X = h.Value.X, Z = h.Value.Z, Y = TrackGeo.Ground0(h.Value.X, h.Value.Z) + TrackGeo.FormationDrop, H = hd };
			NewLine = false; Info = "New line: ⟲ ⟳ turn it, choose a piece and tap Place."; Refresh();
		}
	}

	bool BeginStroke(Vector2 sp)
	{
		var h = Pick(sp); if (h == null) return false;
		// press on the end of the ghost: draw on from there
		Discard();
		var n = EndNear(sp);
		if (n != null) { strokeStart = BuildStart.Of(n); stroke = new List<Vector2> { new(n.X, n.Z) }; }
		else
		{
			var q = Net.NearestOnTrack(h.Value.X, h.Value.Z, Math.Max(4, Cam.Dist * 0.012f));
			if (q != null && TrackNet.JoinAt(q.Value.seg, q.Value.t) is { } t) { var seg = q.Value.seg; var p = TrackGeo.Point(seg, t); strokeStart = new BuildStart { JuncSeg = seg, JuncT = t, X = p.x, Z = p.z, Y = TrackGeo.Y(seg, t), H = p.h, G = TrackGeo.Grade(seg, t) }; juncPick = true; }
			else { strokeStart = new BuildStart { X = h.Value.X, Z = h.Value.Z }; juncPick = false; }
			stroke = new List<Vector2> { new(h.Value.X, h.Value.Z) };
		}
		strokeSnap = null; lastMake = 0; return true;
	}
	bool juncPick;

	void MoveStroke(Vector2 sp)
	{
		var h = Pick(sp); if (h == null || stroke == null) return;
		var l = stroke[^1]; if (new Vector2(h.Value.X - l.X, h.Value.Z - l.Y).Length() < 2.5f) return;
		stroke.Add(new Vector2(h.Value.X, h.Value.Z));
		// a junction start: the branch leaves on the side the finger went
		if (juncPick && stroke.Count == 3)
		{
			var s = strokeStart; var dv = stroke[^1] - stroke[0];
			if (MathF.Cos(s.H) * dv.X + MathF.Sin(s.H) * dv.Y < 0) { s.H = TrackGeo.WrapPi(s.H + Mathf.Pi); s.G = -s.G; }
		}
		var snap = EndNear(sp, strokeStart.Node); strokeSnap = snap;
		double now = Time.GetTicksMsec();
		if (now - lastMake > 60) { lastMake = now; MakeStroke(); }
		ghost.ShowTrail(stroke, (x, z) => main.World.T.Surface(x, z), Cam.Dist);
	}

	void MakeStroke()
	{
		var st = new BuildStart { Node = strokeStart.Node, JuncSeg = strokeStart.JuncSeg, JuncT = strokeStart.JuncT, X = strokeStart.X, Z = strokeStart.Z, Y = strokeStart.Y, H = strokeStart.H, G = strokeStart.G };
		drawn = stroke; Plan = Planner.Draw(Net, st, stroke, strokeSnap, RailSettings.FollowProfile ? ProfileMode.Follow : ProfileMode.EvenToGround); if (!RailSettings.FollowProfile) Net.CheckEven(Plan, st, strokeSnap);
		Info = Plan == null ? "Keep drawing…" : Plan.Msg + (Plan.Ok ? ". ✓ builds it, ✕ throws it away." : "");
		Show();
	}

	void EndStroke()
	{
		if (stroke == null) return;
		MakeStroke();
		stroke = null; strokeFinger = -1; ghost.ShowTrail(null, null, 0);
		if (Plan == null) { Info = "Too short: draw a longer line."; Changed?.Invoke(); }
	}

	// ---- for checks: a stroke from world points
	public void TestStroke(List<Vector2> pts, TNode from = null, TNode to = null)
	{
		strokeStart = from != null ? BuildStart.Of(from) : new BuildStart { X = pts[0].X, Z = pts[0].Y }; juncPick = false;
		stroke = new List<Vector2>(pts); strokeSnap = to; MakeStroke(); stroke = null;
	}
}
