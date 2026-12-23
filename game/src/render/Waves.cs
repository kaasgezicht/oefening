using Godot;
using System;

namespace Trein;

// FFT wind waves for lakes and the sea near the camera (the web's Waves in render.js + FS_WINIT/FS_WTIME/FS_WFFT/FS_WASM in
// objshaders.js, formula for formula): a fetch-limited JONSWAP wind sea (Tessendorf), 3 cascades of 64² over 96, 24 and 6 m,
// each with height, horizontal displacement (choppiness), slopes and the Jacobian's foam memory. The web ran the FFTs on the GPU;
// here they run in C# on a worker (12 complex 64² inverse FFTs, ~1–2 ms) about 30 times a second and land in two texture arrays
// (wave_disp: dx, h, dz, foam; wave_deriv: dh/dx, dh/dz, dDx/dx, dDz/dz) that the water shader samples like the web's.
public sealed class Waves
{
	public const int N = 64, NC = 3;
	public static readonly float[] L = { 96f, 24f, 6f };
	const float G = 9.81f, STen = 7.28e-5f;
	readonly float[] h0 = new float[NC * N * N * 4];   // per cell: h0 re, im, ω
	readonly float[] foamPrev = new float[NC * N * N];
	public float Chop = 0.9f, FoamTh = 0.5f, FoamGain = 3f; public int Layers = NC; public bool Linger = true;   // the web's lakeChop, 0.2 + 0.3 × lakeFoam

	// ---- the spectrum (FS_WINIT)
	static float LGam(float x) { float a = 0; for (int i = 0; i < 8; i++) if (x < 8) { a -= MathF.Log(x); x += 1; } return a + (x - 0.5f) * MathF.Log(x) - x + 0.91893853f + 1f / (12 * x) - 1f / (360 * x * x * x); }
	static float Cos2s(float th, float s) { s = MathF.Max(s, 1e-3f); float q = MathF.Exp(LGam(s + 1) - LGam(s + 0.5f)) / (2 * MathF.Sqrt(MathF.PI)); return q * MathF.Pow(MathF.Max(MathF.Abs(MathF.Cos(th * 0.5f)), 1e-6f), 2 * s); }
	static float Jonswap(float w, float al, float wp, float ga) { if (w < 1e-4f) return 0; float sg = w <= wp ? 0.07f : 0.09f; float r = MathF.Exp(-(w - wp) * (w - wp) / (2 * sg * sg * wp * wp)); return al * G * G / MathF.Pow(w, 5) * MathF.Exp(-1.25f * MathF.Pow(wp / w, 4)) * MathF.Pow(ga, r); }
	static float Tma(float w, float dep) { float x = w * MathF.Sqrt(dep / G); return x <= 1 ? 0.5f * x * x : (x < 2 ? 1 - 0.5f * (2 - x) * (2 - x) : 1); }
	static float HasselS(float w, float wp, float U) { float r = w / wp; if (r <= 1) return 6.97f * MathF.Pow(r, 4.06f); return 9.77f * MathF.Pow(r, Math.Clamp(-2.33f - 1.45f * (U * wp / G - 1.17f), -6f, -1f)); }
	static float ADiff(float a, float b) => MathF.Atan2(MathF.Sin(a - b), MathF.Cos(a - b));

