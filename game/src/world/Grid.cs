using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Trein;

// The fine ground grid, in pages of 64 × 64 cells (cs metres each, cell centres at (i + 0.5)·cs). A page holds the generated height H0
// (made on demand by `Make`: from the coarse map, with detail where the coarse cells are bigger than the fine ones), the ground with the
// player's earthworks H (only once something was cut in or levelled), and the masks: the track bed and its slopes (0..255), the holes
// at tunnel mouths, the ground over tunnels. Everything reads and writes the ground here; reads are thread-safe (workers build meshes
// from it). Pages nobody changed are dropped again when they have not been used for a while (Trim), so a world of any size fits.
public sealed class Grid
{
	public const int P = 64, Sh = 6, Mk = P - 1;
	public readonly int N; public readonly float cs; public readonly int NP;   // cells per side, cell size, pages per side
	public sealed class Page
	{
		public int Pi, Pj; public float[] H0, H; public byte[] Mask, Hole, Tun; public bool Kept; public long Used; public int Ver;
		public float[] Ground => H ?? H0;
	}
	readonly ConcurrentDictionary<long, Page> pages = new();
	readonly Func<int, int, float[]> make;
	public long Frame;   // set each frame by the game: when a page was last used (for Trim)
	public int Version;   // bumped whenever the ground changes (views compare it)
	public Grid(int n, float cellSize, Func<int, int, float[]> make) { N = n; cs = cellSize; NP = (n + P - 1) / P; this.make = make; }
	static long Key(int pi, int pj) => ((long)pi << 32) | (uint)pj;
	public int Count => pages.Count;

	public Page Get(int pi, int pj)
	{
		pi = Math.Clamp(pi, 0, NP - 1); pj = Math.Clamp(pj, 0, NP - 1); long k = Key(pi, pj);
		if (!pages.TryGetValue(k, out var p)) p = New(k, pi, pj);
		p.Used = Frame; return p;
	}
	Page New(long k, int pi, int pj) => pages.GetOrAdd(k, _ => new Page { Pi = pi, Pj = pj, H0 = make(pi, pj) });   // (apart: inside Get the lambda made an object on every read of the ground, hundreds of MB a minute)
	public bool HasAt(float x, float z) => Has(Cell(x) >> Sh, Cell(z) >> Sh);
	public bool Has(int pi, int pj) => pages.ContainsKey(Key(pi, pj));
	Page At(ref int i, ref int j, out int k) { i = Math.Clamp(i, 0, N - 1); j = Math.Clamp(j, 0, N - 1); k = ((j & Mk) << Sh) | (i & Mk); return Get(i >> Sh, j >> Sh); }

	// ---- cells
	public float H(int i, int j) { var p = At(ref i, ref j, out int k); return (p.H ?? p.H0)[k]; }
	public float H0(int i, int j) { var p = At(ref i, ref j, out int k); return p.H0[k]; }
	public void SetH(int i, int j, float v) { var p = At(ref i, ref j, out int k); p.H ??= (float[])p.H0.Clone(); p.H[k] = v; Touch(p); }
	/// change the generated ground itself (a levelled plot: earthworks are worked out from it), and the ground with them alike
	public void SetH0(int i, int j, float v) { var p = At(ref i, ref j, out int k); float d = v - p.H0[k]; p.H0[k] = v; if (p.H != null) p.H[k] += d; Touch(p); }
	/// level toward y by weight w, the generated ground and the ground with earthworks alike (plots, runways)
	public void Blend(int i, int j, float y, float w) { var p = At(ref i, ref j, out int k); p.H0[k] += (y - p.H0[k]) * w; if (p.H != null) p.H[k] += (y - p.H[k]) * w; Touch(p); }
	public void Blend(int i, int j, Func<float, float> to, float w) { var p = At(ref i, ref j, out int k); float y = to(p.Ground[k]); p.H0[k] += (y - p.H0[k]) * w; if (p.H != null) p.H[k] += (y - p.H[k]) * w; Touch(p); }
	public byte Mask(int i, int j) { var p = At(ref i, ref j, out int k); return p.Mask?[k] ?? 0; }
	public byte Hole(int i, int j) { var p = At(ref i, ref j, out int k); return p.Hole?[k] ?? 0; }
	public byte Tun(int i, int j) { var p = At(ref i, ref j, out int k); return p.Tun?[k] ?? 0; }
	public void SetMask(int i, int j, byte v) { var p = At(ref i, ref j, out int k); if (v == 0 && p.Mask == null) return; (p.Mask ??= new byte[P * P])[k] = v; Touch(p); }
	public void SetHole(int i, int j, byte v) { var p = At(ref i, ref j, out int k); if (v == 0 && p.Hole == null) return; (p.Hole ??= new byte[P * P])[k] = v; Touch(p); }
	public void SetTun(int i, int j, byte v) { var p = At(ref i, ref j, out int k); if (v == 0 && p.Tun == null) return; (p.Tun ??= new byte[P * P])[k] = v; Touch(p); }
	void Touch(Page p) { p.Kept = true; p.Ver++; Version++; }
	/// a page back to the generated ground, without earthworks (before they are cut in again)
	public void Reset(Page p) { p.H = null; p.Mask = null; p.Hole = null; p.Tun = null; p.Ver++; Version++; }

