using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

/// a tunnel's mouth: the box round it that is left out of the drawn ground (TerrainView), closed by the portal's apron, wing walls and roof (TrackView)
public sealed class Portal
{
	public const float Half = TrackGeo.TunR + 2.6f, Top = TrackGeo.TunCy + TrackGeo.TunR + 1.6f, Cap = Top + 0.45f, Floor = -1f, Crown = TrackGeo.TunCy + TrackGeo.TunR;   // half the face, its top, the coping, the apron and the top of the tube, from the rail top
	public int Seg, Out; public float T, X, Y, Z, Dx, Dz;   // the piece and where on it, Out: +1 the tunnel lies before T, -1 after it; (Dx, Dz) points out of the tunnel
	public float WL = Half, WR = Half, Front, Back;   // how far the opening reaches: left and right (seen from outside), out of the tunnel and into it
	public float Roof = Cap - 0.06f;   // the roof behind the face, from the rail top: lower where another line crosses right behind it
	public float[] HL, HR;   // the ground along the front's two edges, from the rail top (the wing walls), from the face outwards
	/// a point in the portal's own frame: across (to the right seen from outside), outwards
	public (float la, float f) Local(float x, float z) { float dx = x - X, dz = z - Z; return (-dx * Dz + dz * Dx, dx * Dx + dz * Dz); }
	public bool In(float x, float z, float more = 0) { var (la, f) = Local(x, z); return la > -WL - more && la < WR + more && f > -Back - more && f < Front + more; }
	/// is the drawn ground at this height left out here (the same rule as in terrain.gdshaderinc)
	public bool Open(float x, float y, float z) { var (la, f) = Local(x, z); return la > -WL && la < WR && f < Front && f > -Back && (f > 0 || y < Y + Roof - 0.05f); }
	public int Hash() => HashCode.Combine(MathF.Round(X * 16), MathF.Round(Z * 16), MathF.Round(Y * 16), Out, MathF.Round(WL * 16), MathF.Round(WR * 16), MathF.Round(Front * 8) + 4096 * MathF.Round(Roof * 16), HL.Concat(HR).Sum(h => MathF.Round(h * 8)));
}

public partial class TrackNet
{
	/// made anew by each Carve, never changed after it (views read them on worker threads)
	public List<Portal> Portals = new();
	/// where a line stands so high beside a lower one that no bank fits: a wall holds it up. Per piece: from t0 to t1, on which side, how deep under the rails at both ends
	public Dictionary<int, List<(float t0, float t1, int side, float d0, float d1)>> Walls = new();
	public int GroundHash(Seg s)
	{
		int h = 0; foreach (var p in Portals) if (p.Seg == s.Id) h = HashCode.Combine(h, p.Hash()); if (Walls.TryGetValue(s.Id, out var w)) foreach (var q in w) h = HashCode.Combine(h, MathF.Round(q.t0 * 4), q.side, MathF.Round(q.d0 * 8), MathF.Round(q.d1 * 8)); return h;
	}

	/// what the lines ask of the ground, per page of the grid: at least Lo, at most Hi (and beside a cutting Side, which a tunnel's cover may pass); over a tunnel up to Cov, by weight W, and on its tube (Tube) where another line crosses with little room
	sealed class Wish { public float[] Lo = Fill(-1e9f), Hi = Fill(1e9f), Side = Fill(1e9f), Cov = Fill(-1e9f), Tube = Fill(-1e9f), W = new float[Grid.P * Grid.P]; static float[] Fill(float v) { var a = new float[Grid.P * Grid.P]; Array.Fill(a, v); return a; } }

	/// would the ground dug away before this mouth lay another tunnel bare (a side track that ends inside the tunnel it came from)
	bool IntoTunnel(Portal p)
	{
		foreach (var x in Segs) if (x.Id != p.Seg && x.Spans != null) for (float f = 2; f <= p.Front + 4; f += 4)
				{
					float px = p.X + p.Dx * f, pz = p.Z + p.Dz * f; var (t, d) = TrackGeo.Nearest(x, px, pz); if (d < Portal.Half + 2 && t > 0 && t < x.L && MathF.Abs(TrackGeo.Y(x, t) - p.Y) < 7 && TrackGeo.SpanAt(x.Spans, t)?.Type == 't') return true;
				}
		return false;
	}

