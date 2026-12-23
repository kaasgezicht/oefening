using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The deep sea (plan step SUB1): a plain 39.5 m deep, everywhere, becomes a shelf (to 40 m), a slope (to 90), basins (to 160) with seamounts,
// and trenches (to 240 m), all of it 700 m or more from land. It is laid over the finished world and only ever goes down from the plain, so
// land, coast, villages, harbours and rivers are what the seed always gave. WorldParams.deepGen: null in saves from before it.
public static partial class WorldGen
{
	public const float DeepFrom = 700, ShelfDeep = 40, SlopeDeep = 90, BasinDeep = 160, TrenchDeep = 240;
	public static readonly string[] Zones = { "shelf", "slope", "basin", "trench" };
	public static int Zone(float depth) => depth <= ShelfDeep ? 0 : depth <= SlopeDeep ? 1 : depth <= BasinDeep ? 2 : 3;

	/// metres to the nearest land, by cell
	public static float[] ToLand(Terrain T)
	{
		int N = T.N; float sea = T.Sea ?? -1e9f; var D = new float[N * N];
		// (the rim of the map stands at the sea's level: no land)
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { int k = j * N + i; D[k] = i > 0 && j > 0 && i < N - 1 && j < N - 1 && T.H[k] > sea ? 0 : 1e9f; }
		Chamfer(D, N, T.cs, T.cs * 1.4142f); return D;
	}

