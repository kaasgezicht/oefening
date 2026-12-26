using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Forest fires, the CL-415's work (the web's fire.js). A fire starts when you take the mission: in a dense wood 2–7 km from the
// airfield (or the view), away from villages, near water to scoop. It is driven by two numbers: H, its strength (starts at 0.6,
// grows 0.06 a minute, half that once water has hit it, slower in rain; a full load of water on the flames takes 0.5 off it: three
// good drops put it out) and L, the forest lost (it fills at a speed set by H, so an untouched fire takes it all when its time is up:
// 7 minutes plus the flight there). The 16 m cells on the ground follow them: about H × 56 burn, the front spreads into the wood next
// to it (downwind first), L × 180 have burnt out (their trees gone, the ground black). Paid more the less forest was lost. Plain C#.
public class Fires
{
	public const float Cs = 16, Base = 420, Grow = 0.06f, DropK = 0.5f, H0 = 0.6f; public const int N = 56, LN = 180;
	public class Cell { public int I, J; public float Int, T; public string St = "burn"; public int Trees; public int Steam; }
	public class Fire { public float X, Z, H = H0, L, El, Budget, Water; public int Hits; public string Place; public bool Done; public Dictionary<long, Cell> Cells = new(); public Vector2? LastDrop; public double LastHit = -99; }
	public readonly List<Fire> List = new(); public readonly HashSet<long> Burnt = new();
	public Terrain T; public Vegetation Veg; public Villages Vil; public Air Air; public Money Money; public Action<string> Say = _ => { };
	public Func<float, float, bool> Water = (x, z) => false; public Func<float, float, float> Ground = (x, z) => 0;
	public Func<float, float, float> Rain = (_, _) => 0; public Vector2 Wind = new(0.5f, 0.87f); public float WindStrength = 0.55f;
	public Action<Rect2> KillTrees = _ => { };
	readonly Dictionary<long, int> treeCount = new(); Random rnd = new(); public int Seed { set => rnd = new Random(value); } float R() => (float)rnd.NextDouble();
	static long Key(int i, int j) => (long)i * 65536 + j;

	/// the trees standing in a 16 m cell (from the generator's plants; burnt cells have none)
	public int Trees(int i, int j)
	{
		long k = Key(i, j); if (Burnt.Contains(k)) return 0; if (treeCount.TryGetValue(k, out int n)) return n;
		n = Veg?.TreesAt(i, j) ?? 0;
		treeCount[k] = n; return n;
	}
	/// squares with trees within 130 m
	public int Wood(int i, int j) { int n = 0; for (int a = -8; a <= 8; a++) for (int b = -8; b <= 8; b++) if (i + a >= 0 && j + b >= 0 && Trees(i + a, j + b) > 0) n++; return n; }
	public bool BurntAt(float x, float z) => Burnt.Contains(Key((int)(x / Cs), (int)(z / Cs)));
	void Kill(int i, int j) { long k = Key(i, j); Burnt.Add(k); treeCount[k] = 0; KillTrees(new Rect2(i * Cs, j * Cs, Cs, Cs)); }

