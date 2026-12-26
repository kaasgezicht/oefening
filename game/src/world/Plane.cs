using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The plane (the web's plane.js): the red D17S Staggerwing as a rigid body. Body frame: x forward, y up, z right, origin at the CG.
// Lift curve with a stall at about 16° (flaps add lift and move it; "easy" keeps it on the linear part and limits bank and pitch),
// drag with the gear and flaps, side force; moments for stability, damping and the controls (with propwash at low speed); a
// coordinated rudder. On the ground three wheels (or the belly with the gear up) as springs and dampers with rolling and side
// friction, brakes and a steerable tailwheel. Hard landings, belly landings, the water and the ground end the flight; under a bridge
// earns €1,000. Steps of 8 ms. Plain C#; PlaneView draws it, Ui.Plane flies it.
public class Plane
{
	// the aircraft: the Staggerwing (PL in plane.js) and the DHC-2 Beaver on amphibious floats (PLB in beaver.js)
	public class Spec
	{
		public string Kind, Name; public float Span, S, Mass, Power, PropX, A0 = -0.035f, Cd0 = 0.0205f, Thr0 = 5200, StallA = 0.28f, Float0;
		public Vector3 I, Eye; public Vector3[] Wheels, Belly, Keel; public Vector3 NoseHinge, MainHinge; public float Hk = 1; public Vector3[] Props; public Vector3 Probe; public float WaterCap;
	}
	public static readonly Spec Stag = new()
	{
		Kind = "stag", Name = "Staggerwing", Span = 9.75f, S = 27.5f, Mass = 1900, Power = 336000, PropX = 3.07f, I = new(1700, 4300, 2900), Eye = new(0.8f, 0.7f, -0.22f),
		Wheels = new Vector3[] { new(1.15f, -1.81f, -1.0f), new(1.15f, -1.81f, 1.0f), new(-4.45f, -0.75f, 0) },
		Belly = new Vector3[] { new(1.1f, -0.95f, -0.7f), new(1.1f, -0.95f, 0.7f), new(-4.4f, -0.2f, 0), new(2.4f, -0.8f, 0) },
	};
	public static readonly Spec Beaver = new()
	{
		Kind = "beaver", Name = "Beaver", Span = 14.64f, S = 23.2f, Mass = 2300, Power = 336000, PropX = 3.27f, A0 = -0.07f, Cd0 = 0.034f, Thr0 = 6400, StallA = 0.27f, Float0 = 2.06f,
		I = new(6500, 11000, 8200), Eye = new(0.95f, 0.8f, -0.33f), NoseHinge = new(3.3f, -1.58f, 1.35f), MainHinge = new(-0.1f, -1.62f, 1.78f),
		Wheels = new Vector3[] { new(3.52f, -2.45f, -1.35f), new(3.52f, -2.45f, 1.35f), new(-0.05f, -2.61f, -1.78f), new(-0.05f, -2.61f, 1.78f) },
		Keel = KeelPts(),
	};
	static Vector3[] KeelPts() { var o = new List<Vector3>(); foreach (float z in new[] { -1.35f, 1.35f }) foreach (var (x, y) in new[] { (3.55f, -1.98f), (2.6f, -2.2f), (1.5f, -2.25f), (0.4f, -2.26f), (-0.25f, -2.26f), (-1.2f, -2.13f), (-2.3f, -2.02f), (-3.4f, -1.88f) }) o.Add(new Vector3(x, y, z)); return o.ToArray(); }
	public static readonly Spec CL415 = new()
	{
		Kind = "cl415", Name = "CL-415 water bomber", Span = 28.6f, S = 100.3f, Mass = 14000, Power = 3550000, PropX = 4.95f, A0 = -0.07f, Cd0 = 0.034f, Thr0 = 62000, StallA = 0.27f, Hk = 4.6f, Float0 = 1.65f,
		I = new(130000, 320000, 220000), Eye = new(6.05f, 1.22f, -0.42f), NoseHinge = new(6.6f, -2.45f, 0), MainHinge = new(-0.85f, -2.05f, 1.5f), Probe = new(-0.6f, -2.6f, 0.55f), WaterCap = 6137,
		Props = new Vector3[] { new(4.95f, 2.3f, -4.6f), new(4.95f, 2.3f, 4.6f) },
		Wheels = new Vector3[] { new(6.35f, -3.32f, -0.24f), new(6.35f, -3.32f, 0.24f), new(-0.85f, -3.38f, -1.78f), new(-0.85f, -3.38f, 1.78f) },
		Keel = ClKeel(),
	};
	static Vector3[] ClKeel()
	{
		var o = new List<Vector3>(); foreach (var (x, y) in new[] { (7.4f, -1.5f), (6.2f, -2.3f), (4.8f, -2.55f), (3.2f, -2.6f), (1.5f, -2.6f), (0.2f, -2.6f), (-1.2f, -2.38f), (-2.8f, -2.1f), (-4.4f, -1.8f), (-6.0f, -1.45f) }) foreach (float z in new[] { -0.85f, 0, 0.85f }) o.Add(new Vector3(x, y + MathF.Abs(z) * 0.42f, z));
		foreach (float z in new[] { -11.3f, 11.3f }) foreach (float x in new[] { 1.0f, -1.6f }) o.Add(new Vector3(x, -0.72f, z)); return o.ToArray();
	}
	// the water bomber: water in the tanks (kg = L), the probes (0..1), dropping (seconds left)
	public float WaterKg, ProbeOut, DropT; public Action<Vector3, Vector3, float, float> Splash = (p, v, kg, dt) => { }; public bool Slow;
	public void Drop() { if (K != CL415) return; if (WaterKg < 50) { Say("The tanks are empty: scoop water by skimming a lake or the sea at 100–180 km/h"); return; } if (OnG > 0) { Say("Not on the ground"); return; } DropT = 1.7f; }
	void Scoop(float dt)
	{
		bool skim = OnWater && Speed > 27 && Speed < 50 && GearPos < 0.05f; var K2 = CL415;
		ProbeOut = Math.Clamp(ProbeOut + (skim && WaterKg < K2.WaterCap ? dt * 2 : -dt * 1.5f), 0, 1);
		if (skim && WaterKg < K2.WaterCap) { float was = WaterKg; WaterKg = Math.Min(K2.WaterCap, WaterKg + K2.WaterCap / 12 * dt); if (was < K2.WaterCap && WaterKg >= K2.WaterCap) Say("Tanks full: 6 137 L. Lift off and fly to the fire"); }
		else if (OnWater && Speed > 12 && Speed <= 27 && WaterKg < K2.WaterCap && !Slow) { Slow = true; Say("Scoop at 100–180 km/h with the hull on the water (wheels up)"); }
		if (Speed > 27) Slow = false;
		if (DropT > 0) { float o = Math.Min(WaterKg, K2.WaterCap / 1.6f * dt); WaterKg -= o; DropT -= dt; Splash(P, V, o, dt); if (WaterKg <= 0 || DropT <= 0) DropT = 0; }
	}
	public static readonly Spec Heli = new()
	{
		Kind = "heli", Name = "Rescue helicopter", Mass = 4000, I = new(9000, 26000, 22000), Eye = new(2.3f, 0.3f, 0.36f),
		Wheels = new Vector3[] { new(2.95f, -1.25f, 0), new(-0.95f, -1.25f, -1.08f), new(-0.95f, -1.25f, 1.08f) }, Belly = Array.Empty<Vector3>(),
	};
	public static readonly Vector3 Hub = new(0, 2.22f, 0), Fan = new(-6.2f, 0.3f, 0); public const float HeliCg = 1.25f;
	// the helicopter's rotor speed 0..1, thrust, and what its linkages show (collective, cyclic, pedals, nose wheel, wheels, door)
	public bool WinchOpen;   // the rescue winch wants the door open
	public float RotorUp, Thrust, FanA, AnColl, AnLon, AnLat, AnPed, AnSw, AnWa, AnWn, AnDoor = 1;
	public Spec K = Stag; public Func<string, bool> Fitted = _ => false; public float Boost => K == Stag && Fitted("stagengine") ? 1.08f : 1;   // (the engine from a wreck: Workshop)
	public static readonly Vector2 GearHinge = new(1.05f, -0.69f); public const float GearZ = 1.0f;
	public Func<float, float, float?> WaterY = (x, z) => null;
	public Func<Vector3, (float x, float z, float h)?> Pad = _ => null;   // the helipad beside the nearest airstrip   // the water surface (with the swell on the sea), null on dry land

	public bool On, Crashed, Easy = true, Coord = true, ParkBrake, Lights;
	public Vector3 P, V, W;                 // position, velocity (world), angular rate (body)
	public Quaternion Q = Quaternion.Identity;
	public float Thr, Pitch, Roll, Yaw, Brake; // controls: throttle 0..1, stick −1..1, rudder −1..1, brake 0..1
	public int Gear = 1, Flaps; public float GearPos = 1, FlapPos, Prop, Alpha, Speed, TouchV; public int OnG, Bridges;
	public string Why = "";
	public Func<float, float, float> Ground = (x, z) => 0;      // the ground or the water surface under (x, z)
	public Func<float, float, bool> Water = (x, z) => false;
	public Func<List<(Vector3 a, Vector3 b)>> BridgeDecks = () => new();
	public Action<string> Say = _ => { }; public Money Money;
	public Terrain T; Vector3? prevP; (float x, float z, double t)? lastBr; double clock;

	public Vector3 Rot(Vector3 v) => Q * v;
	public float Rpm => Crashed ? 0 : K == Heli ? 600 + RotorUp * 900 + Thrust / Heli.Mass * 40 : 900 + Thr * 1300 + V.Length() * 4;

	/// put the plane exactly on its wheels where it stands, at rest
	public void Settle()
	{
		float y = -1e9f; foreach (var cp in K.Wheels) { var wp = Q * cp; y = Math.Max(y, Ground(P.X + wp.X, P.Z + wp.Z) - wp.Y); }
		P.Y = y + 0.01f; V = Vector3.Zero; W = Vector3.Zero;
	}

	/// on the flattest dry stretch near (cx, cz), nose up on the ground (a taildragger, about 11°); else in the air
	public Func<Vector3, (float x, float z, float h)?> Strip = _ => null;   // the nearest airstrip's end, when there is one
	public void Spawn(float cx, float cz, float camYaw, Spec kind = null)
	{
		K = kind ?? K; OnWater = false; WaterKg = 0; DropT = 0; ProbeOut = 0;
		if (K == Heli)
		{
			var pad = Pad(new Vector3(cx, 0, cz)); float hx0 = pad?.x ?? cx, hz0 = pad?.z ?? cz, hh0 = pad?.h ?? camYaw;
			if (pad == null) for (int k = 0; k < 400; k++) { var rr = new Random(k); float px = cx + ((float)rr.NextDouble() - 0.5f) * 1500, pz = cz + ((float)rr.NextDouble() - 0.5f) * 1500; if (Water(px, pz)) continue; float a1 = T.SampleH(px - 6, pz), a2 = T.SampleH(px + 6, pz), a3 = T.SampleH(px, pz - 6), a4 = T.SampleH(px, pz + 6); if (Math.Max(Math.Max(a1, a2), Math.Max(a3, a4)) - Math.Min(Math.Min(a1, a2), Math.Min(a3, a4)) < 0.6f) { hx0 = px; hz0 = pz; break; } }
			Q = new Quaternion(Vector3.Up, -hh0); P = new Vector3(hx0, 0, hz0); Settle(); Thr = 0; Pitch = Roll = Yaw = 0; Brake = 1; ParkBrake = true; Gear = 1; GearPos = 1; Flaps = 0; FlapPos = 0;
			Crashed = false; On = true; Prop = 0; FanA = 0; RotorUp = 0; Bridges = 0; prevP = null; AnDoor = 1;
			Say(pad != null ? "On the helipad: the rotors spin up. Raise the collective above the middle to lift off; the stick tilts it, the pedals turn it" : "On a field: the rotors spin up. Raise the collective above the middle to lift off (build an airstrip for a helipad)"); return;
		}
		if (K.Keel != null && SpawnOnWater(cx, cz)) return;
		if (Strip(new Vector3(cx, 0, cz)) is { } spot)
		{
			Q = (new Quaternion(Vector3.Up, -spot.h) * new Quaternion(Vector3.Back, 0.19f)).Normalized(); P = new Vector3(spot.x, 0, spot.z); Settle();
			Thr = 0; Pitch = Roll = Yaw = 0; Brake = 1; ParkBrake = true; Gear = 1; GearPos = 1; Flaps = 0; FlapPos = 0; Crashed = false; On = true; Prop = 0; Bridges = 0; prevP = null;
			Say("On the airstrip: stop on another strip to deliver cargo (the crates load when you stop here with the throttle back)"); return;
		}
		var best = Field(cx, cz);
		bool air = best == null; float x = air ? cx : best.Value.x, z = air ? cz : best.Value.z, h = air ? camYaw : best.Value.h;
		var q0 = new Quaternion(Vector3.Up, -h); var qp = new Quaternion(Vector3.Back, air ? 0 : 0.19f); Q = (q0 * qp).Normalized();
		P = new Vector3(x, air ? Math.Max(T.SampleH(x, z), Ground(x, z)) + 300 : T.SampleH(x, z) + 2.2f, z);
		V = air ? q0 * new Vector3(60, 0, 0) : Vector3.Zero; W = Vector3.Zero; if (!air) Settle();
		Thr = air ? 0.7f : 0; Pitch = Roll = Yaw = 0; Brake = air ? 0 : 1; ParkBrake = !air; Gear = air ? 0 : 1; GearPos = Gear; Flaps = 0; FlapPos = 0; Crashed = false; On = true; Prop = 0; Bridges = 0; prevP = null;
		Say(air ? "Flying: no flat ground nearby, so you start in the air" : "Ready on a flat field: full throttle, keep it straight, lift off at about 110 km/h");
	}

	/// the same place gives the same field every time
	Random PlaceRandom(float cx, float cz) => new((int)cx * 7919 ^ (int)cz * 104729 ^ T.N);

	/// a stretch to take off from: dry, 480 m long and 24 m wide, no steeper than 1 in 30, without bumps, and the land beyond it stays under
	/// the climb. The nearest and flattest one within 3 km (then anywhere); null: none
	public (float x, float z, float h, float f)? Field(float cx, float cz)
	{
		var rnd = PlaceRandom(cx, cz); float R() => (float)rnd.NextDouble();
		float G(float x, float z) => x < 40 || z < 40 || x > T.W - 40 || z > T.W - 40 || Water(x, z) ? float.NaN : T.SampleH(x, z);
		float Rough(float x0, float z0, float hd)
		{
			float c = MathF.Cos(hd), s = MathF.Sin(hd), g0 = G(x0, z0), last = g0, worst = 0; if (float.IsNaN(g0)) return 1e9f;
			for (float t = -10; t <= 480; t += 10)
			{
				float g = G(x0 + c * t, z0 + s * t); if (float.IsNaN(g) || t > -10 && MathF.Abs(g - last) > 0.6f || MathF.Abs(g - g0) > 1 + MathF.Abs(t) / 30) return 1e9f; last = g;
				foreach (int sd in new[] { -12, 12 }) { float e = G(x0 + c * t - s * sd, z0 + s * t + c * sd); if (float.IsNaN(e) || MathF.Abs(e - g) > 1.2f) return 1e9f; }
				worst = Math.Max(worst, MathF.Abs(g - g0));
			}
			for (float t = 480; t <= 1800; t += 30) { float x = x0 + c * t, z = z0 + s * t; if (x < 0 || z < 0 || x > T.W || z > T.W) break; if (T.SampleH(x, z) > g0 + (t - 440) * 0.07f) return 1e9f; }
			return worst;
		}
		(float x, float z, float h, float f)? best = null; float bs = 1e9f;
		for (int k = 0; k < 4000 && !(k >= 2500 && best != null); k++)
		{
			float sp = k < 2500 ? 6000 : T.W * 2, x = cx + (R() - 0.5f) * sp, z = cz + (R() - 0.5f) * sp, far = new Vector2(x - cx, z - cz).Length() * 0.004f, h0 = R() * 6.283f; if (far > bs) continue;
			for (int q = 0; q < 8; q++) { float h = h0 + q * Mathf.Pi / 4, f = Rough(x, z, h); if (f + far < bs) { bs = f + far; best = (x, z, h, f); } }
		}
		return best;
	}

	public void Update(float dt)
	{
		if (!On) return; clock += dt;
		if (ParkBrake && Thr > 0.08f) { ParkBrake = false; if (Brake >= 1) Brake = 0; }   // the parking brake lets go when the throttle opens
		int n = Math.Max(1, (int)MathF.Ceiling(dt / 0.008f)); for (int i = 0; i < n; i++) { if (K == Heli) HeliStep(dt / n); else Step(dt / n); }
		if (K == Heli) { Prop = (Prop + dt * RotorUp * 5.8f * 6.283f) % 6.283f; FanA = (FanA + dt * RotorUp * 3.1f * 6.283f) % 6.283f; return; }
		if (K == CL415) Scoop(dt);
		GearPos += Math.Clamp(Gear - GearPos, -dt / 4, dt / 4); FlapPos += Math.Clamp(Flaps / 2f - FlapPos, -dt / 2, dt / 2);
		BridgeCheck(); Prop = (Prop + dt * Rpm / 60 * 6.283f) % 6.283f;
	}

	// ---- gusts in a storm (Settings → Play, rough weather; step 13M): the air itself moves, a few slow waves of wind and a quick one; none on the ground
	public static bool RoughOn; public Func<float> Storminess; public Vector3 Gust { get; private set; } float gustT;
	Vector3 Gusts(float dt)
	{
		float k = RoughOn && OnG == 0 && Storminess != null ? Math.Clamp(Storminess(), 0, 1) : 0; if (k < 0.05f) { Gust = Vector3.Zero; return Gust; } gustT += dt; float t = gustT;
		float N(float f, float p) => MathF.Sin(t * f + p) * 0.6f + MathF.Sin(t * f * 2.3f + p * 1.7f) * 0.4f; return Gust = new Vector3(N(0.7f, 0) * 5, N(1.1f, 2) * 2.4f, N(0.8f, 4) * 5) * k;
	}
	void Step(float dt)
	{
		if (Crashed) { V *= Math.Max(0, 1 - dt * 2); W *= Math.Max(0, 1 - dt * 3); return; }
		float rho = 1.225f * MathF.Exp(-P.Y / 9000); var qi = Q.Inverse(); var vb = qi * (V - Gusts(dt)); float Vv = vb.Length(), qd = 0.5f * rho * Vv * Vv;
		float alpha = MathF.Atan2(-vb.Y, Math.Max(vb.X, 0.1f)), beta = Vv > 1 ? MathF.Asin(Math.Clamp(vb.Z / Vv, -1, 1)) : 0;
		float fl = FlapPos, a0 = K.A0 - fl * 0.07f, aS = K.StallA - fl * 0.03f, ae = alpha - a0, CL = 5.2f * ae;
		if (MathF.Abs(ae) > aS && !Easy) { float ex = MathF.Abs(ae) - aS; CL = MathF.Sign(ae) * (5.2f * aS - ex * 4.2f); CL = MathF.Sign(ae) * Math.Max(MathF.Abs(CL), 0.6f * MathF.Abs(MathF.Sin(2 * ae))); }
		if (Easy) CL = Math.Clamp(CL, -1.4f, 1.55f + fl * 0.4f);
		float CD = K.Cd0 + 0.06f * CL * CL / (MathF.PI * 6.0f * 0.8f) + GearPos * 0.016f + fl * 0.045f + (MathF.Abs(ae) > aS ? 0.25f * MathF.Sin(MathF.Abs(ae)) : 0), CY = -0.9f * beta;
		float ux = Vv > 0.1f ? vb.X / Vv : 1, uy = Vv > 0.1f ? vb.Y / Vv : 0, uz = Vv > 0.1f ? vb.Z / Vv : 0, L = qd * K.S * CL, D = qd * K.S * CD, Y = qd * K.S * CY;
		float hx = MathF.Sqrt(ux * ux + uy * uy); var lift = new Vector3(-uy * L / Math.Max(hx, 1e-3f) * hx, ux * L, 0);
		float thr = Boost * Thr * Math.Min(K.Thr0, K.Power * 0.82f / Math.Max(Vv, 8)) * (rho / 1.225f);
		var F = new Vector3(thr + lift.X - ux * D, lift.Y - uy * D, Y - uz * D);
		float qw = qd + 0.5f * rho * MathF.Pow(Thr * 28, 2) * 0.6f, b = K.Span, ch = 1.5f;
		// the rudder: with the assists it is softer, the turn coordinator gentler and the yaw damper strong (else the nose swings to
		// and fro after every touch: a stiff weathercock with little damping)
		float ail = Roll, ele = Pitch, rud = Easy ? Yaw * 0.6f : Yaw, yawDamp = Easy ? 1.6f : 0.18f; if (Coord && Vv > 15) rud += Math.Clamp(beta * (Easy ? 1.0f : 2.5f), -0.6f, 0.6f) + ail * 0.15f;
		if (Easy)
		{
			var up = Q * Vector3.Up; var fw = Q * Vector3.Right; float bank = MathF.Atan2(-(Q * new Vector3(0, 0, 1)).Y, up.Y), pit = MathF.Asin(Math.Clamp(fw.Y, -1, 1));
			if (MathF.Abs(bank) > 1.05f && MathF.Sign(ail) == MathF.Sign(-bank) * -1) ail *= 0.2f; ail += Math.Clamp(MathF.Abs(Roll) < 0.05f ? -bank * 1.2f : 0, -0.5f, 0.5f);
			if (pit > 0.45f && ele > 0) ele *= 0.3f; if (pit < -0.6f && ele < 0) ele *= 0.3f; if (MathF.Abs(Pitch) < 0.05f && OnG == 0 && Vv > 20) ele += Math.Clamp(-V.Y * 0.07f - W.Z * 0.5f, -0.5f, 0.5f);
		}
		float Cl = -0.09f * beta + 0.17f * ail - 0.45f * W.X * b / (2 * Math.Max(Vv, 10)), Cm = 0.015f - 1.0f * ae + 0.42f * ele - fl * 0.05f - 20 * W.Z * ch / (2 * Math.Max(Vv, 10)), Cn = -0.11f * beta - 0.11f * rud - yawDamp * W.Y * b / (2 * Math.Max(Vv, 10));
		var M = new Vector3(qw * K.S * b * Cl, qw * K.S * b * Cn, qw * K.S * ch * Cm);
		// the ground: the wheels (or the belly), springs and dampers, friction, brakes, tailwheel steering
		int onG = 0; var Fw = Vector3.Zero; var G = GearPos > 0.95f ? K.Wheels : K.Belly;
		if (K.Keel != null) { if (!FloatContact(qi, Vv, rud, ref Fw, ref M, ref onG)) return; G = Array.Empty<Vector3>(); }
		for (int i = 0; i < G.Length; i++)
		{
			var cp = G[i]; var wp = Q * cp; var Pp = P + wp; float gy = Ground(Pp.X, Pp.Z), pen = gy - Pp.Y; if (pen <= 0) continue; onG++;
			if (Water(Pp.X, Pp.Z) && Vv > 3) { Crash("In the water"); return; }
			var wv = Q * W; var rv = wv.Cross(wp); var pv = V + rv;
			if (G != K.Wheels && -pv.Y > 2.5f) Crash("Belly landing"); if (-pv.Y > 5.5f) { Crash("Hard landing"); return; }
			float k = i < 2 ? 160000 : 60000, dmp = i < 2 ? 14000 : 6000, N = Math.Max(0, k * pen - dmp * pv.Y);
			var fx = Q * Vector3.Right; var hxv = new Vector3(fx.X, 0, fx.Z).Normalized(); var hz = new Vector3(-hxv.Z, 0, hxv.X);
			if (i == 2 && G == K.Wheels) { float st = -rud * 0.5f * (Vv < 25 ? 1 : 0.3f), c2 = MathF.Cos(st), s2 = MathF.Sin(st); var nx = new Vector3(hxv.X * c2 - hz.X * s2, 0, hxv.Z * c2 - hz.Z * s2); hz = new Vector3(-nx.Z, 0, nx.X); hxv = nx; }
			float vr = pv.X * hxv.X + pv.Z * hxv.Z, vs = pv.X * hz.X + pv.Z * hz.Z, mu = G == K.Wheels ? 0.02f + (i < 2 ? Brake * 0.6f : 0) : 0.5f;
			float Fr = -MathF.Sign(vr) * Math.Min(MathF.Abs(vr) * 8000, mu * N), Fs = -Math.Clamp(vs * 9000, -0.8f * N, 0.8f * N);
			var f = hxv * Fr + hz * Fs + new Vector3(0, N, 0); Fw += f; var fb = qi * f; M += cp.Cross(fb);
		}
		if (Crashed) return;
		var Fwld = Q * F; var acc = (Fwld + Fw) / (K.Mass + WaterKg) + new Vector3(0, -9.81f, 0); V += acc * dt; P += V * dt;
		W += new Vector3(M.X / K.I.X, M.Y / K.I.Y, M.Z / K.I.Z) * dt; if (onG > 0) W *= 1 - dt * 1.5f;
		var dq = Q * new Quaternion(W.X, W.Y, W.Z, 0); Q = new Quaternion(Q.X + 0.5f * dq.X * dt, Q.Y + 0.5f * dq.Y * dt, Q.Z + 0.5f * dq.Z * dt, Q.W + 0.5f * dq.W * dt).Normalized();
		float gy2 = WaterY(P.X, P.Z) ?? Ground(P.X, P.Z); if (P.Y < gy2 + 0.5f) { if (V.Length() > 12) Crash("Crashed into the ground"); P.Y = gy2 + 0.5f; }
		if (P.X < -2000 || P.Z < -2000 || P.X > T.W + 2000 || P.Z > T.W + 2000) { V = -V; Say("The edge of the world: turned around"); }
		if (onG > 0 && OnG == 0) TouchV = Math.Max(0, -V.Y); Alpha = ae; Speed = Vv; OnG = onG;
	}

	/// the Beaver's floats (the web's Beaver.contact): the keels in the water (buoyancy, planing lift, drag rising to a hump and falling
	/// once on the step, side force, water rudders), the keels on hard ground (a slide), the wheels on land only. false: crashed
	public bool OnWater;
	bool FloatContact(Quaternion qi, float Vv, float rud, ref Vector3 Fw, ref Vector3 M, ref int onG)
	{
		var wv = Q * W; var fx = Q * Vector3.Right; var hx = new Vector3(fx.X, 0, fx.Z).Normalized(); var hz = new Vector3(-hx.Z, 0, hx.X);
		int onW = 0; bool gearDown = GearPos > 0.95f, wheelsOut = GearPos > 0.3f; var Fw2 = Fw; var M2 = M;
		void AddF(Vector3 cp, Vector3 f) { Fw2 += f; var fb = qi * f; M2 += cp.Cross(fb); }
		foreach (var cp in K.Keel)
		{
			var wp = Q * cp; var Pp = P + wp; var pv = V + wv.Cross(wp); float vr = pv.X * hx.X + pv.Z * hx.Z, vs = pv.X * hz.X + pv.Z * hz.Z;
			var wl = WaterY(Pp.X, Pp.Z);
			if (wl is float wly)
			{
				float d = wly - Pp.Y; if (d <= 0) continue; onW++; float dd = Math.Min(d, 0.75f), fwd = Math.Max(0, vr);
				if (wheelsOut && vr > 7 && cp.X > 2) { Crash("Nosed over: the wheels were down on the water"); return false; }
				float hk = K.Hk, N = hk * Math.Max(0, 7270 * dd + 38 * dd * fwd * fwd - 2600 * pv.Y * Math.Min(1, dd / 0.1f)), av = MathF.Abs(vr);
				float Fr = -hk * MathF.Sign(vr) * dd * (6 * av * av + 160 * av * MathF.Exp(-(av / 11) * (av / 11))), Fs = -hk * (1400 * dd * vs * MathF.Abs(vs) + 2500 * dd * vs);
				if (cp.X < -3 && GearPos < 0.5f) Fs += -hk * rud * 5000 * dd * Math.Clamp(vr, -6, 6);   // water rudders
				AddF(cp, hx * Fr + hz * Fs + new Vector3(0, N, 0)); continue;
			}
			float pen = Ground(Pp.X, Pp.Z) - Pp.Y; if (pen <= 0) continue; onG++;
			if (-pv.Y > 3.5f) { Crash("Landed hard on the floats"); return false; }
			float N2 = K.Hk * Math.Max(0, 120000 * pen - 9000 * pv.Y), Fr2 = -MathF.Sign(vr) * Math.Min(MathF.Abs(vr) * 9000, 0.45f * N2), Fs2 = -Math.Clamp(vs * 9000, -0.7f * N2, 0.7f * N2);
			AddF(cp, hx * Fr2 + hz * Fs2 + new Vector3(0, N2, 0));
		}
		if (gearDown)
			for (int i = 0; i < K.Wheels.Length; i++)
			{
				var cp = K.Wheels[i]; var wp = Q * cp; var Pp = P + wp; if (WaterY(Pp.X, Pp.Z) != null) continue; float pen = Ground(Pp.X, Pp.Z) - Pp.Y; if (pen <= 0) continue; onG++;
				var pv = V + wv.Cross(wp); if (-pv.Y > 5.5f) { Crash("Hard landing"); return false; }
				float k = K.Hk * (i < 2 ? 90000 : 150000), dmp = K.Hk * (i < 2 ? 8000 : 13000), N = Math.Max(0, k * pen - dmp * pv.Y); var ax = hx; var az = hz;
				if (i < 2) { float st = -rud * 0.45f * (Vv < 20 ? 1 : 0.3f), c2 = MathF.Cos(st), s2 = MathF.Sin(st); ax = new Vector3(hx.X * c2 - hz.X * s2, 0, hx.Z * c2 - hz.Z * s2); az = new Vector3(-ax.Z, 0, ax.X); }
				float vr = pv.X * ax.X + pv.Z * ax.Z, vs = pv.X * az.X + pv.Z * az.Z, mu = 0.02f + (i >= 2 ? Brake * 0.6f : 0), Fr = -MathF.Sign(vr) * Math.Min(MathF.Abs(vr) * 8000, mu * N), Fs = -Math.Clamp(vs * 9000, -0.8f * N, 0.8f * N);
				AddF(cp, ax * Fr + az * Fs + new Vector3(0, N, 0));
			}
		Fw = Fw2; M = M2; onG += onW; OnWater = onW > 0; return true;
	}

	/// the Beaver: on open water near the view (a straight 600 m of water at least 1.2 m deep), floats in, wheels up
	bool SpawnOnWater(float cx, float cz)
	{
		var rnd = PlaceRandom(cx, cz); float R() => (float)rnd.NextDouble();
		for (int k = 0; k < 900; k++)
		{
			float r = k < 400 ? 2500 : T.W, x = cx + (R() - 0.5f) * r, z = cz + (R() - 0.5f) * r, h = R() * 6.283f; if (WaterY(x, z) == null) continue;
			bool ok = true; for (float t = -40; t <= 600 && ok; t += 20) { float px = x + MathF.Cos(h) * t, pz = z + MathF.Sin(h) * t; var wl = WaterY(px, pz); if (wl == null || T.SampleH(px, pz) > wl.Value - 1.2f) ok = false; }
			if (!ok) continue;
			Q = new Quaternion(Vector3.Up, -h); P = new Vector3(x, WaterY(x, z).Value + K.Float0, z); V = Vector3.Zero; W = Vector3.Zero;
			Thr = 0; Pitch = Roll = Yaw = 0; Brake = 0; ParkBrake = false; Gear = 0; GearPos = 0; Flaps = 0; FlapPos = 0; Crashed = false; On = true; Prop = 0; Bridges = 0; prevP = null;
			Say("On the water: full throttle, hold the stick a little back until the floats run on the step, then lift off at about 100 km/h. Wheels stay up on water"); return true;
		}
		return false;
	}

	/// the helicopter (the web's Heli.step): rotor thrust along the mast (the collective; with the assists the middle holds the height),
	/// drag (large across the disc), the stick setting the tilt (assists: let go and it levels and stops), pedals the turn, banked
	/// turns and weathercocking in forward flight; three wheels with a castering nose wheel; crash rules for hard or tilted landings
	void HeliStep(float dt)
	{
		var K2 = Heli; float m = K2.Mass, g = 9.81f;
		if (Crashed) { V *= Math.Max(0, 1 - dt * 2); W *= Math.Max(0, 1 - dt * 3); return; }
		RotorUp = Math.Min(1, RotorUp + dt / 6); float rho = 1.225f * MathF.Exp(-P.Y / 9000); var qi = Q.Inverse(); var U = Q * Vector3.Up; var Fv = Q * Vector3.Right; var Zv = Q * new Vector3(0, 0, 1);
		float gy = Ground(P.X, P.Z), agl = P.Y - HeliCg - gy, vh = new Vector2(V.X, V.Z).Length(); var gust = Gusts(dt); var vb = qi * (V - gust); float Vv = V.Length(); V += gust * dt * 0.35f;
		float eff = (1 + 0.1f * Math.Clamp((vh - 4) / 14, 0, 1)) * (1 + 0.12f * Math.Clamp(1 - agl / 10, 0, 1)) * (rho / 1.225f), Tmax = 1.75f * m * g * eff * RotorUp * RotorUp, Tt;
		if (Easy) { float u = (Thr - 0.5f) * 2; u = MathF.Abs(u) < 0.06f ? 0 : (u - MathF.Sign(u) * 0.06f) / 0.94f; float vt = Math.Max(u * 9, -(0.6f + Math.Max(0, agl) * 0.45f)); Tt = Thr < 0.04f ? 0 : m * (g + 2.4f * (vt - V.Y)) / Math.Max(0.5f, U.Y); }
		else Tt = m * g * (0.1f + 1.7f * Thr) * eff * RotorUp * RotorUp;
		Tt = Math.Clamp(Tt, 0, Tmax); Thrust = Tt;
		float q = 0.5f * rho; var Db = new Vector3(-q * 4.4f * MathF.Abs(vb.X) * vb.X, -q * 24 * MathF.Abs(vb.Y) * vb.Y, -q * 9 * MathF.Abs(vb.Z) * vb.Z); var Dw = Q * Db;
		var Fw = U * Tt + Dw + new Vector3(0, -m * g, 0);
		float pitch = MathF.Asin(Math.Clamp(Fv.Y, -1, 1)), bank = MathF.Atan2(-Zv.Y, U.Y); Vector3 wt;
		if (Easy)
		{
			float pt = Pitch * 0.42f, bt = Roll * 0.5f; var hf = new Vector3(Fv.X, 0, Fv.Z); float hl = Math.Max(hf.Length(), 1e-3f), vf = (V.X * hf.X + V.Z * hf.Z) / hl, vr = (-V.X * hf.Z + V.Z * hf.X) / hl;
			if (MathF.Abs(Pitch) < 0.05f) pt = Math.Clamp(vf * (vh < 22 ? 0.045f : 0.012f), -0.3f, 0.3f); if (MathF.Abs(Roll) < 0.05f) bt = Math.Clamp(-vr * 0.05f, -0.3f, 0.3f);
			wt = new Vector3(Math.Clamp((bt - bank) * 2.6f, -1.2f, 1.2f), 0, Math.Clamp((pt - pitch) * 2.4f, -1, 1));
		}
		else wt = new Vector3(Roll * 1.1f, 0, Pitch * 0.8f);
		wt.Y = -Yaw * 0.9f + (Vv > 12 && OnG == 0 ? -g * MathF.Tan(Math.Clamp(bank, -1, 1)) / Math.Max(Vv, 12) * 0.95f : 0) + (Vv > 12 ? -Math.Clamp(vb.Z / Vv, -0.5f, 0.5f) * 1.2f : 0);
		var M = Vector3.Zero; int onG = 0; var Fg = Vector3.Zero;
		for (int i = 0; i < K2.Wheels.Length; i++)
		{
			var cp = K2.Wheels[i]; var wp = Q * cp; var Pp = P + wp; float pen = Ground(Pp.X, Pp.Z) - Pp.Y; if (pen <= 0) continue; onG++;
			if (Water(Pp.X, Pp.Z)) { Crash("In the water: on wheels it sinks"); return; }
			var pv = V + (Q * W).Cross(wp);
			if (-pv.Y > 4.2f) { Crash("Hard landing"); return; } if (MathF.Abs(bank) > 0.45f || MathF.Abs(pitch) > 0.5f) { Crash("Rotor strike: it touched down tilted"); return; }
			float N = Math.Max(0, 90000 * pen - 11000 * pv.Y); var hx = new Vector3(Fv.X, 0, Fv.Z).Normalized(); var hz = new Vector3(-hx.Z, 0, hx.X);
			float vr = pv.X * hx.X + pv.Z * hx.Z, vs = pv.X * hz.X + pv.Z * hz.Z, br = Math.Max(Brake, ParkBrake ? 1 : 0), mu = i == 0 ? 0.03f : 0.03f + br * 0.7f;
			float Fr = -MathF.Sign(vr) * Math.Min(MathF.Abs(vr) * 9000, mu * N), Fs = -Math.Clamp(vs * (i == 0 ? 600 : 9000), -0.8f * N, 0.8f * N);
			var f = hx * Fr + hz * Fs + new Vector3(0, N, 0); Fg += f; M += cp.Cross(qi * f);
		}
		if (Crashed) return;
		bool air = onG == 0 || Tt > 0.75f * m * g; V += (Fw + Fg) / m * dt; P += V * dt;
		for (int k = 0; k < 3; k++) { float w = W[k] + M[k] / K2.I[k] * dt; if (air || k == 1) w += (wt[k] - w) * Math.Min(1, dt * (k == 1 ? 2.5f : 3.5f)); W[k] = w; }
		if (onG > 0) W *= 1 - dt * 2;
		var dq = Q * new Quaternion(W.X, W.Y, W.Z, 0); Q = new Quaternion(Q.X + 0.5f * dq.X * dt, Q.Y + 0.5f * dq.Y * dt, Q.Z + 0.5f * dq.Z * dt, Q.W + 0.5f * dq.W * dt).Normalized();
		float gb = WaterY(P.X, P.Z) ?? Ground(P.X, P.Z); if (P.Y < gb + 0.55f) { if (Vv > 9) Crash("Crashed into the ground"); P.Y = gb + 0.55f; if (V.Y < 0) V.Y = 0; }
		if (P.X < -2000 || P.Z < -2000 || P.X > T.W + 2000 || P.Z > T.W + 2000) { V = -V; Say("The edge of the world: turned around"); }
		if (P.Y > gb + 4000) { P.Y = gb + 4000; if (V.Y > 0) V.Y = 0; }
		if (onG > 0 && OnG == 0) TouchV = Math.Max(0, -V.Y); Speed = Vv; OnG = onG; OnWater = false;
		// the linkages, eased; the wheels roll and the nose wheel castors; the door slides open when it stands with the collective down
		float ek = Math.Min(1, dt * 5); float Err(int k) => air ? wt[k] - W[k] : 0;
		AnColl += (Tt / (m * g) - AnColl) * ek; AnLon += (Math.Clamp(Pitch * 0.7f + Err(2) * 0.6f, -1, 1) - AnLon) * ek; AnLat += (Math.Clamp(Roll * 0.7f + Err(0) * 0.6f, -1, 1) - AnLat) * ek; AnPed += (Math.Clamp(Yaw * 0.8f - Err(1) * 0.6f, -1, 1) - AnPed) * ek;
		{ var hf = new Vector3(Fv.X, 0, Fv.Z); float hl = Math.Max(hf.Length(), 1e-3f), vf = (V.X * hf.X + V.Z * hf.Z) / hl, vs = (-V.X * hf.Z + V.Z * hf.X) / hl; if (onG > 0) { AnWa += vf * dt / 0.29f; AnWn += vf * dt / 0.22f; if (new Vector2(vf, vs).Length() > 0.3f) AnSw += (Math.Clamp(MathF.Atan2(vs, MathF.Abs(vf)) * MathF.Sign(vf == 0 ? 1 : vf), -1, 1) - AnSw) * Math.Min(1, dt * 4); } }
		float want = (onG > 0 && Vv < 0.6f && Thr < 0.45f) || WinchOpen ? 1 : 0; AnDoor += Math.Clamp(want - AnDoor, -dt / 2.2f, dt / 2.2f);
	}

	/// under a bridge: the step from the last position crosses a deck line below the deck (and well above the ground)
	void BridgeCheck()
	{
		if (Crashed) { prevP = null; return; } var o = prevP; prevP = P; if (o == null) return; var p0 = o.Value;
		foreach (var (a, bb) in BridgeDecks())
		{
			float dx = P.X - p0.X, dz = P.Z - p0.Z, ex = bb.X - a.X, ez = bb.Z - a.Z, den = dx * ez - dz * ex; if (MathF.Abs(den) < 1e-9f) continue;
			float t = ((a.X - p0.X) * ez - (a.Z - p0.Z) * ex) / den, u = ((a.X - p0.X) * dz - (a.Z - p0.Z) * dx) / den; if (t < 0 || t > 1 || u < 0 || u > 1) continue;
			float py = p0.Y + (P.Y - p0.Y) * t, dy = a.Y + (bb.Y - a.Y) * u, cx = a.X + ex * u, cz = a.Z + ez * u; if (py > dy - 0.8f || dy - T.SampleH(cx, cz) < 3) continue;
			if (lastBr is { } lb && new Vector2(lb.x - cx, lb.z - cz).Length() < 40 && clock - lb.t < 6) continue; lastBr = (cx, cz, clock);
			Bridges++; Money?.Earn(1000, "under a bridge"); Say($"Under the bridge! +€ 1.000 ({Bridges} this flight)"); break;
		}
	}

	public void Crash(string why)
	{
		if (Crashed) return; Crashed = true; V *= 0.2f; Why = why; Money?.Spend(1000, "plane crash"); Say(why + " — € 1.000 for the repairs — Reset to try again");
	}
}
