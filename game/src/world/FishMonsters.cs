using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// Sea monsters while fishing (plan step SM1), only with the setting "under water and while fishing". A meeting is rare, announced and worth it. It has its own dice and
/// touches the boat only through a few numbers that are neutral without it (Scatter, Pull, Limit), so without the setting fishing is the same number for number.
/// The squid in the net: gulls leave, the shoal scatters, something slow under the boat; whoever has the net in by then is left alone. Else it holds net and stern:
/// cut the net, pull loose at full ahead (a full net tears), or the lamps on it: six seconds in the eyes and it lets go, and has driven the shoal into the net.
public class FishMonsters
{
	public Fishing F; public Terrain T; public Coast C; public Func<double> Days = () => 0; public Action Slow = () => { };
	public Func<bool> Setting = () => Settings.D.SeaMonsters >= 2, Gentle = () => Settings.D.Fright == 0; public bool On => Setting();
	public const int CalmTrips = 3; public const float DeepFrom = 20, SignsS = 24, HoldMax = 60, LampS = 6, PullS = 16, RestDays = 2, Leaves = 260; public const double CutCost = 2000, RepairFull = 5000;
	readonly Random rnd; public FishMonsters(int seed) => rnd = new Random(seed * 53 + 17);
	// ---- now: "" nothing, "signs", "hold", "off" (it swims away)
	public string St = ""; public float T0, Shine, Loose, Out; public Vector3 P, Dir = Vector3.Right; public bool Up = true; float wait = -1, ang; bool met, asked; Vector2 from; int told;
	public int Meetings, Fled, Cut, Pulled, Dazzled, Lost, Tows, Knocks, Plops; public string Last;
	/// the boat's hull, the same for every boat you take out, as its gear is
	public float Hull = 1; public double LastDay = -99;
	// ---- what the boat and the net feel of it
	public float Scatter; public float Pull => St == "hold" ? 0.22f + (F.Order == 3 ? 0.22f : 0) : 0; public bool Holding => St == "hold"; public bool About => St is "signs" or "hold"; public bool GullsGone => About;
	public float Limit(float v) => !On ? v : St == "hold" ? Math.Clamp(v, -0.4f, 0.4f) : Hull < 0.4f ? Math.Clamp(v, -3, F.SpeedMax * 0.5f) : v;
	public float Signs => Gentle() ? SignsS * 1.5f : SignsS;

	/// how likely one net brings a meeting: about one trip in four (three nets), more at night, in rough weather and with a full, bleeding hold
	public float Chance(bool night, float rough, float full) => 0.08f * (1 + 0.5f * (night ? 1 : 0) + 0.8f * rough + 0.6f * full);
	public bool Rested => F.Log1.Trips >= CalmTrips && Days() - LastDay >= RestDays;
	/// a new trip: another chance
	public void NewTrip() { met = false; asked = false; wait = -1; }
	/// the net goes out
	public void NetOut()
	{
		if (!On || F.Drv == null) return; asked = true; if (met || wait >= 0 || !Rested) return; var b = F.Drv; if (F.SeaDepth(b.X, b.Z) < DeepFrom) return;
		if (rnd.NextDouble() < Chance(F.Night(), F.Rough(), Math.Clamp(F.Of(b).Kg / F.HoldKg, 0, 1))) wait = 14 + 22 * (float)rnd.NextDouble();
	}
	public void Begin()
	{
		var b = F.Drv; if (b == null) return; St = "signs"; T0 = 0; met = true; wait = -1; Shine = Loose = 0; Up = true; told = 0; Meetings++; LastDay = Days(); from = new(b.X, b.Z); ang = b.Hd + 2.2f; P = new Vector3(b.X + MathF.Cos(ang) * 95, C.Level - 9, b.Z + MathF.Sin(ang) * 95); Slow();
		foreach (var (q, s) in F.S) if (q != b && s.St == "fish" && new Vector2(q.X - b.X, q.Z - b.Z).Length() < 600) { s.St = "haul"; s.HaulT = 30; }   // (the others fish on tomorrow: they haul and go home)
	}
	void End(string how, string say) { St = "off"; T0 = 0; Last = how; Out = 1; if (say != null) F.Say(say); }

