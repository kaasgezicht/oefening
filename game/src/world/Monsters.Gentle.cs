using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

/// The other three of plan step SUB5 (15b). The young squid of the slope follows your lamps, takes one thing from the rack, plays with it and hides it in its garden:
/// lamps off and it drops it, give it something and it goes home content, follow it and you find the garden. The old whale sounds like a squid on the sonar but is a friend:
/// be gentle and it leads you to a place that is on no map. The lantern fish of the basin hangs still above a find with its warm light: come within 20 m and it wakes, stay and it
/// snaps; a ping dazzles it for a minute. All of them keep to the same rule: one at a time, and three minutes of peace after a theft or a bite.
public partial class Monsters
{
	public readonly List<Squid> Kids = new(), Lanterns = new(); public Squid Gran, Friend; public Dive.Item Toy; public int Chirps, Thefts, Bites, Songs, Growls, Leads, Dazzles; public Dive.Site Target;
	readonly HashSet<int> gardens = new(), lights = new(); int places; float kidCool, granCool, dark, gentle, rough, farT, lanD; bool pinged, warm; Dive.Site aim;
	public const float LanternNear = 20, LanternSigns = 10, BiteHurt = 0.15f; public const int Places = 3;
	public bool Busy => Friend != null; bool Free1 => Friend == null && !About && Near?.St != "lured";

	void InitGentle()
	{
		Kids.Clear(); Lanterns.Clear(); Gran = Friend = null; Toy = null; Target = aim = null; gardens.Clear(); lights.Clear(); places = 0; kidCool = granCool = 0; if (C?.On != true || T.Sea is not float sea) return; var rnd = new Random(Seed * 53 + 7); float R() => (float)rnd.NextDouble();
		(float x, float z)? Spot(float lo, float hi, IEnumerable<Squid> apart, float far) { for (int i = 0; i < 1500; i++) { float x = 200 + R() * (T.W - 400), z = 200 + R() * (T.W - 400), d = sea - T.SampleH(x, z); if (d < lo || d > hi || !D.Lies(x, z) || apart.Any(q => new Vector2(q.Den.X - x, q.Den.Z - z).Length() < far) || D.Sites.Any(s => MathF.Abs(s.X - x) < 70 && MathF.Abs(s.Z - z) < 70)) continue; return (x, z); } return null; }
		int n = Math.Clamp((int)(T.W * T.W / 1e6f / 11), 2, 8); (float a, float b) kid = T.DeepSea ? (52, 92) : (20, 34), lan = T.DeepSea ? (102, 160) : (26, 60);
		for (int i = 0; i < n; i++) if (Spot(kid.a, kid.b, Kids, 500) is { } p) Kids.Add(new Squid { Id = i, Den = new Vector3(p.x, T.SampleH(p.x, p.z) + 6, p.z), Size = 0.34f, Ph = i * 2.1f });
		for (int i = 0; i < n; i++) if (Spot(lan.a, lan.b, Lanterns.Concat(All), 260) is { } p) Lanterns.Add(new Squid { Id = i, Den = new Vector3(p.x, T.SampleH(p.x, p.z) + 4.5f, p.z), Ph = i * 1.7f });
		if (Spot(T.DeepSea ? 70 : 24, 240, Kids, 0) is { } g) Gran = new Squid { Den = new Vector3(g.x, sea - Math.Min(46, (sea - T.SampleH(g.x, g.z)) * 0.6f), g.z), Ph = 1 };
		foreach (var q in Kids.Concat(Lanterns)) q.P = q.Den; if (Gran != null) Gran.P = Gran.Den; Log.Info($"monsters: {Kids.Count} young squids with a garden, {Lanterns.Count} lantern fish, {(Gran != null ? "an old whale" : "no whale")}");
	}
	IEnumerable<Sub.Echo> GentleEchoes(float x, float z, float r)
	{
		bool In(Squid q) => MathF.Abs(q.P.X - x) < r && MathF.Abs(q.P.Z - z) < r; if (Gran != null && In(Gran)) yield return new Sub.Echo { At = Gran.P, R = 12, Kind = 2, Name = "Something big, moving" };
		foreach (var q in Kids) if (In(q)) yield return new Sub.Echo { At = q.P, R = 5, Kind = 2, Name = "Something quick" }; foreach (var q in Lanterns) if (In(q)) yield return new Sub.Echo { At = q.P, R = 5, Kind = 2, Name = "A fish with a lantern" };
	}
	float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
	void Done(float peace) { Friend = null; if (peace > 0) Cool = Math.Max(Cool, peace); }
	void Quit() { if (Toy != null) { Toy.Held = false; Toy = null; } Friend = null; aim = null; foreach (var q in Kids.Concat(Lanterns)) { q.St = "den"; q.P = q.Den; q.V = Vector3.Zero; } if (Gran != null) { Gran.St = "den"; Gran.P = Gran.Den; } }

