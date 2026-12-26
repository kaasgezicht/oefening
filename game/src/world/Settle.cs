using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// Big worlds made in regions: where things stand is chosen all over the world on the coarse map (cells of 64 m), for making all its land first would take
// minutes. On the real ground a village then stood in a brook and a quay under water. So each thing gets its exact place on the fine ground, on a worker, as
// the camera comes near: long before it is drawn or built. The place follows only from the world, never from the order things are visited in.

public partial class Terrain
{
	/// the ground was read from the coarse map here: its land is not made yet
	public bool Rough0(float x, float z) => Land != null && Planning && G?.HasAt(x, z) == false;
	/// the generated ground (no earthworks) and the water on it, from any thread; big worlds made in regions only
	public float LandAt(float x, float z) => Land.Height(Math.Clamp(x, 0, W), Math.Clamp(z, 0, W));
	/// under water, or less than `up` above the sea or the stream beside it
	public bool WetAt(float x, float z, float up = 0) { if (Rivers?.At(x, z).presence > 0) return true; return Sea is float s && LandAt(x, z) < s + up; }
}

public partial class Villages
{
	public Coast Shore;   // its harbours move with the villages
	public const float SiteR = 6500;
	bool sitting;
	/// a dry and fairly level place for the middle of a village, as near as it can to where the coarse map had it (null: there is none, it stays)
	public static Vector2? SiteOf(Terrain T, float x0, float z0, float R)
	{
		(float s, Vector2 at)? best = null;
		for (float d = 0; d <= 2000; d += d < 480 ? 40 : 80) for (int a = 0, n = d == 0 ? 1 : 12; a < n; a++)
			{
				if (best is { } b0 && d / 100 >= b0.s) return b0.at;   // nothing further off can be better
				float x = x0 + MathF.Cos(a * MathF.Tau / 12) * d, z = z0 + MathF.Sin(a * MathF.Tau / 12) * d; if (x < 170 || z < 170 || x > T.W - 170 || z > T.W - 170 || T.WetAt(x, z, 2) || T.Rivers?.Outside(x, z, 0) < 52) continue;
				float mn = T.LandAt(x, z), mx = mn; int wet = 0; for (int k = 0; k < 24 && wet < 7; k++) { float r = k % 3 == 0 ? 24 : k % 3 == 1 ? 48 : R + 6, q = k * MathF.Tau / 24, px = x + MathF.Cos(q) * r, pz = z + MathF.Sin(q) * r; if (T.WetAt(px, pz, 1.2f)) { wet += k % 3 == 2 ? 1 : 7; continue; } float h = T.LandAt(px, pz); mn = MathF.Min(mn, h); mx = MathF.Max(mx, h); }
				if (wet >= 7) continue; float s = wet * 0.4f + (mx - mn > 14 ? 12 : 0) + MathF.Max(0, mx - mn - 6) * 0.25f + d / 100; if (best == null || s < best.Value.s) best = (s, new Vector2(x, z));
			}
		return best?.at;
	}
	(Village v, Vector2? at, Coast.Harbour h, (float x, float z, float rot)? quay) Look1(Village v) { var at = SiteOf(T, v.X, v.Z, v.R); var h = Shore?.HarbourAt(v); var p = at ?? new Vector2(v.X, v.Z); return (v, at, h, h == null ? null : Coast.QuayOf(T, p.X, p.Y, v.R)); }
	void Sit((Village v, Vector2? at, Coast.Harbour h, (float x, float z, float rot)? quay) q)
	{
		if (q.v.Sited) return; q.v.Sited = true; if (q.at is { } p && !q.v.Ready) { q.v.X = p.X; q.v.Z = p.Y; Reg(q.v); }
		if (q.h != null) Shore.Put(q.h, q.quay);
	}
	/// their exact places at once (behind the loading screen)
	public void SiteNow(IEnumerable<Village> vs)
	{
		if (T?.Land == null) return; var L = vs.Where(v => !v.Sited).ToList(); if (L.Count == 0) return; var o = new (Village, Vector2?, Coast.Harbour, (float, float, float)?)[L.Count]; Jobs.For(L.Count, i => o[i] = Look1(L[i])); foreach (var q in o) Sit(q);
	}
	public void SiteNow(float x, float z, float r) { if (T?.Land != null) SiteNow(VillagesNear(x, z, r)); }
	void SiteStep(float x, float z)
	{
		if (T?.Land == null || sitting) return; var L = VillagesNear(x, z, SiteR).Where(v => !v.Sited).OrderBy(v => (v.X - x) * (v.X - x) + (v.Z - z) * (v.Z - z)).Take(4).ToList(); if (L.Count == 0) return;
		sitting = true; Jobs.Run(() => { try { return L.Select(Look1).ToList(); } catch (Exception e) { Log.Warn("village site: " + e.Message); return null; } }, r => { sitting = false; if (r == null) foreach (var v in L) v.Sited = true; else foreach (var q in r) Sit(q); });
	}
}

