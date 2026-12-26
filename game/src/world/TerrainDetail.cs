using System;

namespace Trein;

// The fine ground's generated height at any point: the coarse map read bicubically, plus the detail its cells are too big to hold,
// as noise whose wavelengths run from twice the coarse cell down to 8 m (or down to `band`, for far terrain that can't show them).
// Its strength follows the land: none on water and shores and little on flat ground; more on slopes and in the mountains (rough
// crags), so valleys stay calm and hills gain gullies and knolls. Where the coarse cells are already as small as the fine ones (small
// worlds) it is the coarse map itself. Pure and thread-safe: grid pages, terrain nodes and far views all read the same ground.
public partial class Terrain
{
	public const float FineCs = 4f;
	Noise dn1, dn2; public int Seed;

	public RegionSet Land; public float[] Lift, Open; public Rivers Rivers; public LandCover Cover;   // a big world made in regions (WorldParams.landGen), and what the coarse map adds to their formula
	/// on while the things of a new world are given their places (this thread only): ground of a big world that is not made yet is then read from the coarse map, not made for one look
	[ThreadStatic] public static bool Planning;
	/// on while places are chosen all over the world that must come out the same every time the game is opened: only the coarse map is read then, also where the land happens to be made already
	[ThreadStatic] public static bool Choosing;
	public readonly struct Choice : IDisposable { readonly bool was; public Choice(bool on) { was = Choosing; Choosing = on; } public void Dispose() => Choosing = was; }
	public static Choice Choose(bool on = true) => new(on);
	/// the ground as far as it is known: nothing is made for a look at it (a light beam over far hills)
	public float LookH(float x, float z, bool ask = false) { if (Known(x, z)) return SampleH(x, z); if (ask) Land.Ask(x, z); return Coarse(x, z); }
	/// the real ground is there to be read without waiting
	public bool Known(float x, float z) => Land == null || Land.Has(x, z) || G.HasAt(Math.Max(x - G.cs, 0), Math.Max(z - G.cs, 0)) && G.HasAt(Math.Min(x + G.cs, W - 1), Math.Min(z + G.cs, W - 1)) && G.HasAt(Math.Max(x - G.cs, 0), Math.Min(z + G.cs, W - 1)) && G.HasAt(Math.Min(x + G.cs, W - 1), Math.Max(z - G.cs, 0));
	public float LookSurface(float x, float z) { if (Known(x, z)) return Surface(x, z); Land.Ask(x, z); float h = Coarse(x, z); var w = SampleWater(x, z, plan: true); return w.presence > 0 ? Math.Max(h, w.surface) : h; }
	/// the height to choose places with, anywhere in the world: in a big world made in regions the coarse map, or every place looked at would have its land made first
	public float PlanH(float x, float z) => Land != null ? Coarse(x, z) : SampleH(x, z);
	static float Cub(float a, float b, float c, float d, float t) => b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
	/// the coarse map read bicubically (Catmull-Rom over 4 × 4 cells), so slopes stay smooth between the big cells
	public float Coarse(float x, float z) => Bicubic(H, x, z);
	public float Bicubic(float[] H, float x, float z)
	{
		float At(int i, int j) => H[Math.Clamp(j, 0, N - 1) * N + Math.Clamp(i, 0, N - 1)];
		float fx = Math.Clamp(x / cs - 0.5f, 0, N - 1.001f), fz = Math.Clamp(z / cs - 0.5f, 0, N - 1.001f); int i = (int)fx, j = (int)fz; float u = fx - i, v = fz - j;
		float r0 = Cub(At(i - 1, j - 1), At(i, j - 1), At(i + 1, j - 1), At(i + 2, j - 1), u), r1 = Cub(At(i - 1, j), At(i, j), At(i + 1, j), At(i + 2, j), u);
		float r2 = Cub(At(i - 1, j + 1), At(i, j + 1), At(i + 1, j + 1), At(i + 2, j + 1), u), r3 = Cub(At(i - 1, j + 2), At(i, j + 2), At(i + 1, j + 2), At(i + 2, j + 2), u);
		return Cub(r0, r1, r2, r3, v);
	}
	float Bil(float[] a, int stride, int ofs, float x, float z)
	{
		float fx = Math.Clamp(x / cs - 0.5f, 0, N - 1.001f), fz = Math.Clamp(z / cs - 0.5f, 0, N - 1.001f); int i = (int)fx, j = (int)fz; float u = fx - i, v = fz - j; int k = j * N + i;
		return a[k * stride + ofs] * (1 - u) * (1 - v) + a[(k + 1) * stride + ofs] * u * (1 - v) + a[(k + N) * stride + ofs] * (1 - u) * v + a[(k + N + 1) * stride + ofs] * u * v;
	}

