using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The wakes of boats (and floatplanes): a foam map of 192 x 192 m round the boat you steer (else round the camera), 1 m a texel, which
// the water shader reads with one lookup. Red: the churned water astern, which stays, spreads and fades over ~20 s, so it follows the
// boat's real path through its turns. Green: the two arms of the bow wave, drawn again every step. World positions wrap round the map
// (texel = metre mod 192), so nothing is copied when the middle moves; only the strips that come into range are wiped.
public class WakeMap
{
	public const int N = 192; const float Dt = 1 / 20f, Fade = 11f, ArmLife = 5f;
	public struct Mover { public object Id; public float X, Z, Hd, V, Bow, Stern, Beam; }
	class Trail { public float X, Z, T, Seen; public List<(float x, float z, float dx, float dz, float t, float s)> Arms = new(); }
	readonly float[] wash = new float[N * N], tmp = new float[N * N], arm = new float[N * N]; readonly byte[] px = new byte[N * N * 2];
	readonly Dictionary<object, Trail> trails = new(); int cx, cz; bool any; double last = -1; float clock; bool busy;
	public ImageTexture Tex; public Vector2 Centre => new(cx, cz); public bool Active;
	static int M(int i) => ((i % N) + N) % N;

	/// the churned water (0..1) at a place: for the self-test
	public float WashAt(float x, float z) => MathF.Max(MathF.Abs(x - cx), MathF.Abs(z - cz)) > N / 2 - 1 ? 0 : wash[M((int)MathF.Floor(z)) * N + M((int)MathF.Floor(x))];
	public float ArmAt(float x, float z) => MathF.Max(MathF.Abs(x - cx), MathF.Abs(z - cz)) > N / 2 - 1 ? 0 : arm[M((int)MathF.Floor(z)) * N + M((int)MathF.Floor(x))];

	/// a line of foam, r metres either side, soft at its edges; only inside the map
	void Line(float[] a, float x0, float z0, float x1, float z1, float r, float s)
	{
		int i0 = Math.Max((int)MathF.Floor(MathF.Min(x0, x1) - r), cx - N / 2 + 1), i1 = Math.Min((int)MathF.Ceiling(MathF.Max(x0, x1) + r), cx + N / 2 - 2), j0 = Math.Max((int)MathF.Floor(MathF.Min(z0, z1) - r), cz - N / 2 + 1), j1 = Math.Min((int)MathF.Ceiling(MathF.Max(z0, z1) + r), cz + N / 2 - 2);
		float dx = x1 - x0, dz = z1 - z0, l2 = MathF.Max(dx * dx + dz * dz, 1e-6f); if (l2 > 900) return;   // (a boat that was moved: no line across the sea)
		for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
			{
				float px = i + 0.5f - x0, pz = j + 0.5f - z0, u = Math.Clamp((px * dx + pz * dz) / l2, 0, 1), ex = px - dx * u, ez = pz - dz * u, d = MathF.Sqrt(ex * ex + ez * ez);
				float v = s * Math.Clamp((r + 0.5f - d) / 1f, 0, 1); int k = M(j) * N + M(i); if (v > a[k]) a[k] = v;
			}
	}

	void Recentre(int nx, int nz)
	{
		if (nx == cx && nz == cz) return;
		if (Math.Abs(nx - cx) >= N || Math.Abs(nz - cz) >= N) Array.Clear(wash);
		else
		{
			for (int x = cx; x != nx; x += Math.Sign(nx - cx)) { int c = M(nx > cx ? x + N / 2 : x - N / 2 - 1); for (int j = 0; j < N; j++) wash[j * N + c] = 0; }
			for (int z = cz; z != nz; z += Math.Sign(nz - cz)) { int r = M(nz > cz ? z + N / 2 : z - N / 2 - 1); Array.Clear(wash, r * N, N); }
		}
		cx = nx; cz = nz;
	}

