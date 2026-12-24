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
	public static float FormationWidth = 5f, EmbSlope = 0.65f, CutSlope = 1.2f, TrackCutSlope = 2.6f;   // the line cuts in steeply: only its own width, the scenery stays (stations keep CutSlope)

	// where each id stands in its list: checked on every use and found again when it moved, so it is right after any change
	int[] nodeAt = new int[256], segAt = new int[256];
	static bool Fits(ref int[] at, int id) { if (id < 0) return false; if (id >= at.Length) { if (id > 1 << 22) return false; Array.Resize(ref at, Math.Max(id + 64, at.Length * 2)); } return true; }
	public TNode Node(int id)
	{
		bool f = Fits(ref nodeAt, id); if (f) { int i = nodeAt[id]; if (i < Nodes.Count && Nodes[i].Id == id) return Nodes[i]; }
		for (int i = 0; i < Nodes.Count; i++) if (Nodes[i].Id == id) { if (f) nodeAt[id] = i; return Nodes[i]; } return null;
	}
	public Seg SegById(int id)
	{
		if (Siding != null && id == Siding.Id) return Siding; bool f = Fits(ref segAt, id); if (f) { int i = segAt[id]; if (i < Segs.Count && Segs[i].Id == id) return Segs[i]; }
		for (int i = 0; i < Segs.Count; i++) if (Segs[i].Id == id) { if (f) segAt[id] = i; return Segs[i]; } return null;
	}
	public int Links(int id) { int c = 0; foreach (var s in Segs) if (s.A == id || s.B == id) c++; return c; }
	public IEnumerable<TNode> FreeEnds()
	{
		var d = new Dictionary<int, int>(Nodes.Count); foreach (var s in Segs) { d[s.A] = d.GetValueOrDefault(s.A) + 1; d[s.B] = d.GetValueOrDefault(s.B) + 1; }
		return Nodes.Where(n => d.GetValueOrDefault(n.Id) < 2);
	}
	/// the piece that ends in this free end (null: none, or the line goes on)
	public Seg LastPiece(TNode n) { Seg r = null; foreach (var s in Segs) if (s.A == n.Id || s.B == n.Id) { if (r != null) return null; r = s; } return r; }
	public float Length() => Segs.Where(s => !s.Pend).Sum(s => s.L);
	public void RaiseChanged() { ver++; ClearRouting(); Changed?.Invoke(); }
	public int UndoCount => undo.Count;

	public void PushUndo() { Settle?.Invoke(); paid.Push(0); undo.Push((Nodes.Select(n => new TNode { Id = n.Id, X = n.X, Z = n.Z, Y = n.Y, H = n.H, G = n.G, Sw = n.Sw }).ToList(), Segs.ToList(), NextId,
		Stations.Select(q => q.Clone()).ToList(), Signals.Select(q => q.Clone()).ToList())); }
	/// what the last change cost (Money.Check tells): undoing it gives exactly that back
	public Action Settle; public Action<double, List<Station>> Undone; readonly Stack<double> paid = new(); public void Paid(double c) { if (paid.Count > 0 && c != 0) paid.Push(paid.Pop() + c); }
	public bool Undo() { if (undo.Count == 0) return false; Settle?.Invoke(); double back = paid.Pop(); var st0 = Stations; var named = Stations.ToDictionary(s => s.Id, s => s.Name); (Nodes, Segs, NextId, Stations, Signals) = undo.Pop(); foreach (var s in Stations) if (named.TryGetValue(s.Id, out var n)) s.Name = n; Undone?.Invoke(back, st0); RaiseChanged(); return true; }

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
		// a new free end looks out of the track (the node before a piece looked along it: the next piece would run back over the line)
		if (s != null) foreach (var n in Nodes) if ((n.Id == s.A || n.Id == s.B) && LastPiece(n) is { } q)
				{ bool atB = q.B == n.Id; n.H = TrackGeo.WrapPi(TrackGeo.Point(q, atB ? q.L : 0).h + (atB ? 0 : Mathf.Pi)); n.G = TrackGeo.Grade(q, atB ? q.L : 0) * (atB ? 1 : -1); }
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
		if (reset.Count == 0) return new Rect2I();
		int ri0 = N, ri1 = -1, rj0 = N, rj1 = -1;
		foreach (var pg in reset) { G.Reset(pg); ri0 = Math.Min(ri0, pg.Pi * Grid.P); ri1 = Math.Max(ri1, Math.Min(N - 1, pg.Pi * Grid.P + Grid.P - 1)); rj0 = Math.Min(rj0, pg.Pj * Grid.P); rj1 = Math.Max(rj1, Math.Min(N - 1, pg.Pj * Grid.P + Grid.P - 1)); }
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
					var sp = TrackGeo.SpanAt(s.Spans, tc); float h = G.H(i, j);
					if (sp != null && sp.Type == 't')
					{
						bool oA = !(sp.T0 < 0.01f && contA), oB = !(sp.T1 > s.L - 0.01f && contB);
						float e = Math.Min(oA ? tc - sp.T0 : 99, oB ? sp.T1 - tc : 99);
						if (d < 4.8f && e < 3.5f) { G.SetHole(i, j, 1); G.SetH(i, j, Math.Min(h, TrackGeo.Y(s, tc) - TrackGeo.FormationDrop)); G.SetMask(i, j, 255); continue; }
						if (e > 1.2f && d < 20 && t == tc)
						{
							bool pt = e < 9; float yc = TrackGeo.Y(s, tc) + (pt ? TrackGeo.TunPortal + 0.6f : TrackGeo.TunCy + TrackGeo.TunR + 2.2f) - Math.Max(0, d - (pt ? 8.5f : 5)) * 0.75f;
							if (yc > h) { float w = Math.Clamp((20 - d) / (20 - (pt ? 8.5f : 5)), 0, 1); G.SetH(i, j, h + Math.Min(yc - h, 14) * w * w * (3 - 2 * w)); }
							byte tv = (byte)MathF.Round(255 * Math.Clamp(1 - (d - 12) / 8, 0, 1)); if (tv > G.Tun(i, j)) G.SetTun(i, j, tv);
						}
						continue;
					}
					if (sp != null && sp.Type == 'b') { float top = TrackGeo.Y(s, tc) - TrackGeo.FormationDrop - 0.35f + Math.Max(0, d - hw) * cut; if (d < hw + 8 && h > top && G.H0(i, j) > top) G.SetH(i, j, top); if (d < hw + 3 && G.Mask(i, j) < 25) G.SetMask(i, j, 25); continue; }   // (a low hump under the deck is dug away)
					float yF = TrackGeo.Y(s, tc) - TrackGeo.FormationDrop - 0.35f;   // a little under the bed: the coarse ground must not rise through the ballast
					if (d <= hw) { G.SetH(i, j, yF); G.SetMask(i, j, 255); }
					else
					{
						float dd = d - hw; float nh = Math.Clamp(h, yF - dd * emb, dd <= cs ? yF + dd * cut : float.MaxValue); if (nh != h) G.SetH(i, j, nh);   // cuts: one cell past the bed at most (the scenery stays; deep ones get steep sides)
						byte m = (byte)MathF.Round(255 * Math.Clamp(1 - dd / 3, 0, 1)); if (m > G.Mask(i, j)) G.SetMask(i, j, m);
					}
				}
		}
		CarveStations(T);
		return new Rect2I(ri0, rj0, ri1 - ri0, rj1 - rj0);
	}
}