	/// U: wind speed (m/s), F: fetch (m), dir: wind direction (radians), amp: wave size
	public int InitThread { get; private set; }   // who worked out the last one (12 ms: not the main thread)
	public void Init(float U, float F, float dir, float amp = 1, float depth = 25)
	{
		InitThread = System.Environment.CurrentManagedThreadId;
		float wpMin = MathF.Sqrt(4 * MathF.PI * G / L[0]), wp = MathF.Max(22 * MathF.Pow(G * G / (U * F), 1f / 3), wpMin), alpha = 0.076f * MathF.Pow(U * U / (F * G), 0.22f);
		float[] nyq = { MathF.PI * N / L[0], MathF.PI * N / L[1], MathF.PI * N / L[2] };
		float b1 = 0.6f * nyq[0], b2 = 0.6f * nyq[1]; float[] kmin = { 0, b1, b2 }, kmax = { b1, b2, 1e9f };
		uint sd = 987654321; float Rnd() { sd = sd * 1664525u + 1013904223u; return sd / 4294967296f; }   // the web's noise, same seed
		for (int c = 0; c < NC; c++)
			for (int ly = 0; ly < N; ly++)
				for (int x = 0; x < N; x++)
				{
					float u1 = MathF.Max(Rnd(), 1e-9f), u2 = Rnd(), rr = MathF.Sqrt(-2 * MathF.Log(u1)); float xr = rr * MathF.Cos(6.2831853f * u2), xi = rr * MathF.Sin(6.2831853f * u2);
					int o = ((c * N + ly) * N + x) * 4; h0[o] = h0[o + 1] = h0[o + 2] = 0;
					int nx = x < N / 2 ? x : x - N, nz = ly < N / 2 ? ly : ly - N; float dk = 2 * MathF.PI / L[c], kx = nx * dk, kz = nz * dk, kl = MathF.Sqrt(kx * kx + kz * kz);
					if (kl < 1e-6f) continue;
					float th = MathF.Tanh(MathF.Min(kl * depth, 20)), w = MathF.Sqrt((G * kl + STen * kl * kl * kl) * th);
					float dw = ((G + 3 * STen * kl * kl) * th + (G * kl + STen * kl * kl * kl) * depth * (1 - th * th)) / (2 * w); h0[o + 2] = w;
					if (x == N / 2 || ly == N / 2 || kl < kmin[c] || kl >= kmax[c]) continue;
					float s = HasselS(w, wp, U), Sw = Jonswap(w, alpha, wp, 3.3f) * Cos2s(ADiff(MathF.Atan2(kz, kx), dir), s);
					float Sk = Sw * Tma(w, depth) * dw / kl, a = 0.5f * dk * MathF.Sqrt(MathF.Max(Sk, 0)) * amp;
					h0[o] = xr * a; h0[o + 1] = xi * a;
				}
		Array.Clear(foamPrev);
	}

