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
