using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Trein;

// What grows back beside a railway (docs/railway-style.md, C1 and C3): rocks and bushes round every tunnel mouth, up to the stone, and here and there on the slopes of cuttings and banks.
// Worked out on a worker thread whenever the ground has changed; the same track always gets the same ones, and nothing stands in the way of a train
public partial class DressView : Node3D
{
	const float Chunk = 128, End = 900; static readonly float[] From = { 0, 0, 90, 300, End };   // the level of detail shown from this distance on (the first one is too fine for a bush)
	public struct Spot { public float X, Y, Z, Size, Rot, Rnd; public bool Rock; }
	TrackNet net; Terrain T; Farms farms; Func<float, float, bool> built; bool moved = true, making; readonly Dictionary<(int, int), (int hash, List<Node> nodes)> shown = new();
	public List<Spot> Spots { get; private set; } = new(); public bool Busy => moved || making;
	public void Init(TrackNet n, Terrain t, Farms f, Func<float, float, bool> houseAt) { net = n; T = t; farms = f; built = houseAt; }
	public void GroundMoved() => moved = true;

	/// the places, from the track as it is now (any thread)
	static List<Spot> Make(Seg[] segs, List<Portal> ports, List<Vector2> stations, Terrain T, Farms farms)
	{
		var o = new List<Spot>(); static float R(int seed, int k) { uint h = (uint)(seed * 374761393 + k * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }
		static int At(float x, float z) => (int)MathF.Round(x) * 7919 + (int)MathF.Round(z) * 104729;
		// room for a train: so far from every track that does not lie in a tunnel here
		bool Clear(float x, float z, float r) { foreach (var g in segs) { if ((g.X0 - x) * (g.X0 - x) + (g.Z0 - z) * (g.Z0 - z) > (g.L + 12) * (g.L + 12)) continue; var (t, d) = TrackGeo.Nearest(g, x, z); if (d < 3.9f + r && t > -4 && t < g.L + 4 && TrackGeo.SpanAt(g.Spans, Math.Clamp(t, 0, g.L))?.Type != 't') return false; } return true; }
		void Put(float x, float z, float size, bool rock, int seed, float? on = null)
		{
			float r = size * (rock ? 0.9f : 0.8f); for (int k = 0; k < 5; k++) { float px = x + (k == 1 ? r : k == 2 ? -r : 0), pz = z + (k == 3 ? r : k == 4 ? -r : 0); if (on != null) break; foreach (var p in ports) if (MathF.Abs(p.X - px) < 40 && MathF.Abs(p.Z - pz) < 40 && p.In(px, pz, 0.15f)) return; }
			if (!Clear(x, z, r)) return; if (T.SampleWater(x, z) is { presence: > 0 } || farms?.FieldAt(x, z) != null) return; foreach (var s in stations) if (s.DistanceSquaredTo(new(x, z)) < 45 * 45) return;
			foreach (var q in o) if (MathF.Abs(q.X - x) < 1 && MathF.Abs(q.Z - z) < 1) return; o.Add(new Spot { X = x, Y = (on ?? T.SampleH(x, z)) - size * (rock ? 0.22f : 0.08f), Z = z, Size = size, Rock = rock, Rot = R(seed, 91) * 6.28f, Rnd = R(seed, 92) });
		}
		foreach (var p in ports)
		{
			int s = At(p.X, p.Z); void Here(float la, float f, float size, bool rock, int k, float? on = null) => Put(p.X + p.Dx * f - p.Dz * la, p.Z + p.Dz * f + p.Dx * la, size, rock, s + k, on);
			for (int side = -1; side <= 1; side += 2) for (int k = 0; k < 11; k++)
				{
					int i = k + (side > 0 ? 200 : 0); bool rock = R(s, i) < 0.45f; float size = rock ? 0.6f + 1.4f * R(s, i + 40) * R(s, i + 41) : 0.9f + 0.9f * R(s, i + 40), wide = side < 0 ? p.WL : p.WR;
					Here(side * (wide + 0.25f + size * 0.85f + 3.2f * R(s, i + 60) * R(s, i + 61)), -2.5f + (p.Front + 5) * (k + R(s, i + 80)) / 11, size, rock, i);   // along the wing walls
				}
			for (int k = 0; k < 7; k++) { bool rock = R(s, k + 100) < 0.3f; float size = rock ? 0.45f + 0.5f * R(s, k + 110) : 0.6f + 0.6f * R(s, k + 110), la = -p.WL + (p.WL + p.WR) * (k + 0.2f + 0.6f * R(s, k + 120)) / 7, f = -1.4f - size - 3 * R(s, k + 130); if (-f > p.Back - 1) f = -p.Back - 1 - size; Here(la, f, size, rock, k + 100, -f < p.Back ? p.Y + p.Roof : null); }   // on top, behind the coping: on the roof the mouth has there
		}
		foreach (var g in segs)
		{
			if (g.Pend) continue; for (float t = 3; t < g.L; t += 6)
			{
				if (TrackGeo.SpanAt(g.Spans, t) != null) continue; var q = TrackGeo.Point(g, t); int s = At(q.x, q.z); float y = TrackGeo.Y(g, t) - TrackGeo.FormationDrop;
				for (int side = -1; side <= 1; side += 2)
				{
					int k = side > 0 ? 5 : 0; float d = 7.5f + 5 * R(s, k), x = q.x - MathF.Sin(q.h) * d * side, z = q.z + MathF.Cos(q.h) * d * side, up = T.SampleH(x, z) - y; if (up is > -1.2f and < 1.2f || R(s, k + 1) > (up > 0 ? 0.55f : 0.3f)) continue;
					float r = 3, slope = MathF.Abs(T.SampleH(x + r, z) - T.SampleH(x - r, z)) + MathF.Abs(T.SampleH(x, z + r) - T.SampleH(x, z - r)); bool rock = up > 0 && R(s, k + 2) < (slope > 4 ? 0.6f : 0.25f); Put(x, z, rock ? 0.4f + 0.9f * R(s, k + 3) * R(s, k + 4) : 0.6f + 0.6f * R(s, k + 3), rock, s + k);
				}
			}
		}
		return o;
	}

	public override void _Process(double delta)
	{
		if (net == null || !moved || making) return; moved = false; making = true; var segs = net.Segs.ToArray(); var ports = net.Portals; var st = net.Stations.Select(s => net.Segs.Find(g => g.Id == s.Seg) is { } g ? TrackGeo.Point(g, s.T) : default).Select(q => new Vector2(q.x, q.z)).ToList();
		Jobs.Run(() => { try { return Make(segs, ports, st, T, farms); } catch (Exception e) { Log.Error("dressing: " + e.Message); return null; } }, l => { making = false; if (l != null) Show(l); });
	}
	void Show(List<Spot> l)
	{
		l.RemoveAll(s => built(s.X, s.Z)); Spots = l; var by = l.GroupBy(s => ((int)MathF.Floor(s.X / Chunk), (int)MathF.Floor(s.Z / Chunk))).ToDictionary(g => g.Key, g => g.ToList());
		foreach (var k in shown.Keys.Where(k => !by.ContainsKey(k)).ToList()) { foreach (var n in shown[k].nodes) n.QueueFree(); shown.Remove(k); }
		foreach (var (k, spots) in by)
		{
			int h = spots.Aggregate(spots.Count, (a, s) => HashCode.Combine(a, s.X, s.Y, s.Z, s.Size)); if (shown.TryGetValue(k, out var was)) { if (was.hash == h) continue; foreach (var n in was.nodes) n.QueueFree(); } var nodes = new List<Node>(); shown[k] = (h, nodes);
			foreach (bool rock in new[] { false, true })
			{
				var some = spots.Where(s => s.Rock == rock).ToList(); var m = Models.Get(rock ? "rock" : "bush"); if (some.Count == 0 || m == null) continue;
				foreach (int lod in new[] { 1, 2, 3 })
				{
					var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = m.Lods[Math.Min(lod, m.Lods.Length - 1)], InstanceCount = some.Count };
					for (int i = 0; i < some.Count; i++) { var s = some[i]; float q = s.Size / (rock ? 0.9f : 1.1f); mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, s.Rot).Scaled(new Vector3(q * (0.8f + 0.4f * s.Rnd), q * (rock ? 0.8f : 0.9f), q)), new Vector3(s.X, s.Y, s.Z))); mm.SetInstanceCustomData(i, new Color(s.Rnd, rock ? 0 : 0.5f, 0, rock ? 0 : 1)); }
					var nd = new MultiMeshInstance3D { Multimesh = mm, VisibilityRangeBegin = From[lod], VisibilityRangeEnd = From[lod + 1] }; AddChild(nd); nodes.Add(nd);
				}
			}
		}
	}
}
