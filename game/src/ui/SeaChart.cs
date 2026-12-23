using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The sea floor your sonar and lamps have seen, on the map (plan step SUB3): slopes in light and shade, by depth, with a line every 10 m. One small
// picture per block of 1 km (16 m a pixel), made when it comes into view and again when more of it was seen; two a frame at most.
public class SeaChart
{
	const int N = 64, Pad = 1; const float Block = Dive.Sq * 16, Px = Block / N; static readonly Dictionary<int, (ImageTexture t, int rev)> have = new(); static Dive of; public static int Made;
	static readonly Color High = new(0.80f, 0.95f, 0.84f), Mid = new(0.30f, 0.70f, 0.72f), Low = new(0.20f, 0.36f, 0.62f), Pit = new(0.24f, 0.18f, 0.42f);
	/// lets go of the pictures (before the engine stops: left to C#, they are freed after it is gone)
	public static void Forget() { foreach (var q in have.Values) q.t?.Dispose(); have.Clear(); of = null; }

	public void Draw(Control on, MapView v, GameWorld w, Vector2 a, Vector2 b)
	{
		var D = w.Dive; if (D == null || D.Seen1.Count == 0) return; if (of != D) { Forget(); of = D; } int made = 0; bool more = false;
		foreach (var (key, rev) in D.SeenRev)
		{
			int i = key % 4096, j = key / 4096; var p = new Vector2(i, j) * Block; if (p.X > b.X || p.Y > b.Y || p.X + Block < a.X || p.Y + Block < a.Y) continue;
			if (!have.TryGetValue(key, out var q) || q.rev != rev) { if (made < 2) { made++; q = (ImageTexture.CreateFromImage(Make(D, w, i, j)), rev); have[key] = q; } else more = true; }
			if (q.t != null) on.DrawTextureRectRegion(q.t, new Rect2(v.ToScreen(p), Vector2.One * Block * v.K), new Rect2(Pad, Pad, N, N));
		}
		if (more) Callable.From(() => { if (GodotObject.IsInstanceValid(on)) on.QueueRedraw(); }).CallDeferred();
	}
	static Image Make(Dive D, GameWorld w, int bi, int bj)
	{
		Made++; int M = N + 2 * Pad; var im = Image.CreateEmpty(M, M, false, Image.Format.Rgba8); float sea = w.Coast.Level; var T = w.T; float X(int k) => bi * Block + (k - Pad + 0.5f) * Px; float Z(int k) => bj * Block + (k - Pad + 0.5f) * Px;
		float H(float x, float z) => T.SampleH(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W)); var row = new float[M + 1, M + 1]; for (int j = 0; j <= M; j++) for (int i = 0; i <= M; i++) row[j, i] = H(X(i), Z(j));
		bool Seen(float x, float z) => x >= 0 && z >= 0 && D.Seen1.Contains((int)(z / Dive.Sq) * 4096 + (int)(x / Dive.Sq));
		for (int j = 0; j < M; j++) for (int i = 0; i < M; i++)
			{
				float x = X(i), z = Z(j), h = row[j, i], d = sea - h; if (d < 1.5f) continue; float s = 0; for (int k = 0; k < 4; k++) if (Seen(x + (k % 2 * 2 - 1) * 20, z + (k / 2 * 2 - 1) * 20)) s += 0.25f; if (s == 0) continue;
				float gx = row[j, i + 1] - h, gz = row[j + 1, i] - h, light = Math.Clamp(1 + (gx + gz) * 0.075f, 0.62f, 1.3f); var c = d < 45 ? High.Lerp(Mid, d / 45) : d < 120 ? Mid.Lerp(Low, (d - 45) / 75) : Low.Lerp(Pit, Math.Clamp((d - 120) / 110, 0, 1));
				if ((int)(d / 10) != (int)((sea - row[j, i + 1]) / 10) || (int)(d / 10) != (int)((sea - row[j + 1, i]) / 10)) light *= 0.84f; im.SetPixel(i, j, new Color(Math.Min(1, c.R * light), Math.Min(1, c.G * light), Math.Min(1, c.B * light), s * 0.92f));
			}
		return im;
	}
}
