using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Draws the sea museum (world/Museum.cs, art/models/museum.py): the hall with its garden, on every plinth what was given for it under a glass bell, and a few
// people walking between them for as long as there are visitors inside. Nothing exists before the museum is built.
public partial class MuseumView : Node3D
{
	Main main; Museum M; Farms.Site shown; Node3D root; int finds = -1; ShaderMaterial mat; float lit = -1; readonly List<OmniLight3D> lamps = new(); public float Lit => lit; MultiMeshInstance3D glass; readonly List<Node3D> finder = new(); readonly List<(Node3D n, int spot, float wait, List<Vector3> way)> guests = new(); readonly Random rnd = new(9);
	public int Bells => glass?.Multimesh?.InstanceCount ?? 0; public int Guests => guests.Count(g => g.n.Visible); public bool Standing => root != null;
	/// (tests) how close anybody is to the middle of a plinth
	public float Nearest() { float d = 9; foreach (var g in guests) if (g.n.Visible) for (int i = 0; i < 24; i++) { var (x, z) = Museum.Place(i); d = MathF.Min(d, new Vector2(g.n.Position.X - x, g.n.Position.Z - z).Length()); } return d; }
	public void Init(Main m, Museum mu) { main = m; M = mu; }

	static void Parts(Node3D to, Model m, Material mat, params float[] till)
	{
		float from = 0; for (int l = 0; m != null && l < m.Lods.Length && l < till.Length; l++) { to.AddChild(new MeshInstance3D { Mesh = m.Lods[l], MaterialOverride = mat, VisibilityRangeBegin = from, VisibilityRangeEnd = till[l], CastShadow = l < 2 ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off }); from = till[l]; }
	}
	/// the glass: a bell on a round foot, bright at its edge and with one soft streak of light
	static ArrayMesh Bell()
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var line = new List<Vector2>(); const int N = 20; for (int i = 0; i <= 2; i++) line.Add(new Vector2(0.56f, i * 0.36f)); for (int i = 1; i <= 7; i++) { float a = i / 7f * MathF.PI / 2; line.Add(new Vector2(MathF.Cos(a) * 0.56f, 0.72f + MathF.Sin(a) * 0.52f)); }
		for (int i = 0; i < line.Count; i++) for (int k = 0; k <= N; k++) { float a = k * MathF.Tau / N; var p = line[i]; var n = i <= 2 ? new Vector2(1, 0) : new Vector2(p.X / 0.56f, (p.Y - 0.72f) / 0.52f).Normalized(); st.SetNormal(new Vector3(MathF.Cos(a) * n.X, n.Y, MathF.Sin(a) * n.X)); st.SetUV(new Vector2(k / (float)N, p.Y / 1.24f)); st.AddVertex(new Vector3(MathF.Cos(a) * p.X, p.Y, MathF.Sin(a) * p.X)); }
		for (int i = 0; i + 1 < line.Count; i++) for (int k = 0; k < N; k++) { int a = i * (N + 1) + k, b = a + N + 1; foreach (int j in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(j); }
		return st.Commit();
	}

