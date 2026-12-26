using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the airstrips (world/Air.cs): an asphalt runway on the graded line with grass shoulders, white centre-line dashes and
// threshold bars, the strip's number at both ends and markers in its own colour (the web's Air.mesh, simplified).
public partial class AirView : Node3D
{
	Air A; readonly Dictionary<Air.Strip, Node3D> nodes = new();
	public void Init(Air a) { A = a; }

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Air");
		if (A == null) return;
		foreach (var s in A.List) if (!nodes.ContainsKey(s)) { var n = Make(s); AddChild(n); nodes[s] = n; }
		foreach (var s in new List<Air.Strip>(nodes.Keys)) if (!A.List.Contains(s)) { nodes[s].QueueFree(); nodes.Remove(s); }
		foreach (var n in nodes.Values) if (n.GetNodeOrNull<Node3D>("Sock") is { } k) Blow(k);
	}
	/// how hard (0..1.5) and which way the wind blows
	public Func<(Vector2 way, float force)> Wind;
	// the windsock points where the wind goes, and hangs when there is little of it
	void Blow(Node3D sock) { var (way, f) = Wind?.Invoke() ?? (Vector2.Right, 0.6f); sock.Basis = Basis.FromEuler(new Vector3(0, -MathF.Atan2(way.Y, way.X), 0)) * new Basis(Vector3.Back, -1.2f * (1 - Math.Clamp(f / 0.9f, 0, 1))); }

	Node3D Make(Air.Strip s)
	{
		var root = new Node3D(); var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
		float c = MathF.Cos(s.H), sn = MathF.Sin(s.H), L = Air.Len / 2, W = Air.Wd / 2; var col = Air.Colour(s.N);
		Vector3 Pt(float u, float w, float lift) { float y = s.C + s.M * Math.Clamp(u, -L, L) + lift; return new Vector3(s.X + c * u - sn * w, y, s.Z + sn * u + c * w); }
		void Quad(float u0, float u1, float w0, float w1, Color k, float lift)
		{
			var a = Pt(u0, w0, lift); var b = Pt(u1, w0, lift); var d = Pt(u1, w1, lift); var e = Pt(u0, w1, lift);
			st.SetColor(k); st.SetNormal(Vector3.Up); st.AddVertex(a); st.AddVertex(e); st.AddVertex(d); st.AddVertex(a); st.AddVertex(d); st.AddVertex(b);
		}
		var asph = new Color(0.25f, 0.26f, 0.27f); var white = new Color(0.92f, 0.92f, 0.9f); var grass = new Color(0.34f, 0.47f, 0.22f);
		for (float u = -L; u < L; u += 20) { Quad(u, u + 20, -W, W, asph, 0.12f); Quad(u, u + 20, -W - 6, -W, grass, 0.06f); Quad(u, u + 20, W, W + 6, grass, 0.06f); }
		for (float u = -L + 60; u < L - 60; u += 30) Quad(u, u + 15, -0.4f, 0.4f, white, 0.14f);                   // centre line
		foreach (int e in new[] { -1, 1 })
		{
			for (int k = 0; k < 6; k++) { float w0 = -W + 2 + k * 4.2f; Quad(e < 0 ? -L + 6 : L - 36, e < 0 ? -L + 36 : L - 6, w0, w0 + 1.8f, white, 0.14f); }   // threshold bars
			Quad(e < 0 ? -L + 120 : L - 150, e < 0 ? -L + 150 : L - 120, -W + 3, -W + 6, col, 0.14f); Quad(e < 0 ? -L + 120 : L - 150, e < 0 ? -L + 150 : L - 120, W - 6, W - 3, col, 0.14f);   // touchdown marks
			var lb = new Label3D { Text = s.N.ToString(), FontSize = 160, PixelSize = 0.08f, Modulate = white, OutlineSize = 0, Position = Pt(e < 0 ? -L + 60 : L - 60, 0, 0.2f),
				Rotation = new Vector3(-MathF.PI / 2, -s.H + (e < 0 ? -MathF.PI / 2 : MathF.PI / 2), 0), DoubleSided = true };
			root.AddChild(lb);
		}
		var mesh = st.Commit(); mesh.SurfaceSetMaterial(0, new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 0.92f, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
		root.AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		// a windsock pole with a cone in the strip's colour on the apron side
		var pole = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.1f, Height = 6, Material = new StandardMaterial3D { AlbedoColor = white } }, Position = Pt(-L + 80, -W - 20, 3) };
		var sock = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.25f, BottomRadius = 0.6f, Height = 3, Material = new StandardMaterial3D { AlbedoColor = col } }, Position = new Vector3(1.5f, 0, 0), RotationDegrees = new Vector3(0, 0, -90) };
		var turn = new Node3D { Name = "Sock", Position = Pt(-L + 80, -W - 20, 5.8f) }; turn.AddChild(sock); Blow(turn);
		root.AddChild(pole); root.AddChild(turn);
		return root;
	}
}
