using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// A line straight across another at the same height: a diamond crossing (plan, G2). There is nothing to place or to save: where two pieces cross at one height, there
// is one. For the trains it is a short block of its own: who comes near claims it when it is free and it can go right over it; the other waits before it.
public partial class TrackNet
{
	/// R: this far from the middle, along either line, a train is in the other one's way
	public sealed class Diamond { public Seg A, B; public float Ta, Tb, X, Z, Y, R, Angle; public string Key; public Vector3 At => new(X, Y, Z); public Seg Other(Seg s) => s == A ? B : A; public float T(Seg s) => s == A ? Ta : Tb; }
	public const float DiamondAngle = 0.157f, DiamondStep = 0.3f;   // at least 9°: flatter, the wheels would have nothing to guide them; heights this near are the same
	List<Diamond> diamonds; readonly Dictionary<int, List<Diamond>> diamondsOn = new(); static readonly List<Diamond> noDiamonds = new();

	static float ReachOf(float angle) => SideRoom / MathF.Sin(angle) + 1.5f;
	/// where two pieces cross in plan, seen from above: how far along each, and the angle between them (at most a right angle)
	internal static IEnumerable<(float ta, float tb, float angle)> Meets(Seg a, Seg b)
	{
		var m = TrackGeo.Point(a, a.L / 2); var o = TrackGeo.Point(b, b.L / 2); float far = (a.L + b.L) / 2 + 1; if ((m.x - o.x) * (m.x - o.x) + (m.z - o.z) * (m.z - o.z) > far * far) yield break;
		(float side, float u, float d) At(float t) { var q = TrackGeo.Point(a, t); var (u, d) = TrackGeo.Nearest(b, q.x, q.z); var p = TrackGeo.Point(b, u); return ((q.x - p.x) * -MathF.Sin(p.h) + (q.z - p.z) * MathF.Cos(p.h), u, d); }
		int n = Math.Max(1, (int)MathF.Ceiling(a.L / 3)); var was = At(0);
		for (int i = 1; i <= n; i++)
		{
			float t0 = a.L * (i - 1) / n, t1 = a.L * i / n; var now = At(t1); var from = was; was = now; if (from.side < 0 == now.side < 0 || from.d > 8 || now.d > 8) continue;
			for (int k = 0; k < 18; k++) { float t = (t0 + t1) / 2; if (At(t).side < 0 == from.side < 0) t0 = t; else t1 = t; }
			float ta = (t0 + t1) / 2, tb = At(ta).u; if (tb < 0 || tb >= b.L) continue; float s = MathF.Abs(MathF.Sin(TrackGeo.Point(a, ta).h - TrackGeo.Point(b, tb).h)); yield return (ta, tb, MathF.Asin(Math.Min(1, s)));
		}
	}

	/// so near the loose end of a line that a train there would stand on the crossing
	bool AtLooseEnd(Seg s, float t) => t < 5 && Links(s.A) == 1 || t > s.L - 5 && Links(s.B) == 1;

	/// how far from the crossing a train on a still stands in the way of one on b: on a curve further than the angle says
	static float Foul(Seg a, float t, Seg b) { float r = 0; foreach (int dir in new[] { 1, -1 }) for (float d = 2; d < 60; d += 2) { float at = t + d * dir; if (at < 0 || at > a.L) break; var q = TrackGeo.Point(a, at); var (u, e) = TrackGeo.Nearest(b, q.x, q.z); if (e > 3.9f || u < 0 || u > b.L) break; r = Math.Max(r, d + 1); } return r; }

	/// all of them, until the track changes
	public List<Diamond> Diamonds
	{
		get
		{
			if (diamonds != null) return diamonds; var l = new List<Diamond>(); diamondsOn.Clear();
			for (int i = 0; i < Segs.Count; i++) for (int j = i + 1; j < Segs.Count; j++)
				{
					var a = Segs[i]; var b = Segs[j]; if (a.Pend || b.Pend) continue; float dx = a.X0 - b.X0, dz = a.Z0 - b.Z0, far = a.L + b.L; if (dx * dx + dz * dz > far * far) continue;
					foreach (var (ta, tb, angle) in Meets(a, b))
					{
						float y = TrackGeo.Y(a, ta); if (angle < DiamondAngle - 0.01f || MathF.Abs(y - TrackGeo.Y(b, tb)) > DiamondStep + 0.05f || TrackGeo.SpanAt(a.Spans, ta) != null || TrackGeo.SpanAt(b.Spans, tb) != null) continue;
						var q = TrackGeo.Point(a, ta); l.Add(new Diamond { A = a, B = b, Ta = ta, Tb = tb, X = q.x, Z = q.z, Y = y, Angle = angle, R = Math.Max(ReachOf(angle), Math.Max(Foul(a, ta, b), Foul(b, tb, a))), Key = $"x{a.Id}:{b.Id}:{(int)ta}" });
					}
				}
			foreach (var d in l) foreach (var s in new[] { d.A, d.B }) { if (!diamondsOn.TryGetValue(s.Id, out var k)) diamondsOn[s.Id] = k = new(); k.Add(d); }
			return diamonds = l;
		}
	}
	public List<Diamond> DiamondsOn(int sid) => Diamonds.Count > 0 && diamondsOn.TryGetValue(sid, out var l) ? l : noDiamonds;

