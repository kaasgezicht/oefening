using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

public static partial class WorldGen
{
	static readonly int[] D8X = { 1, -1, 0, 0, 1, 1, -1, -1 }, D8Y = { 0, 0, 1, -1, 1, -1, 1, -1 };
	static readonly double[] D8D = { 1, 1, 1, 1, Math.Sqrt(2), Math.Sqrt(2), Math.Sqrt(2), Math.Sqrt(2) };

	// ---- hydraulic (droplet) and thermal erosion, in "erosion units" h / (cs·128) so the settings mean the same at any resolution
	static void GenErosion(WorldParams p, Terrain T, Action<float, string> y)
	{
		int N = T.N; float cs = T.cs; var H = T.H; float E = cs * 128;
		var flow = new float[N * N]; var depo = new float[N * N];
		for (int k = 0; k < N * N; k++) H[k] /= E;
		var rng = new Rng((long)p.seed * 31 + 7); long drops = (long)Math.Floor(p.dropletsPerCell * N * N); int lim = N - 1;
		double? seaE = T.Sea != null ? T.Sea / E : null; double wetE = seaE != null ? seaE.Value - 6 / E : -1e9; var er = new Eroder(p, H, N, flow, depo, seaE, wetE);
		for (long d = 0; d < drops; d++)
		{
			double px = rng.Next() * (lim - 1) + 0.5, py = rng.Next() * (lim - 1) + 0.5;
			if ((d & 65535) == 0) y(d / (float)drops * 0.85f, "Hydraulic erosion"); er.Drop(px, py);
		}
		er.Slide(p.thermalIter, E, T.Sea ?? 0, y);
		for (int k = 0; k < N * N; k++) { H[k] *= E; depo[k] *= E; }
		T.Flow = flow; T.Depo = depo;
	}

