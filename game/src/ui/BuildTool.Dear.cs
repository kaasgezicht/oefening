using System;
using System.Linq;
using Godot;

namespace Trein;

// A very expensive line (over € 1 million, or more than 1 km of tunnel) is said plainly, in amber. For a route the other ways to go
// (Scenic, Direct, Tunnels, Surface) are tried on a worker while the plan is already on screen, and the cheapest one's price is named.
public partial class BuildTool
{
	public const double DearCost = 1e6; public const float DearTunnel = 1000;
	public static bool Dear(Plan p) => p != null && p.Ok && p.Pieces != null && (Money.PlanCost(p) > DearCost || p.Tunnel > DearTunnel);
	public static string PreferName(Route.Prefer p) => p == Route.Prefer.Tunnel ? "Tunnels" : p.ToString();
	Plan dearFor; string dearText = "";
	public bool DearLooking;   // the other ways are being tried

	string DearLine(Plan p)
	{
		if (!Dear(p) || main.World?.Money?.Free == true) return "";
		return "\n" + (p.Tunnel > DearTunnel ? $"Very expensive: {p.Tunnel / 1000:0.0} km of tunnel" : "Very expensive") + (dearFor == p && dearText != "" ? "\n" + dearText : "");
	}

	/// the plan of a found route, as Search makes it
	Plan PlanOf(Route.Result res, Route.End a, Route.End b, Route.Prefer prefer)
	{
		var st = a.Node != null ? BuildStart.Of(a.Node) : new BuildStart { X = a.X, Z = a.Z, Y = a.Y, H = res.H0 };
		if (a.JuncSeg != null) { st.JuncSeg = a.JuncSeg; st.JuncT = a.JuncT; st.G = TrackGeo.Grade(a.JuncSeg, a.JuncT) * (MathF.Abs(TrackGeo.WrapPi(res.H0 - a.H)) < 1 ? 1 : -1); }   // leaves the line along it
		if (RailSettings.FollowProfile) return Planner.Make(st, res.Pieces, b.Node, ProfileMode.Follow, target: res.Target, smooth: prefer == Route.Prefer.Tunnel);
		var p = Planner.Make(st, res.Pieces, b.Node, ProfileMode.EvenToGround); Net.CheckEven(p, st, b.Node); return p;
	}

	/// tries the other ways for a dear route; a newer search or leaving the tool cancels it
	void LookCheaper(Route.End a, Route.End b, Route.Prefer used, Plan plan)
	{
		dearFor = null; dearText = ""; DearLooking = false; if (!Dear(plan) || main.World?.Money?.Free == true) return;
		int run = routeRun; double cost = Money.PlanCost(plan); dearFor = plan; dearText = "Looking for a cheaper way…"; DearLooking = true;
		Jobs.Run(() =>
		{
			(Route.Prefer way, double cost)? best = null;
			foreach (var way in Enum.GetValues<Route.Prefer>())
			{
				if (way == used) continue; var res = Route.Plan(a, b, way, () => run != routeRun); if (run != routeRun) return null; if (res == null) continue;
				var p = PlanOf(res, a, b, way); if (p.Ok && (best == null || Money.PlanCost(p) < best.Value.cost)) best = (way, Money.PlanCost(p));
			}
			return new object[] { best };
		}, r =>
		{
			if (r == null || run != routeRun) return; DearLooking = false; if (dearFor != Plan) return;
			var best = ((Route.Prefer way, double cost)?)r[0];
			dearText = best != null && best.Value.cost < cost * 0.85 ? $"Cheaper: {PreferName(best.Value.way)}, € {Money.F(best.Value.cost)}" : "No cheaper way there: go part-way first, or choose a nearer place";
			Show();
		});
	}
}
