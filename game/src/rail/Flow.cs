using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// A found route drawn the way a surveyor would draw it (docs/railway-style.md, B): the search goes by steps of 16 m and five curves, and leaves little wiggles. Here the same way is laid again out of long straights
// and wide curves, with a coach length of straight between two opposite curves, never further than a few metres from the line that was found.
public static class Flow
{
	public const float Between = 24;   // straight between two opposite curves
	struct Pose { public int I, J; public float X0, Z0, X1, Z1, H, L, Off; }   // a straight along the found line from sample I to J, or (L = 0) just its direction at I
	static readonly int[] Longs = { 2, 3, 4, 6, 8, 11, 15, 20, 27 }, Gaps = { 1, 2, 3, 4, 5, 6, 8, 10, 13, 16, 20, 25 };

	/// the same way in fewer, wider pieces, at most tol metres aside, and hardly at all where it must hold (the mouths of its tunnels); outside them no further than the ground beside it lies high metres higher or lower; null when there is none
	public static List<Piece> Draw(List<Piece> old, bool fixStart, bool fixEnd, float tol, float high, float Rmin, IEnumerable<(float a, float b)> tunnels, Func<bool> cancelled)
	{
		float Lt = old.Sum(p => p.L); int n = (int)MathF.Round(Lt / 16); if (n < 4) return null; float step = Lt / n;
		var P = new (float x, float z, float h)[n + 1]; { int i = 0; float s0 = 0; for (int k = 0; k <= n; k++) { float s = k * step; while (i < old.Count - 1 && s > s0 + old[i].L) s0 += old[i++].L; P[k] = TrackGeo.Point(old[i], Math.Min(s - s0, old[i].L)); } }
		var room = new float[n + 1]; Array.Fill(room, tol); var holes = tunnels.ToList(); float near = high < 1.5f ? 64 : high < 3 ? 44 : 28, held = high < 1.5f ? 1 : 2.5f; for (int k = 0; k <= n; k++)
		{
			float s = k * step, sx = -MathF.Sin(P[k].h) * 10, sz = MathF.Cos(P[k].h) * 10; if (holes.Exists(t => MathF.Abs(s - t.a) < near || MathF.Abs(s - t.b) < near)) { room[k] = Math.Min(tol, held); continue; }
			if (holes.Exists(t => s > t.a && s < t.b)) continue; float over = MathF.Abs(TrackGeo.Ground0(P[k].x + sx, P[k].z + sz) - TrackGeo.Ground0(P[k].x - sx, P[k].z - sz)) / 20; room[k] = Math.Clamp(high / Math.Max(over, 0.01f), Math.Min(tol, 1.5f), tol);
		}
		// how far a place lies from the found line, near samples a to b, as a part of the room there is
		float Aside(float x, float z, int a, int b) { float best = 1e9f; int at = a; for (int k = Math.Max(0, a - 2); k < Math.Min(n, b + 2); k++) { float dx = P[k + 1].x - P[k].x, dz = P[k + 1].z - P[k].z, t = Math.Clamp(((x - P[k].x) * dx + (z - P[k].z) * dz) / (dx * dx + dz * dz), 0, 1), ex = P[k].x + dx * t - x, ez = P[k].z + dz * t - z; float d = ex * ex + ez * ez; if (d < best) { best = d; at = t > 0.5f ? k + 1 : k; } } return MathF.Sqrt(best) / room[at]; }
		var poses = new List<Pose>(); var starts = new List<int>[n + 1]; for (int i = 0; i <= n; i++)
		{
			var l = starts[i] = new List<int>(); void Add(Pose p) { l.Add(poses.Count); poses.Add(p); } Add(new Pose { I = i, J = i, X0 = P[i].x, Z0 = P[i].z, X1 = P[i].x, Z1 = P[i].z, H = P[i].h });
			foreach (int m in Longs)
			{
				int j = i + m; if (j > n) break; float dx = P[j].x - P[i].x, dz = P[j].z - P[i].z, L = MathF.Sqrt(dx * dx + dz * dz), h = MathF.Atan2(dz, dx), off = 0; if (L < Between) continue;
				// (a line that has its direction already keeps it)
				if (i == 0 && fixStart && MathF.Abs(TrackGeo.WrapPi(h - P[0].h)) > 1e-3f || j == n && fixEnd && MathF.Abs(TrackGeo.WrapPi(h - P[n].h)) > 1e-3f) continue;
				for (int k = i + 1; k < j; k++) off = Math.Max(off, MathF.Abs((P[k].x - P[i].x) * dz - (P[k].z - P[i].z) * dx) / L / room[k]); if (off > 1) break; Add(new Pose { I = i, J = j, X0 = P[i].x, Z0 = P[i].z, X1 = P[j].x, Z1 = P[j].z, H = h, L = L, Off = off });
			}
		}
		int N = poses.Count; var cost = new float[N * 3]; var from = new int[N * 3]; var arc = new List<Piece>[N * 3]; Array.Fill(cost, float.PositiveInfinity); Array.Fill(from, -1);   // three states: free, just out of a curve to the left, to the right
		float Straight(in Pose p) => p.L * (1 + p.Off * 0.05f) + (p.L > 0 ? 6 : 0);
		foreach (int s in starts[0]) cost[s * 3] = Straight(poses[s]);
		for (int i = 0; i < n; i++)
		{
			if ((i & 15) == 0 && cancelled()) return null;
			// every pose that ends here, on to every pose that starts further on. (Poses that end at i start at i or before: all known by now)
			for (int s = 0; s < N; s++)
			{
				if (poses[s].J != i) { if (poses[s].I > i) break; continue; }
				float c0 = Math.Min(cost[s * 3], Math.Min(cost[s * 3 + 1], cost[s * 3 + 2])); if (float.IsInfinity(c0)) continue; var a = poses[s];
				foreach (int g in Gaps)
				{
					int to = i + g; if (to > n) break;
					foreach (int e in starts[to])
					{
						var b = poses[e]; var arcs = TrackGeo.Biarc(a.X1, a.Z1, a.H, b.X0, b.Z0, b.H); if (arcs == null || arcs.Count == 0) continue; float c = 0; bool ok = true; int first = 0, last = 0; float len = 0;
						foreach (var q in arcs) { int sign = MathF.Abs(q.K) < 1e-4f ? 0 : Math.Sign(q.K); if (MathF.Abs(q.K) * Rmin > 1.001f || MathF.Abs(q.K * q.L) > 2.1f || last != 0 && sign != 0 && sign != last) { ok = false; break; } if (sign != 0) { if (first == 0) first = sign; last = sign; } float r = q.K * Rmin; c += q.L * (1 + 0.35f * r * r) + (sign != 0 ? 9 : 4); len += q.L; }
						if (!ok || len > g * step * 1.35f + 4) continue; float best = float.PositiveInfinity; int was = 0;
						for (int k = 0; k < 3; k++) { float v = cost[s * 3 + k]; if (k != 0 && first != 0 && (k == 1 ? -1 : 1) != first) v += 220; if (v < best) { best = v; was = k; } } if (float.IsInfinity(best)) continue;
						if (arcs.Count == 2 && first != 0) { float d = MathF.Abs(arcs[0].K - arcs[1].K) * Rmin; c += 10 * d; } int st = b.L > 0 || last == 0 ? 0 : last < 0 ? 1 : 2; c += best + Straight(b); if (c >= cost[e * 3 + st]) continue;
						float aside = 0; foreach (var q in arcs) for (float t = 8; t < q.L && ok; t += 16) { var x = TrackGeo.Point(q, t); aside = Math.Max(aside, Aside(x.x, x.z, i, to)); if (aside > 1) ok = false; } if (!ok) continue; c += aside * len * 0.05f; if (c >= cost[e * 3 + st]) continue;
						cost[e * 3 + st] = c; from[e * 3 + st] = s * 3 + was; arc[e * 3 + st] = arcs;
					}
				}
			}
		}
		int fin = -1; for (int s = 0; s < N; s++) if (poses[s].J == n) for (int k = 0; k < 3; k++) if (!float.IsInfinity(cost[s * 3 + k]) && (fin < 0 || cost[s * 3 + k] < cost[fin])) fin = s * 3 + k; if (fin < 0) return null;
		var o = new List<Piece>(); for (int s = fin; s >= 0; s = from[s]) { var p = poses[s / 3]; if (p.L > 0) o.Add(new Piece { X0 = p.X0, Z0 = p.Z0, H0 = p.H, K = 0, L = p.L }); if (arc[s] != null) for (int k = arc[s].Count - 1; k >= 0; k--) o.Add(arc[s][k]); }
		o.Reverse(); return o.Count == 0 ? null : o;
	}
}