	/// how rough the ground is at (x, z) (0 on water and shores): the coarse slope and the mountains
	float Rough(float x, float z, float h)
	{
		float e = cs, gx = (Coarse(x + e, z) - Coarse(x - e, z)) / (2 * e), gz = (Coarse(x, z + e) - Coarse(x, z - e)) / (2 * e), slope = MathF.Sqrt(gx * gx + gz * gz);
		float mm = Mm != null ? Bil(Mm, 1, 0, x, z) : 0, dry = 1;
		if (Water != null) dry = 1 - Math.Min(1, Bil(Water, 4, 3, x, z));
		if (Shore != null) dry *= 1 - Math.Min(1, Bil(Shore, 1, 0, x, z) * 1.5f);
		if (Sea is float sl) dry *= Math.Clamp((h - sl - 1) / 6, 0, 1);
		dry = dry * dry * (3 - 2 * dry); return dry <= 0.001f ? 0 : (0.04f + Math.Min(slope, 1.2f) * 0.5f + mm * 0.25f) * dry;
	}
	/// the detail noise (before scaling by Rough): octaves from 2 coarse cells down to `band` (at least 8 m), amplitude growing with
	/// the wavelength (a natural ground spectrum), smooth and ridged in turn
	float Detail(float x, float z, float band)
	{
		double sum = 0; float lam = 2 * cs; int o = 0; float minL = Math.Max(8, band);
		while (lam >= minL && o < 8)
		{
			double nx = x / lam, nz = z / lam, n = o % 2 == 0 ? dn1.At(nx + o * 17.3, nz - o * 9.1) : 1 - 2 * Math.Abs(dn2.At(nx - o * 5.7, nz + o * 13.9)) - 0.36;
			sum += n * lam * 0.11; lam *= 0.5f; o++;
		}
		return (float)sum;
	}
	/// the generated height at (x, z), detail down to wavelength `band` metres
	public float Height(float x, float z, float band = 8)
	{
		if (Land != null) return band < 32 ? Land.Height(x, z) : band < 4 * cs + 200 ? Land.Far(x, z) : Coarse(x, z);
		float h = Coarse(x, z); if (cs <= 8.01f || dn1 == null) return h;   // a coarse map of 8 m or less is eroded detail itself: only smoothed
		float r = Rough(x, z, h); return r <= 0 ? h : h + Detail(x, z, band) * r;
	}
	/// a fine page (64 × 64 cells of 4 m): as Height, with the roughness worked out on the coarse cells and interpolated (it changes
	/// only at that scale; per fine cell it made a page take ~10 ms)
	float[] Page(int pi, int pj)
	{
		const int P = Grid.P; float x0 = pi * P * FineCs, z0 = pj * P * FineCs, span = P * FineCs; int n = (int)MathF.Ceiling(span / cs) + 1; float st = span / (n - 1);
		var rg = new float[n * n]; for (int b = 0; b < n; b++) for (int a = 0; a < n; a++) { float x = x0 + a * st, z = z0 + b * st; rg[b * n + a] = Rough(x, z, Coarse(x, z)); }
		var o = new float[P * P];
		for (int j = 0; j < P; j++)
			for (int i = 0; i < P; i++)
			{
				float x = x0 + (i + 0.5f) * FineCs, z = z0 + (j + 0.5f) * FineCs, h = Coarse(x, z);
				float fa = Math.Min((x - x0) / st, n - 1.001f), fb = Math.Min((z - z0) / st, n - 1.001f); int a = (int)fa, b = (int)fb; float u = fa - a, v = fb - b;
				float r = rg[b * n + a] * (1 - u) * (1 - v) + rg[b * n + a + 1] * u * (1 - v) + rg[(b + 1) * n + a] * (1 - u) * v + rg[(b + 1) * n + a + 1] * u * v;
				o[j * P + i] = r <= 0 ? h : h + Detail(x, z, 8) * r;
			}
		return o;
	}

	/// the fine grid over the coarse map: 4 m cells, each page made from Height
	public void MakeGrid(int seed)
	{
		Seed = seed; dn1 = new Noise(seed + 5151); dn2 = new Noise(seed + 6262);
		if (cs <= 8.01f)   // small worlds (cells of 8 m or less): the fine grid is the coarse map itself, exactly as generated
		{
			var h = H; int n = N;
			G = new Grid(N, cs, (pi, pj) => { var a = new float[Grid.P * Grid.P]; for (int j = 0; j < Grid.P; j++) { int gj = Math.Min(pj * Grid.P + j, n - 1); for (int i = 0; i < Grid.P; i++) a[j * Grid.P + i] = h[gj * n + Math.Min(pi * Grid.P + i, n - 1)]; } return a; });
			return;
		}
		int nf = (int)MathF.Ceiling(W / FineCs);
		G = new Grid(nf, FineCs, Land != null ? (pi, pj) => Land.Page(pi * Grid.P * FineCs, pj * Grid.P * FineCs, Grid.P, FineCs) : Page);
	}
}
