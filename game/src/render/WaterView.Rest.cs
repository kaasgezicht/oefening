using Godot;
using System;

namespace Trein;

// The wind waves cost a worker 5 ms thirty times a second. They rest while no water that shows them is in view: behind a hill, behind
// the camera, or so far that a pixel covers whole waves (the shader reads them through mipmaps: a wave is gone where a pixel's
// footprint along the view, distance² / (height × focal length), passes its length). Coming back they are worked out for that
// moment, as if they had never stopped.
public partial class WaterView
{
	const float WaveLen = 48, Near = 1150, River = 300, Early = 0.15f;   // the footprint (m) that hides the longest waves (half of the 96 m cascade); up to here the waves also move the surface (shader: gone at 1100 m); rivers show their own ripples and the waves only lift them a few cm: seen near by; how much wider than the picture is looked (radians): turning at 100° a second gives five frames to wake
	public bool WavesResting { get; private set; }
	public Func<bool> Afloat = () => false;   // the player's boat, plane or rescue is on the water: never rest

	/// is there water in this view on which the wind waves show? cam: the world position; v: the camera's turn; tx, ty: half the view's width and height at 1 m; focal: pixels per metre at 1 m.
	/// Rays over the coarse ground, outwards from the camera; the ground counts 3 m lower than it is and the view wider, so they wake too early rather than too late
	public bool WavesShow(Vector3 cam, Basis v, float tx, float ty, float focal)
	{
		static float Wider(float t) => MathF.Tan(MathF.Min(MathF.Atan(t) + Early, 1.5f)); tx = Wider(tx); ty = Wider(ty);
		float cs = T.cs, W = T.W; int N = T.N; var H = T.H; var A = T.Water; float flood = (T.Sea ?? -1e9f) + MathF.Max(0, Coast?.Tide ?? 0) + 0.3f, down = MathF.Abs(v.Z.Y), level = MathF.Sqrt(MathF.Max(0, 1 - down * down)), open = level - ty * down;
		float mid = MathF.Atan2(-v.Z.Z, -v.Z.X), half = open < 0.1f ? MathF.PI : MathF.Min(MathF.PI, MathF.Atan2(tx, open)); int rays = Math.Max(8, (int)(half * 2 / 0.014f));
		for (int r = 0; r <= rays; r++)
		{
			// from the middle of the view to its sides
			float an = mid + half * ((r + 1) / 2 * 2f / rays) * (r % 2 == 0 ? 1 : -1), dx = MathF.Cos(an), dz = MathF.Sin(an), top = -1e9f;
			for (float d = cs * 0.5f; d < 12000; d += MathF.Max(cs * 0.7f, d * 0.012f))
			{
				float x = cam.X + dx * d, z = cam.Z + dz * d, y; bool flow = false; int i = (int)MathF.Floor(x / cs), j = (int)MathF.Floor(z / cs);
				if (i < 0 || j < 0 || i >= N || j >= N) { if (T.Sea is not { } sl) break; y = sl; }   // past the map's edge: the open sea, or nothing
				else
				{
					int k = j * N + i; float h = H[k]; bool wet = A != null && A[k * 4 + 3] > 0;
					if (!wet && h > flood) { top = MathF.Max(top, (h - 3 - cam.Y) / d); continue; }   // (flood: where the tide stands now)
					y = wet ? A[k * 4] : T.Sea.Value; flow = wet && A[k * 4 + 1] * A[k * 4 + 1] + A[k * 4 + 2] * A[k * 4 + 2] > 0.02f * 0.02f;
				}
				if (flow ? d > River : d > Near && d * d > WaveLen * MathF.Max(cam.Y - y, 8) * focal) { if (flow) continue; break; }
				if ((y + 2 - cam.Y) / d < top) continue;   // behind a hill
				var q = new Vector3(dx * d, y - cam.Y, dz * d); float ahead = -q.Dot(v.Z); if (ahead > -cs && MathF.Abs(q.Dot(v.X)) <= MathF.Max(ahead, 0) * tx + cs && MathF.Abs(q.Dot(v.Y)) <= MathF.Max(ahead, 0) * ty + cs + 2) return true;
			}
		}
		return false;
	}

	Transform3D restCam; float restFov; bool restShow = true, restAsked; int restSkip, restWait;
	/// asked before every step; looked at again when the view changed (resting: every time, running: every fourth), on a worker (from high up
	/// the rays are long: 12 ms); no answer within a few steps: they run
	bool WavesNeeded(Vector3 cam)
	{
		if (Afloat()) return true; if (restAsked) return restShow || ++restWait > 3; var c = GetViewport()?.GetCamera3D(); if (c == null) return true;
		var x = c.GlobalTransform; x.Origin = cam; if ((x == restCam && c.Fov == restFov) || (restShow && restSkip-- > 0)) return restShow;
		restSkip = 3; restCam = x; restFov = c.Fov; var vs = GetViewport().GetVisibleRect().Size; float ty = MathF.Tan(Mathf.DegToRad(c.Fov) / 2);
		restAsked = true; restWait = 0; float tx = ty * vs.X / Math.Max(vs.Y, 1), focal = GetWindow().Size.Y / 2f / ty; Jobs.Run(() => WavesShow(cam, x.Basis, tx, ty, focal), show => { restAsked = false; restShow = show; }); return restShow;
	}
}