public partial class Coast
{
	/// a harbour got its real place (was: where it stood), a harbour went, a lighthouse or wreck came to stand on the real ground
	public event Action<Harbour, Vector2> Moved; public event Action<Harbour> Went; public event Action<Lighthouse> Lit; public event Action<Wreck, Vector2> Sunk;
	Dictionary<Village, Harbour> byV; public Harbour HarbourAt(Village v) { byV ??= H.Where(h => h.V != null).GroupBy(h => h.V).ToDictionary(g => g.Key, g => g.First()); return byV.GetValueOrDefault(v); }

	/// a quay out from the nearest open shore within 420 m of the village (as in Init, on the real ground): land behind its root, water you can sail in along its end
	public static (float x, float z, float rot)? QuayOf(Terrain T, float vx, float vz, float R)
	{
		float sea = T.Sea ?? 0; bool IsSea(float x, float z) => T.LandAt(x, z) < sea - 0.25f && !(T.Rivers?.At(x, z) is { presence: > 0 } w && w.surface > sea + 0.3f);
		(float s, float x, float z, float rot)? best = null;
		for (int a = 0; a < 48; a++)
		{
			float dx = MathF.Cos(a * 0.1309f), dz = MathF.Sin(a * 0.1309f);
			for (float r = R * 0.7f; r < 560; r += 4)
			{
				float x = vx + dx * r, z = vz + dz * r; if (x < 60 || z < 60 || x > T.W - 60 || z > T.W - 60) break; if (!IsSea(x, z)) continue;
				// straight out from this piece of shore: where there is most sea round it
				float sx = 0, sz = 0; for (int k = 0; k < 24; k++) { float cx = MathF.Cos(k * 0.2618f), cz = MathF.Sin(k * 0.2618f); foreach (float d in new[] { 24f, 60f }) if (IsSea(x + cx * d, z + cz * d)) { sx += cx; sz += cz; } }
				float sl = MathF.Sqrt(sx * sx + sz * sz); if (sl < 4) break; sx /= sl; sz /= sl;
				float back = 0; for (; back < 40 && T.LandAt(x - sx * back, z - sz * back) < sea + 0.9f; back += 2) { } if (back >= 40) break;
				float qx = x - sx * (back - 6), qz = z - sz * (back - 6); bool behind = T.LandAt(qx - sx * 8, qz - sz * 8) > sea + 0.5f && T.LandAt(qx - sx * 8, qz - sz * 8) < sea + 7 && T.LandAt(qx - sx * 16, qz - sz * 16) > sea + 0.5f; if (!behind) break;
				float end = 9, open = 9; for (float u = 24; u <= 40; u += 4) end = MathF.Min(end, sea - T.LandAt(qx + sx * u, qz + sz * u)); for (float u = 48; u <= 130; u += 12) open = MathF.Min(open, sea - T.LandAt(qx + sx * u, qz + sz * u));
				if (end < 1.2f || open < 2) break;
				float s = r + MathF.Max(0, 2.6f - end) * 60 + MathF.Max(0, back - 14) * 6; if (best == null || s < best.Value.s) best = (s, qx, qz, MathF.Atan2(sz, sx)); break;
			}
		}
		return best is { } b ? (b.x, b.z, b.rot) : null;
	}
	/// null: no shore there takes a quay, the village has no harbour after all
	public void Put(Harbour h, (float x, float z, float rot)? q)
	{
		h.Set = true; if (q is not { } p) { H.Remove(h); Gulls.RemoveAll(g => g.Sit == h); Went?.Invoke(h); return; }
		var was = new Vector2(h.X, h.Z); foreach (var g in Gulls) if (g.Sit == null && MathF.Abs(g.Cx - h.X) < 25 && MathF.Abs(g.Cz - h.Z) < 25) { g.Cx = p.x + MathF.Cos(p.rot) * 20; g.Cz = p.z + MathF.Sin(p.rot) * 20; }
		h.X = p.x; h.Z = p.z; h.Rot = p.rot; Moved?.Invoke(h, was);
	}