	/// a new fire in a dense wood 2–7 km from `near` (else anywhere), away from villages and airstrips, with water within ~2 km
	public Fire Start(Vector2? near)
	{
		bool WetNear(float x, float z) { for (int a = 0; a < 12; a++) { float r = 300 + a * 190; for (int b = 0; b < 8; b++) { float t = b / 8f * MathF.Tau; if (Water(x + MathF.Cos(t) * r, z + MathF.Sin(t) * r)) return true; } } return false; }
		float Forest(float x, float z) { int i = Math.Clamp((int)(x / T.cs), 0, T.N - 1), j = Math.Clamp((int)(z / T.cs), 0, T.N - 1); return T.Data[(j * T.N + i) * 4 + 3] / 255f; }
		for (int k = 0; k < 900; k++)
		{
			float x, z;   // a random spot in a wood: 2–7 km from `near` while it tries that, else anywhere
			if (near is Vector2 c0 && k < 800) { float a = R() * MathF.Tau, d = 2000 + R() * 5000; x = c0.X + MathF.Cos(a) * d; z = c0.Y + MathF.Sin(a) * d; } else { x = R() * T.W; z = R() * T.W; }
			if (x < 50 || z < 50 || x > T.W - 50 || z > T.W - 50 || Forest(x, z) < 0.45f) continue;
			if (Vil != null && Vil.List.Any(v => new Vector2(v.X - x, v.Z - z).Length() < v.R + 300)) continue;
			if (Air != null && Air.List.Any(s => new Vector2(s.X - x, s.Z - z).Length() < 500)) continue; if (Water(x, z)) continue;
			if (near is Vector2 nr && k < 800) { float d = new Vector2(nr.X - x, nr.Y - z).Length(); if (d < 2000 || d > 7000 || (k < 500 && !WetNear(x, z))) continue; }
			int i = (int)(x / Cs), j = (int)(z / Cs), n = 0; for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) n += Trees(i + a, j + b); if (n < 14) continue;
			if (k < 700 && Wood(i, j) < 120) continue;   // a wood that burns longer than the flight there
			var f = new Fire { X = x, Z = z, Place = Vil?.Nearest(x, z, 1e9f)?.Name ?? "the hills", Budget = Base + (near is Vector2 n2 ? new Vector2(n2.X - x, n2.Y - z).Length() / 27.8f : 0) };
			f.Cells[Key(i, j)] = new Cell { I = i, J = j, Int = 0.4f, Trees = Trees(i, j) };
			foreach (var (a, b) in new[] { (1, 0), (0, 1), (-1, 0) }) f.Cells[Key(i + a, j + b)] = new Cell { I = i + a, J = j + b, Int = 0.15f, Trees = Trees(i + a, j + b) };
			List.Add(f); Log.Info($"fire: started above {f.Place} at {x:0},{z:0}"); Say($"A forest fire above {f.Place}! Scoop water from a lake or the sea and drop it on the flames"); return f;
		}
		return null;
	}
	public Fire Nearest(float x, float z) => List.Where(f => !f.Done).OrderBy(f => new Vector2(f.X - x, f.Z - z).Length()).FirstOrDefault();

	public void Step(float dt)
	{
		if (List.Count == 0) return; dt = Math.Min(dt, 2); float ws = 0.5f + WindStrength * 2; var wd = Wind.Normalized();
		(int, int)[] N8 = { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1) };
		foreach (var f in List)
		{
			if (f.Done) continue; f.El += dt; float rain = Rain(f.X, f.Z);
			if (f.H > 0) f.H = Math.Min(1, f.H + dt * Grow / 60 * (f.Hits > 0 ? 0.5f : 1) * (1 - rain * 0.8f)); f.L = Math.Min(1, f.L + dt * f.H / (f.Budget * 0.9f));
			var B = new List<Cell>();
			foreach (var c in f.Cells.Values) { if (c.St == "wet") { c.T -= dt; if (c.T <= 0) c.St = "out"; continue; } if (c.St != "burn") continue; B.Add(c); c.T += dt; c.Int += (Math.Min(1, 0.35f + f.H * 0.75f) - c.Int) * Math.Min(1, dt * 0.3f); }
			int nb = f.Cells.Values.Count(c => c.St == "burnt");
			while (nb < MathF.Round(f.L * LN) && B.Count > 0) { var c = B.OrderByDescending(q => q.T).First(); B.Remove(c); c.St = "burnt"; if (c.Trees > 0) Kill(c.I, c.J); nb++; }
			// nothing burns any more though the fire is strong (a small wood that is gone): sparks jump to the nearest trees; with none left it is over
			// (the web's fire stayed like that, without flames to drop water on, until the time was up)
			if (B.Count == 0 && f.H >= 0.05f)
			{
				if (Spark(f) is { } sp) B.Add(sp);
				else { bool wet = f.Cells.Values.Any(c => c.St is "wet" or "out"); f.H = 0; f.Done = true; Finish(f, wet); continue; }
			}
			int want = f.H > 0 ? Math.Max(1, (int)MathF.Round(f.H * N)) : 0, tries = 0;
			while (B.Count < want && tries++ < 12)
			{
				var src = B.Count > 0 ? B[rnd.Next(B.Count)] : null; if (src == null) break; (long k, Cell c)? best = null; float bs = -1;
				foreach (var (a, b) in N8)
				{
					long k = Key(src.I + a, src.J + b); if (f.Cells.TryGetValue(k, out var q) && q.St != "out") continue; int n = Trees(src.I + a, src.J + b); if (n == 0) continue;
					float sc = Math.Max(0, (a * wd.X + b * wd.Y) / MathF.Sqrt(a * a + b * b)) * ws + R(); if (sc > bs) { bs = sc; best = (k, new Cell { I = src.I + a, J = src.J + b, Int = 0.15f, Trees = n }); }
				}
				if (best is { } bb) { f.Cells[bb.k] = bb.c; B.Add(bb.c); } if (R() > dt * 3) break;
			}
			while (B.Count > want + 2)
			{
				int o = 0; if (f.LastDrop is Vector2 ld) { float bd = 1e18f; for (int i = 0; i < B.Count; i++) { float d = new Vector2((B[i].I + 0.5f) * Cs - ld.X, (B[i].J + 0.5f) * Cs - ld.Y).Length(); if (d < bd) { bd = d; o = i; } } }
				var c = B[o]; B.RemoveAt(o); c.St = "wet"; c.T = 300; c.Steam++;
			}
			if (f.H <= 0 || (B.Count == 0 && f.H < 0.05f)) { f.H = 0; foreach (var c in f.Cells.Values) if (c.St == "burn") { c.St = "wet"; c.T = 300; } f.Done = true; Finish(f, true); }
			else if (f.L >= 1) { f.Done = true; Finish(f, false); }
		}
		List.RemoveAll(f => f.Done && f.El > 0 && f.Cells.Values.All(c => c.St != "burn" && c.St != "wet"));
	}
	Cell Spark(Fire f)
	{
		long best = -1; float bd = 1e9f; var from = f.Cells.Values.ToArray();
		for (int r = 1; r <= 8 && best < 0; r++)
			foreach (var c in from) for (int a = -r; a <= r; a++) for (int b = -r; b <= r; b++)
					{
						if (Math.Max(Math.Abs(a), Math.Abs(b)) != r || c.I + a < 0 || c.J + b < 0) continue; long k = Key(c.I + a, c.J + b);
						float d = a * a + b * b + R(); if (d < bd && !f.Cells.ContainsKey(k) && Trees(c.I + a, c.J + b) > 0) { bd = d; best = k; }
					}
		if (best < 0) return null; int i = (int)(best / 65536), j = (int)(best % 65536); return f.Cells[best] = new Cell { I = i, J = j, Int = 0.3f, Trees = Trees(i, j) };
	}
	public void Finish(Fire f, bool won)
	{
		float saved = Math.Clamp(1 - f.L, 0, 1), ha = f.Cells.Values.Count(c => c.St == "burnt") * Cs * Cs / 10000;
		if (won) { double pay = MathF.Round((40000 + 70000 * saved) / 500) * 500; Money?.Earn(pay, "forest fire put out"); Ledger.Current?.Add("plane:cl415", "CL-415 water bomber", "plane", "inc", pay); Ledger.Current?.Add("plane:cl415", "CL-415 water bomber", "plane", "fires", 1); Say($"Fire out above {f.Place}! {f.Hits} drops, {ha:0.0} ha lost, {saved * 100:0} % saved — € {Money.F(pay)}"); }
		else Say($"Too late: the forest above {f.Place} is lost ({ha:0.0} ha)");
		Log.Info($"fire: {(won ? "put out" : "forest lost")}, {ha:0.0} ha, {f.Hits} drops");
	}

	/// water from the CL-415: it lands ahead of the plane by its height; what reaches the burning cells takes its share off the fire
	public void Splash(Vector3 p, Vector3 v, float kg, float dt)
	{
		if (List.Count == 0 || kg <= 0) return; float g = Ground(p.X, p.Z), h = Math.Max(1, p.Y - g), tf = Math.Min(4, MathF.Sqrt(2 * h / 9.81f)), lx = p.X + v.X * tf * 0.6f, lz = p.Z + v.Z * tf * 0.6f, eff = Math.Clamp(1.25f - h / 200, 0.3f, 1), R2 = 26 + h * 0.15f;
		foreach (var f in List)
		{
			if (f.Done) continue; bool hit = false;
			foreach (var c in f.Cells.Values)
			{
				float d = new Vector2((c.I + 0.5f) * Cs - lx, (c.J + 0.5f) * Cs - lz).Length(); if (d > R2 + 16) continue;
				if ((c.St == "wet" && c.T > 285) || (c.St == "burn" && d > R2)) { if (c.St == "burn" || c.St == "wet") hit = true; continue; }
				if (c.St != "burn" && c.St != "out") continue;
				if (c.St == "burn") { hit = true; c.Int -= kg / Plane.CL415.WaterCap * 4 * eff; c.Steam++; if (c.Int <= 0.05f) { c.St = "wet"; c.T = 300; c.Int = 0; } } else { c.St = "wet"; c.T = 300; }
			}
			if (hit) { f.Water += kg; f.H = Math.Max(0, f.H - kg / Plane.CL415.WaterCap * DropK * eff); f.LastDrop = new Vector2(lx, lz); if (f.El - f.LastHit > 2.5) { f.Hits++; f.LastHit = f.El; } }
		}
	}
	public string Hud(Vector3 at)
	{
		var f = Nearest(at.X, at.Z); if (f == null) return "";
		return $" · fire above {f.Place} {new Vector2(f.X - at.X, f.Z - at.Z).Length() / 1000:0.0} km · strength {f.H * 100:0} % · forest lost {f.L * 100:0} %";
	}
}