	/// how many trenches were made
	public static int DeepSea(WorldParams p, Terrain T)
	{
		if (T.Sea is not float sea) return 0; int N = T.N; float cs = T.cs, W = T.W; var H = T.H; var D = ToLand(T); float far = 0; var ne = new Noise(p.seed + 815);
		// how far out: from land, and from the map's edge too (the sea beyond it is drawn as a plain, a cliff there would show)
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
			{
				float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs, e = Math.Min(Math.Min(x, z), Math.Min(W - x, W - z)); ref float d = ref D[j * N + i]; d = Math.Min(d, e < 1800 ? e + DeepFrom - 520 + 270 * Math.Clamp((float)ne.Fbm(x / 700, z / 700, 3, 0.5, 2) * 2, -1, 1) : 1e9f) - DeepFrom; far = Math.Max(far, d);
			}
		if (far < 120) return 0;   // no room: a sea of straits
		float span = Math.Min(far, 1300), step = span * 0.3f; var nz = new Noise(p.seed + 4711); var rng = new Random(p.seed * 91 + 17); float Rn() => (float)rng.NextDouble();
		// trenches: a line along the middle of the open water, from the farthest places
		var trench = new List<List<(float x, float z, float w)>>(); int want = Math.Clamp((int)MathF.Round(W / 8192 * W / 8192), 1, 24); if (want < 3 && far > 700) want++;
		float At(float x, float z) { int i = Math.Clamp((int)(x / cs), 0, N - 1), j = Math.Clamp((int)(z / cs), 0, N - 1); return D[j * N + i]; }
		var spots = new List<(float d, float x, float z)>(); { int st = Math.Max(1, (int)(80 / cs)); for (int j = st; j < N; j += st) for (int i = st; i < N; i += st) { float d = D[j * N + i]; if (d > span * 0.72f) spots.Add((Math.Min(d, 1500) + Rn() * span * 0.15f, (i + 0.5f) * cs, (j + 0.5f) * cs)); } }
		float wide = Math.Max(Math.Min(130, 50 + span * 0.12f), cs * 2.2f), apart = Math.Max(1500, W / 9);
		foreach (var s in spots.OrderByDescending(q => q.d))
		{
			if (trench.Count >= want) break; if (trench.Any(l => l.Any(q => M.Hypot(q.x - s.x, q.z - s.z) < apart))) continue;
			var line = new List<(float x, float z, float w)> { (s.x, s.z, 1) }; float a0 = 0, bd = -1e9f; for (int k = 0; k < 16; k++) { float a = k * MathF.PI / 8, d = Math.Min(At(s.x + MathF.Cos(a) * 300, s.z + MathF.Sin(a) * 300), At(s.x + MathF.Cos(a) * 150, s.z + MathF.Sin(a) * 150)); if (d > bd) { bd = d; a0 = a; } }
			float half = 350 + Rn() * 450 + (W > 20000 ? 1200 : 0);
			foreach (int side in new[] { 1, -1 })
			{
				float x = s.x, z = s.z, h = side > 0 ? a0 : a0 + MathF.PI; for (float t = 40; t < half; t += 40)
				{
					float ba = h, b = -1e9f; for (int k = -2; k <= 2; k++) { float a = h + k * 0.13f, d = At(x + MathF.Cos(a) * 160, z + MathF.Sin(a) * 160) - Math.Abs(k) * 6; if (d > b) { b = d; ba = a; } }
					if (b < span * 0.42f) break; h = ba + (Rn() - 0.5f) * 0.2f; x += MathF.Cos(h) * 40; z += MathF.Sin(h) * 40; line.Add((x, z, 1 - 0.55f * t / half));
				}
			}
			trench.Add(line);
		}
		// seamounts: from the basin up to 30–70 m below the waves, clear of the trenches
		var mounts = new List<(float x, float z, float r, float top)>(); int wantM = Math.Clamp((int)(W / 8192 * W / 8192 * 3), 2, 60);
		foreach (var s in spots.OrderBy(_ => rng.Next()).Take(4000)) { if (mounts.Count >= wantM) break; float r = 90 + Rn() * 110; if (mounts.Any(m => M.Hypot(m.x - s.x, m.z - s.z) < 600) || trench.Any(l => l.Any(q => M.Hypot(q.x - s.x, q.z - s.z) < r + wide * 1.3f))) continue; mounts.Add((s.x, s.z, Math.Max(r, cs * 2.5f), 30 + Rn() * 40)); }
		// which trench points and seamounts are near, by squares of 256 m
		int Gn = (int)(W / 256) + 1; var near = new List<(float x, float z, float w)>[Gn * Gn]; var nearM = new List<int>[Gn * Gn];
		void Put<U>(List<U>[] g, float x, float z, float r, U u) { for (int j = Math.Max(0, (int)((z - r) / 256)); j <= Math.Min(Gn - 1, (int)((z + r) / 256)); j++) for (int i = Math.Max(0, (int)((x - r) / 256)); i <= Math.Min(Gn - 1, (int)((x + r) / 256)); i++) (g[j * Gn + i] ??= new()).Add(u); }
		foreach (var l in trench) foreach (var q in l) Put(near, q.x, q.z, wide * 1.4f + 40, q); for (int m = 0; m < mounts.Count; m++) Put(nearM, mounts[m].x, mounts[m].z, mounts[m].r * 1.3f, m);
		Jobs.For(N, j =>
		{
			for (int i = 0; i < N; i++)
			{
				int k = j * N + i; float d = D[k]; if (d <= 0) continue; float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs, plain = sea - H[k]; if (plain < 25) continue;
				float n1 = (float)nz.Fbm(x / 420, z / 420, 3, 0.5, 2), n2 = (float)nz.Fbm(x / 150 + 9.1, z / 150 - 4.4, 3, 0.5, 2);
				// the slope: a wandering edge, steeper steps (cliffs) here and there; then the basin floor with low hills
				float e = Math.Max(0, d - Math.Max(0, n1) * step * 0.7f), t = Math.Clamp(e / step, 0, 1), cl = M.Clamp(0.5f + n2 * 1.6f, 0, 1), tr = (MathF.Floor(t * 4) + (float)Smooth(0.35, 0.65, t * 4 - MathF.Floor(t * 4))) / 4; t = t + (tr - t) * cl;
				float y = plain + (SlopeDeep + 8 - plain) * t, u = (float)Smooth(step * 0.9f, step * 1.9f, e); y += (BasinDeep - 28 - SlopeDeep) * u + u * (n1 * 22 + n2 * 9); y = Math.Min(y, BasinDeep - 2);
				int g = Math.Min(Gn - 1, (int)(z / 256)) * Gn + Math.Min(Gn - 1, (int)(x / 256));
				if (nearM[g] != null) foreach (int m in nearM[g]) { var q = mounts[m]; float r = (float)M.Hypot(x - q.x, z - q.z) / q.r * (1 + n2 * 0.35f); if (r < 1) { float s = 1 - r; s = s * s * (3 - 2 * s); y += (Math.Min(y, q.top) - y) * MathF.Pow(s, 0.8f); } }
				if (near[g] != null) { float b = 0; foreach (var q in near[g]) { float r = (float)M.Hypot(x - q.x, z - q.z) / (wide * (0.45f + 0.55f * q.w)) * (1 + n2 * 0.3f); b = Math.Max(b, (1 - (float)Smooth(0.35, 1.15, r)) * (float)Smooth(0.3, 0.75, q.w)); } y += (TrenchDeep - 4 + n2 * 6 - y) * b; }
				H[k] = sea - Math.Max(plain, Math.Min(y, TrenchDeep));   // (the rain dug pits deeper than that in the biggest worlds: they stay)
			}
		});
		return trench.Count;
	}
}
