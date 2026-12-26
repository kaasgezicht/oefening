using Godot;
using System;
using System.Linq;

namespace Trein;

// The land of the map (plan step I4), drawn once per world from the coarse maps the generator left in memory: relief with light from the
// north-west, height lines, woods, sand, rock and snow, lakes, rivers and the sea by its depth, an ink line along every shore. One pixel a
// cell (at most 2048 across). Runs on a worker; the texture is made on the main thread.
public static class MapImage
{
	public static readonly Color Deep = new(0.24f, 0.45f, 0.62f), Shallow = new(0.6f, 0.82f, 0.86f), River = new(0.4f, 0.66f, 0.8f), Abyss = new(0.12f, 0.24f, 0.42f);
	static readonly Color Sand = new(0.93f, 0.87f, 0.68f), Low = new(0.72f, 0.83f, 0.52f), Mid = new(0.62f, 0.72f, 0.44f), Rock = new(0.72f, 0.67f, 0.58f), Snow = new(0.97f, 0.97f, 0.98f), Wood = new(0.4f, 0.6f, 0.36f), Ink = new(0.2f, 0.3f, 0.36f);
	/// height lines: about ten from the lowest to the highest ground
	public static float LineStep(float range) { foreach (float s in new[] { 5f, 10, 20, 25, 50, 100, 200 }) if (range / s <= 12) return s; return 400; }

	public static Image Make(Terrain T)
	{
		int n = T.N; var H = T.H; float sea = T.Sea ?? -1e9f, top = -1e9f, low = 1e9f; foreach (float h in H) { if (h > top) top = h; if (h < low) low = h; }
		float baseH = Math.Max(sea, low), range = Math.Max(1, top - baseH), step = LineStep(range); var px = new byte[n * n * 4];
		var wetR = T.Rivers == null ? null : new bool[n * n]; if (wetR != null) Jobs.For(n, j => { for (int i = 0; i < n; i++) { float x = (i + 0.5f) * T.cs, z = (j + 0.5f) * T.cs; int k = j * n + i; wetR[k] = H[k] < sea || T.Rivers.InLake(x, z, out _) > 0 || T.Rivers.Nearest(x, z, out float e, out _, out _, out _, 1) && e < T.cs * 0.3f; } });   // (as they are drawn, not the coarse cells)
		bool Wet(int k) => wetR != null ? wetR[k] : T.Water != null ? T.Water[k * 4 + 3] > 0 : H[k] < sea;
		Jobs.For(n, j0 =>
		{
			int j = Math.Clamp(j0, 3, n - 4);   // (the generator leaves odd cells along the world's edge)
			for (int i0 = 0; i0 < n; i0++)
			{
				int o = (j0 * n + i0) * 4, i = Math.Clamp(i0, 3, n - 4), k = j * n + i, l = j * n + Math.Max(i - 1, 0), r = j * n + Math.Min(i + 1, n - 1), u = Math.Max(j - 1, 0) * n + i, d = Math.Min(j + 1, n - 1) * n + i; float h = H[k]; Color c; bool wet = Wet(k) || h < sea;
				if (wet)
				{
					bool salt = h < sea && (T.Water == null || T.Water[k * 4 + 3] <= 0 || MathF.Abs(T.Water[k * 4] - sea) < 0.6f);
					c = salt ? Shallow.Lerp(Deep, MathF.Sqrt(Math.Clamp((sea - h) / 45, 0, 1))).Lerp(Abyss, Math.Clamp((sea - h - 45) / 190, 0, 1)) : River;
				}
				else
				{
					float t = (h - baseH) / range; c = t < 0.4f ? Low.Lerp(Mid, t / 0.4f) : t < 0.7f ? Mid.Lerp(Rock, (t - 0.4f) / 0.3f) : Rock.Lerp(Snow, Math.Clamp((t - 0.7f) / 0.15f, 0, 1));
					if (T.Mm != null) c = c.Lerp(Rock, Math.Clamp(T.Mm[k] - 0.55f, 0, 0.4f)); if (T.Data != null) c = c.Lerp(Wood, T.Data[k * 4 + 3] / 255f * 0.75f);
					if (T.Sea != null && h < sea + 2.5f) c = c.Lerp(Sand, 1 - Math.Clamp((h - sea) / 2.5f, 0, 1));
					float sh = Math.Clamp(1 - ((H[r] - H[l]) + (H[d] - H[u])) / (4 * T.cs) * 0.9f, 0.74f, 1.13f); c = new Color(c.R * sh, c.G * sh, c.B * sh);
					int a = (int)MathF.Floor((h - baseH) / step); if (a != (int)MathF.Floor((H[r] - baseH) / step) || a != (int)MathF.Floor((H[d] - baseH) / step)) c = c.Darkened(0.13f);
					if (Wet(l) || Wet(r) || Wet(u) || Wet(d)) c = c.Lerp(Ink, 0.45f);
				}
				px[o] = (byte)Math.Clamp(c.R * 255, 0, 255); px[o + 1] = (byte)Math.Clamp(c.G * 255, 0, 255); px[o + 2] = (byte)Math.Clamp(c.B * 255, 0, 255); px[o + 3] = 255;
			}
		});
		var img = Image.CreateFromData(n, n, false, Image.Format.Rgba8, px); img.GenerateMipmaps(); return img;
	}
}
