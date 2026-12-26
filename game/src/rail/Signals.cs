using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Junctions, points, signals and routing (the web version's js/network.js: junction, next, flip, succ, distMap, buildBlocks,
// blockAt). A junction is a node with three pieces: the two leaving closest together are the branches (left first, seen from
// the trunk), the other is the trunk. A train coming from the trunk takes the branch the points are set to (TNode.Sw); one
// coming from a branch goes to the trunk and sets the points as it trails through. Signals cut the track into blocks.
public partial class TrackNet
{
	public sealed class Junc { public Seg Trunk; public Seg[] Branches; }
	// (the drawing asks for points and links on worker threads: the lists are replaced, never emptied or filled while another reads them)
	volatile System.Collections.Concurrent.ConcurrentDictionary<int, Junc> jc = new();
	readonly Dictionary<(int, int, float), Dictionary<int, float>> dms = new();
	(Dictionary<int, float[]> sig, Dictionary<string, string> parent)? blocks; readonly Dictionary<int, Signal[]> sigsOn = new(); readonly Dictionary<int, string[]> names = new();

	/// forget everything worked out from the layout (called on every change)
	public void ClearRouting() { jc = new(); dms.Clear(); blocks = null; linked = null; diamonds = null; }

	sealed record AtNodes(Dictionary<int, List<Seg>> At, List<Seg> Of, int N); volatile AtNodes linked;   // the pieces at each node, until the track changes
	/// the pieces that meet at a node (a kept list: do not change it)
	public List<Seg> Linked(int nid)
	{
		var now = linked; if (now == null || now.Of != Segs || now.N != Segs.Count)
		{
			var links = new Dictionary<int, List<Seg>>(); int n = Segs.Count;
			foreach (var s in Segs) { if (s.Pend) continue; foreach (int k in s.A == s.B ? new[] { s.A } : new[] { s.A, s.B }) { if (!links.TryGetValue(k, out var l)) links[k] = l = new(); l.Add(s); } }
			linked = now = new AtNodes(links, Segs, n);
		}
		return now.At.TryGetValue(nid, out var r) ? r : none;
	}
	static readonly List<Seg> none = new();

	public Junc Junction(int nid)
	{
		var had = jc; if (had.TryGetValue(nid, out var J)) return J;
		var ss = Linked(nid); J = null;
		if (ss.Count == 3)
		{
			var d = ss.Select(s => LeaveDir(s, nid)).ToArray(); int bi = 0, bj = 1; float bd = 9;
			for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++) { float df = MathF.Abs(TrackGeo.WrapPi(d[i] - d[j])); if (df < bd) { bd = df; bi = i; bj = j; } }
			int ti = 3 - bi - bj; float bas = d[ti] + MathF.PI;
			var br = new[] { ss[bi], ss[bj] }.OrderByDescending(s => TrackGeo.WrapPi(LeaveDir(s, nid) - bas)).ToArray();
			J = new Junc { Trunk = ss[ti], Branches = br };
		}
		had[nid] = J; return J;
	}

	public IEnumerable<TNode> Junctions() => Nodes.Where(n => Linked(n.Id).Count == 3);

	/// the piece a train on `seg` takes on at node `nid` (null: the end of the line); setSw: trailing through sets the points
	public Seg Next(Seg seg, int nid, bool setSw)
	{
		Seg one = null; int c = 0; foreach (var s in Linked(nid)) if (s != seg) { one ??= s; c++; }
		if (c <= 1) return one;
		var J = Junction(nid); if (J == null) return one;
		var n = Node(nid);
		if (seg != J.Trunk) { if (setSw && n != null) { int i = Array.IndexOf(J.Branches, seg); if (i >= 0) n.Sw = i; } return J.Trunk; }
		return J.Branches[Math.Clamp(n?.Sw ?? 0, 0, 1)];
	}

	/// throw the points (the caller refuses when a train stands on them)
	public bool Flip(TNode n) { if (Junction(n.Id) == null) return false; n.Sw = (n.Sw + 1) % 2; RaiseChanged(); return true; }

	/// where a train on seg running in dir (+1 towards B) can go next: (piece, its direction, extra cost: 30 for turning back at an end)
	public List<(Seg s, int d, float ex)> Succ(Seg seg, int dir)
	{
		int node = dir > 0 ? seg.B : seg.A;
		var ss = Linked(node).Where(q => q != seg).ToList();
		if (ss.Count == 0) return new() { (seg, -dir, 30) };
		(Seg, int, float) Ent(Seg q) => (q, q.A == node ? 1 : -1, 0);
		var J = Junction(node);
		if (J != null && seg == J.Trunk) return J.Branches.Select(Ent).ToList();
		var n2 = Next(seg, node, false); return n2 != null ? new() { Ent(n2) } : new();
	}

	/// the key of a piece run in a direction (+1 towards B) in a DistMap
	public static int K(Seg q, int d) => q.Id * 2 + (d > 0 ? 1 : 0);

	/// distance (m) from the start of every (piece, direction) to the station along the track, choosing the points freely
	public Dictionary<int, float> DistMap(Station st)
	{
		var key = (st.Id, st.Seg, st.T);
		if (dms.TryGetValue(key, out var dist)) return dist;
		var pred = new Dictionary<int, List<(Seg, int, float)>>(); dist = new();
		foreach (var q in Segs) { if (q.Pend) continue; foreach (int d in new[] { 1, -1 }) foreach (var (s2, d2, ex) in Succ(q, d)) { if (s2.Shut && !q.Shut) continue; var k2 = K(s2, d2); if (!pred.TryGetValue(k2, out var l)) pred[k2] = l = new(); l.Add((q, d, ex)); } }
		var ds = SegById(st.Seg);
		if (ds != null)
		{
			var H = new PriorityQueue<(Seg, int), float>();
			void Push(Seg q, int d, float v) { var k = K(q, d); if (v < (dist.TryGetValue(k, out var o) ? o : float.MaxValue)) { dist[k] = v; H.Enqueue((q, d), v); } }
			Push(ds, 1, st.T); Push(ds, -1, ds.L - st.T);
			while (H.TryDequeue(out var e, out float v))
			{
				var (q, d) = e; if (v > dist[K(q, d)]) continue;
				if (pred.TryGetValue(K(q, d), out var ps)) foreach (var (pq, pd, ex) in ps) Push(pq, pd, v + pq.L + ex);
			}
		}
		dms[key] = dist; return dist;
	}
	/// distance to the station for a train on seg at t running in dir (+1 towards B); null: it cannot get there
	public float? DistTo(Station st, Seg seg, float t, int dir) => DistMap(st).TryGetValue(K(seg, dir), out var v) ? v - (dir > 0 ? t : seg.L - t) : null;

	// ---- blocks: the track between signals, joined at nodes
	void BuildBlocks()
	{
		var sig = new Dictionary<int, float[]>(); var parent = new Dictionary<string, string>();
		string Find(string k) { while (parent[k] != k) { parent[k] = parent[parent[k]]; k = parent[k]; } return k; }
		foreach (var s in Segs) { var ts = Signals.Where(g => g.Seg == s.Id).Select(g => g.T).OrderBy(t => t).ToArray(); sig[s.Id] = ts; for (int i = 0; i <= ts.Length; i++) parent[s.Id + ":" + i] = s.Id + ":" + i; }
		foreach (var nd in Nodes)
		{
			var keys = Linked(nd.Id).Select(s => s.Id + ":" + (s.A == nd.Id ? 0 : sig[s.Id].Length)).ToList();
			for (int i = 1; i < keys.Count; i++) parent[Find(keys[0])] = Find(keys[i]);
		}
		foreach (var k in parent.Keys.ToList()) Find(k);
		blocks = (sig, parent); names.Clear(); foreach (var (id, ts) in sig) { var n = names[id] = new string[ts.Length + 1]; for (int i = 0; i < n.Length; i++) n[i] = Find(id + ":" + i); }
		sigsOn.Clear(); foreach (var g in Signals.GroupBy(g => g.Seg)) sigsOn[g.Key] = g.OrderBy(q => q.T).ToArray();
	}
	/// the block a point of the track is in (the same string for every point between the same signals)
	public string BlockAt(int sid, float t)
	{
		if (blocks == null) BuildBlocks();
		if (!blocks.Value.sig.TryGetValue(sid, out var ts)) return null;
		int i = 0; while (i < ts.Length && t > ts[i]) i++; return names[sid][i];
	}
	/// the blocks a piece lies in, from its start
	public string[] BlocksOn(int sid) { if (blocks == null) BuildBlocks(); return names.TryGetValue(sid, out var n) ? n : Array.Empty<string>(); }
	/// the signals on a piece in the order a train running in dir meets them
	public IEnumerable<Signal> SignalsOn(int sid, int dir)
	{
		if (blocks == null) BuildBlocks(); if (!sigsOn.TryGetValue(sid, out var a)) yield break;
		for (int i = dir > 0 ? 0 : a.Length - 1; i >= 0 && i < a.Length; i += dir) yield return a[i];
	}
	public int BlockCount() { if (blocks == null) BuildBlocks(); var p = blocks.Value.parent; return p.Keys.Count(k => p[k] == k); }

	// ---- editing signals
	/// where a signal beside a platform had better stand: just past where a train stops, when there is room for that before the points (else a train at the platform stands over it, with its nose on the line behind it)
	public (Seg seg, float t, int dir) PastPlatform(Seg s, float t, int dir)
	{
		// the way on, as far as the next points
		float room = 0; { var q = s; float at = t; int d = dir; for (int g = 0; g < 100 && room < 300; g++) { room += d > 0 ? q.L - at : at; int node = d > 0 ? q.B : q.A; if (Junction(node) != null) break; var n = Next(q, node, false); if (n == null) return (s, t, dir); d = n.A == node ? 1 : -1; at = d > 0 ? 0 : n.L; q = n; } }
		foreach (var st in Stations)
			for (float back = 0; back < 95; back += 2)
			{
				var p = Advance(s, t, -dir, back); if (p.blocked) break; if (p.seg.Id != st.Seg || MathF.Abs(p.t - st.T) > 1.05f) continue;
				float move = Math.Max(62, st.Len / 2 + 10) - back;   // (an engine and three coaches that ran in as far as the buffers stands 53 m past the marker)
				 if (move <= 0 || room - move < 22) break; var to = Advance(s, t, dir, move); return to.blocked ? (s, t, dir) : (to.seg, to.t, to.dir);
			}
		return (s, t, dir);
	}

	public Signal AddSignal(Seg s, float t, int dir = 1) { PushUndo(); foreach (var x in DiamondsOn(s.Id)) { float d = t - x.T(s), r = x.R + 1; if (MathF.Abs(d) < r) t = d < 0 && x.T(s) > r || x.T(s) + r > s.L ? x.T(s) - r : x.T(s) + r; } var g = new Signal { Id = NextId++, Seg = s.Id, T = Math.Clamp(t, 0.5f, s.L - 0.5f), Dir = dir }; Signals.Add(g); RaiseChanged(); return g; }
	/// turn it round, and out of the way of a platform it now stands beside (true: it moved)
	public bool TurnSignalClear(Signal g, int dir) { var s = SegById(g.Seg); var (ps, pt, pd) = PastPlatform(s, g.T, dir); if (ps == s && MathF.Abs(pt - g.T) < 0.5f) { TurnSignal(g, dir); return false; } PushUndo(); var q = Signals.Find(x => x.Id == g.Id); (q.Seg, q.T, q.Dir) = (ps.Id, pt, pd); RaiseChanged(); return true; }
	public void TurnSignal(Signal g, int dir) { PushUndo(); var q = Signals.Find(x => x.Id == g.Id); if (q != null) q.Dir = dir; RaiseChanged(); }
	/// signals for a new passing loop (its second track, joined at both ends): one at each end of both tracks, just clear of the points, so that trains
	/// can pass each other there; part of the same undo step. None when signals stand there already or no train fits between them. How many were placed
	public int LoopSignals(List<Seg> laid)
	{
		if (laid.Count == 0) return 0; var put = new List<Signal>(); var ends = new[] { laid[0].A, laid[^1].B };
		foreach (int nid in ends)
		{
			var J = Junction(nid); if (J == null || !J.Branches.Any(laid.Contains)) return 0;
			(Seg seg, float t, int dir, bool blocked) At(Seg b, float d) => Advance(b, b.A == nid ? 0 : b.L, b.A == nid ? 1 : -1, d);
			float d = 10; for (; d < 90; d += 1) { var (p, q) = (At(J.Branches[0], d), At(J.Branches[1], d)); if (p.blocked || q.blocked) return 0; var (u, v) = (TrackGeo.Point(p.seg, p.t), TrackGeo.Point(q.seg, q.t)); if ((u.x - v.x) * (u.x - v.x) + (u.z - v.z) * (u.z - v.z) > 4.2f * 4.2f) break; }
			foreach (var b in J.Branches) { var a = At(b, d + 4); put.Add(new Signal { Seg = a.seg.Id, T = Math.Clamp(a.t, 0.5f, a.seg.L - 0.5f), Dir = -a.dir }); if (Signals.Any(g => g.Seg == a.seg.Id || g.Seg == b.Id)) return 0; }
		}
		if (laid.Sum(q => q.L) < 150) return 0;
		foreach (var g in put) { g.Id = NextId++; Signals.Add(g); } RaiseChanged(); return put.Count;
	}
	public void TouchSignals() { ClearRouting(); RaiseChanged(); }
	public void RemoveSignal(Signal g) { PushUndo(); Signals.Remove(g); RaiseChanged(); }
	public Signal SignalNear(float x, float z, float reach)
	{
		Signal best = null; float bd = reach;
		foreach (var g in Signals) { var s = SegById(g.Seg); if (s == null) continue; var q = TrackGeo.Point(s, g.T); float d = MathF.Sqrt((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z)); if (d < bd) { bd = d; best = g; } }
		return best;
	}
	public TNode JunctionNear(float x, float z, float reach)
	{
		TNode best = null; float bd = reach;
		foreach (var n in Junctions()) { float d = MathF.Sqrt((n.X - x) * (n.X - x) + (n.Z - z) * (n.Z - z)); if (d < bd) { bd = d; best = n; } }
		return best;
	}
}
