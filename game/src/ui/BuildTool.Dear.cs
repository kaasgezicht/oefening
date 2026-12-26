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
		if (main.World?.Money?.Free == true) return ""; if (!Dear(p)) return dearFor == p && dearText != "" ? "\n" + dearText : "";
		return "\n" + (p.Tunnel > DearTunnel ? $"Very expensive: {p.Tunnel / 1000:0.0} km of tunnel" : "Very expensive") + (dearFor == p && dearText != "" ? "\n" + dearText : "");
	}

	/// the plan of a found route, as Search makes it
	Plan PlanOf(Route.Result res, Route.End a, Route.End b, Route.Prefer prefer)
	{
		var p = Planner.FromRoute(Net, res, a, b, prefer); if (!RailSettings.FollowProfile) Net.CheckEven(p, p.Start, p.Snap); return p;
	}

	public const float WhyFrom = 100;   // metres of tunnel in a route from which the label says what they are for
	Plan whyFor; string whyText = "";
	string WhyLine(Plan p) => p != null && p.Ok && whyFor == p && whyText != "" ? "\n" + whyText : "";
	static string Way(float m) => m >= 1000 ? FormattableString.Invariant($"{m / 1000:0.0} km") : $"{MathF.Round(m / 10) * 10:0} m";
	/// what the tunnels of a route are for, next to the line along the ground (round: the way Surface finds, null when there is none)
	public static string WhyTunnel(Plan p, Route.Prefer used, Plan round)
	{
		if (p == null || !p.Ok || p.Tunnel < WhyFrom) return "";   // (its length is in the line above already)
		if (used == Route.Prefer.Surface) return $"Needs the tunnel: no way over the ground within {RailSettings.LimitText}";
		if (round?.Ok != true || round.Tunnel > Math.Max(80, p.Tunnel * 0.4f)) return $"No way round within {RailSettings.LimitText}";
		float more = round.Length - p.Length; return more >= 100 ? $"The tunnel saves {Way(more)} round the hill" : $"Surface needs no such tunnel: {Way(round.Length)}";
	}

	/// on a worker, while the plan is on screen: what its tunnels are for, and for a dear route the price of the other ways. A newer search or leaving the tool cancels it
	void LookCheaper(Route.End a, Route.End b, Route.Prefer used, Plan plan)
	{
		dearFor = whyFor = null; dearText = whyText = ""; DearLooking = false; bool dear = (Dear(plan) || plan?.Ok == true && main.World?.Money?.Short(Money.PlanCost(plan)) != null) && main.World?.Money?.Free != true, why = plan?.Ok == true && plan.Tunnel >= WhyFrom; whyFor = plan;
		if (why && used == Route.Prefer.Surface) { whyText = WhyTunnel(plan, used, null); why = false; } if (!dear && !why) return;
		int run = routeRun; double cost = Money.PlanCost(plan); if (dear) { dearFor = plan; dearText = "Looking for a cheaper way…"; } DearLooking = true;
		var near = Net.NearFor(a, b); Jobs.Run(() =>
		{
			(Route.Prefer way, double cost)? best = null; Plan round = null;
			foreach (var way in Enum.GetValues<Route.Prefer>())
			{
				if (way == used || !dear && way != Route.Prefer.Surface) continue; var res = Route.Plan(a, b, way, () => run != routeRun, near); if (run != routeRun) return null; if (res == null) continue;
				var p = PlanOf(res, a, b, way); if (way == Route.Prefer.Surface) round = p; if (p.Ok && (best == null || Money.PlanCost(p) < best.Value.cost)) best = (way, Money.PlanCost(p));
			}
			return new object[] { best, round };
		}, r =>
		{
			if (r == null || run != routeRun) return; DearLooking = false; if (whyFor != Plan) return;
			if (why) whyText = WhyTunnel(plan, used, (Plan)r[1]);
			var best = ((Route.Prefer way, double cost)?)r[0];
			if (dear) dearText = best != null && best.Value.cost < cost * 0.85 ? $"Cheaper: {PreferName(best.Value.way)}, € {Money.F(best.Value.cost)}" : "No cheaper way there: go part-way first, or choose a nearer place";
			Show();
		});
	}
}
