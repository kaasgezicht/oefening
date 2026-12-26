using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The last wreck (plan step SUB6): the ferry that went down with the royal train on its deck, in the deepest water there is. The third chart tells where. The two coaches are far too
// big for the claw: hold still above the roof of one and fill its air bags; then back away, and up it goes. A tug brings it to the harbour, where the workshop restores them.
public partial class Dive
{
	public const float RoofUp = Deck + 0.33f + 3.9f, FillS = 6; public static readonly float[] CoachU = { -5.4f, 10.3f }; public static readonly string[] Royal = { "royal1", "royal2" };
	/// a coach with full bags: it waits until there is nothing above it, then it rises
	public class Lift { public Site At; public int K; public float Rise, V, T; public bool Free; }
	public readonly List<Lift> Lifts = new(); public int Lifted;   // (Lifted: counts, for the sounds)
	public Site Last => Sites.Find(s => s.Ferry); public Func<IEnumerable<Vector3>> Keep;   // (Keep: places it stays away from, the Krakens')
	/// the coach whose roof is under the claw (-1: none), and how full its bags are
	public int Roof = -1; public Site RoofAt; public bool Filling; public readonly float[] Fill = new float[2];
	public Vector3 CoachAt(Site s, int k) { var (x, z) = At(s.W, CoachU[k], 0); return new Vector3(x, s.Y + Deck + 0.33f, z); }

	/// called when the monsters have their places (they were there first: nothing in a world you already play may move)
	public void PlaceFerry()
	{
		if (Keep == null || C?.On != true || Last != null) return; using var ch = Terrain.Choose(); var away = Keep().ToList(); var rnd = new Random(Seed * 67 + 41); float R() => (float)rnd.NextDouble(); float sea = T.Sea ?? 0; (float x, float z, float s, float rot, float un)? best = null; float deepest = 0; for (int i = 0; i < 4000; i++) deepest = Math.Max(deepest, sea - T.SampleH(200 + R() * (T.W - 400), 200 + R() * (T.W - 400)));
		float lo = T.DeepSea ? 168 : Math.Max(12, Math.Min(deepest * 0.7f, 26)), hi = T.DeepSea ? 236 : 60; for (int pass = 0; pass < 4 && best == null; pass++, lo *= 0.75f)
			for (int k = 0, good = 0; k < 14000 && good < 90; k++)
			{
				float x = 200 + R() * (T.W - 400), z = 200 + R() * (T.W - 400), d = sea - T.SampleH(x, z); if (d < lo || d > hi || Sites.Any(q => MathF.Abs(q.X - x) < 110 && MathF.Abs(q.Z - z) < 110) || away.Any(q => new Vector2(q.X - x, q.Z - z).Length() < 330 - pass * 60)) continue; good++;
				for (int w = 0; w < 8; w++)
				{
					float rot = w * MathF.PI / 8, c = MathF.Cos(rot), q = MathF.Sin(rot), a = 1e9f, b = -1e9f; for (int u = -3; u <= 3; u++) for (int v = -1; v <= 1; v++) { float h = T.SampleH(x + c * u * 9 - q * v * 6, z + q * u * 9 + c * v * 6); a = Math.Min(a, h); b = Math.Max(b, h); }
					float s = b - a - Math.Min(d, 200) * 0.01f; if (best == null || s < best.Value.s) best = (x, z, s, rot, b - a);
				}
			}
		if (best is not { } o) { Log.Info("dive: no place for the ferry"); return; } float g = T.SampleH(o.x, o.z), cc = MathF.Cos(o.rot), n = MathF.Sin(o.rot); for (int u = -2; u <= 2; u++) g = Math.Max(g, T.SampleH(o.x + cc * u * 9, o.z + n * u * 9) - 1.2f);
		Sites.Add(new Site { X = o.x, Z = o.z, Y = g, Zone = ZoneAt(o.x, o.z), Own = true, W = new Coast.Wreck { X = o.x, Z = o.z, Y = g, Kind = "ferry", Rot = o.rot, Hash = 0.5f } }); Log.Info($"dive: the ferry lies {sea - g:0} m deep at {o.x:0},{o.z:0}, {o.un:0.0} m uneven");
	}
	/// what was in its kitchen and saloon lies round it: goods only, the decks of the zones stay as they are
	void OpenFerry(Site s)
	{
		s.Open = true; var rnd = new Random(Seed * 5 + 3); var g = Goods(s.Zone); for (int j = 0, n = 0; j < 120 && n < 4; j++) { float a = j * 2.4f, u = MathF.Cos(a) * (31 + j * 0.05f), v = MathF.Sin(a) * (11 + j * 0.08f); var (x, z) = At(s.W, u, v); if (!Lies(x, z) || s.Items.Any(q => new Vector2(q.X - x, q.Z - z).Length() < 9)) continue; n++; Put(s, g[rnd.Next(g.Count)], x, z, rnd); }
	}
	static float FerryTop(Site s, float u, float v, bool there0, bool there1) => s.Y + (u < -16 && u > -26 && v < 5 ? Deck + 5.4f : u > 17.8f && u < 22.2f && v < 5.6f ? Deck + 8.1f : v < 1.8f && (there0 && MathF.Abs(u - CoachU[0]) < 7.8f || there1 && MathF.Abs(u - CoachU[1]) < 7.8f) ? RoofUp : Deck + 0.9f);
	bool There(Site s, int k) => (s.Raised >> k & 1) == 0 || Lifts.Any(l => l.At == s && l.K == k && !l.Free);

