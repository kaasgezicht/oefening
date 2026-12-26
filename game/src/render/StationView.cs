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

	readonly List<(Station dp, OmniLight3D fire)> fires = new(); public int Burning { get; private set; }
	public Trains Trains; double forgeT;
	/// the forge glows as long as an engine is being looked after, brighter for a moment now and then
	public void Forge(Trains T, double t)
	{
		Burning = 0; if (fires.Count == 0) return;
		foreach (var (dp, fire) in fires) { bool on = false; foreach (var tr in T.List) on |= tr.ShopT >= 0 && tr.Shop == dp.Id; fire.Visible = on; if (on) { Burning++; fire.LightEnergy = 3.4f + 0.8f * MathF.Sin((float)t * 7.3f) * MathF.Sin((float)t * 3.1f + 1); } }
	}

	public int Count => built.GetChildCount();

	public void Sync()
	{
		foreach (var c in built.GetChildren()) { built.RemoveChild(c); c.QueueFree(); } roots.Clear(); fires.Clear(); names.Clear();
		foreach (var st in net.Stands) { var n = Make(st, null); if (n == null) continue; built.AddChild(n); roots[st] = n; if (st.TwinOf == 0) Board(st, n); }
		Names(); Light(lit);
	}

	// ---- the station under the pointer shines a little (both tracks of a grand one); a name over the building (setting "Station names")
	readonly Dictionary<Station, Node3D> roots = new(); readonly Dictionary<Station, Label3D> names = new(); Station lit; Material litMat;
	/// a warm light added over a model's own colours
	public static Material Shine() => new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, AlbedoColor = new Color(1f, 0.82f, 0.45f, 0.14f), DisableFog = true };
	public void Light(Station st)
	{
		lit = st; litMat ??= Shine();
		foreach (var (s, n) in roots) { var m = lit != null && (s.Id == lit.Id || s.TwinOf == lit.Id) ? litMat : null; foreach (var c in n.GetChildren()) if (c is MeshInstance3D g) g.MaterialOverlay = m; }
	}
	public bool IsLit(Station st) => roots.TryGetValue(st, out var n) && n.GetChildCount() > 0 && n.GetChild(0) is MeshInstance3D { MaterialOverlay: not null };
	void Board(Station st, Node3D n)
	{
		if (net.StationFrame(st) is not { } fr) return;
		var lb = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, FontSize = 32, OutlineSize = 10, Modulate = new Color(1, 0.97f, 0.86f), OutlineModulate = new Color(0.1f, 0.12f, 0.1f, 0.85f), PixelSize = 0.00055f,
			VisibilityRangeBegin = 60, VisibilityRangeEnd = 1500, VisibilityRangeEndMargin = 250, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self, Position = fr * new Vector3(-2, st.Town ? 20 : 15, 9) };
		n.AddChild(lb); names[st] = lb;
	}
	/// the boards say what the stations are called now
	public void Names() { foreach (var (st, lb) in names) { lb.Visible = Settings.D.StationNames == true; if (lb.Text != st.Name) lb.Text = st.Name; } }
	double nameT;
	public override void _Process(double delta) { if (Trains != null && fires.Count > 0) Forge(Trains, forgeT += delta); if ((nameT -= delta) > 0) return; nameT = 0.5; if (net != null) Names(); }
	public string BoardOf(Station st) => names.TryGetValue(st, out var lb) && lb.Visible ? lb.Text : null;
	public Vector3 BoardAt(Station st) => names[st].Position;
	/// the station whose name board lies under the screen point
	public Station NameAt(Vector2 at, Camera3D cam, float s)
	{
		foreach (var (st, lb) in names)
		{
			if (!lb.Visible) continue; var w = lb.Position - Origin.Shift; if (cam.IsPositionBehind(w)) continue; float d = cam.GlobalPosition.DistanceTo(w); if (d < lb.VisibilityRangeBegin || d > lb.VisibilityRangeEnd) continue;
			var p = cam.UnprojectPosition(w) - at; if (MathF.Abs(p.Y) < 15 * s && MathF.Abs(p.X) < (6 + 5.5f * lb.Text.Length) * s) return st;
		}
		return null;
	}

	public void ShowGhost(Station g, bool ok)
	{
		foreach (var c in ghost.GetChildren()) c.QueueFree();
		if (g == null) return;
		var n = Make(g, ok ? ghostOk : ghostBad); if (n != null) ghost.AddChild(n);
	}

	/// the variant of the platform piece at x (station frame): plain under the building, railings with lamps and benches beyond
	static string PieceAt(Station st, float x, int k)
	{
		if (st.TwinOf != 0) return k % 3 == 1 ? "plat3" : "plat2";
		float x1 = st.Town ? 15.5f : 12.5f;
		if (x > -15.5f && x < x1) return k % 3 == 1 ? "plat1" : "plat0";
		if (st.Town && x >= x1 && x < 24) return "plat0";   // the footbridge stairs
		return k % 3 == 1 ? "plat3" : "plat2";
	}
	/// the island platform across the line from a grand station (x in the station frame): plain at the shelter and the stairs
	static string IslandAt(float x, int k) => MathF.Abs(x - ShelterX) < 4.6f || (x > 15 && x < 24) ? "plat4" : (k % 3 == 1 ? "plat5" : "plat4");
	public const float ShelterX = -8;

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
				root.AddChild(Detail.Whole(mi));   // (three levels of its own; an automatic one drops the white corner stones)
			}
		}
		if (st.Depot)
		{
			Add("depot", fr.Value, BuildingEnds);
			if (ghostMat == null) { var fire = new OmniLight3D { Position = fr.Value * new Vector3(1, 4.3f, -3.1f), OmniRange = 12, LightColor = new Color(1, 0.62f, 0.28f), LightEnergy = 0, Visible = false, ShadowEnabled = false, DistanceFadeEnabled = true, DistanceFadeBegin = 220, DistanceFadeLength = 80 }; root.AddChild(fire); fires.Add((st, fire)); }
			return root;
		}
		if (st.TwinOf == 0) Add(st.Town ? "stationT" : "station", fr.Value, BuildingEnds);
		var xs = TrackNet.PlatformXs(st);
		for (int k = 0; k < xs.Length; k++) { var pf = net.PlatformFrame(st, xs[k]); if (pf != null) Add(PieceAt(st, xs[k], Math.Min(k, xs.Length - 1 - k)), pf.Value, PieceEnds); }
		float h = TrackNet.PlatformHalf(st) + TrackNet.PlatPiece / 2;
		var ea = net.PlatformFrame(st, h); if (ea != null) Add("platEa", ea.Value, PieceEnds);
		var eb = net.PlatformFrame(st, -h); if (eb != null) Add("platEb", eb.Value, PieceEnds);
		if (st.Town)
		{
			// the island platform across the line (its own frame turned round), its shelter, ramps, and the footbridge
			for (int k = 0; k < xs.Length; k++) { var pf = net.PlatformFrame(st, xs[k], -1); if (pf != null) Add(IslandAt(xs[k], Math.Min(k, xs.Length - 1 - k)), pf.Value, PieceEnds); }
			var sh = net.PlatformFrame(st, ShelterX, -1); if (sh != null) Add("shelter", sh.Value, PieceEnds);
			var ia = net.PlatformFrame(st, h, -1); if (ia != null) Add("platEb", ia.Value, PieceEnds);
			var ib = net.PlatformFrame(st, -h, -1); if (ib != null) Add("platEa", ib.Value, PieceEnds);
			Add("footbr", fr.Value, BuildingEnds);
			if (st.Twin != 0) Add("footbrB", fr.Value, BuildingEnds);
		}
		return root;
	}
}
