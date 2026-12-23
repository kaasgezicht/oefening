using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// The two great ones of plan step SUB5 (15c), and the music box that leads all hunters away. The sea serpent comes at night, anywhere below 25 m, to whoever is loud: it sings,
/// circles three times, closer each time, then rams. It loses you when the engine stops close to a rock, the ground or a wreck, above 25 m, or when a music box plays.
/// The Kraken sleeps in the wall of a trench, on top of the best finds there are. Too loud near it and it wakes: the music stops, sand trickles, two eyes open; then its arms rise
/// round you and sway open and shut in a steady rhythm. Go out while they stand open, over the top, or while a music box keeps them busy; quiet as a mouse it sleeps on.
public partial class Monsters
{
	public class Lair { public int Id; public Vector3 At, Eyes, Look; public float Awake, Close, Rise, T; public bool Open; }
	public readonly List<Lair> Lairs = new(); public readonly Squid Serpent = new() { St = "away" }; public Lair Kraken; readonly Squid kraken = new() { St = "asleep" }; readonly HashSet<int> hoards = new();
	public const float SerpentY = 25, RamHurt = 0.20f, SlapHurt = 0.10f, Ring = 25, ArmTop = 24, OpenS = 8, ShutS = 4; public int Hums, Rams, Slaps, Wakes, Boxes, Escapes; public int Round; public float Hush;
	float serpHeard, serpA, serpT, hideT, krHeard, slapT, serpCool;

	void InitBig()
	{
		Lairs.Clear(); hoards.Clear(); Serpent.St = "away"; Kraken = null; kraken.St = "asleep"; Box = 0; BoxesLeft = MaxBoxes; Hush = 0; serpHeard = krHeard = serpCool = 0; if (C?.On != true || T.Sea is not float sea || !T.DeepSea) return; var rnd = new Random(Seed * 37 + 3); var best = new List<(float s, Vector3 at, Vector3 eyes)>();
		for (int i = 0; i < 9000; i++)
		{
			float x = 250 + (float)rnd.NextDouble() * (T.W - 500), z = 250 + (float)rnd.NextDouble() * (T.W - 500), h = T.SampleH(x, z), d = sea - h; if (d < 150 || d > 238) continue;
			// room for the ring, and a wall close by for the eyes
			float up = 0, flat = 0; Vector3 wall = default; for (int k = 0; k < 12; k++) { float a = k * MathF.Tau / 12, cx = MathF.Cos(a), cz = MathF.Sin(a); flat = Math.Max(flat, MathF.Abs(T.SampleH(x + cx * 20, z + cz * 20) - h)); for (float r = 24; r < 58; r += 4) { float w = T.SampleH(x + cx * r, z + cz * r) - h; if (w > 9 && w / r > up) { up = w / r; wall = new Vector3(x + cx * r, h + 9.5f, z + cz * r); break; } } }
			if (up <= 0 || flat > 13) continue; best.Add((up * 20 - flat + Math.Min(d, 200) * 0.06f, new Vector3(x, h, z), wall));
		}
		foreach (var (_, at, eyes) in best.OrderByDescending(q => q.s)) { if (Lairs.Count >= 2) break; if (Lairs.Any(l => l.At.DistanceTo(at) < 900) || D.Sites.Any(s => MathF.Abs(s.X - at.X) < 60 && MathF.Abs(s.Z - at.Z) < 60)) continue; var look = new Vector3(at.X - eyes.X, 0, at.Z - eyes.Z).Normalized(); float g = 0; var e = eyes; for (int s = 0; s < 16; s++, e += look) { g = -1e9f; for (int k = 0; k < 5; k++) for (int j = -1; j < 2; j++) g = Math.Max(g, T.SampleH(e.X + look.X * k - look.Z * j * 4, e.Z + look.Z * k + look.X * j * 4)); if (g < at.Y + 11 || Flat(e, at) < 30) break; }   // (low enough in the wall to look at you, and not buried in it)
			Lairs.Add(new Lair { Id = Lairs.Count, At = at, Eyes = new Vector3(e.X, g + 2.2f, e.Z), Look = look }); Log.Info($"monsters: a Kraken at {at}, its eyes {Flat(at, e):0} m off and {g + 2.2f - at.Y:0} m up"); }
		// (no squid's den in the Kraken's garden)
		All.RemoveAll(q => Lairs.Any(l => Flat(l.At, q.Den) < 160)); Lanterns.RemoveAll(q => Lairs.Any(l => Flat(l.At, q.Den) < 110));
	}

