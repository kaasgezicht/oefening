using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The rescue helicopter's work (the web's rescue.js): three missions on offer at a time, one taken at a time.
//  - Injured hiker: lying high on a steep slope (no landing there), a companion waving, smoke over them. Hover, lower the hook (it
//    catches by itself), reel them in, fly back to a helipad: paid on landing.
//  - Boat capsized: an upturned boat at sea, two people in the swell. Lift both, then back to a pad.
//  - Supply drop: a crate on the pad. Hook it, fly it to a lighthouse or a village far off, set it down in the ring: paid when it stands inside.
// Cancelling costs a tenth of the pay (at least €1,000) and the board tells what became of the people; lives saved and lost are counted.
// The winch: pay out (3 m/s, the door opens first), reel in (2 m/s), up to 60 m; the hook swings on its cable (a damped pendulum from
// the hoist), rests on the ground and floats on water. Plain C#; the helicopter's card and PlaneView show it.
public class Rescue
{
	public class Thing { public string Kind; public float X, Z, Y, Rot; public bool Person, Swim, Crate, Wave, Aboard, Hooked, Dropped, Inside; }
	public class Mission { public string Type, Place, Kind; public float X, Z, Y, D, Pay; public List<Thing> T = new(); public int Need, AboardN; public Vector3 Pad; public double T0; }
	public static readonly Vector3 Hoist = new(0.9f, 1.12f, 1.02f); public const float MaxL = 60;
	public List<Mission> Offers = new(); public Mission M; public int Saved, Lost;
	public float WL; public Vector3 Hook, HV; public Thing Load; public bool OnGroundHook, DoorLatched; public int WinchDir;   // −1 lowers, +1 raises
	public Plane PL; public Terrain T; public Coast Coast; public Villages Vil; public Money Money; public Action<string> Say = _ => { };
	public Func<Vector3, (float x, float z, float h)?> Pad = _ => null;
	readonly Random rnd = new(); float R() => (float)rnd.NextDouble();
	double clock; double warnT = -99, owT = -99;

	string VName(float x, float z) => Vil?.Nearest(x, z, 1e9f)?.Name ?? "the coast";
	bool Wet(float x, float z) => PL.Water(x, z);

	(float x, float z, float y, float d)? HikerSpot(Vector3 p)
	{
		(float x, float z, float y, float d, float sc)? best = null;
		for (int k = 0; k < 500; k++)
		{
			float a = R() * 6.283f, d = 1200 + R() * Math.Min(7000, T.W * 0.4f), x = p.X + MathF.Cos(a) * d, z = p.Z + MathF.Sin(a) * d; if (x < 60 || z < 60 || x > T.W - 60 || z > T.W - 60) continue;
			float h = T.SampleH(x, z); if (Wet(x, z) || h < p.Y + 60) continue;
			float gx = (T.SampleH(x + 6, z) - T.SampleH(x - 6, z)) / 12, gz = (T.SampleH(x, z + 6) - T.SampleH(x, z - 6)) / 12, sl = MathF.Sqrt(gx * gx + gz * gz); if (sl < 0.32f || sl > 1.2f) continue;
			float sc = h + sl * 80; if (best == null || sc > best.Value.sc) best = (x, z, h, d, sc);
		}
		return best == null ? null : (best.Value.x, best.Value.z, best.Value.y, best.Value.d);
	}
	(float x, float z, float d)? SeaSpot(Vector3 p)
	{
		if (T.Sea == null) return null;
		for (int k = 0; k < 600; k++)
		{
			float a = R() * 6.283f, d = 900 + R() * Math.Min(6000, T.W * 0.35f), x = p.X + MathF.Cos(a) * d, z = p.Z + MathF.Sin(a) * d; if (x < 200 || z < 200 || x > T.W - 200 || z > T.W - 200 || !Wet(x, z)) continue;
			bool ok = true; for (int j = 0; j < 8 && ok; j++) { float b = j / 8f * 6.283f; if (!Wet(x + MathF.Cos(b) * 180, z + MathF.Sin(b) * 180)) ok = false; } if (ok) return (x, z, d);
		}
		return null;
	}
	(float x, float z, float y, float d, string name, string kind)? DropSpot(Vector3 p)
	{
		var C = new List<(float x, float z, float r, string kind, string name)>();
		foreach (var l in Coast?.L ?? new()) C.Add((l.X, l.Z, 30, "lighthouse", "the lighthouse near " + VName(l.X, l.Z)));
		foreach (var v in Vil?.List ?? new()) C.Add((v.X, v.Z, v.R + 30, "village", v.Name));
		var far = C.Where(c => { float d = new Vector2(c.x - p.X, c.z - p.Z).Length(); return d > 1500 && d < 12000; }).ToList(); if (far.Count == 0) return null;
		var pick = far[rnd.Next(far.Count)];
		for (int k = 0; k < 300; k++)
		{
			float a = R() * 6.283f, r = pick.r + R() * 60, x = pick.x + MathF.Cos(a) * r, z = pick.z + MathF.Sin(a) * r; if (Wet(x, z)) continue;
			bool ok = true; for (int j = 0; j < 8 && ok; j++) { float b = j / 8f * 6.283f; if (Wet(x + MathF.Cos(b) * 16, z + MathF.Sin(b) * 16) || MathF.Abs(T.SampleH(x + MathF.Cos(b) * 12, z + MathF.Sin(b) * 12) - T.SampleH(x, z)) > 2.2f) ok = false; }
			if (ok && !(Vil?.Houses.Any(h => !h.Gone && new Vector2(h.X - x, h.Z - z).Length() < 16) ?? false)) return (x, z, T.SampleH(x, z), new Vector2(x - p.X, z - p.Z).Length(), pick.name, pick.kind);
		}
		return null;
	}