	/// the mouths of all tunnels. None where a tunnel's loose end is still deep in the hill (it is not dug through yet)
	List<Portal> FindPortals(float cs)
	{
		var r = new List<Portal>();
		foreach (var s in Segs) if (s.Spans != null) foreach (var sp in s.Spans) if (sp.Type == 't') for (int e = 0; e < 2; e++)
						{
							bool b = e == 1; float t = b ? sp.T1 : sp.T0; bool end = b ? t > s.L - 0.01f : t < 0.01f; if (end && TunnelContinues(s, b)) continue;
							var q = TrackGeo.Point(s, t); int o = b ? 1 : -1; var p = new Portal { Seg = s.Id, Out = o, T = t, X = q.x, Z = q.z, Y = TrackGeo.Y(s, t), Dx = MathF.Cos(q.h) * o, Dz = MathF.Sin(q.h) * o, Front = cs * 1.5f, Back = cs * 1.5f };
							int nid = b ? s.B : s.A; bool loose = end && !Segs.Any(x => x != s && (x.A == nid || x.B == nid));
							if (loose) { float u = cs * 1.5f + 2; if (TrackGeo.Ground0(p.X + p.Dx * u, p.Z + p.Dz * u) > p.Y + Portal.Top || IntoTunnel(p)) continue; }
							// a bridge right in front: the opening ends where it starts
							foreach (var x in Segs) if (x.Spans != null && (x == s || end && (x.A == nid || x.B == nid))) foreach (var z in x.Spans) if (z.Type == 'b')
										{ float d = x == s ? (b ? z.T0 - t : t - z.T1) : x.A == nid ? z.T0 : x.L - z.T1; if (d >= -0.1f) p.Front = Math.Min(p.Front, Math.Max(d, 0.05f)); }
							r.Add(p);
						}
		// two tunnels side by side: their faces meet halfway
		foreach (var p in r) foreach (var s in Segs)
			{
				if (s.Id == p.Seg) continue; var (t, d) = TrackGeo.Nearest(s, p.X, p.Z); if (d > 2 * Portal.Half || d < 3 || t < -1 || t > s.L + 1 || MathF.Abs(TrackGeo.Y(s, Math.Clamp(t, 0, s.L)) - p.Y) > 8) continue;
				var q = TrackGeo.Point(s, Math.Clamp(t, 0, s.L)); if (MathF.Abs(MathF.Cos(q.h) * p.Dx + MathF.Sin(q.h) * p.Dz) < 0.9f) continue; float w = Math.Max(d / 2, TrackGeo.TunR + 0.6f); if (p.Local(q.x, q.z).la < 0) p.WL = Math.Min(p.WL, w); else p.WR = Math.Min(p.WR, w);
			}
		// another line right behind the face, over the tunnel: the roof stays under its bed
		foreach (var p in r) foreach (var s in Segs)
			{
				if (s.Id == p.Seg) continue; var own = SegById(p.Seg); float rise = Math.Max(0, TrackGeo.Y(own, Math.Clamp(p.T - p.Out * p.Back, 0, own.L)) - p.Y); var (tn, dn) = TrackGeo.Nearest(s, p.X, p.Z); if (dn > p.Back + 12) continue;
				for (float t = Math.Max(0, tn - 30); t <= Math.Min(s.L, tn + 30); t += 1.5f) { if (TrackGeo.SpanAt(s.Spans, t) != null) continue; var q = TrackGeo.Point(s, t); float y = TrackGeo.Y(s, t) - p.Y; if (y > 5.5f && y < Portal.Cap + 1.3f && p.In(q.x, q.z, 3) && p.Local(q.x, q.z).f < 1) p.Roof = Math.Min(p.Roof, Math.Max(y - 1.15f, Portal.Crown + 0.1f + rise)); }
			}
		return r;
	}