	// ---- the music box
	public float Box; public Vector3 BoxAt; public int BoxesLeft = MaxBoxes; public const int MaxBoxes = 3; public const float BoxS = 25;
	public bool HasBoxes => Gear?.Has("subdecoy") == true; public bool CanBox => HasBoxes && BoxesLeft > 0 && Box <= 0 && S.On && S.Under;
	/// anything that hunts, or is about to
	public bool Danger => Near?.St is "come" or "watch" or "grab" || Serpent == Friend && Serpent.St is not ("leave" or "lured") || kraken == Friend;
	public bool DropBox()
	{
		if (!CanBox) { sayT = 0; Tell(!HasBoxes ? "No music boxes on board: the workshop fits them, once you have found one" : BoxesLeft <= 0 ? "No music boxes left: a harbour quay fills them up" : Box > 0 ? "One is still playing" : "Music boxes work under water"); return false; }
		BoxesLeft--; Boxes++; Box = BoxS; BoxAt = S.Pos - S.Frame * new Vector3(6.5f, 0.5f, 0); sayT = 0; Tell(Danger ? "The music box plays: everything down here listens to it. Slip away!" : "The music box plays a little tune to the fish"); return true;
	}
	/// what hunts goes to the music instead, as long as that plays
	void Lure(Squid q, float dt, float r, float v) { float a = q.T * 0.5f + q.Ph; Swim(q, BoxAt + new Vector3(MathF.Cos(a) * r, 3 + 2 * MathF.Sin(a * 2), MathF.Sin(a) * r), v, dt, BoxAt - q.P); }

	void Greatly(float dt)
	{
		serpCool -= dt; Hush = Math.Max(0, Hush - dt * 0.25f); if (S.AtQuay) BoxesLeft = MaxBoxes; if (Box > 0) { Box -= dt; BoxAt.Y = Math.Max(T.SampleH(BoxAt.X, BoxAt.Z) + 1, BoxAt.Y - 0.25f * dt); if (Box <= 0 && Near?.St == "lured") Home("The music stops. It has forgotten you"); }
		if (Box > 0 && Near?.St is ("come" or "watch" or "grab")) { Near.St = "lured"; Near.T = 0; } if (Near?.St == "lured") Lure(Near, dt, 7, 7);
		Snake(dt); Pushed(dt); foreach (var l in Lairs) Lie(l, dt);
	}

