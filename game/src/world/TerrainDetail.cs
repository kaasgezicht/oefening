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

	float At(int i, int j) => H[Math.Clamp(j, 0, N - 1) * N + Math.Clamp(i, 0, N - 1)];
	static float Cub(float a, float b, float c, float d, float t) => b + 0.5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
	/// the coarse map read bicubically (Catmull-Rom over 4 × 4 cells), so slopes stay smooth between the big cells
	public float Coarse(float x, float z)
	{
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

	/// the generated height at (x, z), detail down to wavelength `band` metres
	public float Height(float x, float z, float band = 8)
	{
		float h = Coarse(x, z); if (cs <= 8.01f || dn1 == null) return h;   // a coarse map of 8 m or less is eroded detail itself: only smoothed
		// how rough: the coarse slope, the mountains; none where water or sandy shores are near
		float e = cs, gx = (Coarse(x + e, z) - Coarse(x - e, z)) / (2 * e), gz = (Coarse(x, z + e) - Coarse(x, z - e)) / (2 * e), slope = MathF.Sqrt(gx * gx + gz * gz);
		float mm = Mm != null ? Bil(Mm, 1, 0, x, z) : 0, dry = 1;
		if (Water != null) { float pr = Math.Min(1, Bil(Water, 4, 3, x, z)); dry = 1 - pr; }
		if (Shore != null) dry *= 1 - Math.Min(1, Bil(Shore, 1, 0, x, z) * 1.5f);
		if (Sea is float sl) dry *= Math.Clamp((h - sl - 1) / 6, 0, 1);
		dry = dry * dry * (3 - 2 * dry); if (dry <= 0.001f) return h;
		float rough = (0.04f + Math.Min(slope, 1.2f) * 0.5f + mm * 0.25f) * dry;
		// octaves from 2 coarse cells down to `band` (at least 8 m): amplitude grows with the wavelength (a natural ground spectrum)
		double sum = 0; float lam = 2 * cs; int o = 0; float minL = Math.Max(8, band);
		while (lam >= minL && o < 8)
		{
			double nx = x / lam, nz = z / lam, n = o % 2 == 0 ? dn1.At(nx + o * 17.3, nz - o * 9.1) : 1 - 2 * Math.Abs(dn2.At(nx - o * 5.7, nz + o * 13.9)) - 0.36;   // smooth and ridged in turn
			sum += n * lam * 0.11; lam *= 0.5f; o++;
		}
		return h + (float)sum * rough;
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
		G = new Grid(nf, FineCs, (pi, pj) =>
		{
			var a = new float[Grid.P * Grid.P];
			for (int j = 0; j < Grid.P; j++) for (int i = 0; i < Grid.P; i++) a[j * Grid.P + i] = Height((pi * Grid.P + i + 0.5f) * FineCs, (pj * Grid.P + j + 0.5f) * FineCs);
			return a;
		});
	}
}