	public void Step(Coast.Boat b, Fishing.BoatState s, float dt)
	{
		Scatter += Math.Clamp((About && T0 > 4 ? 1 : 0) - Scatter, -dt / 6, dt / 6); if (!On) { if (St != "") { St = ""; } Scatter = 0; wait = -1; return; }
		if (wait >= 0 && St == "" && s.NetSt == "out" && s.Net > 0.5f) { wait -= dt; if (wait <= 0) Begin(); } if (St == "") return; T0 += dt; var at = new Vector2(b.X, b.Z); float c = MathF.Cos(b.Hd), n = MathF.Sin(b.Hd); var stern = new Vector3(b.X - c * 8.9f, C.Level, b.Z - n * 8.9f);
		void To(Vector3 p, float v) { var d = p - P; float L = d.Length(); if (L > 0.05f) { P += d / L * Math.Min(L, v * dt); Dir = Dir.Lerp(d / L, Math.Min(1, dt * 1.5f)).Normalized(); } }
		switch (St)
		{
			case "signs":
				{
					if (told == 0 && T0 > 0.5f) { told = 1; F.Say("The gulls fly up and leave, all at once"); }
					if (told == 1 && T0 > 7) { told = 2; F.Say("The shoal scatters. Something big and slow swims under the boat. Haul the net in and it leaves you alone, or stay and see"); }
					float r = Mathf.Lerp(80, 15, Mathf.SmoothStep(0, 1, Math.Min(1, T0 / (Signs * 0.7f)))); ang += dt * 5.5f / r; if (T0 > Signs - 3 && s.NetSt == "out") To(stern + Vector3.Down * 3, 9); else To(new Vector3(b.X + MathF.Cos(ang) * r, C.Level - (T0 % 9 is > 3 and < 6.5f && T0 > 9 ? 0.9f : 5.5f), b.Z + MathF.Sin(ang) * r), 11);
					if (from.DistanceTo(at) > Leaves) { Fled++; End("fled", "It stays behind. The gulls come back"); break; } if (T0 < Signs) break;
					if (s.NetSt == null) { Fled++; End("fled", "No net, no fish: it loses interest and swims away"); } else if (s.NetSt == "out" && s.Net > 0.4f) { St = "hold"; T0 = 0; s.Lights = false; s.NetWant = false; Knocks++; F.Say("A giant squid holds the net, and your lamps are out! Lamps on it while it looks up, full ahead to pull loose, or cut the net"); }
					break;
				}
			case "hold":
				{
					// it looks over the stern, and ducks now and then; the boat is drawn backwards
					Up = T0 % 7 < 4.6f; var to = stern + Vector3.Down * (Up ? 0.25f : 2.7f); P = new Vector3(Mathf.Lerp(P.X, to.X, Math.Min(1, dt * 4)), P.Y, Mathf.Lerp(P.Z, to.Z, Math.Min(1, dt * 4))); P.Y += Math.Clamp(to.Y - P.Y, -dt * 2.2f, dt * 2.2f); Dir = Dir.Lerp(new Vector3(c, 0, n), Math.Min(1, dt * 3)).Normalized();
					float bx = b.X - c * dt * 0.9f, bz = b.Z - n * dt * 0.9f; if (F.SeaDepth(bx - c * 9, bz - n * 9) > 6) { b.X = bx; b.Z = bz; } s.Wp += 0.35f * dt; s.Wr += 0.22f * MathF.Sin(T0 * 0.8f) * dt;
					bool lit = s.Lights; Hull = Math.Max(0, Hull - (lit ? 0.009f : 0.0045f) * (Gentle() ? 0.5f : 1) * dt); if ((int)(T0 / 5) != (int)((T0 - dt) / 5)) Knocks++;
					if (lit && Up) Shine += dt * (F.Owns("boatlight") ? 1.6f : 1); else Shine = Math.Max(0, Shine - dt * 0.1f); Loose = Math.Clamp(Loose + (F.Order == 3 ? dt / PullS * (1 + 0.4f * F.EngineLv) : -dt / 30), 0, 1);
					if (Hull <= 0) { Tow(b, s); break; }
					if (s.NetSt != "out") { Lost++; End("torn", "The net tore, and the squid is off with the fish. The crew mends the net"); }   // (the strain was too much)
					else if (Shine >= LampS) { Dazzled++; Plops++; s.Fill = Math.Min(F.HoldKg - s.Kg, Math.Max(s.Fill, F.NetCap * 0.85f) * 2); if (F.NearestShoal(b.X, b.Z) is { } q) { s.G ??= q.g; q.g.Stock = 1; } s.NetSt = "haul"; s.Strain = 0.3f; End("lamps", "It blinks, lets go and dives. The shoal it chased is in your net: a double catch!"); }
					else if (Loose >= 1) { Pulled++; Plops++; End("pulled", "Loose! It keeps a corner of the net and sinks away. The fish are still yours"); }
					else if (T0 > HoldMax) { Lost++; Plops++; s.Fill = 0; s.Torn = true; s.NetSt = "haul"; End("lost", "The squid has emptied the net and swims off, quite pleased"); }
					break;
				}
			case "off":
				Up = false; Out = Math.Max(0, 1 - T0 / 7); To(new Vector3(P.X - c * 20, C.Level - 14, P.Z - n * 20), 4.5f); if (T0 > 8) { St = ""; Last ??= ""; } break;
		}
	}
	/// the net cut: the catch in it and the net are gone
	public void CutNet()
	{
		if (St != "hold") return; var s = F.Of(F.Drv); s.Fill = 0; s.Net = 0; s.NetSt = null; s.Strain = 0; s.Snag = s.Torn = false; s.Mend = 45; Cut++; Plops++; F.Money?.Spend(CutCost, "a new net"); End("cut", $"Cut! The squid sinks with the net. A new one: € {Money.F(CutCost)}");
	}
	/// the boat is left: nothing goes on without you
	public void Leave() { if (St == "hold") CutNet(); St = ""; wait = -1; Scatter = 0; }
	void Tow(Coast.Boat b, Fishing.BoatState s)
	{
		Tows++; s.Fill = 0; s.Net = 0; s.NetSt = null; s.Snag = s.Torn = false; s.Strain = 0; s.Mend = 45; s.Lots.Clear(); s.V = 0; F.SetOrder(0); Hull = 0.1f; End("towed", null); St = "";
		if (F.NearestH(b.X, b.Z) is { } q) { float c = MathF.Cos(q.h.Rot), n = MathF.Sin(q.h.Rot); b.X = q.h.X + c * 56; b.Z = q.h.Z + n * 56; b.Hd = WrapHd(q.h.Rot + MathF.PI); s.Py = float.NaN; s.Hd0 = float.NaN; F.Say($"Too much water in the boat: the crew was towed to {q.h.V?.Name ?? "the harbour"}. The catch is gone, everyone is dry"); }
	}
	static float WrapHd(float a) => Mathf.Wrap(a, -MathF.PI, MathF.PI);
	public double RepairCost => Math.Ceiling((1 - Hull) * RepairFull / 100) * 100; public bool Damaged => On && Hull < 0.995f;
	public bool Repair()
	{
		if (!Damaged || !F.AtQuay) return false; double c = RepairCost; if (F.Money != null && !F.Money.Has(c)) { c = Math.Floor(Math.Max(0, F.Money.Cash) / 100) * 100; if (c < 100) { F.Say($"Not enough money: the repair costs € {Money.F(RepairCost)}"); return false; } }
		F.Money?.Spend(c, "boat repair"); Hull = c >= RepairCost ? 1 : Math.Min(1, Hull + (float)(c / RepairFull)); F.Say(Hull > 0.99f ? $"The boat's hull is as good as new: € {Money.F(c)}" : $"Hull repaired to {Hull * 100:0} % for € {Money.F(c)}"); return true;
	}
	/// a short line for the strip in the place of the net's (null: the net's own)
	public string Line => St == "hold" ? F.Of(F.Drv).Lights ? Up ? $"Lamps in its eyes: {Math.Min(99, Shine / LampS * 100):0} %" : "It ducks. Wait..." : Loose > 0.02f ? $"Pulling loose: {Loose * 100:0} %" : "It holds the net!" : St == "signs" && told == 2 ? "Something under the boat" : null;

	public class Saved { public float Hull = 1; public double Day = -99; public bool Met; }
	public Saved Save() => Hull < 1 || LastDay > -90 ? new() { Hull = Hull, Day = LastDay, Met = met } : null;
	public void Load(Saved o) { St = ""; Scatter = 0; wait = -1; asked = false; Shine = Loose = 0; Hull = Math.Clamp(o?.Hull ?? 1, 0.05f, 1); LastDay = o?.Day ?? -99; met = o?.Met == true; }
}
