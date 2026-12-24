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
		var p = Planner.FromRoute(Net, res, a, b, prefer); if (!RailSettings.FollowProfile) Net.CheckEven(p, p.Start, p.Snap); return p;
	}

	/// tries the other ways for a dear route; a newer search or leaving the tool cancels it
	void LookCheaper(Route.End a, Route.End b, Route.Prefer used, Plan plan)
	{
		dearFor = null; dearText = ""; DearLooking = false; if (!Dear(plan) || main.World?.Money?.Free == true) return;
		int run = routeRun; double cost = Money.PlanCost(plan); dearFor = plan; dearText = "Looking for a cheaper way…"; DearLooking = true;
		var near = Net.NearFor(a, b); Jobs.Run(() =>
		{
			(Route.Prefer way, double cost)? best = null;
			foreach (var way in Enum.GetValues<Route.Prefer>())
			{
				if (way == used) continue; var res = Route.Plan(a, b, way, () => run != routeRun, near); if (run != routeRun) return null; if (res == null) continue;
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