	/// the earthworks: H from H0 with every piece cut in, all lines together, so the order in which they were built does not matter. A cell has to stay under every bed near it and
	/// should hold up every bed near it; where that does not go together the lowest line wins and the higher one gets a wall. Mask (0..255) marks the track bed and its slopes
	/// for the ground shader (gravel / bare earth), Hole the cells at tunnel mouths, Tun the ground over tunnels. Returns the changed cell rectangle.
	public Rect2I Carve(Terrain T)
	{
		var G = T.G; int N = G.N; float cs = G.cs;
		float hw = FormationWidth / 2 + cs * 1.05f, emb = EmbSlope, cut = TrackCutSlope, reach = 70;
		var area = new List<(int i0, int i1, int j0, int j1)>();
		foreach (var s in Segs)
		{
			float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f;
			for (int i = 0; i <= 40; i++) { var p = TrackGeo.Point(s, s.L * i / 40); x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x); z0 = Math.Min(z0, p.z); z1 = Math.Max(z1, p.z); }
			area.Add((Math.Clamp((int)MathF.Floor((x0 - reach) / cs), 0, N - 1), Math.Clamp((int)MathF.Ceiling((x1 + reach) / cs), 0, N - 1),
				Math.Clamp((int)MathF.Floor((z0 - reach) / cs), 0, N - 1), Math.Clamp((int)MathF.Ceiling((z1 + reach) / cs), 0, N - 1)));
		}
		// back to the generated ground: the pages with earthworks now (the old track, the stations) and the pages under the track
		var reset = new HashSet<Grid.Page>(G.Edited());
		foreach (var r in area) foreach (var pg in G.Pages(r.i0, r.j0, r.i1, r.j1)) reset.Add(pg);
		var ports = new List<Portal>(); var walls = new Dictionary<int, List<(float, float, int, float, float)>>();
		if (reset.Count == 0) { Portals = ports; Walls = walls; return new Rect2I(); }
		int ri0 = N, ri1 = -1, rj0 = N, rj1 = -1;
		foreach (var pg in reset) { G.Reset(pg); ri0 = Math.Min(ri0, pg.Pi * Grid.P); ri1 = Math.Max(ri1, Math.Min(N - 1, pg.Pi * Grid.P + Grid.P - 1)); rj0 = Math.Min(rj0, pg.Pj * Grid.P); rj1 = Math.Max(rj1, Math.Min(N - 1, pg.Pj * Grid.P + Grid.P - 1)); }
		// ---- what every line asks
		var wish = new Dictionary<(int, int), Wish>(); Wish cur = null; int cpi = -1, cpj = -1;
		Wish At(int i, int j, out int k) { int pi = i >> Grid.Sh, pj = j >> Grid.Sh; if (pi != cpi || pj != cpj) { cpi = pi; cpj = pj; if (!wish.TryGetValue((pi, pj), out cur)) wish[(pi, pj)] = cur = new Wish(); } k = ((j & (Grid.P - 1)) << Grid.Sh) | (i & (Grid.P - 1)); return cur; }
		void Low(int i, int j, float v) { var w = At(i, j, out int k); if (v > w.Lo[k]) w.Lo[k] = v; }
		void High(int i, int j, float v) { var w = At(i, j, out int k); if (v < w.Hi[k]) w.Hi[k] = v; }
		ports = FindPortals(cs);
		for (int si = 0; si < Segs.Count; si++)
		{
			var s = Segs[si]; var (i0, i1, j0, j1) = area[si];
			bool contA = TunnelContinues(s, false), contB = TunnelContinues(s, true);
			for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
				{
					float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs; var (t, d) = TrackGeo.Nearest(s, x, z);
					if (t < -hw || t > s.L + hw) continue;
					float tc = Math.Clamp(t, 0, s.L);
					if (t != tc) { if (t < 0 ? contA : contB) continue; var q = TrackGeo.Point(s, tc); d = MathF.Sqrt((x - q.x) * (x - q.x) + (z - q.z) * (z - q.z)); }
					if (d > hw + reach || (t < -3 || t > s.L + 3) && (d > hw || s.Spans != null && TrackGeo.SpanAt(s.Spans, tc) != null)) continue;   // (its bed goes on a little past a loose end)
					var sp = TrackGeo.SpanAt(s.Spans, tc); float yF = TrackGeo.Y(s, tc) - TrackGeo.FormationDrop - 0.35f;   // a little under the bed: the coarse ground must not rise through the ballast
					if (sp != null && sp.Type == 't')
					{
						bool oA = !(sp.T0 < 0.01f && contA), oB = !(sp.T1 > s.L - 0.01f && contB);
						float e = Math.Min(oA ? tc - sp.T0 : 99, oB ? sp.T1 - tc : 99);
						bool pt = e < 3 * cs; float full = pt ? Math.Max(8.5f, Portal.Half + 1.45f * cs) : 5, fade = Math.Max(20, full + 8);   // (a face needs its whole width covered, on coarse ground too)
						if (d < fade && t == tc)
						{
							// its cover; right behind the mouth up to the portal's roof
							float yc = TrackGeo.Y(s, tc) + (pt ? Portal.Cap + 0.05f + Math.Min(e, 9) * 0.22f : TrackGeo.TunCy + TrackGeo.TunR + 2.2f) - Math.Max(0, d - full) * 0.75f, w = Math.Clamp((fade - d) / (fade - full), 0, 1);
							var a = At(i, j, out int k); if (yc > a.Cov[k]) { a.Cov[k] = yc; a.W[k] = w * w * (3 - 2 * w); }
							byte tv = (byte)MathF.Round(255 * Math.Clamp(1 - (d - 12) / 8, 0, 1)); if (tv > G.Tun(i, j)) G.SetTun(i, j, tv);
						}
						if (d < TrackGeo.TunR + 1.45f * cs) { var a = At(i, j, out int k); a.Tube[k] = Math.Max(a.Tube[k], TrackGeo.Y(s, tc) + Portal.Crown + 0.05f); }
						continue;
					}
					if (sp != null && sp.Type == 'b') { if (d <= hw) High(i, j, yF); else if (d < hw + 8) { var w = At(i, j, out int k); w.Side[k] = Math.Min(w.Side[k], yF + (d - hw) * cut); } if (d < hw + 3 && G.Mask(i, j) < 25) G.SetMask(i, j, 25); continue; }   // (a low hump, or the bank of another line, is dug away under the deck; beside it a tunnel keeps its cover)
					if (d <= hw) { Low(i, j, yF); High(i, j, yF); G.SetMask(i, j, 255); }
					else
					{
						float dd = d - hw; Low(i, j, yF - dd * emb); if (dd <= cs) { var w = At(i, j, out int k); w.Side[k] = Math.Min(w.Side[k], yF + dd * cut); }   // cuts: one cell past the bed at most (the scenery stays; deep ones get steep sides)
						byte m = (byte)MathF.Round(255 * Math.Clamp(1 - dd / 3, 0, 1)); if (m > G.Mask(i, j)) G.SetMask(i, j, m);
					}
				}
		}
		// the mouths: the ground just behind a face no higher than its coping there, then as steep as it likes; in front of it level with the bed
		foreach (var p in ports)
		{
			float r = Portal.Half + 3 * cs; int i0 = G.Cell(p.X - r), i1 = G.Cell(p.X + r), j0 = G.Cell(p.Z - r), j1 = G.Cell(p.Z + r);
			for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
				{
					var (la, f) = p.Local((i + 0.5f) * cs, (j + 0.5f) * cs); if (la < -p.WL - 1.45f * cs || la > p.WR + 1.45f * cs || f > p.Front + 0.5f * cs || f < -3 * cs) continue;
					if (f <= 0) { High(i, j, p.Y + Portal.Cap + 0.05f - f * 1.3f); var a = At(i, j, out int k); float c = p.Y + Portal.Cap + 0.05f + Math.Min(-f, 9) * 0.22f; if (c > a.Cov[k]) a.Cov[k] = c; a.W[k] = 1; } else if (p.Front > 1 && la > -p.WL && la < p.WR) { float yF = p.Y - TrackGeo.FormationDrop - 0.35f; Low(i, j, yF); High(i, j, yF); G.SetMask(i, j, 255); }
					if (p.In((i + 0.5f) * cs, (j + 0.5f) * cs, 1)) G.SetHole(i, j, 1);
				}
		}
		// ---- the ground that gives every line what it asks, as far as it goes together
		foreach (var ((pi, pj), w) in wish)
		{
			var pg = G.Get(pi, pj);
			for (int k = 0; k < w.Lo.Length; k++)
			{
				float h0 = pg.H0[k], h = Math.Min(Math.Max(h0, w.Lo[k]), Math.Min(w.Hi[k], w.Side[k])); if (w.Cov[k] > h) h = Math.Min(h + Math.Min(w.Cov[k] - h, 14) * w.W[k], w.Hi[k]);
				if (w.Tube[k] > h && w.Tube[k] < w.Hi[k] + 1.5f) h = Math.Min(w.Tube[k], w.Hi[k] + 0.6f);   // (only under a line that crosses over: beside a lower one the bed there stays free)
				if (h != h0) G.SetH((pi << Grid.Sh) | (k & (Grid.P - 1)), (pj << Grid.Sh) | (k >> Grid.Sh), h);
			}
		}
		CarveStations(T);
		// ---- the ground along the wing walls, and the walls under a line that stands above another one
		foreach (var p in ports)
		{
			float[] Edge(float la) { var h = new float[5]; for (int k = 0; k < 5; k++) { float f = p.Front * k / 4; h[k] = G.Sample(p.X + p.Dx * f - p.Dz * la, p.Z + p.Dz * f + p.Dx * la) - p.Y; } return h; }
			p.HL = Edge(-p.WL - 0.15f); p.HR = Edge(p.WR + 0.15f);
		}
		foreach (var s in Segs) foreach (int side in new[] { -1, 1 })
			{
				float Deep(float t)
				{
					if (TrackGeo.SpanAt(s.Spans, t) != null) return 0; var q = TrackGeo.Point(s, t); float y = TrackGeo.Y(s, t), x = q.x - MathF.Sin(q.h) * 3.2f * side, z = q.z + MathF.Cos(q.h) * 3.2f * side, g = y - G.Sample(x, z); if (g < 2.4f) return 0;
					for (int j = G.Cell(z - cs / 2); j <= G.Cell(z + cs / 2); j++) for (int i = G.Cell(x - cs / 2); i <= G.Cell(x + cs / 2); i++) { if (!wish.TryGetValue((i >> Grid.Sh, j >> Grid.Sh), out var w)) continue; int k = ((j & (Grid.P - 1)) << Grid.Sh) | (i & (Grid.P - 1)); if (w.Lo[k] > Math.Min(w.Hi[k], w.Side[k]) + 0.3f) return g; }
					return 0;
				}
				int n = Math.Max(1, (int)MathF.Ceiling(s.L / 4)); float a = Deep(0);
				for (int k = 0; k < n; k++) { float t0 = s.L * k / n, t1 = s.L * (k + 1) / n, b = Deep(t1); if (a > 0 || b > 0) { if (!walls.TryGetValue(s.Id, out var l)) walls[s.Id] = l = new(); l.Add((t0, t1, side, Math.Max(a, 1.4f), Math.Max(b, 1.4f))); } a = b; }
			}
		Portals = ports; Walls = walls;
		return new Rect2I(ri0, rj0, ri1 - ri0, rj1 - rj0);
	}
}