	/// water and gravity on a square of ground (heights in erosion units), for the whole map and for a region of it alike
	sealed class Eroder
	{
		readonly WorldParams p; readonly float[] H, flow, depo; readonly int N, lim, nb, life; readonly int[] BO, BI; readonly float[] BW; readonly int rad;   // (BI: the brush as steps in the array, for where it can't reach over the edge)
		 readonly double inertia, capF, minCap = 0.01, er, dep, evap, grav, wetE; readonly double? seaE;
		public Eroder(WorldParams p, float[] H, int N, float[] flow, float[] depo, double? seaE, double wetE)
		{
			this.p = p; this.H = H; this.N = N; this.flow = flow; this.depo = depo; this.seaE = seaE; this.wetE = wetE; lim = N - 1;
			int R = Math.Max(1, p.erosionRadius); var bo = new List<int>(); var bw = new List<double>(); double ws = 0;
			for (int by = -R; by <= R; by++) for (int bx = -R; bx <= R; bx++) { double d = M.Hypot(bx, by); if (d <= R) { double w = 1 - d / (R + 0.5); bo.Add(bx); bo.Add(by); bw.Add(w); ws += w; } }
			nb = bw.Count; BO = bo.ToArray(); BW = bw.Select(w => (float)(w / ws)).ToArray();
			rad = R; BI = new int[nb]; for (int k = 0; k < nb; k++) BI[k] = BO[2 * k + 1] * N + BO[2 * k]; inertia = p.inertia; capF = p.capacity; er = p.erodeRate; dep = p.depositRate; evap = p.evaporation; grav = p.gravity; life = p.maxLife;
		}
		/// one drop from (px, py) downhill
		public void Drop(double px, double py)
		{
			double dx = 0, dy = 0, sp = 1, wa = 1, sed = 0; if (seaE != null && H[(int)py * N + (int)px] < seaE) return;
			for (int l = 0; l < life; l++)
			{
				int nx = (int)px, ny = (int)py, ci = ny * N + nx; double fx = px - nx, fy = py - ny;
				double a = H[ci], b = H[ci + 1], c = H[ci + N], e = H[ci + N + 1];
				double gx = (b - a) * (1 - fy) + (e - c) * fy, gy = (c - a) * (1 - fx) + (e - b) * fx;
				double h = a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + e * fx * fy;
				dx = dx * inertia - gx * (1 - inertia); dy = dy * inertia - gy * (1 - inertia);
				double len = M.Hypot(dx, dy); if (len < 1e-10) break;
				dx /= len; dy /= len; px += dx; py += dy;
				if (px < 0 || px >= lim || py < 0 || py >= lim) break;
				int mx = (int)px, my = (int)py, mi = my * N + mx; double gx2 = px - mx, gy2 = py - my;
				double nh = H[mi] * (1 - gx2) * (1 - gy2) + H[mi + 1] * gx2 * (1 - gy2) + H[mi + N] * (1 - gx2) * gy2 + H[mi + N + 1] * gx2 * gy2;
				if (nh < wetE) break;
				double dh = nh - h, cap = Math.Max(-dh * sp * wa * capF, minCap);
				if (sed > cap || dh > 0)
				{
					double amt = dh > 0 ? Math.Min(dh, sed) : (sed - cap) * dep;
					sed -= amt;
					H[ci] += (float)(amt * (1 - fx) * (1 - fy)); H[ci + 1] += (float)(amt * fx * (1 - fy)); H[ci + N] += (float)(amt * (1 - fx) * fy); H[ci + N + 1] += (float)(amt * fx * fy);
					depo[ci] += (float)amt;
				}
				else
				{
					double amt = Math.Min((cap - sed) * er, -dh);
					if (nx >= rad && ny >= rad && nx < N - rad && ny < N - rad) for (int k = 0; k < BI.Length; k++) { ref float hj = ref H[ci + BI[k]]; double w = amt * BW[k], dd = hj < w ? hj : w; hj -= (float)dd; sed += dd; }
					else for (int k = 0; k < nb; k++)
					{
						int xx = nx + BO[2 * k], yy = ny + BO[2 * k + 1]; if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue;
						int j = yy * N + xx; double w = amt * BW[k], dd = H[j] < w ? H[j] : w; H[j] -= (float)dd; sed += dd;
					}
				}
				sp = Math.Sqrt(Math.Max(0.0001, sp * sp - dh * grav)); if (sp > 8) sp = 8;
				wa *= 1 - evap;
				flow[ci] += (float)wa;
			}
		}
		/// thermal erosion: material slides off slopes steeper than the talus angle (rock high up stands steeper)
		public void Slide(int it, float E, double seaH, Action<float, string> y)
		{
			double tal = Math.Tan(p.talus * Math.PI / 180) / 128; bool MGt = p.mtnGen >= 2;
			for (int r = 0; r < it; r++)
			{
				for (int j = 1; j < N - 1; j++)
					for (int i = 1; i < N - 1; i++)
					{
						int c = j * N + i; float hc = H[c]; if (hc < wetE) continue; int best = -1; double bd = 0;
						double tk = MGt ? Math.Tan(Math.Min(62, p.talus + 22 * Smooth(700, 2000, hc * E - seaH)) * Math.PI / 180) / 128 : tal, tk2 = tk * Math.Sqrt(2);
						for (int k = 0; k < 8; k++) { int n = c + D8Y[k] * N + D8X[k]; double dd = hc - H[n] - (k < 4 ? tk : tk2); if (dd > bd) { bd = dd; best = n; } }
						if (best >= 0) { float m = (float)(bd * 0.25); H[c] -= m; H[best] += m; depo[best] += m * 0.5f; }
					}
				y?.Invoke(0.85f + 0.15f * r / Math.Max(1, it), "Thermal erosion");
			}
		}
	}

	// ---- priority flood (fills pits; eps > 0 gives every cell a way down), with the order cells were taken in
	sealed class MinHeap
	{
		readonly int[] I; readonly double[] K; public int n;
		public MinHeap(int cap) { I = new int[cap]; K = new double[cap]; }
		public void Push(int id, double key) { int a = n++; while (a > 0) { int p = (a - 1) >> 1; if (K[p] <= key) break; I[a] = I[p]; K[a] = K[p]; a = p; } I[a] = id; K[a] = key; }
		public int Pop()
		{
			int top = I[0]; int nn = --n;
			if (nn > 0) { int id = I[nn]; double key = K[nn]; int a = 0; for (; ; ) { int c = 2 * a + 1; if (c >= nn) break; if (c + 1 < nn && K[c + 1] < K[c]) c++; if (K[c] >= key) break; I[a] = I[c]; K[a] = K[c]; a = c; } I[a] = id; K[a] = key; }
			return top;
		}
	}

