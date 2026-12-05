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
	readonly Dictionary<int, Junc> jc = new();
	readonly Dictionary<string, Dictionary<string, float>> dms = new();
	(Dictionary<int, float[]> sig, Dictionary<string, string> parent)? blocks;

	/// forget everything worked out from the layout (called on every change)
	public void ClearRouting() { jc.Clear(); dms.Clear(); blocks = null; }

	public List<Seg> Linked(int nid) => Segs.Where(s => !s.Pend && (s.A == nid || s.B == nid)).ToList();

	public Junc Junction(int nid)
	{
		if (jc.TryGetValue(nid, out var J)) return J;
		var ss = Linked(nid); J = null;
		if (ss.Count == 3)
		{
			var d = ss.Select(s => LeaveDir(s, nid)).ToArray(); int bi = 0, bj = 1; float bd = 9;
			for (int i = 0; i < 3; i++) for (int j = i + 1; j < 3; j++) { float df = MathF.Abs(TrackGeo.WrapPi(d[i] - d[j])); if (df < bd) { bd = df; bi = i; bj = j; } }
			int ti = 3 - bi - bj; float bas = d[ti] + MathF.PI;
			var br = new[] { ss[bi], ss[bj] }.OrderByDescending(s => TrackGeo.WrapPi(LeaveDir(s, nid) - bas)).ToArray();
			J = new Junc { Trunk = ss[ti], Branches = br };
		}
		jc[nid] = J; return J;
	}

	public IEnumerable<TNode> Junctions() => Nodes.Where(n => Linked(n.Id).Count == 3);

	/// the piece a train on `seg` takes on at node `nid` (null: the end of the line); setSw: trailing through sets the points
	public Seg Next(Seg seg, int nid, bool setSw)
	{
		var ss = Linked(nid).Where(s => s != seg).ToList();
		if (ss.Count == 0) return null; if (ss.Count == 1) return ss[0];
		var J = Junction(nid); if (J == null) return ss[0];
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

	static string K(Seg q, int d) => q.Id + (d > 0 ? "+" : "-");

	/// distance (m) from the start of every (piece, direction) to the station along the track, choosing the points freely
	public Dictionary<string, float> DistMap(Station st)
	{
		string key = $"{st.Id}:{st.Seg}:{st.T}";
		if (dms.TryGetValue(key, out var dist)) return dist;
		var pred = new Dictionary<string, List<(Seg, int, float)>>(); dist = new();
		foreach (var q in Segs) { if (q.Pend) continue; foreach (int d in new[] { 1, -1 }) foreach (var (s2, d2, ex) in Succ(q, d)) { var k2 = K(s2, d2); if (!pred.TryGetValue(k2, out var l)) pred[k2] = l = new(); l.Add((q, d, ex)); } }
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
		blocks = (sig, parent);
	}
	/// the block a point of the track is in (the same string for every point between the same signals)
	public string BlockAt(int sid, float t)
	{
		if (blocks == null) BuildBlocks();
		var (sig, parent) = blocks.Value; if (!sig.TryGetValue(sid, out var ts)) return null;
		int i = 0; while (i < ts.Length && t > ts[i]) i++;
		var k = sid + ":" + i; while (parent[k] != k) k = parent[k]; return k;
	}
	public int BlockCount() { if (blocks == null) BuildBlocks(); var p = blocks.Value.parent; return p.Keys.Count(k => p[k] == k); }

	// ---- editing signals
	public Signal AddSignal(Seg s, float t) { PushUndo(); var g = new Signal { Id = NextId++, Seg = s.Id, T = Math.Clamp(t, 0.5f, s.L - 0.5f) }; Signals.Add(g); RaiseChanged(); return g; }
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
