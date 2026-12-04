using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace TreinBench;

// The CPU half of the comparison: the same three tasks as js/cputasks.js in the web version, line for line, with the same checksums
// (so both provably do the same work). Only + - * /, floor, sqrt and abs on doubles and 32-bit integer hashes, which give the same bits in both.
//   terrain: 512 × 512 height map, 6 octaves of value noise, 12 erosion passes · routes: 40 A* paths on 256 × 256 · walkers: 3000 people, 200 steps
public static class CpuTasks
{
	public static double Hash(int x, int y, int s)
	{
		unchecked
		{
			int h = x * 374761393 + y * 668265263 + s * 1442695041;
			h = (h ^ (int)((uint)h >> 13)) * 1274126177; h ^= (int)((uint)h >> 16);
			return (uint)h / 4294967296.0;
		}
	}
	static double Round(double x) => Math.Floor(x + 0.5);
	static string F3(double x) => x.ToString("F3", CultureInfo.InvariantCulture);

	public static (double[] H, string check) Terrain(int N, int seed)
	{
		var H = new double[N * N];
		for (int o = 0; o < 6; o++)
		{
			double f = 4 * (1 << o), a = 1.0 / (1 << o), cs = N / f;
			for (int j = 0; j < N; j++)
			{
				double gy = j / cs, iyd = Math.Floor(gy); int iy = (int)iyd; double ty = gy - iyd; ty = ty * ty * (3 - 2 * ty);
				for (int i = 0; i < N; i++)
				{
					double gx = i / cs, ixd = Math.Floor(gx); int ix = (int)ixd; double tx = gx - ixd; tx = tx * tx * (3 - 2 * tx);
					double h00 = Hash(ix, iy, seed + o), h10 = Hash(ix + 1, iy, seed + o), h01 = Hash(ix, iy + 1, seed + o), h11 = Hash(ix + 1, iy + 1, seed + o);
					H[j * N + i] += ((h00 * (1 - tx) + h10 * tx) * (1 - ty) + (h01 * (1 - tx) + h11 * tx) * ty) * a * 300;
				}
			}
		}
		var D = new double[N * N];
		for (int pass = 0; pass < 12; pass++)
		{
			Array.Clear(D);
			for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++)
				{
					int k = j * N + i, lo = k; double h = H[k], lh = h;
					if (H[k - 1] < lh) { lh = H[k - 1]; lo = k - 1; }
					if (H[k + 1] < lh) { lh = H[k + 1]; lo = k + 1; }
					if (H[k - N] < lh) { lh = H[k - N]; lo = k - N; }
					if (H[k + N] < lh) { lh = H[k + N]; lo = k + N; }
					double d = h - lh; if (d > 0.6) { double m = (d - 0.6) * 0.25; D[k] -= m; D[lo] += m; }
				}
			for (int k = 0; k < N * N; k++) H[k] += D[k];
		}
		double sum = 0; for (int k = 0; k < N * N; k++) sum += H[k];
		return (H, F3(sum));
	}

	public static string Routes(double[] H, int N, int count, int seed)
	{
		int M = N / 2; var G = new double[M * M];
		for (int j = 0; j < M; j++) for (int i = 0; i < M; i++) G[j * M + i] = H[(j * 2) * N + i * 2];
		var cost = new int[M * M]; var stamp = new int[M * M]; var from = new int[M * M]; var heap = new int[M * M * 4]; var hk = new int[M * M * 4]; var ho = new int[M * M * 4];
		long total = 0; long expanded = 0; int found = 0; int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
		for (int r = 0; r < count; r++)
		{
			int s = (int)Math.Floor(Hash(r, 1, seed) * M) + (int)Math.Floor(Hash(r, 2, seed) * M) * M, t = (int)Math.Floor(Hash(r, 3, seed) * M) + (int)Math.Floor(Hash(r, 4, seed) * M) * M, tx = t % M, ty = t / M;
			int run = r + 1, n = 0, order = 0;
			void Swap(int p, int i) { int x = heap[p]; heap[p] = heap[i]; heap[i] = x; x = hk[p]; hk[p] = hk[i]; hk[i] = x; x = ho[p]; ho[p] = ho[i]; ho[i] = x; }
			void Push(int node, int key)
			{
				int i = n++; heap[i] = node; hk[i] = key; ho[i] = order++;
				while (i > 0) { int p = (i - 1) >> 1; if (hk[p] < hk[i] || (hk[p] == hk[i] && ho[p] < ho[i])) break; Swap(p, i); i = p; }
			}
			int Pop()
			{
				int top = heap[0]; n--; heap[0] = heap[n]; hk[0] = hk[n]; ho[0] = ho[n]; int i = 0;
				for (; ; )
				{
					int a = i * 2 + 1, b = a + 1, m = i;
					if (a < n && (hk[a] < hk[m] || (hk[a] == hk[m] && ho[a] < ho[m]))) m = a;
					if (b < n && (hk[b] < hk[m] || (hk[b] == hk[m] && ho[b] < ho[m]))) m = b;
					if (m == i) break; Swap(m, i); i = m;
				}
				return top;
			}
			stamp[s] = run; cost[s] = 0; from[s] = -1; Push(s, 0);
			while (n > 0)
			{
				int c = Pop(); if (c == t) { total += cost[c]; found++; break; }
				expanded++; int cx = c % M, cy = c / M;
				for (int d = 0; d < 4; d++)
				{
					int x = cx + dx[d], y = cy + dy[d]; if (x < 0 || y < 0 || x >= M || y >= M) continue; int k = y * M + x;
					int nc = cost[c] + 10 + (int)Round(Math.Abs(G[k] - G[c]) * 40); if (stamp[k] == run && cost[k] <= nc) continue;
					stamp[k] = run; cost[k] = nc; from[k] = c; Push(k, nc + (Math.Abs(x - tx) + Math.Abs(y - ty)) * 10);
				}
			}
		}
		return $"{found} found, cost {total}, {expanded} expanded";
	}

	public static string Walkers(int count, int steps, int seed)
	{
		const int S = 160, C = 4, GN = S / C;
		var px = new double[count]; var py = new double[count]; var vx = new double[count]; var vy = new double[count]; var gx = new double[count]; var gy = new double[count];
		var head = new int[GN * GN]; var next = new int[count]; int arrived = 0;
		for (int i = 0; i < count; i++) { px[i] = Hash(i, 1, seed) * S; py[i] = Hash(i, 2, seed) * S; gx[i] = Hash(i, 3, seed) * S; gy[i] = Hash(i, 4, seed) * S; }
		for (int st = 0; st < steps; st++)
		{
			Array.Fill(head, -1);
			for (int i = 0; i < count; i++)
			{
				int cx = (int)Math.Min(GN - 1, Math.Max(0, Math.Floor(px[i] / C))), cy = (int)Math.Min(GN - 1, Math.Max(0, Math.Floor(py[i] / C))), c = cy * GN + cx;
				next[i] = head[c]; head[c] = i;
			}
			for (int i = 0; i < count; i++)
			{
				double ax = gx[i] - px[i], ay = gy[i] - py[i]; double dl = Math.Sqrt(ax * ax + ay * ay);
				if (dl < 1.5) { arrived++; gx[i] = Hash(i, st + 5, seed) * S; gy[i] = Hash(i, st + 6, seed) * S; continue; }
				ax = ax / dl * 1.4 - vx[i]; ay = ay / dl * 1.4 - vy[i];
				int cx = (int)Math.Min(GN - 1, Math.Max(0, Math.Floor(px[i] / C))), cy = (int)Math.Min(GN - 1, Math.Max(0, Math.Floor(py[i] / C)));
				for (int y = Math.Max(0, cy - 1); y <= Math.Min(GN - 1, cy + 1); y++) for (int x = Math.Max(0, cx - 1); x <= Math.Min(GN - 1, cx + 1); x++)
						for (int j = head[y * GN + x]; j >= 0; j = next[j])
						{
							if (j == i) continue; double ex = px[i] - px[j], ey = py[i] - py[j], d2 = ex * ex + ey * ey;
							if (d2 < 4 && d2 > 1e-9) { double d = Math.Sqrt(d2), f = (2 - d) / d * 0.8; ax += ex * f; ay += ey * f; }
						}
				vx[i] += ax * 0.25; vy[i] += ay * 0.25;
			}
			for (int i = 0; i < count; i++) { px[i] += vx[i] * 0.2; py[i] += vy[i] * 0.2; }
		}
		double sum = 0; for (int i = 0; i < count; i++) sum += px[i] + py[i];
		return $"{arrived} arrivals, {F3(sum)}";
	}

	// each task 1 + runs times (the first warms up); median milliseconds and the checksum
	public static Dictionary<string, (double ms, string check)> Run(int runs = 3)
	{
		var outp = new Dictionary<string, (double, string)>();
		T Time<T>(string name, Func<T> f, Func<T, string> chk)
		{
			var ms = new List<double>(); T r = default;
			for (int k = 0; k <= runs; k++) { var sw = Stopwatch.StartNew(); r = f(); if (k > 0) ms.Add(sw.Elapsed.TotalMilliseconds); }
			ms.Sort(); outp[name] = (ms[ms.Count >> 1], chk(r)); return r;
		}
		var T0 = Time("terrain", () => Terrain(512, 7), r => r.check);
		Time("routes", () => Routes(T0.H, 512, 40, 7), r => r);
		Time("walkers", () => Walkers(3000, 200, 7), r => r);
		return outp;
	}
}
