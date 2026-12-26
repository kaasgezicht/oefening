using System;
using System.Collections.Generic;

namespace Trein;

// Beaches: every sea shore gets a slope through the waterline. Ground that lies within centimetres of the sea's level over a wide area
// drew the grid's cells as the waterline, and a small wave wet or dried all of it at once. Here the land near the shore is raised and
// the sea floor lowered to a beach profile (never the other way: cliffs and deep water stay), measured from a smoothed coastline.
// The profile leaves room for tides: +-0.6 m moves the waterline about 10 m. WorldParams.shoreGen: null in saves from before it.
public static partial class WorldGen
{
	public const float BeachUp = 0.06f, BeachTop = 1.4f, BeachDown = 0.07f, BeachDeep = 2.5f;   // slopes and where the profile ends (m above / below the sea)
	public static int ShapeBeaches(Terrain T)
	{
		if (T.Sea is not float sea) return 0; int N = T.N, NN = N * N; float cs = T.cs; var H = T.H;
		// the open sea: what is under its level and connected to the map's edge; small pools beside it count as land, tiny low specks as sea
		var cls = new sbyte[NN]; var st = new Stack<int>(); var cells = new List<int>();
		for (int i = 0; i < N; i++) foreach (int k in new[] { i, (N - 1) * N + i, i * N, i * N + N - 1 }) if (cls[k] == 0) { cls[k] = -1; st.Push(k); }
		void Spread(Func<int, bool> ok, sbyte c) { while (st.Count > 0) { int k = st.Pop(), i = k % N, j = k / N; cells.Add(k); void Q(int q) { if (cls[q] == 0 && ok(q)) { cls[q] = c; st.Push(q); } } if (i > 0) Q(k - 1); if (i < N - 1) Q(k + 1); if (j > 0) Q(k - N); if (j < N - 1) Q(k + N); } }
		Spread(q => H[q] < sea, -1); int small = Math.Max(4, (int)(4000 / (cs * cs)));
		for (int k0 = 0; k0 < NN; k0++)
		{
			if (cls[k0] != 0) continue; bool low = H[k0] < sea; cells.Clear(); cls[k0] = 1; st.Push(k0); Spread(q => H[q] < sea == low, 1);
			if (low) { if (cells.Count > small) foreach (int k in cells) cls[k] = 2; }   // a real basin inland: a lake, left alone
			else if (cells.Count <= Math.Max(2, small / 6)) { float top = 0; foreach (int k in cells) top = Math.Max(top, H[k] - sea); if (top < BeachTop) foreach (int k in cells) cls[k] = -1; }
		}
		// signed distance to the coastline (m, + on land), exact in the cells beside it, then smoothed over a few cells
		var D = new float[NN]; Array.Fill(D, 1e9f);
		for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++)
			{
				int k = j * N + i; float a = Math.Abs(H[k] - sea);
				foreach (int q in new[] { k - 1, k + 1, k - N, k + N }) if (cls[q] < 0 != cls[k] < 0) { float b = Math.Abs(H[q] - sea); D[k] = Math.Min(D[k], cs * Math.Clamp(a / Math.Max(a + b, 1e-3f), 0.1f, 0.9f)); }
			}
		Chamfer(D, N, cs, cs * 1.4142f); float far = Math.Max(120, cs * 6);
		for (int k = 0; k < NN; k++) D[k] = Math.Min(D[k], far) * (cls[k] < 0 ? -1 : 1);
		var tmp = new float[NN];
		for (int pass = 0; pass < (cs <= 16 ? 3 : 1); pass++)
		{
			Jobs.For(N, j => { for (int i = 0; i < N; i++) { int k = j * N + i; tmp[k] = (D[j * N + Math.Max(0, i - 1)] + 2 * D[k] + D[j * N + Math.Min(N - 1, i + 1)]) * 0.25f; } });
			Jobs.For(N, j => { for (int i = 0; i < N; i++) { int k = j * N + i; D[k] = (tmp[Math.Max(0, j - 1) * N + i] + 2 * tmp[k] + tmp[Math.Min(N - 1, j + 1) * N + i]) * 0.25f; } });
		}
		int n = 0;
		for (int j = 1; j < N - 1; j++) for (int i = 1; i < N - 1; i++)
			{
				int k = j * N + i; if (cls[k] == 2) continue; float d = D[k], h = H[k] - sea, w;
				if (d > 0) { w = Math.Min(BeachTop, BeachUp * d); if (h >= w || h < -3) continue; }
				else { w = Math.Max(-BeachDeep, BeachDown * d); if (h <= w || h > 3) continue; }
				H[k] = sea + w; n++;
			}
		return n;
	}

	/// how open the sea lies round every cell of the coarse map: the share of sea within some 450 m, more than a half on a cape, less in a bay
	public static float[] OpenSea(Terrain T)
	{
		int N = T.N; float sea = T.Sea ?? -1e9f; var a = new float[N * N]; var b = new float[N * N]; for (int k = 0; k < a.Length; k++) a[k] = T.H[k] < sea ? 1 : 0;
		foreach (float m in new[] { 260f, 200 }) { int r = Math.Max(1, (int)MathF.Round(m / T.cs)); foreach (int st in new[] { 1, N }) { Jobs.For(N, l => { int q = st == 1 ? l * N : l; double sum = 0; int c = 0; for (int i = 0; i < r; i++) { sum += a[q + i * st]; c++; } for (int i = 0; i < N; i++) { if (i + r < N) { sum += a[q + (i + r) * st]; c++; } if (i - r - 1 >= 0) { sum -= a[q + (i - r - 1) * st]; c--; } b[q + i * st] = (float)(sum / c); } }); (a, b) = (b, a); } }
		return a;
	}
	/// the last hand on the coast, against the waterline as it lies after rain and rivers: the land of a cape ends in a cliff, a bay gets a wide beach, narrow water an even bed.
	/// h: n × n cells of c metres, the first middle at (x0, z0). Nothing looks further than 160 m, so regions agree at their edges
	public static void Coastline(Terrain T, LandFn fn, float[] h, int n, float c, float x0, float z0, bool wide)
	{
		if (T?.Sea is not float sea || T.Open == null) return; bool any = false, land = false; for (int k = 0; k < h.Length && !(any && land); k++) if (h[k] < sea) any = true; else land = true; if (!any || !land) return;
		bool Rim(float x, float z) => Math.Min(Math.Min(x, z), Math.Min(T.W - x, T.W - z)) < 100;   // (the last cells of the world are no land)
		var D = new float[n * n]; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) D[j * n + i] = h[j * n + i] < sea || Rim(x0 + i * c, z0 + j * c) ? 0 : 1e9f;
		// a puddle under the level of the sea, all in land, is no coast
		{ var seen = new bool[n * n]; var st = new Stack<int>(); var cells = new List<int>(); int most = (int)(30000 / (c * c)); for (int k0 = 0; k0 < D.Length; k0++) { if (seen[k0] || D[k0] > 0) continue; bool edge = false; cells.Clear(); seen[k0] = true; st.Push(k0); while (st.Count > 0) { int k = st.Pop(), i = k % n, j = k / n; cells.Add(k); if (i == 0 || j == 0 || i == n - 1 || j == n - 1) { edge = true; continue; } foreach (int q in new[] { k - 1, k + 1, k - n, k + n }) if (!seen[q] && D[q] == 0) { seen[q] = true; st.Push(q); } } if (!edge && cells.Count <= most) foreach (int k in cells) { D[k] = 1e9f; h[k] = sea + 0.3f; } } }
		var E = new float[n * n]; for (int k = 0; k < E.Length; k++) E[k] = D[k] == 0 ? 1e9f : 0; Chamfer(D, n, c, c * 1.4142f); Chamfer(E, n, c, c * 1.4142f);
		void Row(int j)
		{
			for (int i = 0; i < n; i++)
			{
				int k = j * n + i; float x = x0 + i * c, z = z0 + j * c;
				if (Rim(x, z)) continue; if (D[k] == 0) { float e = E[k]; if (e < 160) h[k] = Math.Max(h[k], sea - 1.5f - 0.06f * e - 60 * (float)Smooth(110, 160, e)); continue; }
				float open = T.Bicubic(T.Open, x, z), cape = (float)Smooth(0.46, 0.62, open), bay = (float)Smooth(0.45, 0.33, open), d = D[k] - c / 2;
				if (bay > 0 && d < 150) h[k] += (Math.Min(h[k], sea + 0.25f + 0.035f * d) - h[k]) * bay * (1 - (float)Smooth(70, 150, d));
				if (cape > 0) h[k] += cape * (float)fn.Cliff(x, z) * (float)Smooth(-4, 22, d);
			}
		}
		if (wide) Jobs.For(n, Row); else for (int j = 0; j < n; j++) Row(j);
	}

	/// near land the sea is no deeper than its distance to the shore allows: a narrow inlet has an even bed, not a row of holes (big worlds made in regions)
	public static void EvenInlets(Terrain T)
	{
		if (T.Sea is not float sea) return; int N = T.N; var D = new float[N * N]; for (int k = 0; k < D.Length; k++) D[k] = T.H[k] >= sea && Math.Min(Math.Min(k % N, k / N), Math.Min(N - 1 - k % N, N - 1 - k / N)) * T.cs > 100 ? 0 : 1e9f; Chamfer(D, N, T.cs, T.cs * 1.4142f);
		for (int k = 0; k < D.Length; k++) if (D[k] > 0 && D[k] < 500) T.H[k] = Math.Max(T.H[k], sea - 1.5f - 0.06f * D[k]);
	}

	/// how much of the coastline lies on nearly level ground: the share of its cells with less than 2.5 % slope
	public static float FlatCoast(Terrain T)
	{
		if (T.Sea is not float sea) return 0; int N = T.N, all = 0, flat = 0; var H = T.H;
		for (int j = 2; j < N - 2; j++) for (int i = 2; i < N - 2; i++)
			{
				int k = j * N + i; if (H[k] < sea || !(H[k - 1] < sea || H[k + 1] < sea || H[k - N] < sea || H[k + N] < sea)) continue; all++;
				float gx = (H[k + 1] - H[k - 1]) / (2 * T.cs), gz = (H[k + N] - H[k - N]) / (2 * T.cs); if (gx * gx + gz * gz < 0.025f * 0.025f) flat++;
			}
		return flat / (float)Math.Max(1, all);
	}
}