	// ---- one step: time evolution (FS_WTIME), inverse FFTs (FS_WFFT), assembly + foam memory (FS_WASM)
	/// fills disp and deriv (NC × N × N × 4 floats each) for time t; dt since the last step (foam decay)
	readonly float[][] re = { new float[N * N], new float[N * N], new float[N * N], new float[N * N] }, im = { new float[N * N], new float[N * N], new float[N * N], new float[N * N] };
	public void Step(double t, float dt, float[] disp, float[] deriv)
	{
		float decay = MathF.Exp(-dt / (Linger ? 2.2f : 0.25f));
		if (Layers < NC) { int o0 = Layers * N * N * 4; Array.Clear(disp, o0, disp.Length - o0); Array.Clear(deriv, o0, deriv.Length - o0); }
		for (int c = 0; c < Layers; c++)
		{
			float dk = 2 * MathF.PI / L[c];
			for (int ly = 0; ly < N; ly++)
				for (int x = 0; x < N; x++)
				{
					int o = ((c * N + ly) * N + x) * 4, ob = ((c * N + ((N - ly) & (N - 1))) * N + ((N - x) & (N - 1))) * 4, i = ly * N + x;
					int nx = x < N / 2 ? x : x - N, nz = ly < N / 2 ? ly : ly - N; float kx = nx * dk, kz = nz * dk, kl = MathF.Sqrt(kx * kx + kz * kz);
					double ph = h0[o + 2] * (t % 3600); float ec = (float)Math.Cos(ph), es = (float)Math.Sin(ph);
					// h = a·conj(e) + conj(b)·e
					float ar = h0[o], ai = h0[o + 1], br = h0[ob], bi = -h0[ob + 1];
					float hr = ar * ec + ai * es + br * ec - bi * es, hi = ai * ec - ar * es + br * es + bi * ec;
					float knx = kl > 1e-6f ? kx / kl : 0, knz = kl > 1e-6f ? kz / kl : 0;
					// i·h = (−hi, hr)
					float ihr = -hi, ihi = hr;
					// fields: h, Dx=kn.x·ih, Dz=kn.z·ih, hx=k.x·ih, hz=k.z·ih, Dxx=−k.x·kn.x·h, Dzz=−k.z·kn.z·h, Dxz=−k.x·kn.z·h; packed a + i·b
					Pack(re[0], im[0], i, hr, hi, knx * ihr, knx * ihi);
					Pack(re[1], im[1], i, knz * ihr, knz * ihi, kx * ihr, kx * ihi);
					Pack(re[2], im[2], i, kz * ihr, kz * ihi, -kx * knx * hr, -kx * knx * hi);
					Pack(re[3], im[3], i, -kz * knz * hr, -kz * knz * hi, -kx * knz * hr, -kx * knz * hi);
				}
			for (int f = 0; f < 4; f++) Ifft2(re[f], im[f]);
			for (int i = 0; i < N * N; i++)
			{
				float h = re[0][i], Dx = im[0][i], Dz = re[1][i], hx = im[1][i], hz = re[2][i], Dxx = im[2][i], Dzz = re[3][i], Dxz = im[3][i];
				float lx = Chop * Dxx, lz = Chop * Dzz, lxz = Chop * Dxz, J = (1 + lx) * (1 + lz) - lxz * lxz;
				int fi = c * N * N + i; float inj = Math.Clamp((FoamTh - J) * FoamGain, 0, 1); foamPrev[fi] = MathF.Max(foamPrev[fi] * decay, inj);
				int o = fi * 4;
				disp[o] = Chop * Dx; disp[o + 1] = h; disp[o + 2] = Chop * Dz; disp[o + 3] = foamPrev[fi];
				deriv[o] = hx; deriv[o + 1] = hz; deriv[o + 2] = lx; deriv[o + 3] = lz;
			}
		}
	}
	static void Pack(float[] re, float[] im, int i, float ar, float ai, float br, float bi) { re[i] = ar - bi; im[i] = ai + br; }

	// 2D inverse FFT (no scaling, like the web's passes: e^{+iθ} twiddles), radix 2, rows then columns
	static readonly float[] cosT = new float[N / 2], sinT = new float[N / 2];
	static readonly int[] rev = new int[N];
	static Waves()
	{
		for (int k = 0; k < N / 2; k++) { cosT[k] = MathF.Cos(2 * MathF.PI * k / N); sinT[k] = MathF.Sin(2 * MathF.PI * k / N); }
		int bits = (int)Math.Log2(N); for (int i = 0; i < N; i++) { int r = 0; for (int b = 0; b < bits; b++) if ((i & (1 << b)) != 0) r |= 1 << (bits - 1 - b); rev[i] = r; }
	}
	static void Fft1(float[] re, float[] im, int start, int stride)
	{
		for (int i = 0; i < N; i++) { int j = rev[i]; if (j > i) { int a = start + i * stride, b = start + j * stride; (re[a], re[b]) = (re[b], re[a]); (im[a], im[b]) = (im[b], im[a]); } }
		for (int size = 2; size <= N; size <<= 1)
		{
			int half = size >> 1, step = N / size;
			for (int s = 0; s < N; s += size)
				for (int k = 0; k < half; k++)
				{
					int a = start + (s + k) * stride, b = start + (s + k + half) * stride; float wr = cosT[k * step], wi = sinT[k * step];
					float tr = re[b] * wr - im[b] * wi, ti = re[b] * wi + im[b] * wr;
					re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
				}
		}
	}
	static void Ifft2(float[] re, float[] im) { for (int y = 0; y < N; y++) Fft1(re, im, y * N, 1); for (int x = 0; x < N; x++) Fft1(re, im, x, N); }
}
