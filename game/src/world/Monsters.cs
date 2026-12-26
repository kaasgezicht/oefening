using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// Who lives in the deep (plan step SUB5): the giant squids, two or three to a basin or trench, each with its den at a steep place. All of it is led by one number,
/// Loud: a fast screw, a ping, the cutting torch and lamps in the dark make it rise, silence makes it fall. A squid that hears the submarine comes and swims round it,
/// with signs for at least twelve seconds; who is quiet by then is left alone. Else it holds the boat, and the hull suffers: free again with the shock coil, by full astern
/// and the helm left and right, or up in the light. Fair: not in the first two dives, not in shallow water, one at a time, and three minutes of peace after each.
/// The worst that can happen is what the hull at 0 always does: floating up safely, the haul marked below. Real time, with the submarine.
public partial class Monsters
{
	public class Squid { public int Id; public Vector3 Den, P, V, Dir = Vector3.Right; public string St = "den"; public float Hug, T, Ph, Size = 1; public bool Gave; }
	public Terrain T; public Coast C; public Sub S; public Dive D; public Store Gear; public Action<string> Say = _ => { }; public Func<float> Day = () => 1; public int Seed;
	/// settings: do they hunt at all (else they only swim by), and gently
	public Func<bool> Hunts = () => Settings.D.SeaMonsters > 0, Gentle = () => Settings.D.Fright == 0;
	public const float Hears = 260, Rest = 180, Signs = 12, HurtPerS = 0.02f, ShakeS = 20, HoldMax = 60, ShockBatt = 0.12f; public const int CalmDives = 2;
	public readonly List<Squid> All = new(); public Squid Near;   // (Near: the one that matters now)
	public float Loud, Cool, Shake, Grip, Mood; public int Knocks, Moans, Zaps, Grabs, Frees, Inks; public Vector3 InkAt; float heard, quiet, flip = 9, helm, turnA, sayT; bool told;
	/// above this it doesn't come: the light begins
	public float LightY => T.DeepSea ? 40 : 25; public bool Watching => Near?.St is "watch"; public bool Holding => Near?.St == "hold"; public bool About => Near?.St is "come" or "watch" or "grab" or "hold";

	/// the dens: at the steepest places of the deep water; a sea without deep water has a few where it is deepest
	public void Init()
	{
		All.Clear(); Near = null; Loud = Cool = Shake = Grip = 0; if (C?.On != true || T.Sea is not float sea) return; using var ch = Terrain.Choose(); bedded.Clear(); var rnd = new Random(Seed * 71 + 29); float R() => (float)rnd.NextDouble();
		float lo = T.DeepSea ? 100 : 30, hi = 236; var spots = new List<(float x, float z, float s)>(); int n0 = 6000; for (int i = 0; i < n0; i++) { float x = 200 + R() * (T.W - 400), z = 200 + R() * (T.W - 400), d = sea - T.SampleH(x, z); if (d < lo || d > hi) continue; float s = 0; for (int k = 0; k < 4; k++) s = Math.Max(s, MathF.Abs(T.SampleH(x + (k == 0 ? 24 : k == 1 ? -24 : 0), z + (k == 2 ? 24 : k == 3 ? -24 : 0)) + d - sea)); spots.Add((x, z, s + R() * 3)); }
		float km = spots.Count / (float)n0 * T.W * T.W / 1e6f; int want = T.DeepSea ? Math.Clamp((int)MathF.Ceiling(km / 0.75f), 2, 40) : Math.Clamp((int)(km / 14), 1, 6);
		foreach (var (x, z, _) in spots.OrderByDescending(q => q.s)) { if (All.Count >= want) break; if (All.Any(q => new Vector2(q.Den.X - x, q.Den.Z - z).Length() < 380) || C.H.Any(h => new Vector2(h.X0 - x, h.Z0 - z).Length() < 600)) continue; Add(x, z, 0.85f + 0.3f * R()); }
		InitGentle(); InitBig(); Log.Info($"monsters: {All.Count} giant squids in {km:0.0} km² of deep water");
	}
	public Squid Add(float x, float z, float size = 1) { var q = new Squid { Id = All.Count, Den = new Vector3(x, Math.Min(T.SampleH(x, z) + 9, C.Level - 16), z), Size = size, Ph = x * 0.37f + z }; q.P = q.Den; All.Add(q); return q; }