	void Gently(float dt)
	{
		if (!ReferenceEquals(D.Dropped?.Target, this)) D.Dropped = Given; var bow = Bow(); if (lastBow0.DistanceSquaredTo(bow) > 25) lastBow0 = bow; kidCool -= dt; granCool -= dt; if (About && Friend != null && Friend.St != "snap") { if (Friend.St is "follow" or "beside" or "lead" or "wake") { Friend.St = "home"; Friend.T = 0; } if (Toy == null) Friend = null; }
		foreach (var q in Kids) Kid(q, dt); foreach (var q in Lanterns) Lantern(q, dt); if (Gran != null) Whale(Gran, dt); pinged = false; lastBow0 = bow;
		// a place nobody knew is on the compass once you have seen it
		foreach (var s in D.Sites) if (s.Den != null && !s.Found && S.Under && new Vector2(s.X - S.X, s.Z - S.Z).Length() < 45 && S.Y - s.Y < 40) { s.Found = true; sayT = 0; Tell(s.Den == "garden" ? "A little garden of lost things, between the stones" : s.Den == "light" ? "Something lies below that warm light" : s.Den == "kraken" ? "Treasure, heaped up in a hollow. Something very big sleeps here: go softly" : "Something lies here that is on no map"); }
	}

	// ---- the young squid
	Dive.Site Garden(Squid q) { var s = D.Sites.Find(w => w.Den == "garden" && MathF.Abs(w.X - q.Den.X) < 30 && MathF.Abs(w.Z - q.Den.Z) < 30); if (s == null && gardens.Add(q.Id)) s = D.Nest("garden", q.Den.X, q.Den.Z, 1, 3); return s; }
	void Kid(Squid q, float dt)
	{
		float d = q.P.DistanceTo(S.Pos); if (q.St == "den" && d > 400) return; q.T += dt; bool lit = S.Lights && S.Under; dark = q == Friend ? lit ? 0 : dark + dt : dark; var ahead = S.Pos + S.Frame * new Vector3(11, 0.5f + 1.5f * MathF.Sin(q.T * 0.9f), 5 * MathF.Sin(q.T * 0.55f));
		switch (q.St)
		{
			case "den":
				{ float a = q.Ph + q.T * 0.22f; Swim(q, q.Den + new Vector3(MathF.Cos(a) * 7, 1.2f * MathF.Sin(a * 2.3f), MathF.Sin(a) * 7), 1.6f, dt, -q.V); if (Free1 && lit && d < 95 && S.Dives > CalmDives && Cool <= 0 && kidCool <= 0 && Near?.St != "home" && Hunts()) { Friend = q; q.St = "follow"; q.T = 0; dark = 0; Chirps++; sayT = 0; Tell("A young squid! It comes to play in the light of your lamps"); } if (d < 45 && S.Under) Garden(q); break; }
			case "follow":
				Swim(q, ahead, 7, dt, S.Pos - q.P); if (dark > 4) { Tell("Lamps off: the young squid swims home"); q.St = "home"; q.T = 0; }
				else if (d > 130 || !S.Under) { q.St = "home"; q.T = 0; } else if (q.T > 14 * (Gentle() ? 1.6f : 1) && d < 16 && Pick() is { } i) { Take(q, i); sayT = 0; Tell($"It takes {Low(i)} from the rack and plays with it! Lamps off and it drops it, or follow it home", 9); q.St = "play"; q.T = 0; }
				else if (q.T > 45) { Tell("The young squid goes home. Follow it?"); q.St = "home"; q.T = 0; }
				break;
			case "play":
				Swim(q, ahead + new Vector3(0, 2.4f * MathF.Sin(q.T * 1.4f), 0), 7, dt, S.Pos - q.P); if (dark > 4) Drop(q); else if (q.T > 16 || d > 130) { q.St = "home"; q.T = 0; sayT = 0; Tell($"Off it goes with {Low(Toy)}. Where does it take it?"); }
				break;
			case "home":
				{
					// slow enough to follow at half speed; it waits a little when you fall behind
					Swim(q, q.Den, d > 38 && d < 110 && lit ? 1.2f : 3.4f, dt, -q.V); if (Toy != null && q == Friend && dark > 4 && d < 40) { Drop(q); break; }
					if (Flat(q.P, q.Den) < 6 || q.T > 150) { if (Toy != null && q == Friend) { Toy.Held = false; Toy.At.Y = T.SampleH(Toy.At.X, Toy.At.Z); if (d > 60) Tell($"The young squid has hidden {Low(Toy)} somewhere near here", 9); Toy = null; Cool = Math.Max(Cool, Rest); D.Look(); } else if (d < 45) Garden(q); if (q == Friend) Done(0); kidCool = Rest; q.St = "den"; q.T = 0; }
					break;
				}
		}
		if (Toy != null && q == Friend) { q.Hug = Math.Min(1, q.Hug + dt * 2); } else q.Hug = Math.Max(0, q.Hug - dt * 2);
	}
	/// with its article: "the crate of tin", "the captain's cat"
	static string Low(Dive.Item i) => (i.F.Name.StartsWith("The ") ? "" : "the ") + char.ToLowerInvariant(i.F.Name[0]) + i.F.Name[1..];
	/// what it likes: something small, and not the best you have
	Dive.Item Pick() => D.Hold.Where(i => !i.Safe && i.F.Size == 1 && i.F.What is "goods" or "treasure").OrderBy(i => i.F.What == "goods" ? 0 : 1).ThenBy(i => i.Pay).FirstOrDefault();
	void Take(Squid q, Dive.Item i)
	{
		// (in the books it lies in the garden from now on: nothing is ever lost, whatever happens)
		D.Hold.Remove(i); Thefts++; Chirps++; Toy = i; Keep(q, i);
	}
	void Keep(Squid q, Dive.Item i) { var g = Garden(q); if (g == null) g = D.Nest("garden", q.Den.X, q.Den.Z, 0, 0); i.At?.Items.Remove(i); if (i.At is { W: null, Items.Count: 0 } l && l != g) D.Sites.Remove(l); i.X = g.X + 1.5f; i.Z = g.Z - 1.5f; i.Y = T.SampleH(i.X, i.Z); i.In = i.Safe = false; i.Key = -1; i.At = g; i.Held = true; g.Items.Add(i); D.Near.Remove(i); }
	void Drop(Squid q)
	{
		var i = Toy; Toy = null; i.Held = false; i.At.Items.Remove(i); if (i.At.Items.Count == 0) D.Sites.Remove(i.At); var at = q.P; D.Lay(i, at.X, at.Z); Chirps++; sayT = 0; Tell($"In the dark it lets {Low(i)} fall and swims home: it lies below you"); q.St = "home"; q.T = 0; Cool = Math.Max(Cool, Rest); Friend = q;
	}
	/// you put something out for it: it takes that, and goes home content
	void Given(Dive.Item i) { var q = Friend; if (q == null || !Kids.Contains(q) || Toy != null || q.St is not ("follow" or "home") || q.P.DistanceTo(S.Pos) > 40 || i.F.Size > 1) return; Toy = i; Keep(q, i); Chirps++; sayT = 0; Tell($"It is happy with {Low(i)} and takes it home. Follow it?"); q.St = "home"; q.T = 0; dark = 0; }

