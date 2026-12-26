using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The coast and the sea on island maps (the web's coast.js and sea.js): lighthouses on the headlands of the big islands, fishing
// harbours (a quay with moored boats) at the coastal villages, seagulls circling the harbours, the lighthouses and the shore, and sea
// life — whales that surface, blow, dive with their flukes up and now and then breach; dolphin pods porpoising along; fish schools
// with fish leaping out. Everything follows from the seed and the world, so nothing is saved. Plain C#; CoastView draws it.
public partial class Coast
{
	public class Lighthouse { public float X, Y, Z, Rot, Ph; public int Isle; public bool Set; public Vector2? From; public float X0 => From?.X ?? X; public float Z0 => From?.Y ?? Z; public float? FromRot; public float Rot0 => FromRot ?? Rot; }
	public class Boat { public int K; public int Side; public float At, Ph; public float X, Z, Hd, Y, Pitch, Roll; }
	public class Harbour { public bool Set; public Vector2? From; public float X0 => From?.X ?? X; public float Z0 => From?.Y ?? Z; public float X, Z, Rot; public Village V; public List<Boat> Boats = new(); }
	public class Gull { public float Cx, Cz, R, Y, A, W, Ph; public Harbour Sit; public float At; public int Side; }
	public class Whale { public float X, Z, H, T, Y = -6, Pitch, Roll, Fl, FlUp, Hash, Sp, Vy, Blow; public string St = "under"; public bool Splashed; }
	public class Pod { public float X, Z, H, Sp = 6; public List<(float ox, float oz, float ph, float y, float pitch)> M = new(); }
	public class Jump { public float X, Z, H, T, D, Hgt; }
	public class School { public float X, Z, H, Next, Hash; public List<Jump> Jumps = new(); }

	public readonly List<Lighthouse> L = new(); public readonly List<Harbour> H = new(); public readonly List<Gull> Gulls = new();
	public class Wreck { public bool Set; public float X, Y, Z, Rot, Pitch, Roll, Hash; public string Kind; }
	public readonly List<Wreck> Wrecks = new();   // on the sea floor (the web's wrecks.js): fish gather there
	public readonly List<Whale> Whales = new(); public readonly List<Pod> Pods = new(); public readonly List<School> Schools = new();
	public event Action<float, float, float> Spout, Splash;   // x, y, z: a whale blows / falls back (CoastView puffs spray)
	Terrain T; float sea; public float Swell; public float WindDir = 60;
	readonly Random rnd = new(23); float R() => (float)rnd.NextDouble();
	public bool On => T != null && T.Sea != null;

	// ---- tides (Settings > Tides, off by default). `sea` stays the mean level everything is built from; Level is where the water stands now.
	// High water at 2:20 and 14:20 every day, from the game clock alone, so a save opens with the right level
	public const float TideHigh = 14 + 1 / 3f, TideNew = 0.6f, TideOld = 0.15f;   // old saves have no beaches with a slope: a big tide would run far over level ground
	public static float? TideFixed;   // --tide=-1..1: the pictures
	public float TideAmp { get; private set; } = TideNew;
	public float Tide { get; private set; }   // m above or below the mean level now; exactly 0 without tides
	public float TideMix { get; private set; }   // 0 without tides .. 1 with
	public bool TideOn { get; private set; }
	public float Level => sea + Tide;
	/// how much shallower the sea gets at low water: ships keep to what is deep enough then too
	public float Ebb => TideOn ? TideAmp : 0;
	bool tideSet; float tideWant;
	/// -1 low water .. 1 high water
	public static float TideWave(double hour) => MathF.Cos((float)((hour - TideHigh) / 12 % 1 * Math.Tau));
	public void SnapTide() => tideSet = false;   // the next step puts the water where the clock says at once (a game just loaded)
	public void StepTide(bool on, double hour, float dt)
	{
		if (!On) return; TideOn = on || TideFixed != null; float want = TideOn ? TideAmp * (TideFixed ?? TideWave(hour)) : 0;
		if (!tideSet) { tideSet = true; Tide = tideWant = want; TideMix = TideOn ? 1 : 0; return; }
		Tide = Mathf.MoveToward(Tide, want, dt * (dt > 0 ? (MathF.Abs(want - tideWant) < 0.05f ? Math.Max(MathF.Abs(want - tideWant) / dt * 1.5f, 0.12f) : 0.12f) : 0)); tideWant = want; TideMix = Mathf.MoveToward(TideMix, TideOn ? 1 : 0, dt * 0.2f);   // switched, or the clock set: the water glides there in some seconds
	}
	/// the next turn of the tide: rising or not, and the hour of the high (low) water it runs to
	public static (bool rising, float at) NextTurn(double hour)
	{
		double p = (((hour - TideHigh) / 12 % 1) + 1) % 1; bool up = p >= 0.5; double left = (up ? 1 - p : 0.5 - p) * 12; return (up, (float)((hour + left) % 24));
	}
	public static string TideText(double hour) { var (up, at) = NextTurn(hour); int m = (int)MathF.Round(at * 60) % 1440; return $"{(up ? "▲ Tide rising, high" : "▼ Tide falling, low")} water {m / 60}:{m % 60:00}"; }

	bool coarse; float Hc(float x, float z) => T.SampleH(x, z, T.H);
	bool IsSea(float x, float z) => x < 0 || z < 0 || x > T.W || z > T.W || (coarse ? Hc(x, z) : T.SampleH(x, z)) < sea - 0.25f;
	bool Deep(float x, float z, float d)
	{
		if (x < 30 || z < 30 || x > T.W - 30 || z > T.W - 30) return false; var w = T.SampleWater(x, z, plan: true);
		return w.presence > 0 && MathF.Abs(w.surface - sea) < 0.6f && sea - Hc(x, z) > d;   // the coarse map: sea life roams far from the camera
	}

	// the ocean swell (the web's Sea.surf, the shader's swell_d): length, share of the height, angle from the wind
	public static readonly (float len, float sh, float da)[] SW = { (330, 0.42f, 0), (240.9f, 0.27f, 0.32f), (175.86f, 0.17f, -0.41f), (128.38f, 0.09f, 0.75f), (93.71f, 0.05f, -0.9f) };
	readonly float[] ph = new float[5]; public Vector3 Cam; public Func<float, float, Vector3> Wind;   // the wind waves on top (WaterView.WaveAt)
	/// the swell's height setting (m) × the weather: more in wind and storms (the web's Sea.amp); WeatherView keeps Swell up to date
	public static float Amp(float setting, float wind, float storm) => setting * (0.65f + 0.45f * wind + 0.9f * storm);
	/// the phase of each swell wave at a time, within one turn (single floats lose the waves after an hour otherwise)
	public float[] Phases(double time) { for (int i = 0; i < 5; i++) ph[i] = (float)(Math.Sqrt(9.81 * 6.2831853 / SW[i].len) * time % 6.283185307179586 - i * 1.7); return ph; }
	/// the sea surface (m) at (x, z) as the water is drawn. The swell moves the water sideways too, so the height here is that of the point
	/// whose moved position lands here: found in a few steps
	public float Height(float x, float z, double time)
	{
		if (T?.Sea == null) return 0; float lv = sea + Tide; if (Swell <= 0 && Wind == null) return lv; Phases(time); float px = x, pz = z, y = 0, wa = Mathf.DegToRad(WindDir);
		for (int it = 0; it < 4; it++)
		{
			float dep = px < 0 || pz < 0 || px > T.W || pz > T.W ? 40 : lv - Hc(px, pz), fd = Math.Clamp((dep - 0.2f) / 16, 0, 1), dx = 0, dz = 0; y = 0; if (dep <= 0) return lv;
			float dc = new Vector2(px - Cam.X, pz - Cam.Z).Length(), u = Math.Clamp((dc - 1500) / 1500, 0, 1);
			float fade = 1 - u * u * (3 - 2 * u);
			for (int i = 0; i < 5; i++)
			{
				float k = 6.2831853f / SW[i].len, A = Swell * 0.625f * SW[i].sh * fd, Q = Math.Min(0.16f / Math.Max(k * A, 1e-4f), 1), cx = MathF.Cos(wa + SW[i].da), cz = MathF.Sin(wa + SW[i].da);
				var (s, c) = MathF.SinCos(k * (cx * px + cz * pz) - ph[i]); dx -= Q * A * cx * s; dz -= Q * A * cz * s; y += A * c;
			}
			y *= fade; dx *= fade; dz *= fade;
			if (Wind != null && dc < 500) { var w = Wind(px, pz) * Shallow(dep); y += w.Y; dx += w.X; dz += w.Z; }
			if (it < 3) { px = x - dx; pz = z - dz; }
		}
		return lv + y;
	}
	/// how much of the wind waves is left at a depth (m): none in the last 10 cm, so the waterline does not jump over flat ground (the shader's wave_fade)
	public static float Shallow(float dep) { float u = Math.Clamp((dep - 0.1f) / 2.1f, 0, 1); return u * u * (3 - 2 * u); }
	public static double? Still;   // the moment the sea stands still at (pictures to compare)
	public static double ShaderTime => Still ?? Time.GetTicksMsec() / 1000.0;

	public void Init(Terrain t, Villages vil, WorldParams p, float swell)
	{
		T = t; byV = null; stands = null; L.Clear(); H.Clear(); Gulls.Clear(); Wrecks.Clear(); Whales.Clear(); Pods.Clear(); Schools.Clear(); if (T.Sea == null) return;
		// places are chosen on the coarse map (sampling the fine ground made fine pages over the whole sea)
		sea = T.Sea.Value; TideAmp = p.shoreGen >= 1 ? TideNew : TideOld; tideSet = false; Tide = TideMix = 0; Swell = swell; coarse = true; float W = T.W; var rng = new Random(p.seed * 313 + 29); float Rn() => (float)rng.NextDouble();
		// islands: land components on a coarse grid, with their coast cells
		int G = Math.Min(256, T.N); float gc = W / G; var land = new bool[G * G]; var comp = new int[G * G]; Array.Fill(comp, -1);
		var C = new List<(int id, float area, List<int> coast)>();
		for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) land[j * G + i] = Hc((i + 0.5f) * gc, (j + 0.5f) * gc) > sea + 1;
		for (int n0 = 0; n0 < G * G; n0++)
		{
			if (!land[n0] || comp[n0] >= 0) continue; int id = C.Count, n1 = 0; var st = new Stack<int>(); st.Push(n0); comp[n0] = id; var coast = new List<int>();
			while (st.Count > 0)
			{
				int n = st.Pop(); n1++; int i = n % G, j = n / G; bool edge = false;
				foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int a = i + di, b = j + dj; if (a < 0 || b < 0 || a >= G || b >= G) { edge = true; continue; } int m = b * G + a; if (!land[m]) { edge = true; continue; } if (comp[m] < 0) { comp[m] = id; st.Push(m); } }
				if (edge) coast.Add(n);
			}
			C.Add((id, n1 * gc * gc / 1e6f, coast));
		}
		// lighthouses: on headlands (the sea all round but one side), a little back from the waterline, on fairly level rock, away from villages
		float want = p.lighthouses; var V = vil?.List ?? new();
		foreach (var c in C.OrderByDescending(q => q.area))
		{
			if (c.area < 1.2f || want <= 0) continue;
			int n = Math.Max(1, Math.Min(6, (int)MathF.Round(MathF.Sqrt(c.area) / 2f * want))); float spacing = Math.Max(1100, MathF.Sqrt(c.area) * 1000 / Math.Max(1.5f, n) * 0.9f);
			var cand = new List<(float x, float z, float y, float rot, float s)>();
			foreach (int g in c.coast)
			{
				float x0 = (g % G + 0.5f) * gc, z0 = (g / G + 0.5f) * gc, sx = 0, sz = 0; int ns = 0;
				for (int a = 0; a < 24; a++) { float dx = MathF.Cos(a * 0.2618f), dz = MathF.Sin(a * 0.2618f); if (IsSea(x0 + dx * 110, z0 + dz * 110)) { sx += dx; sz += dz; ns++; } }
				float f = ns / 24f; if (f < 0.38f || f > 0.85f) continue; float sl = MathF.Sqrt(sx * sx + sz * sz); if (sl < 1e-3f) continue; float ddx = sx / sl, ddz = sz / sl;
				float r = -60, x = x0, z = z0; for (; r < 160; r += 2) { x = x0 + ddx * r; z = z0 + ddz * r; if (IsSea(x, z)) break; } if (r >= 160) continue;
				x -= ddx * 16; z -= ddz * 16; float h = Hc(x, z) - sea; if (h < 2 || h > 48) continue;
				float mn = 1e9f, mx = -1e9f; for (int a = 0; a < 8; a++) { float hh = T.PlanH(x + MathF.Cos(a * 0.785f) * 4, z + MathF.Sin(a * 0.785f) * 4); mn = Math.Min(mn, hh); mx = Math.Max(mx, hh); }
				if (mx - mn > 7 || V.Any(v => new Vector2(v.X - x, v.Z - z).Length() < v.R + 300)) continue;
				cand.Add((x, z, mx, MathF.Atan2(ddz, ddx), f + (h > 5 && h < 24 ? 0.15f : 0) + Rn() * 0.25f));
			}
			int k2 = 0;
			foreach (var q in cand.OrderByDescending(q => q.s)) { if (k2 >= n) break; if (L.Any(o => new Vector2(o.X - q.x, o.Z - q.z).Length() < spacing)) continue; L.Add(new Lighthouse { X = q.x, Y = q.y, Z = q.z, Rot = q.rot, Ph = Rn() * 6.283f, Isle = c.id }); k2++; }
		}
		// fishing harbours: a quay out from the nearest stretch of open shore within 420 m of a coastal village
		foreach (var v in V)
		{
			(float x, float z, float r, float dx, float dz, int back)? best = null;
			for (int a = 0; a < 48; a++)
			{
				float dx = MathF.Cos(a * 0.1309f), dz = MathF.Sin(a * 0.1309f);
				for (float r = v.R * 0.7f; r < 420; r += 4)
				{
					float x = v.X + dx * r, z = v.Z + dz * r; if (x < 40 || z < 40 || x > W - 40 || z > W - 40) break;
					if (!IsSea(x, z)) continue;
					bool ok = new[] { 14f, 26f, 40f }.All(d => IsSea(x + dx * d, z + dz * d) && Hc(x + dx * d, z + dz * d) <= sea - 2) && !IsSea(x - dx * 8, z - dz * 8);
					int back = 0; if (ok) for (int k = 1; k <= 14; k++) { if (Hc(x - dx * k, z - dz * k) > sea + 1.3f) break; back = k; }
					if (ok && (best == null || r < best.Value.r)) best = (x, z, r, dx, dz, back);
					break;
				}
			}
			if (best is { } b && !L.Any(o => new Vector2(o.X - b.x, o.Z - b.z).Length() < 120))
			{
				var hb = new Harbour { X = b.x - b.dx * (b.back - 6), Z = b.z - b.dz * (b.back - 6), Rot = MathF.Atan2(b.dz, b.dx), V = v };
				int nb = 1 + rng.Next(3); for (int i = 0; i < nb; i++) hb.Boats.Add(new Boat { K = rng.Next(3), Side = i % 2 == 1 ? 1 : -1, At = 10 + i * 9 + Rn() * 2, Ph = Rn() * 6 });
				H.Add(hb);
			}
		}
		// seagulls: a flock over every harbour and lighthouse and along the coast; three sit on each quay
		void Flock(float x, float z, int n, float r, float y) { for (int i = 0; i < n; i++) Gulls.Add(new Gull { Cx = x, Cz = z, R = r * (0.6f + Rn() * 0.7f), Y = y + Rn() * 18, A = Rn() * 6.283f, W = (Rn() < 0.5f ? -1 : 1) * (7 + Rn() * 3), Ph = Rn() * 20 }); }
		foreach (var h in H) { Flock(h.X + MathF.Cos(h.Rot) * 20, h.Z + MathF.Sin(h.Rot) * 20, 5 + rng.Next(4), 40, 10); for (int i = 0; i < 3; i++) Gulls.Add(new Gull { Sit = h, At = 4 + i * 7 + Rn() * 3, Side = Rn() < 0.5f ? -1 : 1, Ph = Rn() * 20 }); }
		foreach (var l in L) Flock(l.X + MathF.Cos(l.Rot) * 40, l.Z + MathF.Sin(l.Rot) * 40, 3 + rng.Next(3), 55, l.Y - sea + 12);
		foreach (var c in C) if (c.area > 1.2f) for (int k = 0; k < Math.Min(6, (int)MathF.Round(c.area / 6) + 1); k++) { int g = c.coast[rng.Next(c.coast.Count)]; Flock((g % G + 0.5f) * gc, (g / G + 0.5f) * gc, 2 + rng.Next(4), 70, 14); }
		// wrecks: one per 2 km square that is mostly sea, in shallow water (5–13 m: the floor shows) if it can, else 6–70 m deep (on the shelf, where the sea has one), clear of harbours
		{
			float deepest = T.DeepSea ? WorldGen.ShelfDeep + 5 : 70; const float Cw = 2000; (string k, float share, float lift)[] KIND = { ("wreckSail", 0.45f, 2.9f), ("wreckSteam", 0.3f, 2.9f), ("wreckTrawl", 0.25f, 0.9f) };
			bool IsDeep(float x, float z) => x > 60 && z > 60 && x < W - 60 && z < W - 60 && Hc(x, z) < sea - 6;
			bool Ok(float x, float z) { if (x < 60 || z < 60 || x > W - 60 || z > W - 60 || H.Any(h => new Vector2(h.X - x, h.Z - z).Length() < 350)) return false; for (int a = 0; a < 6; a++) { float q = Hc(x + MathF.Cos(a) * 16, z + MathF.Sin(a) * 16); if (MathF.Abs(q - Hc(x, z)) > 4 || q > sea - 3) return false; } return true; }
			for (float cz = 0; cz < W; cz += Cw) for (float cx = 0; cx < W; cx += Cw)
				{
					int n = 0; for (int k = 0; k < 16; k++) if (IsDeep(cx + (k % 4 + 0.5f) * Cw / 4, cz + (k / 4 + 0.5f) * Cw / 4)) n++; if (n < 6) { Rn(); continue; }
					var sh = new List<Vector2>(); for (float gz = cz + 25; gz < cz + Cw; gz += 50) for (float gx = cx + 25; gx < cx + Cw; gx += 50) { float d = sea - Hc(gx, gz); if (d >= 5 && d <= 13) sh.Add(new Vector2(gx, gz)); }
					Vector2? spot = null;
					for (int k = 0; k < 30 && sh.Count > 0 && spot == null; k++) { var q = sh[rng.Next(sh.Count)]; float x = q.X + (Rn() - 0.5f) * 40, z = q.Y + (Rn() - 0.5f) * 40, d = sea - Hc(x, z); if (d >= 5 && d <= 13 && Ok(x, z)) spot = new Vector2(x, z); }
					for (int k = 0; k < 40 && spot == null; k++) { float x = cx + Rn() * Cw, z = cz + Rn() * Cw, d = sea - Hc(x, z); if (d >= 6 && d <= deepest && Ok(x, z)) spot = new Vector2(x, z); }
					if (spot is not Vector2 sp) continue; float u = Rn(); int ki = 0; for (; ki < KIND.Length - 1; ki++) { if (u < KIND[ki].share) break; u -= KIND[ki].share; }
					var kd = KIND[ki]; float roll = kd.k == "wreckTrawl" ? (Rn() < 0.5f ? -1 : 1) * (1.0f + Rn() * 0.3f) : (Rn() - 0.5f) * 0.5f, pitch = (Rn() - 0.5f) * 0.12f;
					Wrecks.Add(new Wreck { X = sp.X, Z = sp.Y, Y = T.PlanH(sp.X, sp.Y) + kd.lift * MathF.Cos(roll) - 0.3f, Rot = Rn() * 6.283f, Kind = kd.k, Pitch = pitch, Roll = roll, Hash = Rn() });
				}
		}
		// sea life by the area of deep sea: a whale per ~3 km², a dolphin pod per 6, a fish school per 2
		int nd = 0; for (int k = 0; k < 300; k++) if (Deep(30 + Rn() * (W - 60), 30 + Rn() * (W - 60), 25)) nd++;
		float km = nd / 300f * W * W / 1e6f; int Cnt(float per, int lo, int hi) => (int)MathF.Round(Math.Clamp(km / per, lo, hi));
		Vector2? Spot(float d) { for (int k = 0; k < 400; k++) { float x = 30 + Rn() * (W - 60), z = 30 + Rn() * (W - 60); if (Deep(x, z, d)) return new Vector2(x, z); } return null; }
		for (int i = 0; i < Cnt(3, 8, 120); i++) if (Spot(25) is Vector2 q) Whales.Add(new Whale { X = q.X, Z = q.Y, H = Rn() * 6.28f, T = Rn() * 30, Hash = Rn(), Sp = 1.6f + Rn() * 0.8f });
		for (int i = 0; i < Cnt(6, 5, 60); i++) if (Spot(10) is Vector2 q) { var pd = new Pod { X = q.X, Z = q.Y, H = Rn() * 6.28f }; for (int k = 0; k < 5; k++) pd.M.Add(((Rn() - 0.5f) * 12, (Rn() - 0.5f) * 10, Rn() * 6.28f, 0, 0)); Pods.Add(pd); }
		for (int i = 0; i < Cnt(2, 10, 120); i++) if (Spot(4) is Vector2 q) Schools.Add(new School { X = q.X, Z = q.Y, H = Rn() * 6.28f, Next = Rn() * 3, Hash = Rn() });
		Log.Info($"coast: {L.Count} lighthouses on {C.Count(c => c.area >= 1.2f)} islands, {H.Count} fishing harbours, {Wrecks.Count} wrecks, {Gulls.Count} seagulls; sea life: {Whales.Count} whales, {Pods.Count} dolphin pods, {Schools.Count} fish schools");
	}

	static float WrapPi(float a) { while (a > MathF.PI) a -= MathF.Tau; while (a < -MathF.PI) a += MathF.Tau; return a; }

	/// moves the gulls and the sea life (real seconds, like the web: animals don't race at 8× game speed)
	public void Step(float dt)
	{
		if (!On) return; double now = ShaderTime; float t = (float)now;
		foreach (var g in Gulls) if (g.Sit == null) { g.A += dt * g.W / g.R; g.Ph += dt; }
		void TurnAway(ref float x, ref float z, ref float h, float d, float minD, float hash) { float ax = x + MathF.Cos(h) * d, az = z + MathF.Sin(h) * d; if (!Deep(ax, az, minD)) h += dt * 1.2f; else h += MathF.Sin(t * 0.05f + hash * 20) * dt * 0.05f; }
		foreach (var w in Whales)
		{
			TurnAway(ref w.X, ref w.Z, ref w.H, 60, 20, w.Hash);
			float v = w.St == "under" ? w.Sp * 1.3f : w.St == "breach" ? w.Sp * 0.5f : w.Sp; w.X += MathF.Cos(w.H) * v * dt; w.Z += MathF.Sin(w.H) * v * dt; w.T -= dt; w.Fl += dt * (w.St == "under" ? 1.6f : 0.9f);
			float surf = Height(w.X, w.Z, now) - Level;
			if (w.St == "under") { w.Y += (-7 - w.Y) * Math.Min(1, dt * 0.5f); w.Pitch *= 1 - dt; w.Roll *= 1 - dt; if (w.T < 0) { if (R() < 0.15f) { w.St = "breach"; w.T = 4.2f; w.Vy = 9.5f; w.Y = -5; } else { w.St = "surface"; w.T = 9 + R() * 6; w.Blow = 1.2f; } } }
			else if (w.St == "surface")
			{
				w.Y += (surf - 0.85f - w.Y) * Math.Min(1, dt * 1.5f); w.Pitch += (0 - w.Pitch) * Math.Min(1, dt); w.Roll = MathF.Sin(t * 0.4f + w.Hash * 9) * 0.08f;
				if (w.Blow > 0) { w.Blow -= dt; if (w.Blow <= 0 || R() < dt * 2) Spout?.Invoke(w.X + MathF.Cos(w.H) * 4, Level + surf + 1, w.Z + MathF.Sin(w.H) * 4); }
				if (w.T < 0) { w.St = "dive"; w.T = 6; }
			}
			else if (w.St == "dive")
			{
				float f = 1 - w.T / 6; w.Pitch = -0.55f * MathF.Sin(Math.Min(1, f * 1.3f) * MathF.PI / 2) - 0.15f; w.Y += (surf - 0.8f - f * 6 - w.Y) * Math.Min(1, dt * 2); w.FlUp = MathF.Sin(Math.Min(1, f * 1.6f) * MathF.PI);
				if (w.T < 0) { w.St = "under"; w.T = 25 + R() * 30; w.FlUp = 0; }
			}
			else if (w.St == "breach")
			{
				w.Vy -= 9.81f * dt; w.Y += w.Vy * dt; w.Pitch = MathF.Atan2(w.Vy, w.Sp * 2) * 0.95f; w.Roll += dt * 0.6f;
				if (w.Vy < 0 && w.Y < surf - 1 && !w.Splashed) { w.Splashed = true; Splash?.Invoke(w.X, Level + surf, w.Z); }
				if (w.T < 0 || w.Y < -6) { w.St = "under"; w.T = 30 + R() * 30; w.Splashed = false; w.Roll = 0; }
			}
		}
		foreach (var d in Pods)
		{
			TurnAway(ref d.X, ref d.Z, ref d.H, 40, 6, 0.3f); d.X += MathF.Cos(d.H) * d.Sp * dt; d.Z += MathF.Sin(d.H) * d.Sp * dt;
			for (int i = 0; i < d.M.Count; i++) { var m = d.M[i]; float ph = m.ph + dt * (2.2f + d.Sp * 0.06f), s = MathF.Sin(ph); d.M[i] = (m.ox, m.oz, ph, s > 0 ? s * 1.4f : s * 0.9f, MathF.Cos(ph) * 0.6f); }
		}
		foreach (var s in Schools)
		{
			TurnAway(ref s.X, ref s.Z, ref s.H, 25, 3, s.Hash); s.X += MathF.Cos(s.H) * 1.2f * dt; s.Z += MathF.Sin(s.H) * 1.2f * dt; s.Next -= dt;
			if (s.Next < 0 && s.Jumps.Count < 4) { s.Next = 0.3f + R() * 2.5f; float a = R() * 6.28f, r = R() * 9; s.Jumps.Add(new Jump { X = s.X + MathF.Cos(a) * r, Z = s.Z + MathF.Sin(a) * r, H = R() * 6.28f, D = 0.7f + R() * 0.5f, Hgt = 0.6f + R() * 0.9f }); }
			foreach (var j in s.Jumps) j.T += dt; s.Jumps.RemoveAll(j => j.T > j.D);
		}
		// (the boats: Fishing.Step)
	}
}