	void Lifting(float dt)
	{
		Filling = false; Roof = -1; RoofAt = null;
		foreach (var l in Lifts) { l.T += dt; if (!l.Free) { var c = CoachAt(l.At, l.K); float dx = S.X - c.X, dz = S.Z - c.Z, q = MathF.Cos(l.At.W.Rot), n = MathF.Sin(l.At.W.Rot); if (!S.On || S.Y < c.Y || MathF.Abs(dx * q + dz * n) > 14 || MathF.Abs(-dx * n + dz * q) > 6.5f) { l.Free = true; Lifted++; var h = C.H.OrderBy(k => new Vector2(k.X - c.X, k.Z - c.Z).LengthSquared()).FirstOrDefault(); Say($"Up it goes! A tug takes it to {(h?.V != null ? h.V.Name : "the harbour")}: {(l.At.Raised == 3 ? "both royal coaches are safe. The workshop can restore them" : "one more to go")}"); } } else { l.V = Math.Min(5.5f, l.V + dt * 0.9f); l.Rise += l.V * dt; } }
		Lifts.RemoveAll(l => l.Free && l.At.Y + Deck + l.Rise > C.Level + 14); if (Carry != null || Arm > 0 || !S.Under) return;
		foreach (var s in solid) if (s.Ferry) for (int k = 0; k < 2; k++)
				{
					if ((s.Raised >> k & 1) != 0) continue; var c = CoachAt(s, k); var r = Root; float dx = r.X - c.X, dz = r.Z - c.Z, q = MathF.Cos(s.W.Rot), n = MathF.Sin(s.W.Rot), dy = S.Y - Sub.Keel - s.Y - RoofUp; if (MathF.Abs(dx * q + dz * n) > 6.5f || MathF.Abs(-dx * n + dz * q) > 5 || dy is < -0.4f or > 6) continue; Roof = k; RoofAt = s;
				}
		if (Roof < 0 || !Use) return; if (S.Order != 0) S.SetOrder(0); S.Steady(dt); Filling = true; S.Batt = Math.Max(0, S.Batt - 0.0015f * dt); if ((Fill[Roof] += dt / FillS) < 1) return;
		Fill[Roof] = 1; RoofAt.Raised |= 1 << Roof; RoofAt.Found = true; Stock.Add(Royal[Roof]); seenKinds.Add(Royal[Roof]); Lifts.Add(new Lift { At = RoofAt, K = Roof }); Say("The air bags are full, it wants to go up! Move away from above it"); Filling = false; Roof = -1; RoofAt = null;
	}
	/// how the royal train got here: a line for each find that tells of it, in the order of the zones (the page Charts shows them)
	public static readonly (string id, string text)[] Story =
	{
		("letter", "The cook of the royal train wrote home to Anna: the soup was getting worse."), ("recipe", "It was fish soup for ninety. The whole wedding party was on that train."), ("songs", "On the ferry the band played on the train deck, louder than the storm."),
		("crown", "At midnight everyone stepped into the boats, wet and well. The jewels stayed behind."), ("royal", "And here is the train itself, its lamps still burning, the tables still laid.") };
	public bool Tells(int i) => Story[i].id == "royal" ? Last is { } f && (f.Open || f.Raised > 0) : Knows(Story[i].id);
}
