using Godot;
using System;
using System.Threading.Tasks;

namespace Trein;

// The realistic clouds in numbers: the same sums as shaders/clouds_real.gdshaderinc (keep them alike), for the shadows on the ground and the self-test.
// The 3D noise is made once per run, on workers: r = soft noise pushed apart by billows, g = billows of three sizes (both as ranks: evenly spread from 0 to 1).
public sealed class CloudShape
{
	public const int N = 64; public const float Most = 2500; static Task making; static byte[] tex; static ImageTexture3D tex3; public static bool Ready => making?.IsCompletedSuccessfully == true;
	public static void Make() => making ??= Task.Run(() =>
	{
		var r = new float[N * N * N]; var g = new float[N * N * N];
		Parallel.For(0, N, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 2) }, z =>
		{
			for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
			{
				float u = (x + 0.5f) / N, v = (y + 0.5f) / N, w = (z + 0.5f) / N; float a = Billow(u, v, w, 4, 1), b = Billow(u, v, w, 8, 2), c = Billow(u, v, w, 14, 3), soft = Soft(u, v, w, 3, 4) * 0.6f + Soft(u, v, w, 6, 5) * 0.4f;
				int k = (z * N + y) * N + x; r[k] = soft * 0.75f + a * 0.55f; g[k] = a * 0.55f + b * 0.3f + c * 0.15f;
			}
		});
		var t = new byte[N * N * N * 2]; void Rank(float[] f, int ch) { var o = new int[f.Length]; for (int i = 0; i < o.Length; i++) o[i] = i; var key = (float[])f.Clone(); Array.Sort(key, o); for (int i = 0; i < o.Length; i++) t[o[i] * 2 + ch] = (byte)(i * 255L / (o.Length - 1)); }
		Parallel.Invoke(() => Rank(r, 0), () => Rank(g, 1)); tex = t;
	});
	static float Hash(int x, int y, int z, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + z * 1440662683 + s * 1274126177); h = (h ^ h >> 13) * 1274126177; h ^= h >> 16; return (h & 0xffffff) / 16777216f; }
	static int M(int a, int n) => (a % n + n) % n;
	/// round heaps: 1 in the middle of a cell, 0 between them (n cells across, tiled)
	static float Billow(float u, float v, float w, int n, int s)
	{
		u *= n; v *= n; w *= n; int i = (int)u, j = (int)v, k = (int)w; float best = 9;
		for (int c = -1; c <= 1; c++) for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int x = M(i + a, n), y = M(j + b, n), z = M(k + c, n); float dx = i + a + Hash(x, y, z, s) - u, dy = j + b + Hash(x, y, z, s + 50) - v, dz = k + c + Hash(x, y, z, s + 90) - w; best = Math.Min(best, dx * dx + dy * dy + dz * dz); }
		return 1 - Math.Min(1, MathF.Sqrt(best));
	}
	static float Soft(float u, float v, float w, int n, int s)
	{
		u *= n; v *= n; w *= n; int i = (int)u, j = (int)v, k = (int)w; float f = u - i, g = v - j, h = w - k; f = f * f * (3 - 2 * f); g = g * g * (3 - 2 * g); h = h * h * (3 - 2 * h); float H(int a, int b, int c) => Hash(M(i + a, n), M(j + b, n), M(k + c, n), s);
		float L(float a, float b, float t) => a + (b - a) * t; return L(L(L(H(0, 0, 0), H(1, 0, 0), f), L(H(0, 1, 0), H(1, 1, 0), f), g), L(L(H(0, 0, 1), H(1, 0, 1), f), L(H(0, 1, 1), H(1, 1, 1), f), g), h);
	}
	public static ImageTexture3D Texture()
	{
		if (tex3 != null) return tex3; var im = new Godot.Collections.Array<Image>(); for (int z = 0; z < N; z++) im.Add(Image.CreateFromData(N, N, false, Image.Format.Rg8, tex.AsSpan(z * N * N * 2, N * N * 2).ToArray()));
		tex3 = new ImageTexture3D(); tex3.Create(Image.Format.Rg8, N, N, N, false, im); return tex3;
	}

	// ---- one sky
	readonly float[] map; readonly int mn; readonly float[] kind; const int KN = 128;
	public float Base, Tile, Coverage, Storm, Deck, Evo; public Vector2 Off, Lean;
	/// weather that travels: cover, storm, rain, snow on a coarse grid (null: the same everywhere)
	public float[] Sky; public Vector3 SkyAt; public const int SN = 256;
	float S1(int ch, float u, float v) { u = Math.Clamp(u * SN - 0.5f, 0, SN - 1.001f); v = Math.Clamp(v * SN - 0.5f, 0, SN - 1.001f); int i = (int)u, j = (int)v; float f = u - i, g = v - j; int q = (j * SN + i) * 4 + ch; return (Sky[q] * (1 - f) + Sky[q + 4] * f) * (1 - g) + (Sky[q + SN * 4] * (1 - f) + Sky[q + SN * 4 + 4] * f) * g; }
	/// cover and storm at a place, as the clouds' map has them
	public (float cover, float storm) SkyOf(float x, float z) => (S1(0, (x - SkyAt.X) / SkyAt.Z, (z - SkyAt.Y) / SkyAt.Z), S1(1, (x - SkyAt.X) / SkyAt.Z, (z - SkyAt.Y) / SkyAt.Z));
	public CloudShape(float[] weather, int n, int seed)
	{
		map = weather; mn = n; var wn = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.045f, FractalOctaves = 3, Seed = seed + 77 }; var im = wn.GetSeamlessImage(KN, KN); im.Convert(Image.Format.L8); var d = im.GetData();
		var o = new int[d.Length]; for (int i = 0; i < o.Length; i++) o[i] = i; Array.Sort(o, (a, b) => d[a] != d[b] ? d[a].CompareTo(d[b]) : a.CompareTo(b)); kind = new float[d.Length]; for (int i = 0; i < o.Length; i++) kind[o[i]] = i * 255 / (o.Length - 1) / 255f;
	}
	public Texture2D KindTexture() => ImageTexture.CreateFromImage(Image.CreateFromData(KN, KN, false, Image.Format.L8, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(kind, k => (byte)MathF.Round(k * 255)))));
	/// a copy to hand to a worker
	public CloudShape Now() => (CloudShape)MemberwiseClone();
	/// how high above the base any cloud reaches now
	public float SkyStorm; public float Tallest => Sky != null ? Mathf.Lerp(1450, 2450, Mathf.SmoothStep(0, 0.3f, SkyStorm)) + 10 : Mathf.Lerp(Mathf.Lerp(1450f, 2450f, Storm), 460f, Deck) + 10;

	static float Two(float[] at, int n, float u, float v) { u = (u % 1 + 1) % 1 * n - 0.5f; v = (v % 1 + 1) % 1 * n - 0.5f; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v); float f = u - i, g = v - j; int i0 = M(i, n), i1 = M(i + 1, n), j0 = M(j, n) * n, j1 = M(j + 1, n) * n; return (at[j0 + i0] * (1 - f) + at[j0 + i1] * f) * (1 - g) + (at[j1 + i0] * (1 - f) + at[j1 + i1] * f) * g; }
	static (float r, float g) Three(Vector3 p)
	{
		float u = (p.X % 1 + 1) % 1 * N - 0.5f, v = (p.Y % 1 + 1) % 1 * N - 0.5f, w = (p.Z % 1 + 1) % 1 * N - 0.5f; int i = (int)MathF.Floor(u), j = (int)MathF.Floor(v), k = (int)MathF.Floor(w); float f = u - i, g = v - j, h = w - k, r = 0, b = 0;
		for (int c = 0; c < 8; c++) { int q = ((((k + (c >> 2)) & (N - 1)) * N + ((j + (c >> 1 & 1)) & (N - 1))) * N + ((i + (c & 1)) & (N - 1))) * 2; float m = ((c & 1) == 0 ? 1 - f : f) * ((c & 2) == 0 ? 1 - g : g) * ((c & 4) == 0 ? 1 - h : h) / 255f; r += tex[q] * m; b += tex[q + 1] * m; }
		return (r, b);
	}
	static float Sm(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
	public (float e, float tall, float anvil, float deck) Place(Vector3 p)
	{
		float x = p.X - Lean.X * (p.Y - Base) + Off.X, z = p.Z - Lean.Y * (p.Y - Base) + Off.Y, w = Two(map, mn, x / Tile, z / Tile), k = Two(kind, KN, x / (Tile * 1.7f), z / (Tile * 1.7f));
		float cov = Coverage, st = Storm, dk = Deck; if (Sky != null) { (cov, st) = SkyOf(p.X, p.Z); st = Sm(0, 1, st); dk = Sm(0.72f, 0.95f, cov + (w - 0.5f) * 0.3f) * (1 - st); cov -= 0.24f * st; }
		float tower = Sm(0.55f, 0.95f, k) * (1 - dk), an = st * (Sky != null ? 1 : Sm(0.45f, 0.75f, k)); return ((w - 1 + cov) / 0.55f + 0.72f, Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(560f, 1450f, tower), 2450f, an), 460f, dk), an, dk);
	}
	/// how thick the cloud is here, 0..1 (real_dens without its scale)
	public float Dens(Vector3 p, bool fine = true)
	{
		var c = Place(p); var q = p + new Vector3(Off.X, -Evo, Off.Y); float n = -1, y = p.Y - Base; float Noise() { var a = Three(q / new Vector3(3300, 2300, 3300)); return a.r * 0.42f + a.g * 0.30f + Three(q / new Vector3(1130, 870, 1130)).g * 0.28f; }
		if (c.anvil > 0.02f && y > 150) { n = Noise(); y += (0.5f - n) * 1100 * c.anvil * Sm(150, 700, y); }
		float h = y / c.tall; if (h <= 0 || h >= 1) return 0; float spread = c.anvil * Sm(0.66f, 0.84f, h), waist = c.anvil * 0.7f * Sm(0.1f, 0.5f, h) * Sm(0.80f, 0.62f, h), f = Math.Clamp(c.e - waist - (h * 0.45f + h * h * 0.5f) * (1 - c.deck) + spread * 1.9f, 0, 1) * Sm(0, 70, y) * Sm(1, 0.82f, h); if (f <= 0.02f) return 0;
		if (n < 0) n = Noise(); float s = f - (1 - n) * Mathf.Lerp(1.3f, 0.62f, Math.Max(c.deck, spread * 0.75f)); if (s <= 0) return 0;
		if (fine) { float e = Three((q - new Vector3(0, Evo, 0)) / new Vector3(310, 290, 310)).g; e = Mathf.Lerp(e, 1 - e, Math.Clamp(h * 5, 0, 1)); s -= e * 0.2f * (1 - s); } else s -= 0.1f * (1 - s); return Sm(0, 1, s * 3);
	}
	/// how much of the sun the cloud over this place takes away, 0..1 (three heights in the lower part, where every cloud is widest)
	public float Shade(float x, float z) { float d = 0; for (int i = 0; i < 3; i++) d += Dens(new Vector3(x, Base + 90 + i * 170, z), false); return 1 - MathF.Exp(-d * 1.6f); }
}