	/// three missions on offer from a helipad at p
	public List<Mission> Offer(Vector3 p)
	{
		var L = new List<Mission>();
		if (HikerSpot(p) is { } h) L.Add(new Mission { Type = "hiker", X = h.x, Z = h.z, Y = h.y, D = h.d, Place = VName(h.x, h.z), Pay = MathF.Round((20000 + h.d * 8) / 500) * 500 });
		if (SeaSpot(p) is { } s) L.Add(new Mission { Type = "sea", X = s.x, Z = s.z, Y = T.Sea.Value, D = s.d, Place = VName(s.x, s.z), Pay = MathF.Round((30000 + s.d * 10) / 500) * 500 });
		if (DropSpot(p) is { } q) L.Add(new Mission { Type = "supply", X = q.x, Z = q.z, Y = q.y, D = q.d, Place = q.name, Kind = q.kind, Pay = MathF.Round((12000 + q.d * 6) / 500) * 500 });
		return Offers = L;
	}
	public static string Title(Mission m) => m.Type == "hiker" ? $"Injured hiker above {m.Place}" : m.Type == "sea" ? $"Boat capsized off {m.Place}" : $"Medical supplies for {m.Place}";
	public static string What(Mission m) => m.Type == "hiker" ? "Winch them up from the slope and bring them to a helipad: an ambulance waits" : m.Type == "sea" ? "Two people in the water: winch both up, then back to a helipad" : "Hook the crate on the helipad, fly it there and lower it into the ring";

