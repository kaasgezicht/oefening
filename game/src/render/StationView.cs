using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the stations (models from art/models/station.py and platform.py): the building stands straight at the station's frame,
// the platform is 4.1 m pieces that follow the track, with a ramp at each end. Each part has its detail levels switched by distance.
// The station ghost (while placing one) is the same set of parts in a see-through green or red.
public partial class StationView : Node3D
{
	TrackNet net;
	Node3D built, ghost;
	StandardMaterial3D ghostOk, ghostBad;
	static readonly float[] BuildingEnds = { 150, 600, 3200 }, PieceEnds = { 110, 380, 1400 };

	public void Init(TrackNet n)
	{
		net = n; built = new Node3D(); AddChild(built); ghost = new Node3D(); AddChild(ghost);
		StandardMaterial3D G(Color c) => new() { Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Back };
		ghostOk = G(new Color(0.45f, 1f, 0.55f, 0.42f)); ghostBad = G(new Color(1f, 0.38f, 0.3f, 0.42f));
		net.Changed += Sync; Sync();
	}

	public int Count => built.GetChildCount();

	public void Sync()
	{
		foreach (var c in built.GetChildren()) c.QueueFree();
		foreach (var st in net.Stations) { var n = Make(st, null); if (n != null) built.AddChild(n); }
	}

	public void ShowGhost(Station g, bool ok)
	{
		foreach (var c in ghost.GetChildren()) c.QueueFree();
		if (g == null) return;
		var n = Make(g, ok ? ghostOk : ghostBad); if (n != null) ghost.AddChild(n);
	}

	/// the variant of the platform piece at x (station frame): plain under the building, railings with lamps and benches beyond
	static string PieceAt(float x, int k) => x > -15.5f && x < 12.5f ? (k % 3 == 1 ? "plat1" : "plat0") : (k % 3 == 1 ? "plat3" : "plat2");

	Node3D Make(Station st, Material ghostMat)
	{
		var fr = net.StationFrame(st); if (fr == null) return null;
		var root = new Node3D { Name = "station" + st.Id };
		void Add(string model, Transform3D at, float[] ends)
		{
			var m = Models.Get(model); if (m == null) return;
			for (int l = 0; l < m.Lods.Length; l++)
			{
				if (ghostMat != null && l != Math.Min(1, m.Lods.Length - 1)) continue;   // the ghost: one middle level, always shown
				var mi = new MeshInstance3D { Mesh = m.Lods[l], Transform = at };
				if (ghostMat != null) { mi.MaterialOverride = ghostMat; mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
				else
				{
					mi.VisibilityRangeBegin = l == 0 ? 0 : ends[l - 1]; mi.VisibilityRangeEnd = ends[Math.Min(l, ends.Length - 1)];
					if (l >= 2) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
				}
				root.AddChild(mi);
			}
		}
		Add("station", fr.Value, BuildingEnds);
		var xs = TrackNet.PlatformXs(st);
		for (int k = 0; k < xs.Length; k++) { var pf = net.PlatformFrame(st, xs[k]); if (pf != null) Add(PieceAt(xs[k], Math.Min(k, xs.Length - 1 - k)), pf.Value, PieceEnds); }
		float h = TrackNet.PlatformHalf(st) + TrackNet.PlatPiece / 2;
		var ea = net.PlatformFrame(st, h); if (ea != null) Add("platEa", ea.Value, PieceEnds);
		var eb = net.PlatformFrame(st, -h); if (eb != null) Add("platEb", eb.Value, PieceEnds);
		return root;
	}
}