	void Make(Farms.Site s)
	{
		root?.QueueFree(); root = null; glass = null; finder.Clear(); guests.Clear(); lamps.Clear(); lit = -1; finds = -1; shown = s; if (s == null) return;
		root = new Node3D { Transform = new Transform3D(new Basis(Vector3.Up, -s.Rot), new Vector3(s.X, s.Y, s.Z)) }; AddChild(root); var hall = Models.Get("museum"); mat ??= (ShaderMaterial)Models.Material.Duplicate(); Parts(root, hall, mat, 110, 420, 6000);
		glass = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Bell() }, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/bell.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 170 }; root.AddChild(glass);
		foreach (int e in new[] { -1, 1 }) { var l = new OmniLight3D { Position = new Vector3(e * 2.75f, 3.2f, -7.4f), OmniRange = 15, OmniAttenuation = 1.1f, LightColor = new Color(1f, 0.8f, 0.5f), ShadowEnabled = false, Visible = false, DistanceFadeEnabled = true, DistanceFadeBegin = 150, DistanceFadeLength = 60 }; root.AddChild(l); lamps.Add(l); }
	}
	/// what stands on the plinths: as large as fits under its bell
	void Fill()
	{
		finds = M.Shown.Count; foreach (var n in finder) n.QueueFree(); finder.Clear(); var at = new List<Vector3>();
		for (int i = 0; i < Museum.All.Length; i++)
		{
			var f = Museum.All[i]; if (!M.Shown.Contains(f.Id)) continue; var m = Models.Get("find_" + f.Model); var (x, z) = Museum.Place(i); at.Add(new Vector3(x, Museum.Top, z)); if (m == null) continue;
			float k = MathF.Min(0.96f / m.Box.Size.Y, 0.9f / MathF.Max(m.Box.Size.X, m.Box.Size.Z)); var c = m.Box.GetCenter();
			var h = new Node3D { Transform = new Transform3D(new Basis(Vector3.Up, MathF.PI + (i % 5 - 2) * 0.16f).Scaled(Vector3.One * k), new Vector3(x, Museum.Top + 0.015f, z)) }; var j = new Node3D { Position = new Vector3(-c.X, -m.Box.Position.Y, -c.Z) }; h.AddChild(j); Parts(j, m, null, 26, 80, 170); root.AddChild(h); finder.Add(h);
		}
		var mm = glass.Multimesh; mm.InstanceCount = 0; mm.InstanceCount = at.Count; for (int i = 0; i < at.Count; i++) mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, at[i]));
	}
	/// where a guest stands to look at place i: on the path's side of the plinth
	static Vector3 Look(int i) { var (x, z) = Museum.Place(i); return new Vector3(x - MathF.Sign(x) * 1.35f, 0.06f, z - 0.5f + i % 3 * 0.5f); }

	/// from one find to the next: along the lanes between the rows, and from row to row over the path in the middle, so never through a plinth or a lamp
	static void Route(Vector3 p, int from, int to, List<Vector3> way)
	{
		var end = Look(to); float Lane(int i) => Museum.Place(i).z + 1.5f; float lb = Lane(to), mid = MathF.Sign(end.X) * 1.1f; Vector3 V(float x, float z) => new(x, 0.06f, z);
		if (from < 0) way.Add(V(p.X, lb)); else if (Lane(from) == lb && MathF.Sign(p.X) == MathF.Sign(end.X)) way.Add(V(p.X, lb)); else { float la = Lane(from), m0 = MathF.Sign(p.X) * 1.1f; way.Add(V(p.X, la)); way.Add(V(m0, la)); way.Add(V(mid, lb)); }
		way.Add(V(end.X, lb)); way.Add(end);
	}

	public override void _Process(double delta)
	{
		if (M == null) return; using var __prof = Prof.S("Museum"); if (M.Site != shown) Make(M.Site); if (root == null) return; if (finds != M.Shown.Count) Fill();
		// dusk: the windows, the lantern and the garden's lamps
		float dark = Mathf.SmoothStep(0.3f, 0.75f, main.Sky.Night); if (MathF.Abs(dark - lit) > 0.01f) { lit = dark; mat.SetShaderParameter("lit", dark * 1.5f); foreach (var l in lamps) { l.Visible = dark > 0.02f; l.LightEnergy = dark * 1.6f; } }
		bool near = main.Cam.World.DistanceTo(new Vector3(shown.X, shown.Y, shown.Z)) < 260; int want = near && finds > 0 && main.Sky.Night < 0.7f ? Math.Min(6, (M.Inside + 1) / 2) : 0;
		while (guests.Count < want) { int g = guests.Count; var n = WebModels.Place(new[] { "pp_man", "pp_woman", "pp_elder", "pp_child" }[g * 3 % 4], Transform3D.Identity, new Color(0.15f + g * 0.14f, 0.02f, 22, 0), moves: true); if (n == null) return; n.Position = new Vector3(-1.4f + g * 0.55f, 0.08f, -15.5f + g * 2.1f); root.AddChild(n); guests.Add((n, -1, g * 0.8f, new())); }
		if (!near && guests.All(g => !g.n.Visible)) return; float dt = (float)Math.Min(delta, 0.1) * Math.Min(main.Clock.Speed, 4);
		for (int g = 0; g < guests.Count; g++)
		{
			var (n, spot, wait, way) = guests[g]; n.Visible = g < want; if (!n.Visible || dt <= 0) continue; if (wait > 0) { guests[g] = (n, spot, wait - dt, way); continue; }
			var g0 = guests[g]; if (g0.way.Count == 0)   // arrived: turn to the find, look a while, choose another
			{
				if (spot >= 0) { var (px, pz) = Museum.Place(spot); n.Basis = new Basis(Vector3.Up, MathF.Atan2(px - n.Position.X, pz - n.Position.Z)); } int next = rnd.Next(24); Route(n.Position, spot, next, g0.way); guests[g] = (n, next, spot < 0 ? 0 : 3 + (float)rnd.NextDouble() * 6, g0.way); continue;
			}
			var d = g0.way[0] - n.Position; float L = d.Length(), go = 1.1f * dt; if (L <= go) { n.Position = g0.way[0]; g0.way.RemoveAt(0); continue; }
			n.Position += d / L * go; n.Basis = new Basis(Vector3.Up, MathF.Atan2(d.X, d.Z));
		}
	}
}