	// ---- positions
	public int Cell(float x) => Math.Clamp((int)(x / cs), 0, N - 1);
	public float Sample(float x, float z) => Sample(x, z, false);
	public float Sample0(float x, float z) => Sample(x, z, true);
	float Sample(float x, float z, bool gen)
	{
		float fx = Math.Clamp(x / cs - 0.5f, 0, N - 1.001f), fz = Math.Clamp(z / cs - 0.5f, 0, N - 1.001f);
		int i = (int)fx, j = (int)fz; float u = fx - i, v = fz - j;
		if ((i & Mk) != Mk && (j & Mk) != Mk)   // all four in one page
		{
			var p = Get(i >> Sh, j >> Sh); var h = gen ? p.H0 : (p.H ?? p.H0); int k = ((j & Mk) << Sh) | (i & Mk);
			return h[k] * (1 - u) * (1 - v) + h[k + 1] * u * (1 - v) + h[k + P] * (1 - u) * v + h[k + P + 1] * u * v;
		}
		float a = gen ? H0(i, j) : H(i, j), b = gen ? H0(i + 1, j) : H(i + 1, j), c = gen ? H0(i, j + 1) : H(i, j + 1), d = gen ? H0(i + 1, j + 1) : H(i + 1, j + 1);
		return a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v;
	}
	/// whether earthworks of a railway lie in these cells
	public bool AnyMask(Rect2I r) { for (int j = Math.Max(0, r.Position.Y); j <= Math.Min(N - 1, r.End.Y); j++) for (int i = Math.Max(0, r.Position.X); i <= Math.Min(N - 1, r.End.X); i++) if (Mask(i, j) > 0) return true; return false; }
	public byte MaskAt(float x, float z) => Mask(Cell(x), Cell(z));
	public byte HoleAt(float x, float z) => Hole(Cell(x), Cell(z));

	/// the pages over a cell rectangle (inclusive), made where missing
	public IEnumerable<Page> Pages(int i0, int j0, int i1, int j1)
	{
		for (int pj = Math.Max(0, j0 >> Sh); pj <= Math.Min(NP - 1, j1 >> Sh); pj++) for (int pi = Math.Max(0, i0 >> Sh); pi <= Math.Min(NP - 1, i1 >> Sh); pi++) yield return Get(pi, pj);
	}
	public IEnumerable<Page> Edited() { foreach (var p in pages.Values) if (p.H != null || p.Mask != null) yield return p; }

	/// drop pages nobody changed that were used least recently, down to `keep` pages
	public int Trim(int keep)
	{
		if (pages.Count <= keep + keep / 10) return 0;   // only when clearly over, and at most 500 a round (a full sort of every page took ~19 ms)
		var free = new List<Page>(); foreach (var p in pages.Values) if (!p.Kept && Frame - p.Used > 300) free.Add(p);
		int n = 0;
		for (int q = 0; q < free.Count && q < 500 && pages.Count > keep; q++) if (pages.TryRemove(Key(free[q].Pi, free[q].Pj), out _)) n++;
		return n;
	}
}