	public void Accept(Mission m, Vector3 pad, float padH)
	{
		if (M != null) { Say("Finish or cancel the current mission first"); return; }
		if (m.Type == "hiker") { m.T.Add(new Thing { Kind = "lying", X = m.X, Z = m.Z, Y = m.Y, Person = true }); float a = R() * 6.283f; float x = m.X + MathF.Cos(a) * 2.2f, z = m.Z + MathF.Sin(a) * 2.2f; m.T.Add(new Thing { Kind = "stand", X = x, Z = z, Y = PL.Ground(x, z), Wave = true }); }
		if (m.Type == "sea") { m.T.Add(new Thing { Kind = "boat", X = m.X, Z = m.Z, Y = T.Sea.Value, Rot = R() * 6.283f }); foreach (int sd in new[] { -1, 1 }) m.T.Add(new Thing { Kind = "swim", X = m.X + sd * 5, Z = m.Z + 3, Y = T.Sea.Value, Person = true, Swim = true }); }
		if (m.Type == "supply") { float c = MathF.Cos(padH), sn = MathF.Sin(padH); float x = pad.X + c * 4 - sn * 6, z = pad.Z + sn * 4 + c * 6; m.T.Add(new Thing { Kind = "crate", X = x, Z = z, Y = PL.Ground(x, z), Crate = true }); }
		m.Pad = pad; m.Need = m.T.Count(t => t.Person); m.AboardN = 0; m.T0 = clock; M = m; Offers.Remove(m);
		Say($"Mission: {Title(m)} — {What(m)}");
	}
	static readonly Dictionary<string, string[]> Grief = new()
	{
		["hiker"] = new[] { "Nobody else could reach the slope above {0} in time. The hiker died of the cold that night.", "The mountain rescue team found the hiker above {0} the next morning. Too late." },
		["sea"] = new[] { "The lifeboat from {0} came too late. Both of them drowned.", "Only the upturned boat was found off {0}. The two fishermen were never seen again." },
		["supply"] = new[] { "The medicine never reached {0}. An old man there died waiting for it.", "Without the supplies, a child in {0} could not be treated in time." },
	};
	public void Cancel()
	{
		var m = M; if (m == null) return; float fee = Math.Max(1000, MathF.Round(m.Pay * 0.1f / 100) * 100); int lives = m.Type == "sea" ? Math.Max(1, m.Need - m.AboardN) : 1;
		Money?.Spend(fee, "mission cancelled"); Lost += lives; M = null; Load = null;
		Say($"Mission cancelled (−€ {Money.F(fee)}). " + string.Format(Grief[m.Type][rnd.Next(2)], m.Place));
	}
	public void Complete(string how) { var m = M; Money?.Earn(m.Pay, m.Type == "supply" ? "supplies delivered" : "rescue"); var lb = Ledger.Current; lb?.Add("plane:heli", "Rescue helicopter", "plane", "inc", m.Pay); lb?.Add("plane:heli", "Rescue helicopter", "plane", "missions", 1); lb?.Add("plane:heli", "Rescue helicopter", "plane", "lives", m.Type == "supply" ? 0 : m.Need); Saved += m.Type == "supply" ? 0 : m.Need; Say($"{how} € {Money.F(m.Pay)} ({Saved} lives saved)"); M = null; Load = null; Offers.Clear(); }

	Vector3 Anchor() => PL.P + PL.Q * Hoist;
	public float WaveY(Thing t) => (Coast?.On == true ? Coast.Height(t.X, t.Z, Coast.ShaderTime) : T.Sea ?? t.Y) - 0.25f + MathF.Sin((float)clock * 1.7f + t.X) * 0.08f;

