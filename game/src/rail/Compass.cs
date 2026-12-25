using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// A coarse map of what it costs to reach the destination from every place and height round it, at the prices of Works: cells of 64 to 110 m, heights in steps
// a line can climb from one cell to the next, and eight ways to go, for a train cannot turn on the spot: 45 degrees a cell. The route search follows it, so it knows from the start which valley, pass or tunnel leads there.
public class Compass
{
	readonly float C; readonly int nx, nz, ny; readonly float ox, oz, oy, q; readonly float[] cost; readonly float known, gx, gz;
	public bool Reached { get; }   // the start can be reached at all
	int I(int i, int j, int k, int d) => ((j * nx + i) * ny + k) * 8 + d;
	static readonly (int i, int j)[] Way = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) }; static float Turn(float h, int d) => MathF.Abs(TrackGeo.WrapPi(h - d * Mathf.Pi / 4));

	public Compass(float ax, float az, float ay, float bx, float bz, float by, float grade, float most, Works.Prices w, float side, float bore, float radius, float? from, float[] arrive, Func<bool> cancelled)
	{
		C = Math.Clamp(radius * 0.66f, 64, 110); var T = TrackGeo.T; float crow = new Vector2(ax - bx, az - bz).Length(), m = MathF.Max(500, MathF.Max(crow * 0.45f, MathF.Min(1600, (MathF.Abs(ay - by) / grade - crow) * 0.55f))), x0 = MathF.Max(14, MathF.Min(ax, bx) - m), z0 = MathF.Max(14, MathF.Min(az, bz) - m), x1 = MathF.Min(T.W - 14, MathF.Max(ax, bx) + m), z1 = MathF.Min(T.W - 14, MathF.Max(az, bz) + m);
		ox = x0; oz = z0; this.gx = bx; this.gz = bz; nx = (int)MathF.Ceiling((x1 - x0) / C) + 1; nz = (int)MathF.Ceiling((z1 - z0) / C) + 1; q = grade * C;
		// the land: the ground and the water on a grid of half cells
		int gx = nx * 2 + 1, gz = nz * 2 + 1; var g = new float[gx * gz]; var wet = new float[gx * gz]; for (int j = 0; j < gz; j++) for (int i = 0; i < gx; i++) { float x = Math.Clamp(ox + i * C / 2, 2, T.W - 2), z = Math.Clamp(oz + j * C / 2, 2, T.W - 2); g[j * gx + i] = TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop; var wt = TrackGeo.Water0(x, z); wet[j * gx + i] = wt.presence > 0 && wt.surface > g[j * gx + i] - 0.9f ? wt.surface : float.MinValue; }
		// the heights a line here can have: what can be climbed from the destination, and no higher or lower than any line would want
		float lo = MathF.Min(ay, by), hi = MathF.Max(ay, by), room = MathF.Min(260, 60 + new Vector2(ax - bx, az - bz).Length() * grade); lo -= room; hi += room; ny = Math.Max(3, (int)MathF.Ceiling((hi - lo) / q) + 1); oy = by - MathF.Floor((by - lo) / q) * q;
		cost = new float[nx * nz * ny * 8]; Array.Fill(cost, float.PositiveInfinity); var done = new bool[cost.Length]; var heap = new PriorityQueue<int, float>(1 << 14);
		// how steep a step may be: the easy grade, and above it as far as the limits go, at a price
		var rises = new List<int> { 0, 1, -1 }; if (most > grade * 1.9f) { rises.Add(2); rises.Add(-2); } if (most > grade * 3.9f) { rises.Add(4); rises.Add(-4); } if (most > grade * 7.9f) { rises.Add(8); rises.Add(-8); }
		float Per(int at, float y)   // a metre of line at height y over this place
		{
			float d = y - g[at]; bool water = wet[at] > float.MinValue; if (RailSettings.Tunnels && (water ? d < -14 : d < -Works.TunnelRoof)) return MathF.Min(w.Tunnel * bore, !water && d > -w.Cut ? w.Earth * Works.Dig(d) : float.PositiveInfinity);
			if (water) return RailSettings.Bridges && y > wet[at] + 0.6f ? w.Bridge + MathF.Max(0, d) * 0.05f : float.PositiveInfinity; if (d < -w.Cut) return float.PositiveInfinity; if (d > RailSettings.BridgeMin) return RailSettings.Bridges ? w.Bridge + d * 0.05f : w.Earth * Works.Dig(d); return w.Earth * Works.Dig(d);
		}
		{
			int i0 = (int)((bx - ox) / C), j0 = (int)((bz - oz) / C), k0 = (int)MathF.Round((by - oy) / q); for (int j = j0; j <= j0 + 1; j++) for (int i = i0; i <= i0 + 1; i++) for (int k = k0 - 1; k <= k0 + 1; k++) if (i >= 0 && j >= 0 && i < nx && j < nz && k >= 0 && k < ny) { float d = new Vector2(ox + i * C - bx, oz + j * C - bz).Length(); for (int way = 0; way < 8; way++) { if (arrive != null && !Array.Exists(arrive, h => Turn(h, way) < 0.9f)) continue; int id = I(i, j, k, way); cost[id] = d + 1; heap.Enqueue(id, d + 1); } }
		}
		int si = Math.Clamp((int)MathF.Round((ax - ox) / C), 0, nx - 1), sj = Math.Clamp((int)MathF.Round((az - oz) / C), 0, nz - 1), sk = Math.Clamp((int)MathF.Round((ay - oy) / q), 0, ny - 1); float stop = float.PositiveInfinity; int n = 0; known = 0;
		while (heap.TryDequeue(out int id, out float c))
		{
			if (done[id]) continue; if (c > stop) break; done[id] = true; known = c; if ((++n & 8191) == 0 && cancelled()) return; int go = id & 7, kk = id >> 3, k = kk % ny, ij = kk / ny, i = ij % nx, j = ij / nx; float y = oy + k * q;
			if (float.IsInfinity(stop) && Math.Abs(i - si) <= 1 && Math.Abs(j - sj) <= 1 && Math.Abs(k - sk) <= 1 && (from == null || Turn(from.Value, go) < 0.9f)) { Reached = true; stop = c * side + 300; }
			// (backwards from the destination: where the line may have come from to go this way here)
			for (int turn = -1; turn <= 1; turn++)
			{
				int was = (go + turn) & 7; var (di, dj) = (-Way[was].i, -Way[was].j); int i1 = i + di, j1 = j + dj; if (i1 < 0 || j1 < 0 || i1 >= nx || j1 >= nz) continue; float L = di != 0 && dj != 0 ? C * 1.4142f : C; int me = (2 * j + dj) * gx + 2 * i + di, en = 2 * j1 * gx + 2 * i1;
				foreach (int r in rises)
				{
					int k1 = k + r; if (k1 < 0 || k1 >= ny) continue; int to = I(i1, j1, k1, was); if (done[to]) continue; float y1 = y + r * q, p = Per(me, (y + y1) / 2); if (float.IsInfinity(p)) continue; float pe = Per(en, y1); if (float.IsInfinity(pe)) continue;
					float steep = Math.Abs(r) * q / L / grade, v = c + L * (1 + (p + pe) / 2 + w.Climb * MathF.Min(1, steep * steep) + (steep > 1 ? 2.5f * (steep - 1) * (steep - 1) : 0)) + (turn != 0 ? radius * 0.12f : 0); if (v < cost[to]) { cost[to] = v; heap.Enqueue(to, v); }
				}
			}
		}
		for (int i = 0; i < cost.Length; i++) if (!done[i]) cost[i] = float.PositiveInfinity;
	}

	const float Dead = 400;   // beside a place or a height from which the destination cannot be reached: most lines so close to it end there too
	/// what is left to the destination from here; for places the map does not know: more than it does know
	public float Left(float x, float z, float y, float h)
	{
		float fx = Math.Clamp((x - ox) / C, 0, nx - 1.001f), fz = Math.Clamp((z - oz) / C, 0, nz - 1.001f), fy = Math.Clamp((y - oy) / q, 0, ny - 1.001f); int i = (int)fx, j = (int)fz, k = (int)fy; fx -= i; fz -= j; fy -= k; float s = 0, sw = 0, lost = 0, far = known + 200, fd = (TrackGeo.WrapPi(h) / (Mathf.Pi / 4) + 8) % 8; int d0 = (int)fd & 7, d1 = (d0 + 1) & 7; fd -= (int)fd;
		for (int a = 0; a < 8; a++) { float wt = ((a & 1) == 0 ? 1 - fx : fx) * ((a & 2) == 0 ? 1 - fz : fz) * ((a & 4) == 0 ? 1 - fy : fy); if (wt <= 0) continue; int at = I(i + (a & 1), j + ((a >> 1) & 1), k + ((a >> 2) & 1), 0); float c0 = cost[at + d0], c1 = cost[at + d1], c = float.IsInfinity(c0) ? c1 : float.IsInfinity(c1) ? c0 : c0 + (c1 - c0) * fd; if (float.IsInfinity(c)) { lost += wt; continue; } s += wt * c; sw += wt; }
		if (sw < 0.05f) return far;
		// a map of eight ways makes a straight line at an angle to them longer than it is, up to 8 %: taken off again, or the line would follow the eight ways
		float dx = MathF.Abs(x - gx), dz = MathF.Abs(z - gz); return s / sw + lost * Dead - (MathF.Max(dx, dz) + 0.4142f * MathF.Min(dx, dz) - MathF.Sqrt(dx * dx + dz * dz));
	}
}
