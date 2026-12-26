using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The salvage submarine (plan step SUB2): how it moves, its battery and its hull. One clock, the battery: the motor and the lamps drain it, about eight
// minutes at half speed; at the surface the engine fills it in 40 s. One health, the hull: too deep it creaks and leaks slowly, a hard knock costs a
// little. It can't sink and can't get stuck: it keeps off the ground by itself, the ballast works without battery, and with an empty battery or a hull
// at 0 it floats up. Origin of the boat: the hull's axis (art/models/submarine.py). Real time, like the aircraft; stands still when the game is paused.
public class Sub
{
	public Terrain T; public Coast C; public Money Money; public Store Gear; public Action<string> Say = _ => { };
	public const float Keel = 2.3f, Draft = 0.35f, Clear = 0.5f, Shallow = 3.2f, QuayR = 80, RepairFull = 15000, ChargeS = 40;
	public static readonly float[] HullDepth = { 45, 95, 165, 245 };   // what each hull stands (hull 2 to 4: the workshop, SUB4)
	public bool On; public Coast.Harbour H; public float X, Y, Z, Hd, V, W, Pitch, Roll, Spin;
	public float InSteer, InRise; public int Order; public bool Lights, Blow;
	public float Batt = 1, Hull = 1; public int Dives; float turn, sayT, deepest, knockT; bool warnB, warnD, under;
	public float Sea => C.Height(X, Z, Coast.ShaderTime);
	/// metres from the hull's axis to the mean sea level; under water: the tower is gone below the waves
	public float Depth => Math.Max(0, C.Level - Y - Draft); public bool Under => under;
	public int HullLv => Gear?.Has("subhull4") == true ? 3 : Gear?.Has("subhull3") == true ? 2 : Gear?.Has("subhull2") == true ? 1 : 0;
	public float MaxDepth => HullDepth[HullLv]; public float SeaBed => T.SampleH(X, Z);
	/// metres of water under the skids
	public float Below => Y - Keel - SeaBed;
	public bool Wreck => Hull < 0.03f;   // no more diving before a repair

	// ---- the engine: −1 astern, 0 stop, 1 slow (silent under water), 2 half, 3 full
	public float OrderV(int o) => under ? o switch { < 0 => -1.8f, 0 => 0, 1 => 2, 2 => 3.5f, _ => 5 } : o switch { < 0 => -2.5f, 0 => 0, 1 => 2.5f, 2 => 5, _ => 8 };
	public void SetOrder(int o) => Order = Math.Clamp(o, -1, 3);
	/// how fast the battery goes: 1/s
	public float Drain(float v, bool lamps) => (0.0004f + 0.0017f * (Quiet ? 0.8f : 1) * MathF.Pow(MathF.Abs(v) / 3.5f, 1.8f) + (lamps ? 0.0003f : 0)) / BattMul;
	// what the workshop fitted (world/Workshop.cs)
	public float BattMul => Gear?.Has("subbatt3") == true ? 2.2f : Gear?.Has("subbatt2") == true ? 1.5f : 1; public bool Quiet => Gear?.Has("subquiet") == true; public bool BigLamps => Gear?.Has("sublamps2") == true; public float LampR => BigLamps ? 68 : 45; public int Rack => Gear?.Has("subrack2") == true ? 8 : 6;
	/// how much the screw is heard under water: 0 (nothing: slow, or half speed with the quiet one) to 1 (full)
	public float Noise => under ? Math.Clamp((MathF.Abs(V) - (Quiet ? 3.6f : 1.9f)) / 3.1f, 0, 1) : 0;
	public float MinutesLeft => Batt / Drain(V, Lights) / 60;

