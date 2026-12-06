using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The track graph (the web version's Track object and its edit functions): nodes and segments, adding planned pieces, removing,
// undo, and the earthworks — the ground is cut and filled from the generated ground (H0) to the track bed, with embankment and
// cutting slopes, bridges keep the ground, tunnel mouths are opened and a mound covers a too-thin hill. Changed is raised after
// every edit; the views rebuild from it.
public partial class TrackNet
{
	public List<TNode> Nodes = new();
	public List<Seg> Segs = new();
	public List<Station> Stations = new();
	public List<Signal> Signals = new();
	public int NextId = 1;
	public event Action Changed;
	public event Action PointsChanged;   // points thrown by a train (lighter than Changed: no rebuild)
	public void PointsMoved() => PointsChanged?.Invoke();
	readonly Stack<(List<TNode>, List<Seg>, int, List<Station>, List<Signal>)> undo = new();
	public static float FormationWidth = 5f, EmbSlope = 0.65f, CutSlope = 1.2f;

	public TNode Node(int id) => Nodes.Find(n => n.Id == id);
	public int Links(int id) { int c = 0; foreach (var s in Segs) if (s.A == id || s.B == id) c++; return c; }
	public IEnumerable<TNode> FreeEnds() => Nodes.Where(n => Links(n.Id) < 2);
	public float Length() => Segs.Where(s => !s.Pend).Sum(s => s.L);
	public void RaiseChanged() { ClearRouting(); Changed?.Invoke(); }
	public int UndoCount => undo.Count;

	public void PushUndo() => undo.Push((Nodes.Select(n => new TNode { Id = n.Id, X = n.X, Z = n.Z, Y = n.Y, H = n.H, G = n.G, Sw = n.Sw }).ToList(), Segs.ToList(), NextId,
		Stations.Select(q => q.Clone()).ToList(), Signals.Select(q => q.Clone()).ToList()));
	public bool Undo() { if (undo.Count == 0) return false; (Nodes, Segs, NextId, Stations, Signals) = undo.Pop(); RaiseChanged(); return true; }

	/// adds the planned pieces from a start (an existing node, or a free point) to an end (snap: an existing node to join, or null)
	public TNode AddPieces(TNode start, List<Piece> pieces, TNode snap = null, bool pend = false, bool pushUndo = true)
	{
		if (pushUndo) PushUndo();
		TNode a = start;
		if (a == null)
		{
			var p0 = pieces[0];
			a = new TNode { Id = NextId++, X = p0.X0, Z = p0.Z0, Y = TrackGeo.Y(p0, 0), H = TrackGeo.WrapPi(p0.H0 + Mathf.Pi), G = -TrackGeo.Grade(p0, 0) };
			Nodes.Add(a);
		}
		var prev = a;
		for (int i = 0; i < pieces.Count; i++)
		{
			var p = pieces[i]; bool last = i == pieces.Count - 1; TNode b;
			if (last && snap != null) b = snap;
			else { var e = TrackGeo.Point(p, p.L); b = new TNode { Id = NextId++, X = e.x, Z = e.z, Y = TrackGeo.Y(p, p.L), H = TrackGeo.WrapPi(e.h), G = TrackGeo.Grade(p, p.L) }; Nodes.Add(b); }
			Segs.Add(new Seg { Id = NextId++, A = prev.Id, B = b.Id, X0 = p.X0, Z0 = p.Z0, H0 = p.H0, K = p.K, L = p.L, Y0 = p.Y0, Y1 = p.Y1, G0 = p.G0, G1 = p.G1, Prof = p.Prof, Spans = p.Spans, Pend = pend });
			prev = b;
		}
		RaiseChanged();
		return prev;
	}

	/// cuts a piece in two at distance t (a junction there): the new node in between. pushUndo false when the caller already did.
	public TNode Split(Seg s, float t, bool pushUndo = true)
	{
		t = Math.Clamp(t, 1f, s.L - 1f);
		if (pushUndo) PushUndo();
		var q = TrackGeo.Point(s, t);
		var n = new TNode { Id = NextId++, X = q.x, Z = q.z, Y = TrackGeo.Y(s, t), H = TrackGeo.WrapPi(q.h), G = TrackGeo.Grade(s, t) };
		Nodes.Add(n);
		float[] Prof(float a, float b) { int m = Math.Max(2, (int)MathF.Ceiling((b - a) / 4)); var r = new float[m + 1]; for (int i = 0; i <= m; i++) r[i] = TrackGeo.Y(s, a + (b - a) * i / m); return r; }
		List<Span> Spans(float a, float b)
		{
			if (s.Spans == null) return null;
			var r = s.Spans.Where(sp => sp.T1 > a && sp.T0 < b).Select(sp => new Span { T0 = Math.Max(sp.T0, a) - a, T1 = Math.Min(sp.T1, b) - a, Type = sp.Type, Style = sp.Style }).Where(sp => sp.T1 - sp.T0 > 0.5f).ToList();
			return r.Count > 0 ? r : null;
		}
		var p1 = Prof(0, t); var p2 = Prof(t, s.L);
		var a = new Seg { Id = NextId++, A = s.A, B = n.Id, X0 = s.X0, Z0 = s.Z0, H0 = s.H0, K = s.K, L = t, Prof = p1, Y0 = p1[0], Y1 = p1[^1], Spans = Spans(0, t), Wear = s.Wear };
		var b = new Seg { Id = NextId++, A = n.Id, B = s.B, X0 = q.x, Z0 = q.z, H0 = q.h, K = s.K, L = s.L - t, Prof = p2, Y0 = p2[0], Y1 = p2[^1], Spans = Spans(t, s.L), Wear = s.Wear };
		int i = Segs.IndexOf(s); Segs[i] = a; Segs.Insert(i + 1, b);
		foreach (var st in Stations) if (st.Seg == s.Id) { if (st.T <= t) st.Seg = a.Id; else { st.Seg = b.Id; st.T -= t; } }
		foreach (var g in Signals) if (g.Seg == s.Id) { if (g.T <= t) g.Seg = a.Id; else { g.Seg = b.Id; g.T -= t; } }
		return n;
	}

	/// the piece nearest (x, z) within reach: the piece, the distance along it and the distance from it
	public (Seg seg, float t, float d)? NearestOnTrack(float x, float z, float reach)
	{
		(Seg, float, float)? best = null;
		foreach (var s in Segs)
		{
			var (t, d) = TrackGeo.Nearest(s, x, z);
			if (t < -0.5f || t > s.L + 0.5f || d > reach) continue;
			if (best == null || d < best.Value.Item3) best = (s, Math.Clamp(t, 0, s.L), d);
		}
		return best;
	}

	public void RemoveSeg(int id)
	{
		PushUndo();
		var s = Segs.Find(q => q.Id == id); Segs.RemoveAll(q => q.Id == id);
		int ns = Stations.RemoveAll(q => q.Seg == id); TidyTwins(); Signals.RemoveAll(q => q.Seg == id); if (ns > 0) Log.Info($"{ns} station(s) on it removed too");
		Nodes.RemoveAll(n => Links(n.Id) == 0);
		Log.Info($"track piece removed ({(s != null ? s.L : 0):0} m)");
		RaiseChanged();
	}

	/// the neighbour piece at a node continues a tunnel (then there is no portal there)
	public bool TunnelContinues(Seg seg, bool atEnd)
	{
		int nid = atEnd ? seg.B : seg.A;
		foreach (var o in Segs)
		{
			if (o == seg) continue;
			if (o.A == nid) { var sp = TrackGeo.SpanAt(o.Spans, 0); if (sp != null && sp.Type == 't') return true; }
			if (o.B == nid) { var sp = TrackGeo.SpanAt(o.Spans, o.L); if (sp != null && sp.Type == 't') return true; }
		}
		return false;
	}

	/// the earthworks: H from H0 with every piece cut in. Mask (0..255) marks the track bed and its slopes for the ground shader
	/// (gravel / bare earth), Hole the cells opened at tunnel mouths, Tun the ground over tunnels. Returns the changed cell rectangle.
	public Rect2I Carve(Terrain T)
	{
		int N = T.N; float cs = T.cs; var H = T.H;
		T.TrackMask ??= new byte[N * N]; T.Hole ??= new byte[N * N]; T.TunMask ??= new byte[N * N];
		var mask = T.TrackMask; var hole = T.Hole; var tun = T.TunMask;
		// start again from the generated ground where the track was or is
		var dirty = T.CarveDirty; Array.Clear(mask); Array.Clear(hole); Array.Clear(tun);
		float hw = FormationWidth / 2 + cs * 1.05f, emb = EmbSlope, cut = CutSlope, reach = 70;
		var area = new List<(int i0, int i1, int j0, int j1)>();
		foreach (var s in Segs)
		{
			float x0 = 1e9f, z0 = 1e9f, x1 = -1e9f, z1 = -1e9f;
			for (int i = 0; i <= 40; i++) { var p = TrackGeo.Point(s, s.L * i / 40); x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x); z0 = Math.Min(z0, p.z); z1 = Math.Max(z1, p.z); }
			area.Add((Math.Clamp((int)MathF.Floor((x0 - reach) / cs), 0, N - 1), Math.Clamp((int)MathF.Ceiling((x1 + reach) / cs), 0, N - 1),
				Math.Clamp((int)MathF.Floor((z0 - reach) / cs), 0, N - 1), Math.Clamp((int)MathF.Ceiling((z1 + reach) / cs), 0, N - 1)));
		}
		// reset the old and new areas to the generated ground
		int ri0 = N, ri1 = -1, rj0 = N, rj1 = -1;
		void Grow(int i0, int i1, int j0, int j1) { ri0 = Math.Min(ri0, i0); ri1 = Math.Max(ri1, i1); rj0 = Math.Min(rj0, j0); rj1 = Math.Max(rj1, j1); }
		foreach (var r in area) Grow(r.i0, r.i1, r.j0, r.j1);
		if (dirty.Size.X > 0) Grow(dirty.Position.X, dirty.End.X, dirty.Position.Y, dirty.End.Y);
		if (ri1 < 0) return new Rect2I();
		for (int j = rj0; j <= rj1; j++) Array.Copy(T.H0, j * N + ri0, H, j * N + ri0, ri1 - ri0 + 1);
		for (int si = 0; si < Segs.Count; si++)
		{
			var s = Segs[si]; var (i0, i1, j0, j1) = area[si];
			bool contA = TunnelContinues(s, false), contB = TunnelContinues(s, true);
			for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
				{
					float x = (i + 0.5f) * cs, z = (j + 0.5f) * cs; var (t, d) = TrackGeo.Nearest(s, x, z);
					if (t < -3 || t > s.L + 3) continue;
					float tc = Math.Clamp(t, 0, s.L);
					if (t != tc) { var q = TrackGeo.Point(s, tc); d = MathF.Sqrt((x - q.x) * (x - q.x) + (z - q.z) * (z - q.z)); }
					if (d > hw + reach) continue;
					int k = j * N + i; var sp = TrackGeo.SpanAt(s.Spans, tc);
					if (sp != null && sp.Type == 't')
					{
						bool oA = !(sp.T0 < 0.01f && contA), oB = !(sp.T1 > s.L - 0.01f && contB);
						float e = Math.Min(oA ? tc - sp.T0 : 99, oB ? sp.T1 - tc : 99);
						if (d < 4.8f && e < 3.5f) { hole[k] = 1; H[k] = Math.Min(H[k], TrackGeo.Y(s, tc) - TrackGeo.FormationDrop); mask[k] = 255; continue; }
						if (e > 1.2f && d < 20 && t == tc)
						{
							bool pt = e < 9; float yc = TrackGeo.Y(s, tc) + (pt ? TrackGeo.TunPortal + 0.6f : TrackGeo.TunCy + TrackGeo.TunR + 2.2f) - Math.Max(0, d - (pt ? 8.5f : 5)) * 0.75f;
							if (yc > H[k]) { float w = Math.Clamp((20 - d) / (20 - (pt ? 8.5f : 5)), 0, 1); H[k] += Math.Min(yc - H[k], 14) * w * w * (3 - 2 * w); }
							byte tv = (byte)MathF.Round(255 * Math.Clamp(1 - (d - 12) / 8, 0, 1)); if (tv > tun[k]) tun[k] = tv;
						}
						continue;
					}
					if (sp != null && sp.Type == 'b') { if (d < hw + 3 && mask[k] < 25) mask[k] = 25; continue; }
					float yF = TrackGeo.Y(s, tc) - TrackGeo.FormationDrop - 0.35f;   // a little under the bed: the coarse ground must not rise through the ballast
					if (d <= hw) { H[k] = yF; mask[k] = 255; }
					else
					{
						float dd = d - hw; H[k] = Math.Clamp(H[k], yF - dd * emb, yF + dd * cut);
						byte m = (byte)MathF.Round(255 * Math.Clamp(1 - dd / 3, 0, 1)); if (m > mask[k]) mask[k] = m;
					}
				}
		}
		CarveStations(T);
		var cur = new Rect2I(ri0, rj0, ri1 - ri0, rj1 - rj0);
		// next time, also reset where the track is now (it may be removed)
		int ci0 = N, ci1 = -1, cj0 = N, cj1 = -1;
		foreach (var r in area) { ci0 = Math.Min(ci0, r.i0); ci1 = Math.Max(ci1, r.i1); cj0 = Math.Min(cj0, r.j0); cj1 = Math.Max(cj1, r.j1); }
		T.CarveDirty = ci1 < 0 ? new Rect2I() : new Rect2I(ci0, cj0, ci1 - ci0, cj1 - cj0);
		return cur;
	}
}
