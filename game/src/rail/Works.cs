using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// What a line costs in the eyes of an engineer, and the heights that make the best of a line drawn on the map (docs/railway-style.md, A).
// Unit: a metre of plain, level track.
public static class Works
{
	public const float LeastTunnel = 64, LeastGap = 48;   // a route's tunnels are at least this long, with at least this much daylight between two
	/// the prices of a choice. Cut: how deep a cutting may get before it must be a tunnel; Tunnel, Bridge: a metre of it; Mouth: a portal; End: an abutment; Earth: digging and banks; Climb: steepness
	public record Prices(float Cut, float Tunnel, float Mouth, float Bridge, float End, float Earth, float Climb);
	public static Prices For(Route.Prefer p) => p switch
	{
		Route.Prefer.Direct => new(9.5f, 0.7f, 40, 1.1f, 25, 0.6f, 0.4f),
		Route.Prefer.Tunnel => new(9.5f, 0.5f, 80, 2.6f, 30, 1.2f, 0.7f),
		Route.Prefer.Surface => new(9.5f, 9, 90, 3.5f, 30, 0.8f, 0.3f),
		_ => new(9.5f, 4.2f, 60, 3.4f, 28, 1, 0.6f),
	};
	/// a metre of cutting (d under 0) or bank (d over 0)
	public static float Dig(float d) { d = MathF.Abs(d); return 0.05f * d + 0.022f * d * d; }
	/// how good a place is for a tunnel mouth (0: none better, 1: poor, more: very poor), going into the hill along heading h: square to a slope that goes on rising
	public static float MouthAt(float x, float z, float h)
	{
		float fx = MathF.Cos(h), fz = MathF.Sin(h); float G(float f, float s) => TrackGeo.Ground0(x + fx * f - fz * s, z + fz * f + fx * s);
		float up = (G(20, 0) - G(-4, 0)) / 24, side = MathF.Abs(G(8, 12) - G(8, -12)) / 24, off = MathF.Atan2(side, up) * 57.3f;
		return Math.Clamp((0.45f - up) / 0.25f, 0, 2.5f) + Math.Clamp((off - 25) / 20, 0, 3);
	}

