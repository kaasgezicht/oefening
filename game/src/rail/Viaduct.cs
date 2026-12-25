using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// What a bridge is made of when the player leaves it to the land (docs/railway-style.md, C2): stone in the mountains, brick in the low land, steel over wide water, timber where it is low and short.
// One viaduct is one kind with one rhythm of arches, however many pieces of track lie on it
public static class Viaduct
{
	public const int ByLand = -1; public const float WideWater = 24, TimberHigh = 7.5f, TimberLong = 45, Relief = 100;
	public static string Name(int kind) => kind < 0 ? "by the land" : TrackView.BridgeNames[kind];
	public struct At { public float X, Z, Y, S; }   // a place on the line: its height, and how far along the line

	/// its height over the ground on the whole; the spans follow from that (0: not known, a bridge from an older save: each piece for itself)
	public static float High(List<At> l) => l.Count == 0 ? 0 : MathF.Max(1, l.Average(p => MathF.Max(0, p.Y - TrackView.Ground(p.X, p.Z))));
	/// the length of its spans: what suits the kind and the height, moved a little so that it goes a whole number of times into every piece of track on it, as evenly as that allows
	public static float SpanOf(int kind, float high, IEnumerable<float> pieces)
	{
		if (kind == 5) return 0; var (w0, lo, hi) = kind switch { 0 => (Math.Clamp(high * 0.9f, 9, 22), 8, 24), 1 => (Math.Clamp(high * 0.65f, 7, 15), 6, 17), 2 => (36f, 22, 48), 3 => (Math.Clamp(high * 1.1f, 14, 26), 12, 28), _ => (30f, 18, 40) };
		var l = pieces.Where(p => p > 6).ToList(); if (l.Count == 0) return w0; float best = w0, least = 1e9f;
		for (float w = MathF.Max(lo, w0 * 0.55f); w <= MathF.Min(hi, w0 * 1.35f); w += 0.25f)
		{
			float a = 1e9f, b = 0; foreach (float p in l) { float s = p / MathF.Max(1, MathF.Round(p / w)); a = MathF.Min(a, s); b = MathF.Max(b, s); }
			float bad = b / a - 1 + 0.5f * MathF.Abs(MathF.Log(w / w0)); if (bad < least) { least = bad; best = w; }
		}
		return best;
	}
	public static int Kind(List<At> l)
	{
		float wide = 0, from = -1, clear = 0, top = 0; int wets = 0; foreach (var p in l) { var w = TrackGeo.Water0(p.X, p.Z); if (w.presence > 0) { if (from < 0) from = p.S; wide = MathF.Max(wide, p.S - from); clear += p.Y - w.surface; wets++; } else from = -1; top = MathF.Max(top, p.Y - TrackGeo.Ground0(p.X, p.Z)); }
		if (wide > WideWater && (wide > 60 || wide > 0.35f * (l[^1].S - l[0].S))) return clear / wets > 9 ? 3 : 2;   // high over the water: girders under the track, low: a truss round it
		if (top <= TimberHigh && l[^1].S - l[0].S <= TimberLong) return 5; var m = l[l.Count / 2]; float lo = 1e9f, hi = -1e9f;
		for (int k = 0; k < 24; k++) { float a = k * Mathf.Tau / 12, r = k < 12 ? 130 : 260, g = TrackGeo.Ground0(m.X + MathF.Cos(a) * r, m.Z + MathF.Sin(a) * r); lo = MathF.Min(lo, g); hi = MathF.Max(hi, g); } return hi - lo > Relief ? 0 : 1;
	}
	/// the bridges of a plan, all of the kind asked for (or by the land)
	public static void Restyle(List<Piece> pieces, int kind)
	{
		var run = new List<Span>(); var pts = new List<At>(); float s0 = 0, end = -9; void Done() { if (run.Count > 0) { int k = kind < 0 ? Kind(pts) : kind; float w = SpanOf(k, run[0].H, run.Select(q => q.T1 - q.T0)); foreach (var sp in run) { sp.Style = k; sp.W = w; } } run.Clear(); pts.Clear(); }
		foreach (var p in pieces) { foreach (var sp in (p.Spans ?? new()).Where(q => q.Type == 'b').OrderBy(q => q.T0)) { if (s0 + sp.T0 - end > 1) Done(); run.Add(sp); for (float t = sp.T0; t <= sp.T1; t += 2) { var q = TrackGeo.Point(p, t); pts.Add(new At { X = q.x, Z = q.z, Y = TrackGeo.Y(p, t), S = s0 + t }); } end = s0 + sp.T1; } s0 += p.L; } Done();
	}
}