	// ---- the ping: one ring of sound; what lies there answers (render/PingView.cs draws it, SubFx.cs plays it)
	public class Echo { public Vector3 At; public float R, D; public int Kind; public string Name; }   // kind 1 wreck, 2 fish, 3 a find; D: metres from the ping
	public const float PingR = 160, PingV = 80, PingLast = 13, PingWait = 4, PingCost = 0.004f;
	public Func<float, float, float, IEnumerable<Echo>> Around; public readonly List<Echo> Found = new(); public int Pings; public float PingT = 99; public Vector3 PingAt;
	public bool PingReady => On && PingT >= PingWait && (Batt > PingCost || !under);
	public bool Ping()
	{
		if (!PingReady) return false; Pings++; PingT = 0; PingAt = Pos; Batt = Math.Max(0, Batt - PingCost); Found.Clear();
		if (Around != null) foreach (var e in Around(X, Z, PingR)) { e.D = new Vector2(e.At.X - X, e.At.Z - Z).Length(); if (e.D <= PingR) Found.Add(e); }
		Found.Sort((a, b) => a.D.CompareTo(b.D)); return true;
	}
	// a find close by first, then wrecks, finds, fish
	int Rank(Echo e) => e.Kind == 3 ? new Vector2(e.At.X - X, e.At.Z - Z).Length() < 45 ? 0 : 2 : e.Kind == 1 ? 1 : 3;
	/// what the last ping heard, seen from where the boat is now: wrecks before fish (null: nothing to say)
	public string Heard()
	{
		if (PingT > PingLast) return null; Echo e = null; foreach (var q in Found) if (q.D * 2 / PingV <= PingT && (e == null || Rank(q) < Rank(e))) e = q;
		if (e == null) return PingT < 1.5f ? "Ping…" : PingT > PingR * 2 / PingV ? "No echo but the ground" : "Listening…";
		float dx = e.At.X - X, dz = e.At.Z - Z, a = Mathf.RadToDeg(Mathf.AngleDifference(Hd, MathF.Atan2(dz, dx))); return $"{e.Name} · {MathF.Round(MathF.Sqrt(dx * dx + dz * dz) / 10) * 10:0} m {(MathF.Abs(a) < 20 ? "ahead" : MathF.Abs(a) > 150 ? "behind" : a < 0 ? "left" : "right")}";
	}