	/// the winch and the mission, each frame the helicopter flies
	public void Step(float dt)
	{
		clock += dt; if (PL == null || !PL.On || PL.K != Plane.Heli) return;
		var A = Anchor(); int dir = WinchDir;
		if (dir < 0) DoorLatched = true; if (Load != null && Load.Person && dir == 0) dir = 1; if (dir > 0 && WL < 0.05f && Load == null) DoorLatched = false;
		if (dir < 0 && PL.AnDoor < 0.95f) { }
		else if (dir < 0) WL = Math.Min(MaxL, WL + dt * 3); else if (dir > 0) WL = Math.Max(0, WL - dt * 2);
		PL.WinchOpen = WL > 0.05f || dir < 0 || DoorLatched;
		if (Hook == Vector3.Zero) Hook = A + Vector3.Down * 0.45f;
		int n = Math.Max(1, (int)MathF.Ceiling(dt / 0.01f)); float st = dt / n;
		for (int i = 0; i < n; i++)
		{
			HV.Y -= 9.81f * st; HV *= 1 - st * 0.6f; Hook += HV * st; float L = Math.Max(0.45f, WL + 0.45f); var d = Hook - A; float dl = d.Length();
			if (dl > L) { var u = d / dl; Hook = A + u * L; float vn = HV.Dot(u), an2 = PL.V.Dot(u); if (vn > an2) HV -= (vn - an2) * u; }
			float ld = Load != null ? (Load.Crate ? 0.95f : 1.6f) : 0, gy = PL.Water(Hook.X, Hook.Z) ? (PL.WaterY(Hook.X, Hook.Z) ?? 0) - 0.2f : PL.Ground(Hook.X, Hook.Z);
			if (Hook.Y - 0.45f - ld < gy) { Hook.Y = gy + 0.45f + ld; if (HV.Y < 0) HV.Y = 0; HV.X *= 1 - st * 8; HV.Z *= 1 - st * 8; OnGroundHook = true; } else OnGroundHook = false;
		}
		if (WL < 0.05f) { Hook = A + Vector3.Down * 0.45f; HV = Vector3.Zero; }
		var m = M; if (m == null) return;
		if (Load == null && WL > 0.5f)
			foreach (var t in m.T)
			{
				if (!(t.Person || t.Crate) || t.Aboard || t.Dropped) continue; float ty = t.Swim ? WaveY(t) : t.Y;
				if (new Vector2(Hook.X - t.X, Hook.Z - t.Z).Length() < 3.2f && MathF.Abs(Hook.Y - (ty + 1.0f)) < 2.6f) { Load = t; t.Hooked = true; Say(t.Crate ? "Crate hooked: lift it and fly it to the ring" : "Hooked! Reeling them in…"); break; }
			}
		if (Load != null)
		{
			var t = Load; t.X = Hook.X; t.Z = Hook.Z; t.Y = Hook.Y - 0.45f - (t.Crate ? 0.95f : 1.6f);
			if (WL < 0.05f) { if (t.Person) { t.Aboard = true; m.AboardN++; Load = null; Say(m.AboardN < m.Need ? $"{m.AboardN} on board — one more in the water" : "On board! Fly to a helipad: the ambulance is waiting"); } else t.Inside = true; }
			else if (t.Crate) t.Inside = false;
			if (t.Crate && OnGroundHook && !t.Inside)
			{
				float dr = new Vector2(t.X - m.X, t.Z - m.Z).Length();
				if (dr < 12) { t.Dropped = true; Load = null; Complete($"Supplies delivered to {m.Place}!"); return; }
				if (clock - owT > 6) { owT = clock; Say($"Not inside the ring yet ({dr:0} m off): lift it and set it down in the ring"); }
			}
			if (t != null && t.Person && !t.Aboard && PL.Speed > 22 && clock - warnT > 8) { warnT = clock; Say("Slow down: someone is hanging on the line!"); }
		}
		if (m.Need > 0 && m.AboardN >= m.Need && WL < 0.05f && PL.OnG > 0 && PL.Speed < 1 && Pad(PL.P) is { } pd && new Vector2(PL.P.X - pd.x, PL.P.Z - pd.z).Length() < 16)
			Complete(m.Type == "sea" ? "Both survivors handed to the ambulance. Well flown!" : "The hiker is in the ambulance. Well flown!");
	}
	public string Hud()
	{
		var m = M; if (m == null) return WL > 0.05f ? $" · winch {WL:0} m" : "";
		var t = m.T.FirstOrDefault(q => (q.Person || q.Crate) && !q.Aboard && !q.Dropped); string s;
		if (t != null && !t.Hooked) s = $"{(t.Crate ? "crate" : "person")} {new Vector2(PL.P.X - t.X, PL.P.Z - t.Z).Length():0} m";
		else if (m.Type == "supply") s = $"ring at {m.Place} {new Vector2(PL.P.X - m.X, PL.P.Z - m.Z).Length() / 1000:0.0} km";
		else s = $"{m.AboardN}/{m.Need} aboard · helipad";
		return $" · {Title(m)}: {s} · winch {WL:0} m";
	}
}
