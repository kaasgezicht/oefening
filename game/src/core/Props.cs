using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Many copies of the same models (trees, houses, props), drawn as MultiMeshes per square cell of the world, one per model and
// detail level. The detail level is chosen per copy by its distance to the camera (with a margin, so nothing flips back and
// forth at a border), a few times a second, only in cells near the camera; far cells show everything at the coarsest level.
// Add() collects; changed cells are rebuilt in Update(). (Instance colours are always on: without them the GL renderer reads
// the custom data as the vertex colour.)
public partial class Props : Node3D
{
	public const float Cell = 64f;
	class Group
	{
		public Model M;
		public readonly List<Transform3D> T = new();
		public readonly List<Color> C = new();
		public byte[] Lod = Array.Empty<byte>();
		public MultiMeshInstance3D[] Nodes;
		public bool Dirty = true;
	}
	class CellData { public readonly Dictionary<string, Group> Groups = new(); public Vector3 Centre; public bool Near; public bool Far; }
	readonly Dictionary<(int, int), CellData> cells = new();
	public float DetailScale = 1f;   // quality setting: larger = finer models further away
	public float ViewDistance = 3500f;
	public int Count { get; private set; }
	Vector3 lastCam = new(1e9f, 0, 0);
	double since;

	static (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Z / Cell));

	public void Add(string model, Transform3D t, float random = 0, float sway = 0, float tint = 0)
	{
		var k = Key(t.Origin);
		if (!cells.TryGetValue(k, out var c)) cells[k] = c = new CellData { Centre = new Vector3((k.Item1 + 0.5f) * Cell, t.Origin.Y, (k.Item2 + 0.5f) * Cell) };
		if (!c.Groups.TryGetValue(model, out var g)) { c.Groups[model] = g = new Group { M = Models.Get(model) }; if (g.M == null) { c.Groups.Remove(model); return; } }
		g.T.Add(t); g.C.Add(new Color(random, sway, tint, 0)); g.Dirty = true; Count++;
	}

	public void RemoveNear(Vector3 centre, float radius, string model = null)
	{
		foreach (var c in cells.Values)
			foreach (var (name, g) in c.Groups)
			{
				if (model != null && name != model) continue;
				for (int i = g.T.Count - 1; i >= 0; i--)
					if (g.T[i].Origin.DistanceTo(centre) < radius) { g.T.RemoveAt(i); g.C.RemoveAt(i); g.Dirty = true; Count--; }
			}
	}

	/// removes the copies inside a world rectangle (x, z) for which pred(position) is true (e.g. trees where track was laid)
	public int RemoveWhere(Rect2 area, Func<Vector3, bool> pred)
	{
		int n = 0;
		int i0 = Mathf.FloorToInt(area.Position.X / Cell), i1 = Mathf.FloorToInt(area.End.X / Cell), j0 = Mathf.FloorToInt(area.Position.Y / Cell), j1 = Mathf.FloorToInt(area.End.Y / Cell);
		for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
			{
				if (!cells.TryGetValue((i, j), out var c)) continue;
				foreach (var g in c.Groups.Values)
					for (int k = g.T.Count - 1; k >= 0; k--)
						if (pred(g.T[k].Origin)) { g.T.RemoveAt(k); g.C.RemoveAt(k); g.Dirty = true; Count--; n++; }
			}
		return n;
	}

	/// where each detail level ends, for a model of this radius
	float End(Model m, int lod) => (lod == 0 ? m.Radius * 10f + 12f : lod == 1 ? m.Radius * 30f + 40f : m.Radius * 90f + 100f) * DetailScale;

	public void Update(Vector3 cam, double dt, bool force = false)
	{
		since += dt;
		if (!force && since < 0.2 && cam.DistanceTo(lastCam) < 4f) return;
		since = 0; lastCam = cam;
		foreach (var c in cells.Values)
		{
			float d = new Vector2(c.Centre.X - cam.X, c.Centre.Z - cam.Z).Length();
			bool near = d < 900f * DetailScale + Cell, far = d > ViewDistance + Cell;
			foreach (var g in c.Groups.Values)
			{
				int n = g.T.Count;
				if (g.Lod.Length != n) { g.Lod = new byte[n]; Array.Fill(g.Lod, (byte)(g.M.Lods.Length - 1)); g.Dirty = true; }
				if (near || c.Near != near)
				{
					int last = g.M.Lods.Length - 1;
					for (int i = 0; i < n; i++)
					{
						float di = g.T[i].Origin.DistanceTo(cam);
						int cur = g.Lod[i], want = last;
						for (int l = 0; l < last; l++) if (di < End(g.M, l)) { want = l; break; }
						if (want != cur)
						{
							// a margin of 8 %: switch to coarser only once clearly past the border
							if (want > cur && di < End(g.M, cur) * 1.08f) continue;
							g.Lod[i] = (byte)want; g.Dirty = true;
						}
					}
				}
				if (g.Dirty) Rebuild(g);
				if (g.Nodes != null && c.Far != far) foreach (var nd in g.Nodes) if (nd != null) nd.Visible = !far;
			}
			c.Near = near; c.Far = far;
		}
	}

	void Rebuild(Group g)
	{
		g.Dirty = false;
		int L = g.M.Lods.Length;
		g.Nodes ??= new MultiMeshInstance3D[L];
		var counts = new int[L];
		for (int i = 0; i < g.T.Count; i++) counts[g.Lod[i]]++;
		for (int l = 0; l < L; l++)
		{
			var node = g.Nodes[l];
			if (counts[l] == 0) { if (node != null) node.Multimesh.InstanceCount = 0; continue; }
			if (node == null)
			{
				node = g.Nodes[l] = new MultiMeshInstance3D
				{
					Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, UseColors = true, Mesh = g.M.Lods[l] },
					CastShadow = l >= 2 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On,
				};
				AddChild(node);
			}
			var buf = new float[counts[l] * 20]; int o = 0;
			for (int i = 0; i < g.T.Count; i++)
			{
				if (g.Lod[i] != l) continue;
				var t = g.T[i]; var b = t.Basis; var c = g.C[i];
				buf[o++] = b.X.X; buf[o++] = b.Y.X; buf[o++] = b.Z.X; buf[o++] = t.Origin.X;
				buf[o++] = b.X.Y; buf[o++] = b.Y.Y; buf[o++] = b.Z.Y; buf[o++] = t.Origin.Y;
				buf[o++] = b.X.Z; buf[o++] = b.Y.Z; buf[o++] = b.Z.Z; buf[o++] = t.Origin.Z;
				buf[o++] = 1; buf[o++] = 1; buf[o++] = 1; buf[o++] = 1;   // instance colour (multiplies the vertex colour)
				buf[o++] = c.R; buf[o++] = c.G; buf[o++] = c.B; buf[o++] = c.A;
			}
			node.Multimesh.InstanceCount = counts[l];
			node.Multimesh.Buffer = buf;
		}
	}
}