	/// what the sonar hears of them
	public IEnumerable<Sub.Echo> Echoes(float x, float z, float r) { foreach (var q in All) if (MathF.Abs(q.P.X - x) < r && MathF.Abs(q.P.Z - z) < r) yield return new Sub.Echo { At = q.P, R = 12, Kind = 2, Name = "Something big, moving" }; foreach (var e in GentleEchoes(x, z, r)) yield return e; foreach (var e in BigEchoes(x, z, r)) yield return e; }
	void Tell(string t, float quietFor = 7) { if (sayT > 0) return; sayT = quietFor; Say(t); }
	bool Fair => S.Dives > CalmDives && Cool <= 0 && S.Under && S.Hull > 0 && !S.Blow && S.Depth > LightY + 3;
	void Home(string t) { Near.St = "home"; Near.T = 0; Cool = Rest; Grip = 0; S.Grip = 0; Shake = 0; if (t != null) { sayT = 0; Tell(t); } }

	public void Pinged() => Loud = Math.Min(1, Loud + 0.35f);
	int pings;
	public void Step(float dt)
	{
		if (C?.On != true || dt <= 0) return; sayT -= dt; Cool -= dt;
		if (!S.On) { if (Near != null) { Near.St = "den"; Near.P = Near.Den; Near = null; } if (Friend != null) Quit(); if (Serpent.St != "away" || Box > 0 || Hush > 0) QuitBig(); Loud = 0; Grip = S.Grip = Shake = 0; pings = S.Pings; return; }
		// how loud it is down here
		if (S.Pings != pings) { if (S.Pings > pings && S.Under) { Pinged(); pinged = true; } pings = S.Pings; }
		float dark = 1 - MathF.Exp(-S.Depth / 36) * Day(), want = !S.Under ? 0 : Math.Min(1, S.Noise * 0.9f + (D?.Cutting == true ? 0.5f : D?.Filling == true ? 0.3f : 0) + (S.Lights ? 0.22f * dark : 0)); Loud += Math.Clamp(want - Loud, -dt / 9, dt / 5);
		if (D != null) { Gently(dt); Greatly(dt); }
		// the nearest one counts; the others stay at home
		if (!About && Near?.St is not ("home" or "lured")) { Squid b = null; float bd = 420; foreach (var q in All) { float d = new Vector2(q.Den.X - S.X, q.Den.Z - S.Z).Length(); if (d < bd) { bd = d; b = q; } } if (b != Near) { if (Near != null) { Near.P = Near.Den; Near.St = "den"; } Near = b; heard = 0; } }
		if (Near == null) return; var m = Near; m.T += dt; var sp = S.Pos; var bow0 = lastBow; lastBow = Bow(); if (bow0.DistanceSquaredTo(lastBow) > 25) bow0 = lastBow; float dist = m.P.DistanceTo(sp); bool shallow = !S.Under || S.Depth < LightY;
		if (About && m.St != "hold" && (shallow || !Hunts())) Home(m.St == "come" ? null : "It stays behind, down in the dark");
		quiet = Loud < 0.33f ? quiet + dt : Math.Max(0, quiet - 2 * dt);
		switch (m.St)
		{
			case "den":
				{
					// slowly round its den
					float a = m.Ph + m.T * 0.09f; Swim(m, m.Den + new Vector3(MathF.Cos(a) * 15, 2.5f * MathF.Sin(a * 2.3f), MathF.Sin(a) * 15), 1.8f, dt, -m.V);
					heard = Fair && Friend == null && Hunts() && Loud > 0.6f && dist < Hears ? heard + dt : 0; if (heard > 1.5f) { m.St = "come"; m.T = 0; quiet = 0; Moans++; Tell("A low song, far off. Something has heard you", 5); }
					break;
				}
			case "come":
				Swim(m, sp + (m.P - sp).Normalized() * 26, 6.5f, dt, -m.V); if (dist < 34) { m.St = "watch"; m.T = 0; turnA = MathF.Atan2(m.P.Z - sp.Z, m.P.X - sp.X); knockT = 2; told = false; } else if (quiet > 9 || m.T > 75 || dist > 420) Home("The song fades away");
				break;
			case "watch":
				{
					// round and round, a pale shape at the edge of what you see; it knocks on the hull
					turnA += dt * 0.17f; float r = 27 - 5 * Math.Min(1, m.T / Signs); Swim(m, sp + new Vector3(MathF.Cos(turnA) * r, 2.5f * MathF.Sin(m.T * 0.4f), MathF.Sin(turnA) * r), 6.2f, dt, sp - m.P);
					if (!told && m.T > 1) { told = true; sayT = 0; Tell("Something big swims round you. It follows the sound: engine to slow or stop, lamps off, no ping"); } if ((knockT -= dt) <= 0) { knockT = 3.6f; Knocks++; }
					if (quiet > 6) Home("It loses interest and swims away"); else if (m.T > 50) Home("It has seen enough and swims away"); else if (m.T > Signs * (Gentle() ? 1.6f : 1) && Loud > 0.45f && !S.Blow) { m.St = "grab"; m.T = 0; }
					break;
				}
			case "grab":
				{
					var to = Bow(); m.P += (to - bow0) * Math.Min(1, m.T / 2); Swim(m, to, 9.5f, dt, -(S.Frame * Vector3.Right));   // (along with the boat, however fast that goes)
				    if (m.P.DistanceTo(to) < 2.5f) { m.St = "hold"; m.T = 0; Shake = 0; flip = 9; helm = 0; Grabs++; sayT = 0; Tell(CanShock ? "A giant squid holds the submarine! The shock coil makes it let go" : "A giant squid holds the submarine! Full astern, and the helm left, right, left, right", 9); } else if (m.T > 14) Home("It gives up and swims away");
					break;
				}
			case "hold":
				{
					var to = Bow(); m.P = m.P.Lerp(to, Math.Min(1, dt * 5)); m.V = Vector3.Zero; Turn(m, -(S.Frame * Vector3.Right), dt * 3); S.Grip = 1; S.Hurt(HurtPerS * (Gentle() ? 0.5f : 1) * dt, null); if ((knockT -= dt) <= 0) { knockT = 5; Knocks++; }
					// full astern, and the helm from one side to the other again and again: it loses its hold
					flip += dt; if (MathF.Abs(S.InSteer) > 0.5f && MathF.Sign(S.InSteer) != helm) { if (helm != 0) flip = 0; helm = MathF.Sign(S.InSteer); } bool works = S.Order < 0 && flip < 3.5f; Shake = Math.Clamp(Shake + (works ? dt / ShakeS : -dt / 60), 0, 1); if (works) S.Roll += 0.05f * MathF.Sin(m.T * 7) * dt * 10;
					if (S.Hull <= 0) Home("It lets go of the broken hull"); else if (Shake >= 1) Free("You shook it off! It swims away in a cloud of ink"); else if (shallow) Free("It doesn't like the light: it lets go"); else if (m.T > HoldMax) Free("It is tired of you and lets go");
					break;
				}
			case "home":
				// (first away from the boat, not through it)
				{ var off = m.P - sp; var to = m.Den; if (m.T < 6 && off.Length() < 45) to = m.P + (off.Normalized() + (m.Den - m.P).Normalized() * 0.3f) * 20; Swim(m, to, m.T < 6 ? 10 : 5, dt, -m.V); } if (m.P.DistanceTo(m.Den) < 12 || m.T > 90) { m.St = "den"; m.T = 0; heard = 0; }
				break;
		}
		Grip += Math.Clamp((m.St == "hold" ? 1 : 0) - Grip, -dt * 1.4f, dt * 0.8f); Mood += Math.Clamp((m.St is "hold" or "grab" ? 1 : m.St == "watch" ? 0.35f : 0) - Mood, -dt * 0.5f, dt * 0.7f);
	}
	float knockT; Vector3 lastBow;
	/// its place while it holds the boat: before the bow, looking in at the window
	Vector3 Bow() => S.Pos + S.Frame * new Vector3(6.3f, 0.3f, 0);
	void Turn(Squid m, Vector3 dir, float k) { if (dir.LengthSquared() < 1e-3f) return; dir = dir.Normalized(); if (m.Dir.Dot(dir) < -0.995f) m.Dir = (m.Dir + new Vector3(-m.Dir.Z, 0, m.Dir.X) * 0.2f).Normalized(); m.Dir = m.Dir.Lerp(dir, Math.Min(1, k)).Normalized(); }
	void Swim(Squid m, Vector3 to, float v, float dt, Vector3 face)
	{
		var d = to - m.P; float L = d.Length(); var w = L > 0.01f ? d / L * Math.Min(v, L * 0.9f) : Vector3.Zero; m.V = m.V.Lerp(w, Math.Min(1, dt * 1.3f)); m.P += m.V * dt; float bed = T.SampleH(m.P.X, m.P.Z) + 3.2f; if (m.P.Y < bed) m.P.Y = Mathf.MoveToward(m.P.Y, bed, dt * 9); m.P.Y = Math.Min(m.P.Y, Math.Max(C.Level - 9, bed)); Turn(m, face, dt * 1.6f);
	}
	/// it lets go; the first time each of them leaves something behind that a harbour pays well for
	void Free(string t)
	{
		var m = Near; Frees++; Inks++; InkAt = m.P; Home(null); if (!m.Gave && D != null) { m.Gave = true; t += D.Give("sucker") ? ". A sucker as big as a plate stays behind on the hull: it is in the rack" : ". A sucker as big as a plate falls to the sea floor"; } sayT = 0; Tell(t);
	}

