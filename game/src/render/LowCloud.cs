using Godot;
using System;

namespace Trein;

// Clouds that follow the land (plan step 13K): a coarse map round the camera of where low cloud hangs and how high, made on a worker. Air that has to climb over a hill cools: above the height
// where that makes cloud it hangs round the peak, goes over the ridge with the wind and sinks and dissolves behind it. In a damp dawn or after rain cloud lies in the valleys.
// The clouds' shader draws it (low_map): per place how much, from which height, to which height, and the ground.
public static class LowCloud
{
	public const int N = 128, Pad = 28; public const float Cell = 125, Span = N * Cell; const int G = N + 2 * Pad;
	/// the ground (above the sea) on the map and a border round it, a little smoothed
	public static float[] Ground(float x0, float z0, Func<float, float, float> height)
	{
		var h = new float[G * G]; for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) h[j * G + i] = Math.Max(0, height(x0 + (i - Pad + 0.5f) * Cell, z0 + (j - Pad + 0.5f) * Cell)); return Blur(h, 1);
	}
	static float[] Blur(float[] f, int r)
	{
		var a = new float[f.Length]; var b = new float[f.Length]; for (int j = 0; j < G; j++) { float s = 0; for (int i = -r; i <= r; i++) s += f[j * G + Math.Clamp(i, 0, G - 1)]; for (int i = 0; i < G; i++) { a[j * G + i] = s / (2 * r + 1); s += f[j * G + Math.Min(i + r + 1, G - 1)] - f[j * G + Math.Max(i - r, 0)]; } }
		for (int i = 0; i < G; i++) { float s = 0; for (int j = -r; j <= r; j++) s += a[Math.Clamp(j, 0, G - 1) * G + i]; for (int j = 0; j < G; j++) { b[j * G + i] = s / (2 * r + 1); s += a[Math.Min(j + r + 1, G - 1) * G + i] - a[Math.Max(j - r, 0) * G + i]; } } return b;
	}
	static float At(float[] f, float i, float j) { i = Math.Clamp(i, 0, G - 1.001f); j = Math.Clamp(j, 0, G - 1.001f); int a = (int)i, b = (int)j; float s = i - a, t = j - b; int q = b * G + a; return (f[q] * (1 - s) + f[q + 1] * s) * (1 - t) + (f[q + G] * (1 - s) + f[q + G + 1] * s) * t; }
	static float Sm(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
	/// peak: the highest ground of the world; low: how low the clouds hang in the weather at a place (Weather.State.Low, 0..0.7); damp: cloud in the valleys, 0..1
	public static (float[] map, float top, float most) Make(float[] h, Vector2 wind, float peak, Func<int, int, float> low, float damp)
	{
		var m = new float[N * N * 4]; var w = wind.Normalized(); var wide = damp > 0.01f ? Blur(Blur(h, 7), 7) : null; float topAll = 0, most = 0;
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
		{
			int gi = i + Pad, gj = j + Pad; float g = h[gj * G + gi], z = g, L = low(i, j); for (int k = 1; k <= 26; k++) z = Math.Max(z, At(h, gi - w.X * k, gj - w.Y * k) - k * Cell * 0.25f);   // (the height of the air here: it comes over the ridge and sinks slowly)
			float line = peak * (0.8f - 0.5f * Sm(0.02f, 0.45f, L)), a = peak < 120 ? 0 : Sm(line - 20, line + 0.1f * peak, z) * Sm(0.01f, 0.07f, L), from = z - 120, to = z + 70 + 150 * a;
			if (wide != null) { float deep = wide[gj * G + gi] - g, v = damp * Sm(22, 80, deep); if (v > a) { a = v; from = g + 15; to = Math.Min(wide[gj * G + gi] - deep * 0.35f, g + 240) + 25; } }
			float edge = Math.Min(Math.Min(i, N - 1 - i), Math.Min(j, N - 1 - j)) / 10f; a *= Sm(0, 1, edge); int q = (j * N + i) * 4; m[q] = a; m[q + 1] = from; m[q + 2] = to; m[q + 3] = g; if (a > 0.02f) topAll = Math.Max(topAll, to); most = Math.Max(most, a);
		}
		return (m, topAll, most);
	}
}
