using System;

namespace Trein;

// The web version's seeded random numbers (mulberry32) and 2D simplex noise, number for number.
public sealed class Rng
{
	uint a;
	public Rng(long seed) { a = unchecked((uint)(int)seed); }
	public double Next()
	{
		unchecked
		{
			a += 0x6D2B79F5;
			uint t = (a ^ (a >> 15)) * (1 | a);
			t = (t + ((t ^ (t >> 7)) * (61 | t))) ^ t;
			return (t ^ (t >> 14)) / 4294967296.0;
		}
	}
	public float F() => (float)Next();
}

public sealed class Noise
{
	readonly byte[] perm = new byte[512];
	static readonly double[] GX = new double[8], GY = new double[8];
	static readonly double F2 = 0.5 * (Math.Sqrt(3) - 1), G2 = (3 - Math.Sqrt(3)) / 6;
	static Noise() { for (int i = 0; i < 8; i++) { GX[i] = Math.Cos(i * Math.PI / 4 + 0.3927); GY[i] = Math.Sin(i * Math.PI / 4 + 0.3927); } }

	public Noise(long seed)
	{
		var rnd = new Rng(seed * 7919 + 13); var p = new byte[256];
		for (int i = 0; i < 256; i++) p[i] = (byte)i;
		for (int i = 255; i > 0; i--) { int j = (int)(rnd.Next() * (i + 1)); (p[i], p[j]) = (p[j], p[i]); }
		for (int i = 0; i < 512; i++) perm[i] = p[i & 255];
	}

	public double this[double x, double y] => At(x, y);

	public double At(double x, double y)
	{
		double s = (x + y) * F2; int i = (int)Math.Floor(x + s), j = (int)Math.Floor(y + s); double t = (i + j) * G2;
		double x0 = x - (i - t), y0 = y - (j - t); int i1, j1; if (x0 > y0) { i1 = 1; j1 = 0; } else { i1 = 0; j1 = 1; }
		double x1 = x0 - i1 + G2, y1 = y0 - j1 + G2, x2 = x0 - 1 + 2 * G2, y2 = y0 - 1 + 2 * G2; int ii = i & 255, jj = j & 255;
		double n = 0, q;
		q = 0.5 - x0 * x0 - y0 * y0; if (q > 0) { int g = perm[ii + perm[jj]] & 7; q *= q; n += q * q * (GX[g] * x0 + GY[g] * y0); }
		q = 0.5 - x1 * x1 - y1 * y1; if (q > 0) { int g = perm[ii + i1 + perm[jj + j1]] & 7; q *= q; n += q * q * (GX[g] * x1 + GY[g] * y1); }
		q = 0.5 - x2 * x2 - y2 * y2; if (q > 0) { int g = perm[ii + 1 + perm[jj + 1]] & 7; q *= q; n += q * q * (GX[g] * x2 + GY[g] * y2); }
		return n * 99.2;
	}

	public double Fbm(double x, double y, int oct, double gain, double lac)
	{
		double s = 0, a = 1, f = 1, norm = 0;
		for (int i = 0; i < oct; i++) { s += a * At(x * f, y * f); norm += a; a *= gain; f *= lac; }
		return s / norm;
	}

	public double Ridged(double x, double y, int oct, double gain, double lac)
	{
		double s = 0, a = 1, f = 1, prev = 1, norm = 0;
		for (int i = 0; i < oct; i++) { double v = 1 - Math.Abs(At(x * f, y * f)); v *= v; s += v * a * prev; norm += a; prev = M.Clamp(v * 1.6, 0, 1); a *= gain; f *= lac; }
		return s / norm;
	}
}

public static class M
{
	public static double Clamp(double x, double a, double b) => x < a ? a : x > b ? b : x;
	public static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
	public static int Clamp(int x, int a, int b) => x < a ? a : x > b ? b : x;
	public static double Lerp(double a, double b, double t) => a + (b - a) * t;
	public static double Smooth(double a, double b, double x) { double t = Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
	public static double Hypot(double a, double b) => Math.Sqrt(a * a + b * b);
	/// the web version's position hash (fract(sin(...)·43758.5453))
	public static double Hash(double x, double z, double s) { double v = Math.Sin(x * 12.9898 + z * 78.233 + s * 37.719) * 43758.5453; return v - Math.Floor(v); }
}