	// ---- the lantern fish
	void Lantern(Squid q, float dt)
	{
		float d = q.P.DistanceTo(S.Pos); if (q.St == "den" && d > 200) return; q.T += dt; var to = q.Den + Vector3.Up * 0.7f * MathF.Sin(q.T * 0.5f + q.Ph); if (d < 62 && S.Under && lights.Add(q.Id)) D.Nest("light", q.Den.X, q.Den.Z, 1, 1).Found = false; bool find = D.Sites.Any(s => s.Den == "light" && s.Items.Count > 0 && MathF.Abs(s.X - q.Den.X) < 20 && MathF.Abs(s.Z - q.Den.Z) < 20);
		if (pinged && S.Under && d < 62 && q.St is "den" or "wake" && pinged) { q.St = "dazed"; q.T = 0; Dazzles++; if (Friend == q) Friend = null; sayT = 0; Tell(find ? "The ping dazzles the lantern fish: it swims off for a minute. Now, its find!" : "The ping dazzles the lantern fish"); }
		switch (q.St)
		{
			case "den":
				Swim(q, to, 2.5f, dt, d < 60 ? S.Pos - q.P : new Vector3(MathF.Cos(q.Ph + q.T * 0.1f), 0, MathF.Sin(q.Ph + q.T * 0.1f))); q.Hug = Math.Max(0, q.Hug - dt); if (find && d < LanternNear && Free1 && Near?.St != "home" && Cool <= 0 && S.Dives > CalmDives && S.Under && S.Hull > 0 && Hunts()) { Friend = q; q.St = "wake"; q.T = 0; farT = 0; Growls++; sayT = 0; Tell("The warm light has teeth! Keep 20 m away, or dazzle it with a ping"); }
				break;
			case "wake":
				if (d > lanD + 0.15f * dt) q.T -= dt; lanD = d;   // (it waits as long as you are backing off)
				Swim(q, to, 1, dt, S.Pos - q.P); q.Hug = Math.Min(1, q.T / LanternSigns); if (q.T > 5 && q.T - dt <= 5) Growls++; farT = d > LanternNear + 1.5f ? farT + dt : 0; if (farT > 1.5f || !S.Under) { q.St = "den"; q.T = 0; Done(0); Tell("It goes back to sleep"); } else if (q.T > LanternSigns * (Gentle() ? 1.6f : 1)) { q.St = "snap"; q.T = 0; }
				break;
			case "snap":
				q.Hug = 1; q.P += (Bow() - lastBow0) * Math.Min(1, q.T * 2); Swim(q, Bow(), 13, dt, S.Pos - q.P); if (q.P.DistanceTo(Bow()) < 3.5f) { S.Hurt(BiteHurt * (Gentle() ? 0.5f : 1), null); S.Roll += 0.10f; Bites++; sayT = 0; Tell("Snap! It bit a piece off the hull, and swims off to chew on it"); q.St = "dazed"; q.T = -20; Done(Rest); } else if (q.T > 6) { q.St = "dazed"; q.T = 0; Done(30); }
				break;
			case "dazed":
				{ q.Hug = Math.Max(0, q.Hug - dt); var off = new Vector3(q.Den.X - S.X, 0, q.Den.Z - S.Z); if (off.Length() < 1) off = Vector3.Right; if (q.T < 60) Swim(q, q.Den + off.Normalized() * 48 + Vector3.Up * 10, 7, dt, q.V); else { Swim(q, q.Den, 4, dt, q.V); if (q.P.DistanceTo(q.Den) < 3) { q.St = "den"; q.T = 0; } } }
				break;
		}
	}
	Vector3 lastBow0;

