using System;
using System.Collections.Generic;
using Godot;

namespace Trein;

// A station placed away from the track brings its own piece of line (the web's makeSiding): a straight, level siding with two free
// ends, to be joined to the railway later. Until it is built the siding is a planned piece the ghost station stands on (Net.Siding).
public partial class BuildTool
{
	public const float SidingLen = 70, SidingTurn = Planner.Turn / 3;   // turned in steps of 7.5°: three make one curve piece
	public Plan SidePlan;         // the siding of the ghost station (null: it stands on a line)
	float? sgH;                   // its heading, once chosen
	Vector2 sgAt;
	string sideBad;               // why it cannot lie here
	public bool SidingFree => SG != null && SidePlan != null;
	/// room for the platform with 11 m or more of plain track at both ends
	static float SidingL(Station g) => Math.Max(SidingLen, 2 * TrackNet.PlatformHalf(g) + 24);

	/// the ghost on open ground: its siding lies across the view, or along the nearest line when there is one within 250 m, the building behind it
	void SidingAt(Vector3 h)
	{
		var f = -Cam.GlobalTransform.Basis.Z; var g = SG ?? new Station { Len = 44 };
		if (sgH == null)
		{
			float hd = MathF.Atan2(f.Z, f.X) + Mathf.Pi / 2; var q = Net.NearestOnTrack(h.X, h.Z, 250);
			sgH = q != null ? TrackGeo.Point(q.Value.seg, q.Value.t).h : MathF.Round(hd / Planner.Turn) * Planner.Turn;
		}
		sgAt = new Vector2(h.X, h.Z); bool first = SG == null; SG = g; SidingMake();
		if ((first || !sgSideSet) && Net.StationFrame(g) is { } fr) { g.Side = fr.Basis.Z.X * f.X + fr.Basis.Z.Z * f.Z >= 0 ? 1 : -1; }
		StationCheck();
	}

	/// lays the planned siding at sgAt: level, halfway between the highest and the lowest ground under it (as much dug as filled)
	void SidingMake()
	{
		var g = SG; float L = SidingL(g), hd = sgH.Value, c = MathF.Cos(hd), s = MathF.Sin(hd), x0 = sgAt.X - c * L / 2, z0 = sgAt.Y - s * L / 2, lo = 1e9f, hi = -1e9f; sideBad = null; bool wet = false;
		var T = TrackGeo.T; if (Math.Min(x0, x0 + c * L) < 12 || Math.Min(z0, z0 + s * L) < 12 || Math.Max(x0, x0 + c * L) > T.W - 12 || Math.Max(z0, z0 + s * L) > T.W - 12) sideBad = "Too close to the edge of the world";
		for (float t = 0; t <= L; t += 2)
		{
			float x = x0 + c * t, z = z0 + s * t, gy = TrackGeo.Ground0(x, z); lo = Math.Min(lo, gy); hi = Math.Max(hi, gy);
			var (ws, wp) = TrackGeo.Water0(x, z); wet |= wp > 0 && ws > gy - 0.2f;
		}
		float y = (lo + hi) / 2 + TrackGeo.FormationDrop;
		for (float t = 0; t <= L && sideBad == null; t += 3) { var n = Net.NearestOnTrack(x0 + c * t, z0 + s * t, 6); if (n != null && MathF.Abs(TrackGeo.Y(n.Value.seg, n.Value.t) - y) < 9) sideBad = "Other track is in the way"; }
		var st = new BuildStart { X = x0, Z = z0, Y = y, H = hd };
		SidePlan = Planner.Make(st, new List<Piece> { new() { X0 = x0, Z0 = z0, H0 = hd, L = L } }, null, ProfileMode.Fixed, 0);
		if (wet) sideBad ??= "The water is in the way"; else if (SidePlan.Bridge > 0 || SidePlan.Tunnel > 0) sideBad ??= $"Too steep here: the ground rises {hi - lo:0} m over the {L:0} m of track";
		var p = SidePlan.Pieces[0];
		Net.Siding = new Seg { Id = -7, A = -1, B = -2, X0 = p.X0, Z0 = p.Z0, H0 = p.H0, L = p.L, Y0 = y, Y1 = y };
		g.Seg = -7; g.T = L / 2;
	}

	/// turns the siding with its station
	public void StationTurn(int d) { if (!SidingFree) return; sgH = TrackGeo.WrapPi(sgH.Value + d * SidingTurn); SidingMake(); StationCheck(); }

	public string GhostLabel => ghost?.LabelText ?? "";

	/// the price of the ghost station, with its siding, and what it is; or why it cannot be built
	public string StationLabel()
	{
		if (SG == null) return ""; if (!SGOk) return "Cannot build\n" + sgWhy;
		var M = main.World?.Money; double c = Money.StationCost + (SidePlan != null ? Money.PlanCost(SidePlan) : 0);
		string price = M?.Free == true ? "Free" : "€ " + Money.F(c) + (M != null && !M.Has(c) ? " (on loan)" : "");
		return price + $"\n{(SG.Town ? "Grand station" : "Station")} · platform {SG.Len:0} m" + (SidePlan != null ? $"\nwith its own {SidePlan.Length:0} m of level track" : "");
	}
}