	/// a lighthouse on the real headland: on fairly level rock, close behind the edge
	public static (float x, float y, float z, float rot)? LightOf(Terrain T, float x0, float z0, float rot)
	{
		float sea = T.Sea ?? 0; (float s, float x, float y, float z, float rot)? best = null;
		for (int a = -4; a <= 4; a++)
		{
			float r0 = rot + a * 0.3f, dx = MathF.Cos(r0), dz = MathF.Sin(r0), u = -240; while (u < 0 && T.LandAt(x0 + dx * u, z0 + dz * u) < sea + 2) u += 8;   // from the land out to sea
			for (; u < 480; u += 4) if (T.LandAt(x0 + dx * u, z0 + dz * u) < sea) break; if (u >= 480) continue;
			for (float back = 14; back <= 110; back += 6)
			{
				float x = x0 + dx * (u - back), z = z0 + dz * (u - back); if (x < 40 || z < 40 || x > T.W - 40 || z > T.W - 40 || T.WetAt(x, z, 2)) continue; float mn = 1e9f, mx = -1e9f; for (int k = 0; k < 8; k++) { float h = T.LandAt(x + MathF.Cos(k * 0.785f) * 5, z + MathF.Sin(k * 0.785f) * 5); mn = MathF.Min(mn, h); mx = MathF.Max(mx, h); }
				float s = (mx - mn) * 12 + back + MathF.Abs(a) * 8 + MathF.Abs(u) * 0.1f; if (mx - mn < 5 && (best == null || s < best.Value.s)) best = (s, x, mn + (mx - mn) * 0.6f, z, r0);
			}
		}
		return best is { } b ? (b.x, b.y, b.z, b.rot) : null;
	}
	public const float LightR = 9000, WreckR = 2600; bool settling; float settleT;
	/// lighthouses and wrecks near the camera onto the real ground
	public void SettleStep(float x, float z, float dt)
	{
		if (T?.Land == null || !On || settling || (settleT -= dt) > 0) return; settleT = 0.3f;
		var l = L.Where(q => !q.Set && MathF.Abs(q.X - x) < LightR && MathF.Abs(q.Z - z) < LightR).Take(2).ToList(); var w = Wrecks.Where(q => !q.Set && MathF.Abs(q.X - x) < WreckR && MathF.Abs(q.Z - z) < WreckR).Take(4).ToList(); if (l.Count + w.Count == 0) return;
		settling = true; Jobs.Run(() => { try { return (l.Select(q => LightOf(T, q.X, q.Z, q.Rot)).ToList(), w.Select(q => BedOf(T, q.X, q.Z)).ToList()); } catch (Exception e) { Log.Warn("coast: " + e.Message); return (null, null); } },
			r => { settling = false; for (int i = 0; i < l.Count; i++) Stand(l[i], r.Item1?[i]); for (int i = 0; i < w.Count; i++) if (r.Item2 != null) Sink(w[i], r.Item2[i]); });
	}
	/// the wrecks near places a saved game speaks of, at once
	public void WrecksNow(IEnumerable<(float x, float z)> at)
	{
		if (T?.Land == null || !On) return; var p = at.ToList(); var w = Wrecks.Where(q => !q.Set && p.Exists(o => MathF.Abs(o.x - q.X) < 460 && MathF.Abs(o.z - q.Z) < 460)).ToList(); var r = new Vector3[w.Count]; Jobs.For(w.Count, i => r[i] = BedOf(T, w[i].X, w[i].Z)); for (int i = 0; i < w.Count; i++) Sink(w[i], r[i]);
	}
	/// the nearest piece of sea floor a wreck can lie on: deep enough to sail over, not much deeper than meant, fairly level (x, floor, z)
	public static Vector3 BedOf(Terrain T, float x0, float z0)
	{
		float sea = T.Sea ?? 0, want = Math.Max(5.5f, sea - T.PlanH(x0, z0)), deepest = sea - T.LandAt(x0, z0); var deep = new Vector2(x0, z0);
		for (float d = 0; d <= 420; d += 30) for (int a = 0, n = d == 0 ? 1 : 12; a < n; a++)
			{
				float x = x0 + MathF.Cos(a * MathF.Tau / 12) * d, z = z0 + MathF.Sin(a * MathF.Tau / 12) * d; if (x < 60 || z < 60 || x > T.W - 60 || z > T.W - 60) continue; float h = T.LandAt(x, z), dp = sea - h; if (dp > deepest) { deepest = dp; deep = new(x, z); }
				if (dp < 5.2f || dp > want + 12) continue; bool ok = true; for (int k = 0; k < 6 && ok; k++) { float q = T.LandAt(x + MathF.Cos(k * 1.047f) * 16, z + MathF.Sin(k * 1.047f) * 16); ok = MathF.Abs(q - h) < 4 && q < sea - 3; } if (ok) return new(x, h, z);
			}
		return new(deep.X, T.LandAt(deep.X, deep.Y), deep.Y);
	}
	public void Stand(Lighthouse l, (float x, float y, float z, float rot)? q)
	{
		if (l.Set) return; l.Set = true; if (q is { } p) { foreach (var g in Gulls) if (g.Sit == null && MathF.Abs(g.Cx - l.X - MathF.Cos(l.Rot) * 40) < 1 && MathF.Abs(g.Cz - l.Z - MathF.Sin(l.Rot) * 40) < 1) { g.Cx = p.x + MathF.Cos(p.rot) * 40; g.Cz = p.z + MathF.Sin(p.rot) * 40; g.Y += p.y - l.Y; } l.X = p.x; l.Y = p.y; l.Z = p.z; l.Rot = p.rot; } else l.Y = T.LandAt(l.X, l.Z); Lit?.Invoke(l);
	}
	public void Sink(Wreck w, Vector3 to) { if (w.Set) return; w.Set = true; var was = new Vector2(w.X, w.Z); w.Y += to.Y - T.PlanH(w.X, w.Z); w.X = to.X; w.Z = to.Z; Sunk?.Invoke(w, was); }
}