	static (float[] F, int[] order) PriorityFlood(float[] H, int N, float eps)
	{
		var F = (float[])H.Clone(); var closed = new byte[N * N]; var hp = new MinHeap(N * N); var order = new int[N * N]; int oc = 0;
		for (int i = 0; i < N; i++) foreach (int c in new[] { i, (N - 1) * N + i, i * N, i * N + N - 1 }) if (closed[c] == 0) { closed[c] = 1; hp.Push(c, F[c]); }
		while (hp.n > 0)
		{
			int c = hp.Pop(); order[oc++] = c; int cx = c % N, cy = c / N; float fc = F[c];
			for (int k = 0; k < 8; k++)
			{
				int x = cx + D8X[k], yy = cy + D8Y[k]; if (x < 0 || yy < 0 || x >= N || yy >= N) continue; int n = yy * N + x; if (closed[n] != 0) continue; closed[n] = 1;
				if (F[n] <= fc + eps) F[n] = (float)(fc + eps) > fc ? (float)(fc + eps) : fc + eps * 4;
				hp.Push(n, F[n]);
			}
		}
		return (F, order);
	}

	sealed class Depression { public float spill, minH, level; public int minC, area; public bool sea, keep; }

	static (int[] comp, List<Depression> list) Depressions(Terrain T, float[] F0)
	{
		int N = T.N, NN = N * N; var H = T.H; var comp = new int[NN]; Array.Fill(comp, -1); var list = new List<Depression>(); var stack = new int[NN];
		for (int s0 = 0; s0 < NN; s0++)
		{
			if (comp[s0] >= 0 || F0[s0] - H[s0] <= 0.02f) continue;
			int id = list.Count; float lev = F0[s0]; int sp = 0, area = 0, minC = s0; float minH = 1e9f; bool edge = false; stack[sp++] = s0; comp[s0] = id;
			while (sp > 0)
			{
				int c = stack[--sp]; area++; if (H[c] < minH) { minH = H[c]; minC = c; } int cx = c % N, cy = c / N; if (cx <= 1 || cy <= 1 || cx >= N - 2 || cy >= N - 2) edge = true;
				for (int k = 0; k < 8; k++)
				{
					int x = cx + D8X[k], yy = cy + D8Y[k]; if (x < 0 || yy < 0 || x >= N || yy >= N) continue; int n = yy * N + x;
					if (comp[n] < 0 && F0[n] - H[n] > 0.02f && Math.Abs(F0[n] - lev) < 0.05f) { comp[n] = id; stack[sp++] = n; }
				}
			}
			list.Add(new Depression { spill = lev, minH = minH, minC = minC, area = area, sea = edge && T.Sea != null && Math.Abs(lev - T.Sea.Value) < 0.5f });
		}
		return (comp, list);
	}

