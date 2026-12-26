using Godot;
using System;
using System.Linq;

namespace Trein;

// Weather that travels (plan step 13J): highs, fronts, showers and storms drift over the world with the wind, so it can rain there and be dry here, and you see it coming.
// No simulation: the weather at a place and time is a sum from the seed (two layers of noise carried by the wind, steep at their front side), so the same seed and time always give the same
// weather and a saved game only keeps its time. How much falls: the noise is turned into ranks, and each season's shares of clear, fair … storm are those of the "Changing" weather
// (counted once from its own rules), so fields and fires keep their balance. Hills lift the air: more cloud and rain on the side the wind comes from, less behind.
public sealed class WeatherMap
{
	public static readonly string[] Ladder = { "clear", "mist", "fair", "cloudy", "overcast", "snow", "rain", "storm" }; static readonly Weather.State[] LS = Ladder.Select(n => Weather.WX[n]).ToArray();
	const int N = 256, HN = 64; const float L = 72000, LB = 40000, Steep = 2300, SteepB = 1100, Second = 1.15f; readonly float[] a, b; readonly float[] cdf = new float[257], lift = new float[HN * HN]; readonly float W;
	public readonly Vector2 Wind; readonly Vector2 dir;   // m/s, the way everything drifts
	static float[][] shares;   // per season, per rung
	public WeatherMap(int seed, Vector2 wind, float world, Func<float, float, float> height)
	{
		W = world; Wind = wind; dir = wind.Normalized(); a = Layer(seed * 3 + 101, 0.021f, 2); b = Layer(seed * 3 + 202, 0.032f, 1); shares ??= Weather.Shares(Ladder);
		var v = new float[60000]; var r = new Rng(77); for (int i = 0; i < v.Length; i++) v[i] = Raw(new Vector2((float)r.Next() * L * 5, (float)r.Next() * L * 7), (float)r.Next() * 1e5f); Array.Sort(v); int k = 0; for (int i = 0; i <= 256; i++) { while (k < v.Length && v[k] < i / 256f) k++; cdf[i] = k / (float)v.Length; }
		if (height != null) for (int j = 0; j < HN; j++) for (int i = 0; i < HN; i++) { var p = new Vector2(i + 0.5f, j + 0.5f) * W / HN; float H(Vector2 q) => q.X < 0 || q.Y < 0 || q.X > W || q.Y > W ? 0 : Math.Max(0, height(q.X, q.Y)); lift[j * HN + i] = Math.Clamp((H(p + dir * 700) + H(p + dir * 1400) - H(p - dir * 700) - H(p - dir * 1400)) / 900, -1, 1) * 0.13f; }
	}
	static float[] Layer(int seed, float freq, int oct)
	{
		var im = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = freq, FractalType = FastNoiseLite.FractalTypeEnum.Fbm, FractalOctaves = oct, Seed = seed }.GetSeamlessImage(N, N); im.Convert(Image.Format.L8); var d = im.GetData();
		var o = Enumerable.Range(0, d.Length).ToArray(); var key = d.Select((x, i) => x * 65536 + i).ToArray(); Array.Sort(key, o); var f = new float[d.Length]; for (int i = 0; i < o.Length; i++) f[o[i]] = i / (float)(o.Length - 1);
		for (int pass = 0; pass < 12; pass++) { var g = (float[])f.Clone(); for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) f[j * N + i] = (g[j * N + i] * 2 + g[j * N + (i + 1) % N] + g[j * N + (i + N - 1) % N] + g[(j + 1) % N * N + i] + g[(j + N - 1) % N * N + i]) / 6; } return f;
	}
	static float At(float[] f, int n, float u, float v, bool wrap = true) { u = u * n - 0.5f; v = v * n - 0.5f; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); float s = u - i, t = v - j; int I(int q) => wrap ? (q % n + n) % n : Math.Clamp(q, 0, n - 1); int i0 = I(i), i1 = I(i + 1), j0 = I(j) * n, j1 = I(j + 1) * n; return (f[j0 + i0] * (1 - s) + f[j0 + i1] * s) * (1 - t) + (f[j1 + i0] * (1 - s) + f[j1 + i1] * s) * t; }
	float Raw(Vector2 p, double t)
	{
		double x = p.X - Wind.X * t, z = p.Y - Wind.Y * t, x2 = p.X - Wind.X * Second * t, z2 = p.Y - Wind.Y * Second * t; float u = (float)(x / L % 1), v = (float)(z / L % 1), s = At(a, N, u, v) * Steep / L;   // (what is bad runs ahead: a steep front, a long tail)
		float ub = (float)(x2 / LB % 1), vb = (float)(z2 / LB % 1), sb = At(b, N, ub, vb) * SteepB / LB;
		return At(a, N, u - dir.X * s, v - dir.Y * s) * 0.76f + At(b, N, ub - dir.X * sb, vb - dir.Y * sb) * 0.24f;
	}
	/// how bad the weather is at a place, 0 (the best of the year) to 1 (the worst)
	public float Rank(float x, float z, double t)
	{
		float q = Math.Clamp(Raw(new Vector2(x, z), t), 0, 1) * 256; int i = Math.Min(255, (int)q); q = cdf[i] + (cdf[i + 1] - cdf[i]) * (q - i); if (x > 0 && z > 0 && x < W && z < W) q += At(lift, HN, x / W, z / W, false) * MathF.Min(1, 6 * q * (1 - q)); return Math.Clamp(q, 0, 1);
	}
	/// the weather at a place (written into st); returns the name of what it mostly is. day: 0 at night and in the morning, when there can be mist, 1 by day
	public string Get(float x, float z, double t, float[] season, float day, Weather.State st)
	{
		float r = Rank(x, z, t), sum = 0; Span<float> sh = stackalloc float[8]; for (int i = 0; i < 8; i++) { for (int s = 0; s < 4; s++) sh[i] += shares[s][i] * season[s]; sum += sh[i]; }
		float at = 0; int k = 0; while (k < 7 && (sh[k] <= 0 || r > at + sh[k] / sum)) { at += sh[k] / sum; k++; } while (k > 0 && sh[k] <= 0) k--; float w = sh[k] / sum, u = Math.Clamp((r - at) / Math.Max(w, 1e-5f), 0, 1);
		int lo = k - 1; while (lo >= 0 && sh[lo] <= 0) lo--; int hi = k + 1; while (hi < 8 && sh[hi] <= 0) hi++; int o = -1; float m = 0; float El = lo >= 0 ? 0.35f * Math.Min(1, sh[lo] / sh[k]) : 0, Eh = hi < 8 ? 0.35f * Math.Min(1, sh[hi] / sh[k]) : 0;   // (the outer parts of a stretch go over into the next one, as much on both sides of the border)
		if (u < El) { o = lo; m = 0.5f * (1 - Ease(u / El)); } else if (u > 1 - Eh) { o = hi; m = 0.5f * (1 - Ease((1 - u) / Eh)); }
		st.Set(LS[k], o < 0 ? LS[k] : LS[o], m); st.Mist *= Ladder[k] == "mist" || o == 1 ? 1 - 0.8f * day : 1; return k == 1 && day > 0.5f ? "fair" : Ladder[k];
	}
	static float Ease(float x) => x * x * (3 - 2 * x);
	/// the weather's time at which a new game begins: dry and bright at that place for a while
	public double Begin(float x, float z, float[] season) { for (double t = 1000; t < 60000; t += 60) { bool ok = true; for (int i = 0; i <= 5 && ok; i++) ok = Rank(x, z, t + i * 60) is > 0.12f and < 0.42f; if (ok) return t; } return 1000; }
}