	// ---- the old whale
	void Whale(Squid q, float dt)
	{
		var sp = S.Pos; float d = q.P.DistanceTo(sp); q.T += dt; bool soft = Loud < 0.62f && MathF.Abs(S.V) < 4.2f; rough = Loud > 0.78f ? rough + dt : Math.Max(0, rough - dt);
		if (q == Friend && (rough > 3 || !S.Under && q.St != "den" || d > 220)) { sayT = 0; Tell(rough > 3 ? "Too loud for the old whale: it swims away. Slowly, next time" : "The old whale swims on"); q.St = "home"; q.T = 0; granCool = 120; aim = null; Done(0); }
		switch (q.St)
		{
			case "den":
				{ float a = q.Ph + q.T * 0.013f; Swim(q, q.Den + new Vector3(MathF.Cos(a) * 130, 6 * MathF.Sin(a * 3), MathF.Sin(a) * 130), 1.7f, dt, q.V); gentle = Free1 && S.Under && S.Depth > 8 && soft && d < 150 && granCool <= 0 ? gentle + dt : 0; if (gentle > 5) { Friend = q; q.St = "beside"; q.T = 0; rough = 0; Songs++; sayT = 0; Tell("A great shadow, and a slow old song: a whale. Go gently and it stays with you"); } break; }
			case "beside":
				Swim(q, sp + S.Frame * new Vector3(9, 2, 17), 6.5f, dt, S.Frame * Vector3.Right); if (q.T > 16 && d < 40) { aim = Choose(); if (aim == null) { if (q.T > 60) { q.St = "home"; q.T = 0; granCool = 300; Done(0); Tell("The old whale sings goodbye"); } } else { q.St = "lead"; q.T = 0; Songs++; sayT = 0; Tell("The old whale turns and looks back: it wants to show you something. Follow it at half speed"); } }
				break;
			case "lead":
				{
					var goal = new Vector3(aim.X, aim.Y + 14, aim.Z); float left = Flat(sp, goal); var dir = new Vector3(goal.X - sp.X, 0, goal.Z - sp.Z).Normalized(); var to = sp + dir * Math.Min(30, left); to.Y = left < 70 ? goal.Y : Math.Min(sp.Y + 3, C.Level - 12); if (to.Y < T.SampleH(to.X, to.Z) + 9) to.Y = T.SampleH(to.X, to.Z) + 9; Swim(q, to, 6.5f, dt, q.V.Length() > 0.8f ? q.V : dir); if (q.T % 25 < dt) Songs++;
					if (left < 42) { aim.Found = true; Leads++; Songs++; sayT = 0; Tell($"Here it is: something lies below, {Math.Max(0, C.Level - aim.Y):0} m deep. The old whale sings goodbye", 9); Target = aim; aim = null; q.St = "home"; q.T = 0; granCool = 420; Done(0); } else if (!D.Sites.Contains(aim) || q.T > 420) { q.St = "home"; q.T = 0; granCool = 120; aim = null; Done(0); }
					break;
				}
			case "home":
				Swim(q, q.Den, 5, dt, q.V); if (Flat(q.P, q.Den) < 135) { q.St = "den"; q.T = 0; } break;
		}
	}
	/// where it leads: first to places of its own that are on no map, then to a garden, then to a wreck nobody searched; always one the hull can stand
	Dive.Site Choose()
	{
		float max = S.MaxDepth - 6; if (places < Places) { var rnd = new Random(Seed * 19 + places); for (int i = 0; i < 400; i++) { float a = (float)rnd.NextDouble() * MathF.Tau, r = 170 + (float)rnd.NextDouble() * (130 + i), x = S.X + MathF.Cos(a) * r, z = S.Z + MathF.Sin(a) * r, dp = C.Level - T.SampleH(x, z); if (dp < 16 || dp > max || !D.Lies(x, z) || D.Sites.Any(s => MathF.Abs(s.X - x) < 60 && MathF.Abs(s.Z - z) < 60) || !Wet(x, z)) continue; places++; return D.Nest("whale", x, z, 1, 2); } }
		foreach (var k in Kids.Where(k => !gardens.Contains(k.Id) && Flat(k.Den, S.Pos) < 1200 && C.Level - k.Den.Y < max - 6 && Wet(k.Den.X, k.Den.Z)).OrderBy(k => Flat(k.Den, S.Pos))) return Garden(k);
		return D.Sites.Where(s => s.W != null && !s.Open && C.Level - s.Y < max && new Vector2(s.X - S.X, s.Z - S.Z).Length() is > 90 and < 1200 && Wet(s.X, s.Z)).OrderBy(s => new Vector2(s.X - S.X, s.Z - S.Z).Length()).FirstOrDefault();
	}
	/// deep enough all the way there in a straight line
	bool Wet(float x, float z) { for (int i = 1; i < 24; i++) if (C.Level - T.SampleH(Mathf.Lerp(S.X, x, i / 24f), Mathf.Lerp(S.Z, z, i / 24f)) < 14) return false; return true; }
	public string GentleLine => Friend == null ? null : Friend.St switch { "follow" or "play" => "A young squid", "home" when Toy != null => "It carries something off", "wake" or "snap" => "The light has teeth!", "beside" => "An old whale", "lead" => "Follow the whale", _ => null };
}