	// ---- lakes, rivers, waterfalls, streams, shores
	static void GenWater(WorldParams p, Terrain T, Action<float, string> y)
	{
		int N = T.N, NN = N * N; float cs = T.cs; var H = T.H;
		if (p.shoreGen >= 1) { float f0 = FlatCoast(T); int nb = ShapeBeaches(T); Log.Info($"beaches: {nb} cells shaped, nearly level coast {f0:P1} -> {FlatCoast(T):P1}"); }
		if (T.Sea != null) SetRim(H, N, T.Sea.Value);
		y(0, "Finding lakes");
		// 1) every basin keeps a lake of at most "max lake depth" and gets an outlet gorge carved to lower ground
		{
			var F0 = PriorityFlood(H, N, 0).F; var Fe = PriorityFlood(H, N, 1e-3f).F; var D = Depressions(T, F0);
			var rc0 = new int[NN]; Array.Fill(rc0, -1);
			for (int c = 0; c < NN; c++)
			{
				int cx = c % N, cy = c / N; if (cx == 0 || cy == 0 || cx == N - 1 || cy == N - 1) continue; int best = -1; double bs = 0;
				for (int k = 0; k < 8; k++) { int n = (cy + D8Y[k]) * N + cx + D8X[k]; double slp = (Fe[c] - Fe[n]) / D8D[k]; if (slp > bs) { bs = slp; best = n; } }
				rc0[c] = best;
			}
			double wallT = Math.Tan(48 * Math.PI / 180) * cs; int carved = 0;
			var order = Enumerable.Range(0, D.list.Count).OrderByDescending(i => D.list[i].spill).ToList();
			foreach (int id in order)
			{
				var d = D.list[id]; if (d.sea) continue; double depth = d.spill - d.minH; if (depth <= p.minLakeDepth * 0.5) continue;
				double L = d.minH + Math.Min(p.lakeFill * depth, p.maxLakeDepth); if (L >= d.spill - 0.05) continue;
				var path = new List<(double x, double z, double cur, bool inLake)>(); int c = d.minC; double cur = L; int steps = 0;
				while (c >= 0 && steps < N * 4)
				{
					steps++; if (D.comp[c] != id && H[c] <= cur) break; if (D.comp[c] >= 0 && D.list[D.comp[c]].sea) break;
					path.Add(((c % N) + 0.5, (c / N) + 0.5, cur, D.comp[c] == id)); if (D.comp[c] != id) cur -= 0.03 * cs; c = rc0[c];
				}
				if (path.Count < 2) continue;
				int n = path.Count;
				var sm = new (double x, double z)[n];
				for (int i = 0; i < n; i++) { double x = 0, z = 0; int kk = 0; for (int j = Math.Max(0, i - 4); j <= Math.Min(n - 1, i + 4); j++) { x += path[j].x; z += path[j].z; kk++; } sm[i] = (x / kk, z / kk); }
				var rg = new Rng((long)p.seed * 97 + id * 13 + 5); double lam = 26 + rg.Next() * 18, ph = rg.Next() * 6.283, amp = Math.Min(6, n / 8.0) * (0.7 + rg.Next() * 0.5), sl2 = 0;
				int first = path.FindIndex(q => !q.inLake); if (first < 0) first = n;
				var pts = new (double x, double z, double cur, bool inLake)[n];
				for (int i = 0; i < n; i++)
				{
					if (i > 0) sl2 += M.Hypot(sm[i].x - sm[i - 1].x, sm[i].z - sm[i - 1].z);
					var a = sm[Math.Max(0, i - 2)]; var b = sm[Math.Min(n - 1, i + 2)]; double tx = b.x - a.x, tz = b.z - a.z, tl = M.Hypot(tx, tz); if (tl == 0) tl = 1; tx /= tl; tz /= tl;
					double outF = i < first ? 0 : Math.Min(1, (i - first) / 14.0) * Math.Min(1, (n - 1 - i) / 10.0), o = amp * outF * (Math.Sin(sl2 / lam * 6.283 + ph) + 0.35 * Math.Sin(sl2 / lam * 15.7 + ph * 2.3));
					pts[i] = (sm[i].x - tz * o, sm[i].z + tx * o, path[i].cur, path[i].inLake);
				}
				T.Gorges.Add(pts.Where((q, i) => i % 6 == 0).Select(q => ((float)(q.x * cs), (float)(q.z * cs))).ToList());
				for (int i = 0; i < n; i++)
				{
					var A = pts[i]; var B = pts[Math.Min(n - 1, i + 1)]; int seg = Math.Max(1, (int)Math.Ceiling(M.Hypot(B.x - A.x, B.z - A.z) * 2));
					for (int q = 0; q < seg; q++)
					{
						double t = (double)q / seg, px = A.x + (B.x - A.x) * t, pz = A.z + (B.z - A.z) * t, cv = A.cur + (B.cur - A.cur) * t; int ci = (int)Math.Floor(px), cj = (int)Math.Floor(pz);
						if (ci < 0 || cj < 0 || ci >= N || cj >= N) continue; int c0 = cj * N + ci; if (H[c0] <= cv && !A.inLake) continue; if (H[c0] > cv) { H[c0] = (float)cv; carved++; }
						for (int dy = -12; dy <= 12; dy++) for (int dx = -12; dx <= 12; dx++)
							{
								int x = ci + dx, yy = cj + dy; if (x < 0 || yy < 0 || x >= N || yy >= N) continue; int nn = yy * N + x;
								double v = cv + Math.Max(0, M.Hypot(x + 0.5 - px, yy + 0.5 - pz) - 0.7) * wallT; if (H[nn] > v) H[nn] = (float)v;
							}
					}
				}
			}
			T.Stats["carved cells"] = carved;
			if (T.Sea != null) SetRim(H, N, T.Sea.Value);
		}
		y(0.12f, "Finding lakes");
		var Fx = PriorityFlood(H, N, 0).F; var DL = Depressions(T, Fx);
		var lakeId = new int[NN]; Array.Fill(lakeId, -1); var lakes = DL.list;
		bool real = p.landGen >= 1 && cs > 8.01f; double minA = p.minLakeArea / (cs * cs); int lakeCount = 0; if (real) minA = Math.Max(minA, 14);   // (big worlds: a dent of a few cells of 64 m is no lake, or every gorge gets a stair of ponds)
		foreach (var Lk in lakes) { Lk.keep = Lk.area >= minA && Lk.spill - Lk.minH >= p.minLakeDepth; Lk.level = Lk.spill; if (Lk.keep) lakeCount++; }
		for (int c = 0; c < NN; c++) { int id = DL.comp[c]; if (id < 0) continue; if (lakes[id].keep) lakeId[c] = id; else H[c] = Fx[c]; }
		y(0.25f, "Routing rivers");
		var fe = PriorityFlood(H, N, 1e-3f); var F = fe.F; var order2 = fe.order;
		var rcv = new int[NN]; Array.Fill(rcv, -1); var rdist = new float[NN];
		for (int c = 0; c < NN; c++)
		{
			int cx = c % N, cy = c / N; if (cx == 0 || cy == 0 || cx == N - 1 || cy == N - 1) continue;
			int best = -1; double bs = 0;
			for (int k = 0; k < 8; k++) { int n = (cy + D8Y[k]) * N + cx + D8X[k]; double s = (F[c] - F[n]) / D8D[k]; if (s > bs) { bs = s; best = n; rdist[c] = (float)(D8D[k] * cs); } }
			rcv[c] = best;
		}
		var acc = new float[NN]; Array.Fill(acc, 1f);
		for (int k = NN - 1; k >= 0; k--) { int c = order2[k], r = rcv[c]; if (r >= 0) acc[r] += acc[c]; }
		y(0.45f, "Tracing rivers");
		double thr = (real ? Math.Max(p.riverThreshold, 0.8) : p.riverThreshold) * 1e6 / (cs * cs);   // (big worlds: what gathers less than 0.8 km² of rain is a stream, not a river)
		var isRiv = new byte[NN]; for (int c = 0; c < NN; c++) if (acc[c] >= thr && lakeId[c] < 0) isRiv[c] = 1;
		var s2 = new float[NN]; var sUp = new float[NN]; Array.Fill(s2, 1e9f); Array.Fill(sUp, 1e9f);
		for (int k = NN - 1; k >= 0; k--) { int c = order2[k]; if (isRiv[c] == 0) continue; s2[c] = Math.Min(H[c], sUp[c]); int r = rcv[c]; if (r >= 0 && isRiv[r] != 0) sUp[r] = Math.Min(sUp[r], s2[c]); }
		var water = new float[NN * 4];
		var dist = new float[NN]; Array.Fill(dist, 1e9f); var near = new int[NN]; Array.Fill(near, -1);
		double widthOf(int c) => p.riverWidth * 6.5 * Math.Sqrt(acc[c] * cs * cs / 1e6);
		var emitters = new List<float[]>(); int fallCells = 0; var fall = new byte[NN];
		for (int c = 0; c < NN; c++)
		{
			if (isRiv[c] == 0) continue; int r = rcv[c]; if (r < 0) continue;
			double drop = s2[c] - (isRiv[r] != 0 ? s2[r] : (lakeId[r] >= 0 ? lakes[lakeId[r]].level : H[r]));
			if (drop / rdist[c] > p.fallSlope)
			{
				fall[c] = 1; fallCells++; double wd = widthOf(c);
				float ex = ((r % N) + 0.5f) * cs, ez = ((r / N) + 0.5f) * cs, ey = isRiv[r] != 0 ? s2[r] : H[r]; float str = (float)Math.Min(3, drop * wd / 40);
				bool merged = false;
				foreach (var e in emitters) if (M.Hypot(e[0] - ex, e[2] - ez) < 14) { if (str > e[3]) { e[0] = ex; e[1] = ey; e[2] = ez; } e[3] = Math.Max(e[3], str); merged = true; break; }
				if (!merged) emitters.Add(new[] { ex, ey, ez, str });
			}
		}
		emitters.Sort((a, b) => b[3].CompareTo(a[3])); if (emitters.Count > 64) emitters.RemoveRange(64, emitters.Count - 64);
		for (int c = 0; c < NN; c++)
		{
			if (isRiv[c] == 0) continue; double rc = Math.Max(0.55, widthOf(c) * 0.5 / cs) + 0.5; int RR = (int)Math.Ceiling(rc + 1.5), cx = c % N, cy = c / N;
			for (int dy = -RR; dy <= RR; dy++) for (int dx = -RR; dx <= RR; dx++)
				{
					int x = cx + dx, yy = cy + dy; if (x < 0 || yy < 0 || x >= N || yy >= N) continue; double d = M.Hypot(dx, dy); int n = yy * N + x;
					if (d <= rc + 1.5 && d / rc < dist[n]) { dist[n] = (float)(d / rc); near[n] = c; }
				}
		}
		y(0.65f, "Carving river beds");
		double depthOf(int c) => p.riverDepth * Clamp(widthOf(c) / 8, 0.35, 1.6);
		for (int n = 0; n < NN; n++)
		{
			int Lk = lakeId[n];
			if (Lk >= 0) { water[n * 4] = lakes[Lk].level; water[n * 4 + 3] = 1; continue; }
			int c = near[n];
			if (c >= 0)
			{
				float t = dist[n], sv = s2[c];
				if (t <= 1)
				{
					water[n * 4] = sv; water[n * 4 + 3] = fall[c] != 0 ? 2 : 1; H[n] = (float)Math.Min(H[n], sv - depthOf(c) * (1 - t * t) - 0.05);
					int r = rcv[c];
					if (r >= 0)
					{
						float fx = (r % N) - (c % N), fz = (r / N) - (c / N), l = MathF.Sqrt(fx * fx + fz * fz); if (l == 0) l = 1;
						float drop = Math.Max(0, sv - (isRiv[r] != 0 ? s2[r] : sv)); float spd = fall[c] != 0 ? 2 : M.Clamp(0.25f + drop / rdist[c] * 25, 0.25f, 1);
						water[n * 4 + 1] = fx / l * spd; water[n * 4 + 2] = fz / l * spd;
					}
					continue;
				}
				else if (H[n] < sv + 0.2f) H[n] = sv + 0.2f;
			}
			water[n * 4] = H[n] - 3; water[n * 4 + 3] = 0;
		}
		// dry cells next to water keep the neighbours' surface so lake and river surfaces stay flat up to the shore
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				int n = j * N + i; if (water[n * 4 + 3] > 0) continue; float sv = 0; int c = 0;
				for (int k = 0; k < 8; k++) { int x = i + D8X[k], yy = j + D8Y[k]; if (x < 0 || yy < 0 || x >= N || yy >= N) continue; int m = (yy * N + x) * 4; if (water[m + 3] > 0) { sv += water[m]; c++; } }
				water[n * 4] = c > 0 ? sv / c : H[n] - 3;
			}
		// soften the river flow field
		var fl = new float[NN * 2];
		for (int pass = 0; pass < 2; pass++)
		{
			for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++)
				{
					int n = j * N + i; if (water[n * 4 + 3] == 0 || lakeId[n] >= 0) { fl[n * 2] = water[n * 4 + 1]; fl[n * 2 + 1] = water[n * 4 + 2]; continue; }
					float sx = 0, sz = 0; int cnt = 0;
					for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int m = n + dy * N + dx; if (water[m * 4 + 3] > 0 && lakeId[m] < 0) { sx += water[m * 4 + 1]; sz += water[m * 4 + 2]; cnt++; } }
					fl[n * 2] = sx / cnt; fl[n * 2 + 1] = sz / cnt;
				}
			for (int n = 0; n < NN; n++) { water[n * 4 + 1] = fl[n * 2]; water[n * 4 + 2] = fl[n * 2 + 1]; }
		}
		y(0.8f, "Shorelines");
		var sd = new float[NN]; var sl = new float[NN]; Array.Fill(sd, 99f); Array.Fill(sl, -1e9f);
		for (int n = 0; n < NN; n++) if (lakeId[n] >= 0) { sd[n] = 0; sl[n] = water[n * 4]; }
		void relax(int n, int m, float w) { if (sd[m] + w < sd[n]) { sd[n] = sd[m] + w; sl[n] = sl[m]; } }
		for (int j = 1; j < N; j++) for (int i = 1; i < N - 1; i++) { int n = j * N + i; relax(n, n - 1, 1); relax(n, n - N, 1); relax(n, n - N - 1, 1.41f); relax(n, n - N + 1, 1.41f); }
		for (int j = N - 2; j >= 0; j--) for (int i = N - 2; i > 0; i--) { int n = j * N + i; relax(n, n + 1, 1); relax(n, n + N, 1); relax(n, n + N + 1, 1.41f); relax(n, n + N - 1, 1.41f); }
		var shore = new float[NN];
		for (int n = 0; n < NN; n++) { double dm = sd[n] * cs; shore[n] = lakeId[n] >= 0 ? 1 : water[n * 4 + 3] > 0 ? 0.3f : (float)(Smooth(7, 1, dm) * Smooth(1.8, 0.3, H[n] - sl[n])); }
		// mountain streams (always flowing) and run-off rills (rain only): D8 paths below the river threshold
		{
			double sThr = p.streams > 0 ? thr * 0.14 / p.streams : 1e30, rThr = thr * 0.035; var smk = new byte[NN]; var don = new byte[NN]; var vis = new byte[NN];
			for (int c = 0; c < NN; c++) { if (acc[c] < rThr || isRiv[c] != 0 || lakeId[c] >= 0) continue; int cx = c % N, cy = c / N; if (cx < 2 || cy < 2 || cx > N - 3 || cy > N - 3) continue; smk[c] = 1; }
			for (int c = 0; c < NN; c++) if (smk[c] != 0) { int r = rcv[c]; if (r >= 0 && smk[r] != 0 && don[r] < 255) don[r]++; }
			int pts = 0; var q = new List<float>();
			for (int c0 = 0; c0 < NN && pts < 60000; c0++)
			{
				if (smk[c0] == 0 || don[c0] != 0) continue; q.Clear(); int c = c0, st = 0;
				while (c >= 0 && st++ < 4000) { float ar = acc[c] * cs * cs / 1e6f; q.Add(((c % N) + 0.5f) * cs); q.Add(((c / N) + 0.5f) * cs); q.Add(acc[c] >= sThr ? ar : -ar); if (smk[c] == 0 || vis[c] != 0) break; vis[c] = 1; c = rcv[c]; }
				if (q.Count >= 9) { T.Streams.Add(q.ToArray()); pts += q.Count / 3; }
			}
			T.Stats["streams"] = T.Streams.Count; T.Stats["stream points"] = pts;
		}
		T.Water = water; T.Shore = shore; T.Acc = acc; T.Emitters = emitters;
		if (real)
		{
			// with the brooks: what gathers the rain of a quarter of a km²
			double brook = 0.25e6 / (cs * cs); var all = new byte[NN]; var sb = new float[NN]; Array.Fill(sUp, 1e9f); for (int k = NN - 1; k >= 0; k--) { int c = order2[k]; if (lakeId[c] >= 0 || acc[c] < brook) continue; all[c] = (byte)(isRiv[c] != 0 ? 1 : 2); sb[c] = Math.Min(isRiv[c] != 0 ? s2[c] : H[c], sUp[c]); int r = rcv[c]; if (r >= 0) sUp[r] = Math.Min(sUp[r], sb[c]); }
			for (int c = 0; c < NN; c++) if (all[c] != 0 && rcv[c] >= 0) { int r = rcv[c]; double low = all[r] != 0 ? sb[r] : lakeId[r] >= 0 ? lakes[lakeId[r]].level : H[r]; fall[c] = (byte)((sb[c] - low) / rdist[c] > 0.3 ? 1 : 0); }
			T.Rivers = new Rivers(T, Rivers.Trace(T, p, all, rcv, acc, sb, widthOf, fall, r => lakeId[r] >= 0 ? lakes[lakeId[r]].level : H[r]), p); T.Rivers.Settle(); T.Stats["river pieces"] = T.Rivers.Segs.Length;
		}
		T.Stats["lakes"] = lakeCount; T.Stats["river cells"] = isRiv.Sum(b => (int)b); T.Stats["fall cells"] = fallCells;
	}
}