	/// one step of dt seconds (on a worker): the old foam spreads and fades, the movers lay new foam
	public void Step(float dt, float x, float z, IReadOnlyList<Mover> movers)
	{
		clock += dt; Recentre((int)MathF.Round(x), (int)MathF.Round(z)); any = false;
		float keep = MathF.Exp(-dt / Fade), sp = Math.Min(dt * 0.35f, 0.1f);
		for (int j = 0; j < N; j++)
		{
			int a = M(j - 1) * N, b = j * N, c = M(j + 1) * N;
			for (int i = 0; i < N; i++) { float w = wash[b + i]; float n = wash[a + i] + wash[c + i] + wash[b + (i == 0 ? N - 1 : i - 1)] + wash[b + (i == N - 1 ? 0 : i + 1)]; w = (w + (n - 4 * w) * sp) * keep; tmp[b + i] = w < 0.01f ? 0 : w; }
		}
		Array.Copy(tmp, wash, wash.Length); Array.Clear(arm);
		foreach (var m in movers)
		{
			float c = MathF.Cos(m.Hd), s = MathF.Sin(m.Hd), v = MathF.Abs(m.V), sx = m.X - c * m.Stern, sz = m.Z - s * m.Stern;
			if (!trails.TryGetValue(m.Id, out var t)) trails[m.Id] = t = new Trail { X = sx, Z = sz };
			if (v > 0.5f) Line(wash, t.X, t.Z, sx, sz, m.Beam * 0.62f, Math.Clamp(0.25f + v / 11, 0, 1));
			t.X = sx; t.Z = sz; t.Seen = clock;
			if (m.V > 1.5f && clock - t.T > 0.25f)
			{
				t.T = clock; float st = Math.Clamp((m.V - 1) / 8, 0, 1), o = m.V * 0.3f;
				foreach (int e in new[] { 1, -1 }) t.Arms.Add((m.X + c * m.Bow - s * e * m.Beam * 0.5f, m.Z + s * m.Bow + c * e * m.Beam * 0.5f, -s * e * o, c * e * o, clock, st));
			}
		}
		var gone = new List<object>();
		foreach (var (id, t) in trails)
		{
			t.Arms.RemoveAll(q => clock - q.t > ArmLife); if (t.Arms.Count == 0 && clock - t.Seen > 2) { gone.Add(id); continue; }
			for (int i = 0; i + 2 < t.Arms.Count; i++)
			{
				var (p, q) = (t.Arms[i], t.Arms[i + 2]); if (q.t - p.t > 0.8f) continue; float ap = clock - p.t, aq = clock - q.t, k = 1 - ap / ArmLife;
				Line(arm, p.x + p.dx * ap, p.z + p.dz * ap, q.x + q.dx * aq, q.z + q.dz * aq, 0.7f + ap * 0.2f, Math.Min(1, p.s * 1.7f) * k);
			}
		}
		foreach (var g in gone) trails.Remove(g);
		for (int k = 0; k < N * N; k++) { float w = wash[k]; if (w > 0 || arm[k] > 0) any = true; px[k * 2] = (byte)(Math.Clamp(w, 0, 1) * 255); px[k * 2 + 1] = (byte)(Math.Clamp(arm[k], 0, 1) * 255); }
	}

	/// every frame: a step 20 times a second while something moves or old foam is left. True when the texture changed
	public bool Update(double now, float x, float z, List<Mover> movers)
	{
		if (busy || (!any && movers.Count == 0) || now - last < Dt) return false;
		float dt = last < 0 ? Dt : (float)Math.Min(now - last, 0.25); last = now; busy = true;
		Jobs.Run(() => { Step(dt, x, z, movers); return Image.CreateFromData(N, N, false, Image.Format.Rg8, px); }, im => { busy = false; Active = any; if (Tex == null) Tex = ImageTexture.CreateFromImage(im); else Tex.Update(im); Changed = true; });
		return true;
	}
	public bool Changed;
}
