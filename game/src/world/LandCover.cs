using System;

namespace Trein;

// What lies on the ground of a big world made in regions, at any point (plan BW4): wetness, sediment, sand of the shores and forest, from the fine ground and the water as they are drawn,
// not from the 64 m cells of the coarse map. The ground's colours (a small map per terrain node), the plants, the grass and the coarse map itself all ask here, so they agree
public sealed class LandCover
{
	readonly Terrain T; readonly WorldParams p; readonly Vegetation veg; readonly Noise n; readonly byte[] far;
	public LandCover(Terrain t, WorldParams wp) { T = t; p = wp; veg = new Vegetation(t, wp); n = new Noise(wp.seed + 6151); far = Far(t); }
	const float Step = 4;   // m per step of `far`
	/// how far every cell of the coarse map lies from the sea (steps of 4 m, 255: a kilometre or more). Two sweeps over the map
	static byte[] Far(Terrain T)
	{
		if (T.Sea is not float sea || T.H == null) return null; int N = T.N; float a = T.cs, b = a * 1.4142f; var d = new float[N * N];
		for (int i = 0; i < d.Length; i++) d[i] = T.H[i] < sea ? 0 : 1e6f;
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int k = j * N + i; float v = d[k]; if (v == 0) continue; if (i > 0) v = Math.Min(v, d[k - 1] + a); if (j > 0) { v = Math.Min(v, d[k - N] + a); if (i > 0) v = Math.Min(v, d[k - N - 1] + b); if (i < N - 1) v = Math.Min(v, d[k - N + 1] + b); } d[k] = v; }
		for (int j = N - 1; j >= 0; j--) for (int i = N - 1; i >= 0; i--) { int k = j * N + i; float v = d[k]; if (v == 0) continue; if (i < N - 1) v = Math.Min(v, d[k + 1] + a); if (j < N - 1) { v = Math.Min(v, d[k + N] + a); if (i > 0) v = Math.Min(v, d[k + N - 1] + b); if (i < N - 1) v = Math.Min(v, d[k + N + 1] + b); } d[k] = v; }
		var o = new byte[N * N]; for (int i = 0; i < o.Length; i++) o[i] = (byte)Math.Min(255, d[i] / Step); return o;
	}
	/// how far the sea is (m, to a kilometre), without the edges of the coarse map's cells
	public float SeaFar(float x, float z) { if (far == null) return 1020; var (a, b) = Bent(x, z); return Spline(far, 1, 0, a, b) * Step; }
	(float, float) Bent(float x, float z) => (x + 34 * (float)n.At(x / 95 + 40, z / 95) + 9 * (float)n.At(x / 27, z / 27 + 80), z + 34 * (float)n.At(x / 95, z / 95 + 40) + 9 * (float)n.At(x / 27 + 80, z / 27));
	static float Sm(float t) { t = Math.Clamp(t, 0, 1); return t * t * (3 - 2 * t); }

	/// how sandy the shore is, 0..1. blur: the distance between the points asked for (a narrow band seen from afar is wider and fainter)
	public float Shore(float x, float z, float h, float blur = 0) => Shore(x, z, h, blur, T.Rivers?.InLake(x, z, out _) ?? -1);
	float Shore(float x, float z, float h, float blur, float q)
	{
		float o = 0; void Band(float d, float w) { if (d < w + blur) o = Math.Max(o, (d <= 0 ? 1 : 1 - Sm((d - w * 0.4f) / (w * 0.6f + blur))) * (w / (w + blur * 0.5f))); }
		float v = 0.5f + 0.5f * (float)n.At(x / 170, z / 170);   // (sand here, grass down to the water there)
		if (q > -0.42f) Band(-q * 90, 4 + 20 * v); else if (T.Rivers != null && T.Rivers.Nearest(x, z, out float e, out _, out _, out _, 1)) Band(e, 2 + 22 * v);
		// the sea's sand: always right at the water; above it only as far as the beach goes (30 to 140 m, now wide, now narrow), not over every plain that lies low
		if (T.Sea is float sea && h < sea + 3.6f)
		{
			float wide = 30 + 110 * Sm(0.5f + 0.9f * (float)n.At(x / 420 + 7, z / 420)) + 14 * (float)n.At(x / 38, z / 38 + 7), edge = 0.35f * wide + 12 + blur, up = 1 - Sm((h - sea - 1.2f - 0.5f * (float)n.At(x / 30 + 3, z / 30)) / 2.4f),
				off = SeaFar(x, z);
			o = Math.Max(o, Math.Max((1 - Sm((h - sea - 0.15f) / 0.7f)) * (h < sea ? 1 : 1 - Sm((off - 130 - wide) / 90)), up * (1 - Sm((off - wide) / edge))));
		}
		return o;
	}
	/// the ground at a point of height h: wetness, sediment and shore (0..1), and how deep it lies under a river or lake (m; 0 on dry land)
	public (float wet, float sed, float shore, float depth) Soil(float x, float z, float h, float blur = 0)
	{
		float q = -1, depth = 0, near = 99; var R = T.Rivers;
		if (R != null) { q = R.InLake(x, z, out _); var w = R.At(x, z); if (w.presence > 0) depth = Math.Max(0, w.surface - h); near = q > -0.42f ? -q * 90 : 99; if (R.Nearest(x, z, out float e, out _, out _, out _)) near = Math.Min(near, e); }
		// the coarse maps, read through a gentle twist: no edge follows their cells
		var (a, b) = Bent(x, z); float wet = Read(a, b, 0), sed = Read(a, b, 1);
		return (Math.Max(wet, 1 - Sm(near / (26 + blur))), sed, Shore(x, z, h, blur, q), depth);
	}
	float Read(float x, float z, int c) => T.Data == null ? 0 : Spline(T.Data, 4, c, x, z) / 255;
	/// a coarse map read as a smooth surface (cubic B-spline over 4 x 4 cells): its lines of equal value are round, never square
	float Spline(byte[] d, int step, int c, float x, float z)
	{
		int N = T.N; float fx = Math.Clamp(x / T.cs - 0.5f, 0, N - 1.001f), fz = Math.Clamp(z / T.cs - 0.5f, 0, N - 1.001f); int i = (int)fx, j = (int)fz; fx -= i; fz -= j; Span<float> u = stackalloc float[4], v = stackalloc float[4]; W(fx, u); W(fz, v); float s = 0;
		for (int b = 0; b < 4; b++) { int row = Math.Clamp(j + b - 1, 0, N - 1) * N; for (int a = 0; a < 4; a++) s += v[b] * u[a] * d[(row + Math.Clamp(i + a - 1, 0, N - 1)) * step + c]; }
		return s;
		static void W(float t, Span<float> w) { float q = 1 - t; w[0] = q * q * q / 6; w[1] = (3 * t * t * t - 6 * t * t + 4) / 6; w[2] = (3 * q * q * q - 6 * q * q + 4) / 6; w[3] = t * t * t / 6; }
	}
	/// how dense the forest is (as the coarse map has it, WorldGen.GenVegetation)
	public float Forest(float x, float z, float h, float slopeDeg, float wet, float shore, float depth) => depth > 0 || T.Sea is float s && h < s + 1.2f ? 0 : (float)Math.Clamp(veg.Chance(x, z, h / p.maxHeight, slopeDeg, wet, shore) * 1.15, 0, 1);

	/// a terrain node's own map of n × n points: wetness (to a half; above it the depth of the water, 12 m to the full), sediment, shore, forest. h: its heights, step sp
	public byte[] Map(float x0, float z0, float sp, int m, float[] h)
	{
		var o = new byte[m * m * 4];
		for (int b = 0; b < m; b++) for (int a = 0; a < m; a++)
			{
				int k = b * m + a, l = a > 0 ? k - 1 : k, r = a < m - 1 ? k + 1 : k, u = b > 0 ? k - m : k, d = b < m - 1 ? k + m : k; float x = x0 + a * sp, z = z0 + b * sp, gx = (h[r] - h[l]) / ((r - l) * sp), gz = (h[d] - h[u]) / ((d - u) / m * sp);
				var s = Soil(x, z, h[k], sp > 5 ? sp : 0); float f = Forest(x, z, h[k], MathF.Atan(MathF.Sqrt(gx * gx + gz * gz)) * 57.3f, s.wet, s.shore, s.depth);
				o[k * 4] = (byte)((s.depth > 0 ? 0.5f + Math.Min(0.5f, s.depth / 24) : s.wet * 0.5f) * 255); o[k * 4 + 1] = (byte)(s.sed * 255); o[k * 4 + 2] = (byte)(s.shore * 255); o[k * 4 + 3] = (byte)(f * 255);
			}
		return o;
	}
}