	// ---- the sea serpent
	/// close to the ground, a wall or a wreck: something to hide behind
	public bool Cover { get { if (S.Below < 5 || S.Hold?.Invoke() == true) return true; foreach (var s in D.Sites) if (s.W != null && MathF.Abs(s.X - S.X) < 26 && MathF.Abs(s.Z - S.Z) < 26 && S.Y - s.Y < 16) return true; for (int k = 0; k < 8; k++) if (T.SampleH(S.X + 14 * MathF.Cos(k * 0.785f), S.Z + 14 * MathF.Sin(k * 0.785f)) > S.Y - 1) return true; return false; } }
	void Gone(string t, float peace = Rest) { var q = Serpent; q.St = "leave"; q.T = 0; Cool = Math.Max(Cool, peace); sayT = 0; if (t != null) Tell(t); }
	void Snake(float dt)
	{
		var q = Serpent; q.T += dt; var sp = S.Pos; bool night = Day() < 0.3f, down = S.Under && S.Depth > SerpentY; float slow = Gentle() ? 1.5f : 1;
		if (q.St == "away")
		{
			if (Friend != null || About || Near?.St is "home" or "lured" || !night || !Fair25 || !Hunts()) { serpHeard = 0; return; } serpHeard = Loud > 0.5f ? serpHeard + dt : Math.Max(0, serpHeard - dt); if (serpHeard < 9) return;
			serpHeard = 0; Friend = q; q.St = "pass"; q.T = 0; serpA = S.Hd + 0.5f; q.P = sp + new Vector3(MathF.Cos(serpA) * -70, 17, MathF.Sin(serpA) * -70); q.P.Y = Math.Clamp(q.P.Y, T.SampleH(q.P.X, q.P.Z) + 4, C.Level - 5); q.Dir = new Vector3(MathF.Cos(serpA), 0, MathF.Sin(serpA)); q.V = q.Dir * 8; Fresh1 = true; Hums++; Round = 0; hideT = 0; sayT = 0; Tell("Singing in the night, and a long, long shadow above you"); return;
		}
		if (q.St is ("pass" or "circle") && Friend == q)
		{
			hideT = down && MathF.Abs(S.V) < 0.6f && S.Order == 0 && Loud < 0.4f && Cover ? hideT + dt : 0;
			if (!down) { Gone("The serpent turns away from the light of the moon"); return; } if (Box > 0) { q.St = "lured"; q.T = 0; return; } if (hideT > 4) { Gone("Quiet as a stone, close to the rock: the serpent has lost you"); Escapes++; return; }
		}
		if (q.St is ("pass" or "circle" or "ram") && !Hunts()) Gone(null);
		switch (q.St)
		{
			case "pass": Snaking(sp + new Vector3(MathF.Cos(serpA) * 60, 15, MathF.Sin(serpA) * 60), 9, dt); if (q.T > 11 * slow || Flat(q.P, sp) > 52 && q.T > 7) { q.St = "circle"; q.T = 0; Round = 1; serpT = 0; serpA = MathF.Atan2(q.P.Z - sp.Z, q.P.X - sp.X); sayT = 0; Tell("A sea serpent! It circles you, closer each time. Hide: engine stop, close to a rock, the ground or a wreck"); } break;
			case "circle":
				{
					float R = Round == 1 ? 44 : Round == 2 ? 33 : 23, w = 9.5f / R; serpA += w * dt; serpT += w * dt; Snaking(sp + new Vector3(MathF.Cos(serpA + 0.35f) * R, 2 + 2 * MathF.Sin(serpA * 2), MathF.Sin(serpA + 0.35f) * R), 10.5f + MathF.Abs(S.V), dt); if (serpT < 3.6f * slow) break; serpT = 0;
					if (Round < 3) { Round++; Hums++; sayT = 0; Tell(Round == 2 ? "Closer. It sings to you" : "Very close now: hide, or go up above 25 m"); } else { q.St = "ram"; q.T = 0; sayT = 0; Tell("It turns towards you!"); }
					break;
				}
			case "ram": { var to = sp - q.P; if (q.T < 1.6f) Snaking(q.P + to.Normalized() * -6, 5, dt); else Snaking(sp + to.Normalized() * 4, 15 + MathF.Abs(S.V), dt); if (to.Length() < 4.6f) { S.Hurt(RamHurt * (Gentle() ? 0.5f : 1), null); S.Roll += 0.22f; S.V *= 0.3f; Rams++; Gone("Bonk! It gave you a push, and is very pleased with itself"); } else if (q.T > 12 || !down) Gone("It misses you, and swims on"); break; }
			case "lured": Lure1(dt); if (Box <= 0) Gone("The music stops. The serpent hums along and swims on"); break;
			case "leave": if (Friend == q) Friend = null; Snaking(q.P + (q.P - sp).Normalized() * 30 + Vector3.Down * 2, 11, dt); if (q.P.DistanceTo(sp) > 130 || q.T > 25) q.St = "away"; break;
		}
	}
	bool Fair25 => S.Dives > CalmDives && Cool <= 0 && S.Under && S.Hull > 0 && !S.Blow && S.Depth > SerpentY + 3; public bool Fresh1;   // (Fresh1: it has just come: the view lays its body out behind the head)
	void Lure1(float dt) { float a = Serpent.T * 0.7f; Snaking(BoxAt + new Vector3(MathF.Cos(a) * 11, 3 * MathF.Sin(a * 1.7f), MathF.Sin(a) * 11), 9, dt); }
	/// it always swims forward, in wide bends; the body follows the way of the head
	void Snaking(Vector3 to, float v, float dt) { var q = Serpent; var d = to - q.P; if (d.LengthSquared() < 0.01f) d = q.Dir; Turn(q, d, dt * 2.6f); q.V = q.Dir * Mathf.MoveToward(q.V.Length(), v, dt * 9); q.P += q.V * dt; float bed = T.SampleH(q.P.X, q.P.Z) + 2.2f; if (q.P.Y < bed) q.P.Y = Mathf.MoveToward(q.P.Y, bed, dt * 12); q.P.Y = Math.Min(q.P.Y, C.Level - 4); }

