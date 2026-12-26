using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Wildlife in the woods and at their edges (the web's wild.js): red deer (some stags with antlers), wild boar, foxes, rabbits and
// crows. Herds are placed among the trees, away from villages and water; rabbits at the woodland edge (fields come with farms).
// They graze, wander inside a home range and flee from trains, then settle again. Crows circle over the woods in flocks, now and
// then land on a meadow to peck, and lift off when something comes. Only animals within 1.5 km of the camera move. Plain C#.
public class Wildlife
{
	public class Animal { public string K; public float X, Z, Hx, Hz, H, T, Tx, Tz, V, Ph, Sc; public string St = "graze"; public bool Stag, Dry; }
	public class Bird { public float Ph, Oa, Or, Oy, Gx, Gz, Hop; }
	public class Flock { public float X, Z, Hx, Hz, A, R, Alt, Sp, T, Tx, Tz; public string St = "circle"; public List<Bird> B = new(); }
	record Kind(int N, int S0, int S1, float Home, float Walk, float Run, float Flee);
	static readonly Dictionary<string, Kind> WILD = new()
	{
		["deer"] = new(14, 3, 6, 60, 1.3f, 9, 45), ["boar"] = new(8, 3, 5, 35, 1.0f, 6, 30), ["fox"] = new(10, 1, 1, 130, 1.8f, 8, 35), ["rabbit"] = new(16, 2, 4, 12, 2.6f, 7, 18),
	};
	public readonly List<Animal> L = new(); public readonly List<Flock> Flocks = new();
	public float Amount = 2;                         // the web's wildlife setting
	public Func<List<Vector2>> Threats = () => new();
	public Func<float, float, float> Ground = (x, z) => 0;
	public Func<float, float, bool> Meadow = (x, z) => true;
	Terrain T; readonly Random rnd = new(17); float R() => (float)rnd.NextDouble();

	/// a big world: its home was chosen on the coarse map; where a brook or the sea turns out to be, it lives on the bank instead
	void Ashore(Animal a)
	{
		if (!Wet(a.X, a.Z) && !Wet(a.Hx, a.Hz)) return;
		for (float r = 0; r <= 500; r += 25) for (int k = 0; k < 12; k++) { float x = a.Hx + MathF.Cos(k * 0.5236f) * r, z = a.Hz + MathF.Sin(k * 0.5236f) * r; if (x < 40 || z < 40 || x > T.W - 40 || z > T.W - 40 || Wet(x, z) || Wet(x + 6, z) || Wet(x - 6, z) || Wet(x, z + 6) || Wet(x, z - 6)) continue; a.X = a.Hx = a.Tx = x; a.Z = a.Hz = a.Tz = z; return; }
	}
	bool Wet(float x, float z) { var w = T.SampleWater(x, z, plan: true); return w.presence > 0 && w.surface > (Terrain.Planning ? T.PlanH(x, z) : T.LookH(x, z)) - 0.3f; }

	public void Init(Terrain t, Villages vil, int seed)
	{
		T = t; L.Clear(); Flocks.Clear(); var rng = new Random(seed * 9301 + 71); float Rn() => (float)rng.NextDouble();
		float A = (T.W / 4096f) * (T.W / 4096f); float Forest(float x, float z) { int i = Math.Clamp((int)(x / T.cs), 0, T.N - 1), j = Math.Clamp((int)(z / T.cs), 0, T.N - 1); return T.Data[(j * T.N + i) * 4 + 3] / 255f; }
		bool OkAt(float x, float z) => x >= 40 && z >= 40 && x <= T.W - 40 && z <= T.W - 40 && !Wet(x, z) && !(vil?.List.Any(v => new Vector2(v.X - x, v.Z - z).Length() < v.R + 70) ?? false);
		Vector2? InWood()
		{
			for (int k = 0; k < 200; k++)   // a random spot in a wood (the forest map)
			{
				float x = 40 + Rn() * (T.W - 80), z = 40 + Rn() * (T.W - 80);
				if (Forest(x, z) > 0.4f && OkAt(x, z)) return new Vector2(x, z);
			}
			return null;
		}
		Vector2? AtEdge() { for (int k = 0; k < 20; k++) { var p = InWood(); if (p is Vector2 q && Meadow(q.X + 20, q.Y)) return q + new Vector2(20, 0); } return InWood(); }
		foreach (var (k, W) in WILD)
		{
			int groups = (int)MathF.Round(Math.Min(500, W.N * A * Amount));
			for (int g = 0; g < groups; g++)
			{
				var at = k == "rabbit" || (k == "deer" && Rn() < 0.35f) ? AtEdge() : InWood(); if (at is not Vector2 c) continue;
				int n = W.S0 + rng.Next(W.S1 - W.S0 + 1);
				for (int i = 0; i < n; i++)
				{
					float x = c.X + (Rn() - 0.5f) * 14, z = c.Y + (Rn() - 0.5f) * 14; if (Wet(x, z)) { x = c.X; z = c.Y; }   // never in a pond or a brook by the spot
					L.Add(new Animal { K = k, X = x, Z = z, Hx = c.X, Hz = c.Y, H = Rn() * 6.28f, T = Rn() * 8, Tx = x, Tz = z, Ph = Rn() * 6.28f, Sc = 0.9f + Rn() * 0.2f, Stag = k == "deer" && i == 0 && Rn() < 0.7f });
				}
			}
		}
		for (int f = 0; f < (int)MathF.Round(Math.Min(20, 4 * A)); f++)
		{
			if (InWood() is not Vector2 c) continue; var fl = new Flock { X = c.X, Z = c.Y, Hx = c.X, Hz = c.Y, R = 18 + Rn() * 20, Alt = 22 + Rn() * 18, Sp = 0.25f + Rn() * 0.2f, T = 20 + Rn() * 30 };
			int n = 7 + rng.Next(9); for (int i = 0; i < n; i++) fl.B.Add(new Bird { Ph = Rn() * 6.28f, Oa = Rn() * 6.28f, Or = Rn() * 18, Oy = (Rn() - 0.5f) * 8, Hop = Rn() * 3 });
			Flocks.Add(fl);
		}
		Log.Info($"wildlife: {L.Count(a => a.K == "deer")} deer, {L.Count(a => a.K == "boar")} wild boar, {L.Count(a => a.K == "fox")} foxes, {L.Count(a => a.K == "rabbit")} rabbits, {Flocks.Count} crow flocks");
	}

	static float WrapPi(float a) { while (a > MathF.PI) a -= MathF.Tau; while (a < -MathF.PI) a += MathF.Tau; return a; }

	public void Step(float dt, Vector3 cam)
	{
		if (T == null) return; var TH = Threats();
		bool Near(float x, float z, float r) => MathF.Abs(x - cam.X) < r && MathF.Abs(z - cam.Z) < r;
		foreach (var a in L)
		{
			if (!Near(a.X, a.Z, 1500)) continue; if (T.Land != null && !a.Dry) { if (!T.Known(a.X, a.Z)) { T.Land.Ask(a.X, a.Z); continue; } a.Dry = true; Ashore(a); } var W = WILD[a.K];
			Vector2? th = null; float td = W.Flee; foreach (var q in TH) { float d = new Vector2(q.X - a.X, q.Y - a.Z).Length(); if (d < td) { td = d; th = q; } }
			if (th is Vector2 tq && a.St != "flee") { a.St = "flee"; a.T = 3 + R() * 3; float ang = MathF.Atan2(a.Z - tq.Y, a.X - tq.X) + (R() - 0.5f) * 0.8f; a.Tx = a.X + MathF.Cos(ang) * W.Run * a.T; a.Tz = a.Z + MathF.Sin(ang) * W.Run * a.T; }
			a.T -= dt;
			if (a.St == "graze")
			{
				a.V = 0;
				if (a.T <= 0) { float r = W.Home * MathF.Sqrt(R()), an = R() * 6.28f, x = a.Hx + MathF.Cos(an) * r, z = a.Hz + MathF.Sin(an) * r; if (!Wet(x, z)) { a.Tx = x; a.Tz = z; a.St = "walk"; } a.T = 4 + R() * 10; }
				continue;
			}
			float dx = a.Tx - a.X, dz = a.Tz - a.Z, dd = MathF.Sqrt(dx * dx + dz * dz), sp = a.St == "flee" ? W.Run : W.Walk;
			if (dd < 0.6f || (a.St == "flee" && a.T <= 0)) { a.St = "graze"; a.T = 3 + R() * 9; if (new Vector2(a.X - a.Hx, a.Z - a.Hz).Length() > W.Home * 2) { a.Hx = a.X; a.Hz = a.Z; } continue; }
			a.H += WrapPi(MathF.Atan2(dz, dx) - a.H) * Math.Min(1, dt * (a.St == "flee" ? 6 : 2.5f)); a.V = sp;
			float nx = a.X + MathF.Cos(a.H) * sp * dt, nz = a.Z + MathF.Sin(a.H) * sp * dt;
			if (Wet(nx, nz)) { a.St = "graze"; a.T = 2; continue; }
			a.X = nx; a.Z = nz; a.Ph += dt * sp * (a.K == "rabbit" ? 2.6f : a.K == "deer" ? 1.4f : 2);
		}
		foreach (var f in Flocks)
		{
			if (!Near(f.X, f.Z, 1800)) continue; f.T -= dt; bool th = TH.Any(q => new Vector2(q.X - f.X, q.Y - f.Z).Length() < 60);
			if (f.St == "circle")
			{
				f.A += dt * f.Sp;
				if (f.T <= 0)
				{
					f.T = 30; for (int k = 0; k < 12; k++) { float an = R() * 6.28f, r = 80 + R() * 350, x = f.Hx + MathF.Cos(an) * r, z = f.Hz + MathF.Sin(an) * r; if (x > 20 && z > 20 && x < T.W - 20 && z < T.W - 20 && !Wet(x, z) && Meadow(x, z)) { f.St = "go"; f.Tx = x; f.Tz = z; break; } }
				}
			}
			else if (f.St == "go" || f.St == "home")
			{
				float dx = f.Tx - f.X, dz = f.Tz - f.Z, d = MathF.Sqrt(dx * dx + dz * dz);
				if (d < 3) { if (f.St == "go") { f.St = "ground"; f.T = 15 + R() * 25; foreach (var b in f.B) { b.Gx = (R() - 0.5f) * 16; b.Gz = (R() - 0.5f) * 16; } } else { f.St = "circle"; f.T = 25 + R() * 40; } }
				else { float sp = Math.Min(d, 11 * dt); f.X += dx / d * sp; f.Z += dz / d * sp; }
			}
			else if (f.St == "ground") { if (th || f.T <= 0) { f.St = "home"; f.Tx = f.Hx; f.Tz = f.Hz; } foreach (var b in f.B) b.Hop -= dt; }
		}
	}
}