	// ---- leaving from a quay
	readonly Dictionary<Coast.Harbour, Vector2?> berths = new();
	public void Forget(Coast.Harbour h) => berths.Remove(h);
	/// where the boat lies at a harbour: the water nearest to the quay that is deep enough and joined to the open sea (null: it all silted up)
	public Vector2? Berth(Coast.Harbour h)
	{
		if (berths.TryGetValue(h, out var q)) return q; const int N = 121; const float st = 10; var wet = new bool[N * N]; var id = new int[N * N]; var deep = new List<int> { 0 };
		float Px(int i) => h.X + (i - N / 2) * st; float Pz(int j) => h.Z + (j - N / 2) * st;
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) wet[j * N + i] = Fits(Px(i), Pz(j), Shallow + C.Ebb);
		var todo = new Stack<int>(); for (int s = 0; s < N * N; s++)
		{
			if (!wet[s] || id[s] != 0) continue; int k = deep.Count, n = 0; todo.Push(s); id[s] = k;
			while (todo.Count > 0) { int c = todo.Pop(), i = c % N, j = c / N; if (T.SampleH(Px(i), Pz(j)) < C.Level - 10) n++; foreach (var (a, b) in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) }) if (a >= 0 && b >= 0 && a < N && b < N && wet[b * N + a] && id[b * N + a] == 0) { id[b * N + a] = k; todo.Push(b * N + a); } }
			deep.Add(n);
		}
		Vector2? best = null; float bd = 1e9f; for (int s = 0; s < N * N; s++) { if (!wet[s] || deep[id[s]] < 20) continue; { int i = s % N, j = s / N; if (i == 0 || j == 0 || i == N - 1 || j == N - 1 || !wet[s - 1] || !wet[s + 1] || !wet[s - N] || !wet[s + N]) continue; } var p = new Vector2(Px(s % N), Pz(s / N)); float d = p.DistanceTo(new Vector2(h.X, h.Z)); if (d < 22 || d >= bd) continue; bd = d; best = p; }
		return berths[h] = best;
	}
	public (Coast.Harbour h, float d)? NearestH(float x, float z) => C.H.Count == 0 ? null : C.H.Where(h => MathF.Abs(h.X - x) < 1200 && MathF.Abs(h.Z - z) < 1200).Select(h => (h, d: Berth(h) is { } b ? MathF.Min(b.DistanceTo(new Vector2(x, z)), new Vector2(h.X, h.Z).DistanceTo(new Vector2(x, z))) : 1e9f)).OrderBy(q => q.d).Cast<(Coast.Harbour, float)?>().FirstOrDefault();
	public bool AtQuay => On && !under && NearestH(X, Z) is { } q && q.d <= QuayR;
	/// the nearest harbour with room for it
	public Coast.Harbour Near(float x, float z) => C?.On != true ? null : C.H.OrderBy(h => new Vector2(h.X - x, h.Z - z).Length()).Take(12).FirstOrDefault(h => Berth(h) != null);

	public bool Take(Coast.Harbour h)
	{
		if (On) return true; if (h == null || Berth(h) is not { } b) { Say("No harbour here is deep enough for the submarine"); return false; }
		H = h; X = b.X; Z = b.Y; Y = C.Level - Draft; V = W = Pitch = Roll = InSteer = InRise = turn = 0; Order = 0; Blow = under = warnB = warnD = false; deepest = 0; Batt = 1;
		// the bow to where the water is deepest
		float best = -1; for (int k = 0; k < 24; k++) { float a = k * MathF.Tau / 24, s = 0; for (int r = 20; r <= 200; r += 20) { float d = C.Level - T.SampleH(X + MathF.Cos(a) * r, Z + MathF.Sin(a) * r); if (d < Shallow) break; s += Math.Min(d, 60); } if (s > best) { best = s; Hd = a; } }
		if (Hull < 0.5f) { Hull = 0.5f; Say("The crew has patched the hull a little: a quay repairs the rest"); }
		On = true; Lights = false; PingT = 99; Found.Clear(); return true;
	}
	/// the crew sails it home; only at the surface
	public bool Leave() { if (!On) return false; if (under) { Say("Come up first: you can leave the submarine at the surface"); return false; } Stop(); Say("The crew brings the submarine to the harbour"); return true; }
	/// another vehicle was chosen, or the world closes
	public void Stop() { On = false; Order = 0; V = W = 0; Grip = 0; Blow = under = false; }

	// ---- the hull and the quay
	public double RepairCost => Math.Ceiling((1 - Hull) * RepairFull / 100) * 100;
	public bool Repair()
	{
		if (!AtQuay || Hull > 0.995f) return false; double c = RepairCost; if (Money != null && !Money.Has(c)) { double all = Math.Max(0, Money.Cash); if (all < 100) { Say($"Not enough money: the repair costs € {Money.F(c)}"); return false; } c = all; }
		Hull = Math.Min(1, Hull + (float)(c / RepairFull)); Money?.Spend(c, "Submarine repair"); Say(Hull > 0.99f ? $"Hull repaired for € {Trein.Money.F(c)}" : $"Hull repaired to {Hull * 100:0} % for € {Trein.Money.F(c)}"); return true;
	}
	public void Hurt(float k, string why)
	{
		if (k <= 0) return; Hull = Math.Max(0, Hull - k); if (why != null && sayT <= 0) { sayT = 6; Say(why); }
		if (Hull <= 0 && under && !Blow) { Blow = true; sayT = 8; Say("The hull is leaking: the ballast goes, you float up safely"); }
	}

	public float Grip;   // 1: a squid holds it (world/Monsters.cs): hardly any way, and slowly up
	public Func<bool> Hold;   // down between the walls of a ship's hold: it creeps, stops at the walls, and does not climb out by itself
	public Func<float, float, float> Solid;   // wrecks: gone over, not through
	/// the claw is out: it holds its place
	public void Steady(float dt) { V *= MathF.Exp(-dt * 2.5f); turn *= MathF.Exp(-dt * 3); }

	// ---- where it fits
	bool In(float x, float z) => x > 25 && z > 25 && x < T.W - 25 && z < T.W - 25;
	bool Quay(float x, float z) { foreach (var h in C.H) { float dx = x - h.X, dz = z - h.Z; if (dx * dx + dz * dz > 2100) continue; float c = MathF.Cos(h.Rot), s = MathF.Sin(h.Rot), u = dx * c + dz * s, w = -dx * s + dz * c; if (u > -6 && u < 42 && MathF.Abs(w) < 3.2f) return true; } return false; }
	bool Fits(float x, float z, float depth) => In(x, z) && !Quay(x, z) && T.SampleH(x, z) < C.Level - depth && T.SampleWater(x, z) is var w && w.presence > 0 && MathF.Abs(w.surface - T.Sea.Value) < 0.6f;
	static readonly (float u, float w)[] Feet = { (5, 0), (2.5f, 1.8f), (2.5f, -1.8f), (0, 0), (0, 2), (0, -2), (-2.8f, 1.5f), (-2.8f, -1.5f), (-5.8f, 0) };
	/// the highest ground under the hull there (1e9: no way through)
	float Floor(float x, float z, float hd)
	{
		float c = MathF.Cos(hd), s = MathF.Sin(hd), m = -1e9f; foreach (var (u, w) in Feet) { float px = x + c * u - s * w, pz = z + s * u + c * w; if (!In(px, pz) || Quay(px, pz)) return 1e9f; m = Math.Max(m, T.SampleH(px, pz)); if (Solid != null) m = Math.Max(m, Solid(px, pz)); }
		return m;
	}
	/// touching ground or quay with the engine on: it works itself loose, slowly, to where the water is deeper (else a swung stern could lock it in on all sides)
	float touchT; bool touched; Vector2 from; Vector2? free;
	/// a pocket between sandbanks, where every way out scrapes: after some seconds of touching it slides over the sand to the nearest good water (not over land)
	Vector2? WayOut()
	{
		for (float r = 3; r <= 75; r += 3) for (int k = 0; k < 24; k++)
			{
				float a = k * MathF.Tau / 24, c = MathF.Cos(a), s = MathF.Sin(a); if (Floor(X + c * r, Z + s * r, Hd) + Keel > High - 1.2f || Floor(X + c * r, Z + s * r, Hd + 1.57f) + Keel > High - 0.6f) continue;
				bool ok = true; for (float q = 1; q < r && ok; q += 1.5f) ok = Floor(X + c * q, Z + s * q, Hd) + Keel < High + 0.8f; if (ok) return new Vector2(X + c * r, Z + s * r);
			}
		return null;
	}
	void PushOff(float dt)
	{
		var h = C.H.OrderBy(q => (q.X - X) * (q.X - X) + (q.Z - Z) * (q.Z - Z)).FirstOrDefault(); float Score(float x, float z) => Floor(x, z, Hd) - (h == null ? 0 : 0.03f * Math.Min(60, new Vector2(x - h.X, z - h.Z).Length()));
		float best = Score(X, Z), bx = 0, bz = 0; for (int k = 0; k < 12; k++) { float a = k * MathF.Tau / 12, c = MathF.Cos(a), s = MathF.Sin(a), f = Score(X + c * 1.5f, Z + s * 1.5f); if (f < best - 0.005f) { best = f; bx = c; bz = s; } }
		X += bx * 0.8f * dt; Z += bz * 0.8f * dt;
	}
	float High => C.Level - Draft + 0.05f;   // the highest it can lie

	public void Step(float dt)
	{
		if (!On || dt <= 0) return; sayT -= dt; PingT += dt; knockT -= dt; float sea = Sea; bool dead = Batt <= 0;
		// the engine and the helm; heavy: everything comes and goes slowly
		bool hold = under && Hold?.Invoke() == true; float want = OrderV(Order); if (hold) want = Math.Clamp(want, -1, 1); if (under && dead) want = Math.Clamp(want, -0.6f, 0.6f); if (Hull < 0.3f) want *= 0.6f; if (Grip > 0) want = Math.Clamp(want, -0.5f, 0.5f); V += Math.Clamp(want - V, -dt * (MathF.Abs(want) < MathF.Abs(V) ? 1.3f : 0.9f), dt * (MathF.Abs(want) < MathF.Abs(V) ? 1.3f : 0.9f));
		turn += (InSteer * (under ? 0.42f : 0.36f) * Math.Clamp(0.45f + MathF.Abs(V) / 5, 0, 1) * (V < -0.3f ? -1 : 1) * (1 - 0.6f * Grip) - turn) * Math.Min(1, dt * 2.2f);
		float nh = Hd + turn * dt, nx = X + MathF.Cos(nh) * V * dt, nz = Z + MathF.Sin(nh) * V * dt;
		// up and down: asked, blown, or kept off the ground that comes near
		float rise = Blow ? 4 : InRise > 0 ? InRise * 2.5f : InRise * 1.8f; if (Grip > 0) rise = Math.Clamp(rise, -0.5f, Blow ? 2.4f : 1.3f); if (Wreck && !under) rise = Math.Max(rise, 0); if (Wreck && InRise < 0 && !under && sayT <= 0) { sayT = 6; Say("The hull leaks: have it repaired at a quay before you dive"); }
		float floor = Floor(nx, nz, nh); bool blocked = floor > 1e8f || floor + Keel > High; if (blocked && Floor(X, Z, Hd) is var f0 && f0 + Keel > High && floor <= f0) blocked = false;   // aground (the tide went out): towards deeper water is always free
		if (!blocked && under)
		{
			// a look ahead along the course: climb in time (lying still it looks only straight down: else it would not sink beside a wreck or into a hold with a wall before the bow)
			float a = Math.Max(MathF.Abs(V) * 2.5f, Math.Min(3, MathF.Abs(V) * 6)) * MathF.Sign(V), f2 = floor; if (!hold) for (int k = 1; k <= 3; k++) { float f = Floor(nx + MathF.Cos(nh) * a * k / 3, nz + MathF.Sin(nh) * a * k / 3, nh); if (f < 1e8f) f2 = Math.Max(f2, f); }
			if (hold && floor > Y - Keel + 0.5f) f2 = Floor(X, Z, Hd);   // (a wall ahead is no ground to climb)
			float gap = Y - Keel - Clear - f2; if (gap < 2.5f) rise = Math.Max(rise, gap < 0 ? Math.Min(3, -gap * 1.5f) : -gap * 0.7f);
			if (Y - Keel < floor && floor + Keel - Y > 0.25f + 3 * dt) blocked = true;   // too steep: it touches
		}
		// engine on, touching, and hardly a boat's width further in five seconds: slide free. As long as the engine runs; under water it can always go up
		touched |= blocked; if (Order == 0 || under) { touchT = 0; touched = false; from = new(X, Z); } else if ((touchT += dt) > 5) { bool slow = touched && from.DistanceTo(new Vector2(X, Z)) < 4; touchT = 0; touched = false; from = new(X, Z); if (slow && free == null) free = WayOut(); if (free != null && sayT <= 0) { sayT = 5; Say("A sandbank: it slides free, slowly"); } }
		if (free is { } to) { var d = to - new Vector2(X, Z); if (Order == 0 || under || d.Length() < 0.8f) free = null; else { d = d.Normalized() * 1.3f * dt; X += d.X; Z += d.Y; V = 0; nx = X; nz = Z; nh = Hd; turn = 0; floor = Math.Min(Floor(X, Z, Hd), High - Keel); if (rise < 0) rise = 0; blocked = false; } }
		if (blocked)
		{
			float hit = MathF.Abs(V); if (hit > 1.2f && knockT <= 0) { knockT = 1.5f; Hurt(0.012f * (hit - 1), under ? "Bump! Rock ahead: go astern, or up" : "Too shallow here: go astern"); }
			V = Math.Abs(V) > 0.4f ? -V * 0.15f : 0; nx = X; nz = Z; nh = Hd; turn = 0; if (Order != 0) PushOff(dt); floor = Floor(X, Z, Hd); if (floor > 1e8f) floor = SeaBed;
		}
		else { X = nx; Z = nz; Hd = Mathf.Wrap(nh, -MathF.PI, MathF.PI); }
		W += Math.Clamp(rise - W, -dt * 1.6f, dt * 1.6f); float top = sea - Draft;
		if (!under)
		{
			// afloat: it rides the swell; down asked with water under it: it dives
			if (rise < -0.2f && !Blow) { if (Math.Min(High, top) - Keel - Clear - floor < 0.8f) { if (sayT <= 0) { sayT = 5; Say("Too shallow to dive here"); } W = 0; } else { under = true; Dives++; warnD = false; } }
			else W = 0;
		}
		if (under)
		{
			float y = Y + W * dt; if (y < floor + Keel) { y = Math.Min(Math.Max(y, Y + 3 * dt), floor + Keel); W = Math.Max(W, 0); } Y = y;
			if (Y >= top - 0.3f && rise >= 0) { under = false; Blow = false; if (deepest > 5) Say($"At the surface: the battery fills. You were {deepest:0} m down"); deepest = 0; }
			Y = Math.Min(Y, Math.Max(top, floor + Keel));   // (a deep trough over a bank does not press it into the ground)
		}
		else Y += (Math.Max(top, floor + Keel) - Y) * Math.Min(1, dt * 3);
		// how it lies: the nose with the climb, over in the turns, on the swell when afloat
		float wp = 0, wr = 0; if (!under) { float c = MathF.Cos(Hd), s = MathF.Sin(Hd); double t = Coast.ShaderTime; wp = (C.Height(X + c * 4, Z + s * 4, t) - C.Height(X - c * 4, Z - s * 4, t)) / 8; wr = (C.Height(X - s * 2, Z + c * 2, t) - C.Height(X + s * 2, Z - c * 2, t)) / 4 * 0.7f; }
		float tp = under ? Math.Clamp(W * 0.10f, -0.32f, 0.32f) : Math.Clamp(wp, -0.25f, 0.25f) + V * 0.006f, tr = (under ? 0 : Math.Clamp(wr, -0.3f, 0.3f)) + turn * V * 0.10f; Pitch += (tp - Pitch) * Math.Min(1, dt * 1.6f); Roll += (tr - Roll) * Math.Min(1, dt * 1.8f); Spin += (V * 2.2f + (Order != 0 ? MathF.Sign(Order) * 1.5f : 0)) * dt;
		// the battery
		if (under)
		{
			Batt = Math.Max(0, Batt - Drain(V, Lights) * dt); float d = Depth; deepest = Math.Max(deepest, d);
			if (Batt < 0.25f && !warnB) { warnB = true; sayT = 6; Say($"Battery at a quarter: about {Math.Max(1, MinutesLeft):0} minutes. At the surface it fills by itself"); }
			if (Batt <= 0 && !dead) { Lights = false; Blow = true; sayT = 6; Say("The battery is empty: the ballast goes, you float up"); }
			if (d > MaxDepth) { if (!warnD) { warnD = true; sayT = 6; Say($"The hull creaks: {MaxDepth:0} m is what it stands. Go up"); } Hurt((0.004f + 0.0012f * (d - MaxDepth)) * dt, null); } else if (d < MaxDepth - 4) warnD = false;
		}
		else { if (Batt < 1) Batt = Math.Min(1, Batt + dt / ChargeS); if (Batt > 0.5f) warnB = false; }
	}

	/// the boat's frame: x forward, y up, z to the right
	public Basis Frame => new Basis(new Vector3(MathF.Cos(Hd), 0, MathF.Sin(Hd)), Vector3.Up, new Vector3(-MathF.Sin(Hd), 0, MathF.Cos(Hd))) * new Basis(Vector3.Back, Pitch) * new Basis(Vector3.Right, Roll);
	public Vector3 Pos => new(X, Y, Z);

	/// at once somewhere else (pictures, tests)
	public void Put(float x, float z, float y, float hd) { On = true; X = x; Z = z; Hd = hd; under = y < C.Level - Draft - 0.5f; Y = under ? Math.Max(y, Floor(x, z, hd) + Keel) : C.Level - Draft; V = W = Pitch = Roll = turn = InSteer = InRise = 0; Order = 0; free = null; touchT = 0; Blow = warnB = warnD = false; deepest = 0; PingT = 99; Found.Clear(); }
	/// metres between the skids and the highest ground under them
	public float Free => Y - Keel - Math.Min(Floor(X, Z, Hd), 1e6f);

	public class Saved { public bool On; public float X, Y, Z, Hd, Batt = 1, Hull = 1; public bool Lights, Under; public int Dives, Order; }
	public Saved Save() => Gear?.Has("sub") != true ? null : new Saved { On = On, X = X, Y = Y, Z = Z, Hd = Hd, Batt = Batt, Hull = Hull, Lights = Lights, Under = under, Dives = Dives };
	public void Load(Saved s)
	{
		Stop(); Batt = Hull = 1; Dives = 0; X = Y = Z = 0; if (s == null) return; Batt = Math.Clamp(s.Batt, 0, 1); Hull = Math.Clamp(s.Hull, 0, 1); Dives = s.Dives; if (!s.On || C?.On != true || !In(s.X, s.Z)) return;
		(X, Y, Z, Hd, Lights, under) = (s.X, s.Y, s.Z, s.Hd, s.Lights, s.Under); Pitch = Roll = W = V = turn = 0; Order = 0; warnB = warnD = false; deepest = 0; PingT = 99; Found.Clear(); On = true;
	}
}