	// ---- the shock coil from the workshop
	public bool CanShock => Gear?.Has("subshock") == true && S.On && S.Batt > ShockBatt && (Holding || About && Near.P.DistanceTo(S.Pos) < 34);
	public bool Shock()
	{
		if (!CanShock) return false; S.Batt -= ShockBatt; Zaps++; if (Holding) Free("Bzzt! It lets go and swims away in a cloud of ink"); else { Inks++; InkAt = Near.P; Home("Bzzt! It has had enough and swims away"); } return true;
	}
	/// one short line for the strip (null: nothing)
	public string Line => Near?.St switch { "hold" => Shake > 0.02f ? $"Working loose: {Shake * 100:0} %" : "It holds you!", "watch" or "grab" => "Something is out there", "come" => "A low song...", "lured" => "It listens to the music", _ => BigLine ?? GentleLine };

	public class Saved { public List<int> Gave = new(); public float Cool; public List<int> Gardens = new(), Lights = new(); public int Places, Used; public List<int> Hoards = new(); }
	public Saved Save() => All.Any(q => q.Gave) || gardens.Count + lights.Count + places + hoards.Count + MaxBoxes - BoxesLeft > 0 ? new() { Hoards = hoards.ToList(), Used = MaxBoxes - BoxesLeft, Gardens = gardens.ToList(), Lights = lights.ToList(), Places = places, Gave = All.Where(q => q.Gave).Select(q => q.Id).ToList(), Cool = Math.Max(0, Cool) } : null;
	public void Load(Saved o) { foreach (var q in All) { q.Gave = o?.Gave.Contains(q.Id) == true; q.St = "den"; q.P = q.Den; q.V = Vector3.Zero; } Quit(); QuitBig(); hoards.Clear(); foreach (int i in o?.Hoards ?? new()) hoards.Add(i); BoxesLeft = Math.Clamp(MaxBoxes - (o?.Used ?? 0), 0, MaxBoxes); serpHeard = krHeard = serpCool = 0; gardens.Clear(); lights.Clear(); foreach (int i in o?.Gardens ?? new()) gardens.Add(i); foreach (int i in o?.Lights ?? new()) lights.Add(i); places = o?.Places ?? 0; kidCool = granCool = 0; Near = null; Loud = Grip = Shake = Mood = 0; S.Grip = 0; Cool = Math.Max(o?.Cool ?? 0, 45); pings = S.Pings; }
}