	/// the best heights for a line: over the lie of the land, between two fixed ends, every step of 16 m on one of nine grades up to gmax, in a cutting, on a bank or a bridge, or in a
	/// tunnel that is long enough, starts in a good place and has no dip. Null when there are none within the limits
	public class Best { public float[] Y; public float Step, Cost; public List<(float a, float b)> Tunnels = new(); public Func<float, float> Target; }
	public static Best Heights(List<Piece> pieces, float y0, float y1, float gmax, Prices w, TrackNet.Near near, Func<bool> cancelled = null)
	{
		float Lt = pieces.Sum(p => p.L); int n = Math.Max(2, (int)MathF.Round(Lt / 16)); float step = Lt / n, q = gmax * step / 4; if (MathF.Abs(y1 - y0) > gmax * Lt) return null;
		// the land under every half step
		int H = 2 * n; var px = new float[H + 1]; var pz = new float[H + 1]; var ph = new float[H + 1]; var pk = new float[H + 1]; var g = new float[H + 1]; var wet = new float[H + 1]; var by = new bool[H + 1]; { int i = 0; float s0 = 0; for (int k = 0; k <= H; k++) { float s = k * step / 2; while (i < pieces.Count - 1 && s > s0 + pieces[i].L) s0 += pieces[i++].L; var a = TrackGeo.Point(pieces[i], Math.Min(s - s0, pieces[i].L)); px[k] = a.x; pz[k] = a.z; ph[k] = a.h; pk[k] = pieces[i].K; g[k] = TrackGeo.Ground0(a.x, a.z) + TrackGeo.FormationDrop; var wt = TrackGeo.Water0(a.x, a.z); wet[k] = wt.presence > 0 && wt.surface > g[k] - 0.9f ? wt.surface : float.MinValue; by[k] = near?.Round(a.x, a.z) == true; } }
		// the heights: a grid of q; row i holds those that can be reached from both ends
		int top = (int)MathF.Round((y1 - y0) / q); float q2 = q + ((y1 - y0) - top * q) / Math.Max(1, Math.Abs(top)) * Math.Sign(top == 0 ? 1 : top); if (top == 0) q2 = q; if (Math.Abs(top) > 4 * n) return null;
		int Lo(int i) => Math.Max(-4 * i, top - 4 * (n - i)); int Hi(int i) => Math.Min(4 * i, top + 4 * (n - i));
		// what the line is doing: 0 open, 1..2 open since a tunnel (no new one yet), 3 bridge, 4..8 in a tunnel, not yet gone down (8: long enough to leave), 9..13 the same, going down
		const int K = 14; bool tun = RailSettings.Tunnels, bri = RailSettings.Bridges; int gapN = Math.Max(1, (int)MathF.Ceiling(LeastGap / step)); gapN = Math.Min(gapN, 3);
		var inn = new float[n + 1]; var outq = new float[n + 1]; for (int i = 0; i <= n; i++) { float by1 = Beside(near, px[2 * i], pz[2 * i], g[2 * i]); inn[i] = by1 + w.Mouth * (0.6f + MouthAt(px[2 * i], pz[2 * i], ph[2 * i])); outq[i] = by1 + w.Mouth * (0.6f + MouthAt(px[2 * i], pz[2 * i], ph[2 * i] + Mathf.Pi)); }
		var from = new ushort[n + 1][]; var cur = new float[(Hi(0) - Lo(0) + 1) * K]; Array.Fill(cur, float.PositiveInfinity); { float d = y0 - g[0]; cur[d < -w.Cut ? 8 : d > RailSettings.BridgeMin || wet[0] > float.MinValue ? 3 : 0] = 0; }
		// on or through the very line it leaves or joins, 40 m or further from there
		bool Over(int k, float y) => by[k] && MathF.Min(k, 2 * n - k) * step / 2 > 36 && near.Hit(px[k], pz[k], y, 1.6f, all: true) != null;
		for (int i = 0; i < n; i++)
		{
			if ((i & 15) == 0 && cancelled?.Invoke() == true) return null; int lo = Lo(i), hi = Hi(i), lo1 = Lo(i + 1), hi1 = Hi(i + 1), W1 = hi1 - lo1 + 1; var nxt = new float[W1 * K]; Array.Fill(nxt, float.PositiveInfinity); var fr = from[i + 1] = new ushort[W1 * K];
			int m = 2 * i + 1, e = 2 * i + 2; float bend = MathF.Abs(pk[m]) > 1e-5f ? 0.5f / MathF.Max(40, 1 / MathF.Abs(pk[m]) - 30) : 0;   // a curve holds a train back like a grade (Röckl)
			// what this step costs at each height, open, on a bridge and in a tunnel
			for (int j = lo; j <= hi; j++)
			{
				int at = (j - lo) * K; float least = float.PositiveInfinity; for (int s = 0; s < K; s++) least = Math.Min(least, cur[at + s]); if (float.IsInfinity(least)) continue; float ya = y0 + j * q2;
				for (int r = -4; r <= 4; r++)
				{
					int j1 = j + r; if (j1 < lo1 || j1 > hi1) continue; float yb = y0 + j1 * q2, ym = (ya + yb) / 2, dm = ym - g[m], de = yb - g[e], gr = MathF.Abs(r) / 4f, over = MathF.Max(0, gr + bend / gmax - 1); float run = step * (1 + w.Climb * gr * gr + over * 6);
					if (by[e] && near.Hit(px[e], pz[e], yb, 5, TrackNet.HeadRoom + 0.7f) != null || by[m] && near.Hit(px[m], pz[m], ym, 5, TrackNet.HeadRoom + 0.7f) != null || Over(m, ym) || Over(e, yb)) continue; bool water = wet[m] > float.MinValue || wet[e] > float.MinValue;
					// over water: three metres over it is good, one the least, under it only with rock enough
					float um = wet[m] - ym, ue = wet[e] - yb, low = MathF.Max(um, ue) > (i < 3 || i > n - 4 ? 0 : -0.7f) ? float.PositiveInfinity : step * 1.5f * (MathF.Max(0, um + 3) + MathF.Max(0, ue + 3)); bool under = water && !(wet[m] > float.MinValue && dm > -14 || wet[e] > float.MinValue && de > -14);
					float open = water || dm < -w.Cut || de < -w.Cut && i + 1 < n || bri && (dm > RailSettings.BridgeMin || de > RailSettings.BridgeMin) ? float.PositiveInfinity : run + step / 2 * w.Earth * (Dig(dm) + Dig(de));
					float bridge = !bri || !water && (Math.Max(dm, de) < 0 || Math.Min(dm, de) < -w.Cut) ? float.PositiveInfinity : run + low + step * w.Bridge + (Math.Max(0, dm) + Math.Max(0, de)) * step / 2 * 0.05f;
					float bore = !tun || water && !under || Math.Max(dm, de) > -5 || Math.Min(dm, de) > -TunnelRoof ? float.PositiveInfinity : run + step * w.Tunnel;
					// beside other track: no cutting that lays its tunnel bare, no tunnel that its cutting lays bare (Clear.cs)
					if (by[m] && dm < 4) { char? dug = near.Dug(px[m], pz[m], ph[m], ym); if (dug == 't') open = float.PositiveInfinity; else if (dug == 'o') bore = float.PositiveInfinity; }
					int to = (j1 - lo1) * K; void Go(int s, int s1, float c) { float v = cur[at + s] + c; if (v < nxt[to + s1]) { nxt[to + s1] = v; fr[to + s1] = (ushort)((r + 4) * K + s); } }
					if (!float.IsInfinity(open)) { Go(0, 0, open); Go(1, gapN > 1 ? 2 : 0, open); Go(2, 0, open); Go(3, 0, open + w.End); Go(8, 1, open + outq[i]); Go(13, 1, open + outq[i]); }
					if (!float.IsInfinity(bridge)) { Go(3, 3, bridge); Go(0, 3, bridge + w.End); Go(1, 3, bridge + w.End); Go(2, 3, bridge + w.End); Go(8, 3, bridge + outq[i] + w.End); Go(13, 3, bridge + outq[i] + w.End); }
					// a cliff: the mouth lies within this step
					if (tun && !water && Math.Max(dm, de) > -5 && Math.Max(dm, de) < 4 && Math.Min(dm, de) < -TunnelRoof)
					{
						float c = run + step * w.Tunnel; if (dm > de) { Go(0, r >= 0 ? 4 : 9, c + inn[i]); Go(3, r >= 0 ? 4 : 9, c + inn[i] + w.End); } else { Go(8, 1, c + outq[i]); Go(13, 1, c + outq[i]); Go(8, 3, c + outq[i] + w.End); Go(13, 3, c + outq[i] + w.End); }
					}
					if (!float.IsInfinity(bore))
					{
						if (r >= 0) { Go(0, 4, bore + inn[i]); Go(3, 4, bore + inn[i] + w.End); Go(4, 5, bore); Go(5, 6, bore); Go(6, 7, bore); Go(7, 8, bore); Go(8, 8, bore); }
						else { Go(0, 9, bore + inn[i]); Go(3, 9, bore + inn[i] + w.End); Go(4, 10, bore); Go(5, 11, bore); Go(6, 12, bore); Go(7, 13, bore); Go(8, 13, bore); }
						if (r <= 0) { Go(9, 10, bore); Go(10, 11, bore); Go(11, 12, bore); Go(12, 13, bore); Go(13, 13, bore); }
					}
				}
			}
			if (nxt.All(float.IsInfinity)) return null;
			cur = nxt;
		}
		int best = -1; { bool deep = y1 - g[H] < -w.Cut; for (int s = 0; s < K; s++) if ((s < 4 || s == 8 || s == 13 || deep) && (best < 0 || cur[s] < cur[best])) best = s; } if (float.IsInfinity(cur[best])) return null;
		var o = new Best { Y = new float[n + 1], Step = step, Cost = cur[best] }; int jj = top, st = best; var kind = new bool[n + 1];
		for (int i = n; i >= 0; i--) { o.Y[i] = y0 + jj * q2; if (i == 0) break; kind[i] = st >= 4; int f = from[i][(jj - Lo(i)) * K + st]; jj -= f / K - 4; st = f % K; }
		for (int i = 1; i <= n; i++) if (kind[i]) { int a = i; while (i < n && kind[i + 1]) i++; o.Tunnels.Add(((a - 1) * step, i * step)); }
		var Y = o.Y; o.Target = s => { float f = Math.Clamp(s / step, 0, n); int i = Math.Min(n - 1, (int)f); return Mathf.Lerp(Y[i], Y[i + 1], f - i); };
		return o;
	}
	/// what it costs more to have a mouth here, with other track a few metres above or beside it: the ground of that line would lie bare behind the face, or fill the mouth
	public static float Beside(TrackNet.Near near, float x, float z, float ground) => near != null && near.Round(x, z) && near.Hit(x, z, ground - 9, 24, 14) != null ? 600 : 0;
	public const float TunnelRoof = 8.2f;   // from here on there is hill enough over the bore
}