	// ---- the Kraken
	/// how far its arms stand shut now: 0 open (the way is free) .. 1 shut
	static float Beat(float t) { t %= OpenS + ShutS; return t < OpenS ? Math.Clamp(1 - t / 0.8f, 0, 1) : Math.Clamp((t - OpenS) / 0.9f, 0, 1); }
	void Lie(Lair l, float dt)
	{
		var sp = S.Pos; float d = Flat(sp, l.At), high = sp.Y - l.At.Y; if (d < 75 && S.Under && high < 60 && hoards.Add(l.Id)) D.Nest("kraken", l.At.X, l.At.Z, 3, 1);
		bool mine = Kraken == l; l.T += dt; l.Awake = Mathf.MoveToward(l.Awake, mine && kraken.St != "asleep" ? 1 : 0, dt / (mine ? 6 : 3)); l.Rise = Mathf.MoveToward(l.Rise, mine && kraken.St == "ring" ? 1 : 0, dt / 3); l.Close = mine && kraken.St == "ring" ? l.Rise < 1 ? 0 : Beat(Math.Max(0, kraken.T) + 0.8f) : Mathf.MoveToward(l.Close, 0, dt);
		if (!mine) { if (Friend != null || About || Near?.St == "lured" || Cool > 0 || !(S.Dives > CalmDives) || !S.Under || S.Hull <= 0 || !Hunts() || d > 34 || high > 30) { if (d < 80) krHeard = 0; return; } krHeard = Loud > 0.5f ? krHeard + dt : Math.Max(0, krHeard - dt); if (krHeard < 2) return; krHeard = 0; Kraken = l; Friend = kraken; kraken.St = "wake"; kraken.T = 0; Wakes++; sayT = 0; Tell("The music stops. Sand trickles from the wall, and two great eyes open"); return; }
		kraken.T += dt; kraken.P = l.Eyes; Hush = 1; slapT -= dt; bool outside = d > Ring + 7 || high > ArmTop + 3;
		if (kraken.St == "wake") { if (outside || !S.Under) Sleep("The great eyes close again"); else if (kraken.T > 6 && kraken.T - dt <= 6) { Growls++; sayT = 0; Tell("The Kraken! Its arms come up round you. They sway open and shut: go out while they stand open"); } else if (kraken.T > 11 * (Gentle() ? 1.5f : 1)) { kraken.St = "ring"; kraken.T = -3; l.Rise = 0; } return; }
		if (kraken.St == "ring")
		{
			if (Box > 0) { kraken.St = "charmed"; kraken.T = 0; sayT = 0; Tell("The arms sway along with the music. Go!", 6); return; }
			if (outside || !S.Under) { Escapes++; Sleep("Out! Behind you the arms sink back into the sand"); return; } if (kraken.T > 60) { Sleep("The Kraken yawns. Its arms sink back into the sand"); return; }
			// between the arms while they are shut: a slap that sends you back in
			float r = new Vector2(sp.X - l.At.X, sp.Z - l.At.Z).Length(); if (l.Close > 0.55f && MathF.Abs(r - Ring) < 3 && slapT <= 0) { slapT = 3; S.Hurt(SlapHurt * (Gentle() ? 0.5f : 1), null); Slaps++; S.Roll += 0.16f; push = new Vector2(l.At.X - sp.X, l.At.Z - sp.Z).Normalized() * 7; S.V = 0; sayT = 0; Tell("Slap! Wait until the arms stand open"); }
			return;
		}
		if (kraken.St == "charmed" && (outside || !S.Under || Box <= 0 && kraken.T > 1)) Sleep(outside ? "Out! Behind you the arms still dance" : "The music stops, and the Kraken has dozed off");
	}
	Vector2 push;
	void Pushed(float dt) { if (push.LengthSquared() < 0.01f) return; float x = S.X + push.X * dt, z = S.Z + push.Y * dt; if (T.SampleH(x, z) < S.Y - Sub.Keel - 0.6f) { S.X = x; S.Z = z; } push *= MathF.Exp(-dt * 1.6f); }
	void Sleep(string t) { kraken.St = "asleep"; Kraken = null; if (Friend == kraken) Friend = null; Cool = Math.Max(Cool, Rest); sayT = 0; Tell(t); }
	void QuitBig() { Serpent.St = "away"; kraken.St = "asleep"; Kraken = null; Box = 0; Hush = 0; push = Vector2.Zero; foreach (var l in Lairs) l.Awake = l.Close = l.Rise = 0; }
	public string BigLine => Friend == Serpent ? Serpent.St switch { "pass" => "Singing...", "circle" => hideT > 0.5f ? "Hiding..." : $"It circles you: {Round} of 3", "ram" => "It turns towards you!", "lured" => "It follows the music", _ => null } : Friend == kraken ? kraken.St switch { "wake" => "Two great eyes...", "ring" => Kraken.Rise < 1 ? "Arms all round!" : Kraken.Close > 0.05f ? "Shut: wait..." : "Open: go now!", "charmed" => "It dances: go!", _ => null } : null;
	IEnumerable<Sub.Echo> BigEchoes(float x, float z, float r) { if (Serpent.St != "away" && Flat(Serpent.P, new Vector3(x, 0, z)) < r) yield return new Sub.Echo { At = Serpent.P, R = 14, Kind = 2, Name = "Something very long" }; foreach (var l in Lairs) if (Flat(l.Eyes, new Vector3(x, 0, z)) < r) yield return new Sub.Echo { At = l.Eyes, R = 14, Kind = 2, Name = l.Awake > 0 ? "The Kraken" : "Something huge, asleep" }; }
	public string BigState => Friend == Serpent ? Serpent.St : kraken.St;
}