	public partial class Near
	{
		internal List<Seg> All = new(); internal List<Station> Stops = new(); List<(float x, float z, float h, float k, float r)> open;   // k: how it curves there
		
		/// the same track, but with room for the lines that cross here
		internal Near Crossed(List<(float x, float z, float h, float k, float r)> at) { var n = (Near)MemberwiseClone(); n.open = at; return n; }
		internal int Opens => open?.Count ?? 0;
		bool Opened(float x, float z) { if (open != null) foreach (var o in open) { float dx = x - o.x, dz = z - o.z, a = dx * MathF.Cos(o.h) + dz * MathF.Sin(o.h), l = dz * MathF.Cos(o.h) - dx * MathF.Sin(o.h); if (MathF.Abs(a) < o.r && MathF.Abs(l - o.k * a * a / 2) < 1.2f) return true; } return false; }
	}
}

public static partial class Planner
{
	/// brings a line to the height of the lines it crosses, where that is not far off (most: metres) and not too steep: what is then left out of the track in its way, or null
	static TrackNet.Near Across(BuildStart st, List<Piece> pieces, TNode snap, TrackNet.Near near, float most, float gmax, out string why)
	{
		why = null; if (near == null || near.Empty) return null; var hit = new List<(float s, float dy)>(); var open = new List<(float, float, float, float, float)>(); float s0 = 0, Lt = pieces.Sum(p => p.L);
		foreach (var p in pieces)
		{
			var a = new Seg { X0 = p.X0, Z0 = p.Z0, H0 = p.H0, K = p.K, L = p.L };
			foreach (var b in near.All) foreach (var (ta, tb, angle) in TrackNet.Meets(a, b))
				{
					float dy = TrackGeo.Y(b, tb) - TrackGeo.Y(p, ta); if (MathF.Abs(dy) >= TrackNet.HeadRoom || st.Fixed && s0 + ta < 6 || snap != null && s0 + ta > Lt - 6) continue; string at = $", {s0 + ta:0} m along";
					if (angle < TrackNet.DiamondAngle) { why = $"It crosses the other line at too flat an angle{at}: at least {Mathf.RadToDeg(TrackNet.DiamondAngle):0}°"; return null; }
					if (MathF.Abs(dy) > most) { why = $"Other track is in the way{at}, {MathF.Abs(dy):0.0} m {(dy > 0 ? "higher" : "lower")}: go over it with Up pieces, or come to its height and cross it there"; return null; }
					if (TrackGeo.SpanAt(b.Spans, tb) != null) { why = $"Lines can't cross at one height on a bridge or in a tunnel{at}"; return null; }
					if (near.Stops.Any(o => o.Seg == b.Id && MathF.Abs(o.T - tb) < o.Len / 2 + TrackNet.SideRoom / MathF.Sin(angle) + 2)) { why = $"A station is in the way{at}"; return null; }
					var q = TrackGeo.Point(b, tb); float sin = MathF.Sin(angle); hit.Add((s0 + ta, dy)); open.Add((q.x, q.z, q.h, b.K, (TrackNet.SideRoom + 1.5f) / sin * 1.7f + 4));
				}
			s0 += p.L;
		}
		if (hit.Count == 0) return null; hit = hit.OrderBy(h => h.s).ToList(); if (!st.Fixed) st.Y += hit[0].dy;
		// the heights it had, and gently up or down to each crossing: level with itself there and at the ends that are fixed
		var via = new List<(float s, float d)> { (0, st.Fixed ? 0 : hit[0].dy) }; via.AddRange(hit); via.Add((Lt, snap != null ? 0 : hit[^1].dy));
		float D(float s) { for (int i = 1; i < via.Count; i++) if (s <= via[i].s || i == via.Count - 1) { var (a, b) = (via[i - 1], via[i]); float u = b.s - a.s < 0.01f ? 1 : Math.Clamp((s - a.s) / (b.s - a.s), 0, 1); return a.d + (b.d - a.d) * u * u * (3 - 2 * u); } return 0; }
		s0 = 0; bool steep = false;
		foreach (var p in pieces)
		{
			int n = Math.Max(2, (int)MathF.Ceiling(p.L / 2)); var y = new float[n + 1]; for (int i = 0; i <= n; i++) y[i] = TrackGeo.Y(p, p.L * i / n) + D(s0 + p.L * i / n); s0 += p.L;
			for (int i = 1; i <= n; i++) steep |= MathF.Abs(y[i] - y[i - 1]) > gmax * 1.01f * p.L / n + 0.002f; p.Prof = y; p.Y0 = y[0]; p.Y1 = y[n]; p.G0 = (y[1] - y[0]) * n / p.L; p.G1 = (y[n] - y[n - 1]) * n / p.L;
		}
		if (steep) { why = $"Too steep to come to the height of the line it crosses, {hit[0].s:0} m along"; return null; }
		return near.Crossed(open);
	}
}
