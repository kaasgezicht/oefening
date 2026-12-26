using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Draws the villages: every house as the web's kit building with its four levels of detail (WebModels.Building), a building site
// in three stages while a house goes up (the web's site0/1/2), the streets and paths as cobbled ribbons laid on the ground
// (pulled a little toward the camera so the ground never shows through), the squares, and each village's name over it.
public partial class VillageView : Node3D
{
	Villages V; Terrain T;
	readonly Dictionary<House, Node3D> houses = new();
	readonly Dictionary<House, (int stage, MultiMeshInstance3D mi)> sites = new();
	readonly Dictionary<Village, MeshInstance3D> streets = new();
	readonly Dictionary<Village, Label3D> labels = new();
	readonly Dictionary<Village, MultiMeshInstance3D> lamps = new();
	public int LampCount { get; private set; }
	ShaderMaterial streetMat; public Material StreetMat => streetMat;
	readonly HashSet<Village> stale = new(), staleHouses = new();   // to make again: all of it, or its houses and building sites only
	bool gone;   // a village was taken off the map
	public int HouseCount => houses.Count;
	public int SiteCount => sites.Count; public bool HasSite(House h) => sites.ContainsKey(h);
	public int Rebuilds { get; private set; }   // villages made again so far

	const string StreetShader = @"
shader_type spatial;
render_mode cull_disabled;
uniform vec3 col = vec3(0.34, 0.31, 0.27);
global uniform vec3 world_origin;
varying vec3 wp;
float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
void vertex() {
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz + world_origin;
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); v.xyz *= 0.996;   // a little toward the eye: never under the ground
	POSITION = PROJECTION_MATRIX * v;
}
void fragment() {
	vec2 c = wp.xz * 2.2; vec2 id = floor(c + vec2(0.0, floor(c.x) * 0.5)); vec2 f = fract(c + vec2(0.0, floor(c.x) * 0.5)) - 0.5;
	float stone = smoothstep(0.5, 0.36, max(abs(f.x), abs(f.y)));
	float edge = COLOR.r;   // 1 in the middle, 0 at the edges
	vec3 c0 = col * (0.82 + 0.3 * hash(id));
	ALBEDO = mix(col * 0.72, c0, stone * (0.55 + 0.45 * edge));
	ROUGHNESS = 0.92;
}";

	public void Init(Villages v, Terrain t)
	{
		V = v; T = t;
		streetMat = new ShaderMaterial { Shader = new Shader { Code = StreetShader } };
		V.Changed += v => { gone = true; if (v != null) stale.Add(v); else stale.UnionWith(shown); };
		V.HouseAdded += h => stale.Add(h.Vil); V.HouseDone += h => staleHouses.Add(h.Vil);
	}
	/// the ground was dug or raised here: the streets of the villages it touches lie on it again
	public void GroundMoved(Rect2 r) { foreach (var v in shown) if (r.Grow(v.R + 130).HasPoint(new Vector2(v.X, v.Z))) stale.Add(v); }

	// villages are drawn within ShowR of the camera (all of them in small worlds), each on its own: a change redraws only those shown
	public float ShowR = 5000; readonly HashSet<Village> shown = new(); double look;
	/// a village's badge as the settings ask: the name (size, on/off, how far) and a smaller line under it (level, houses,
	/// growth, people carried by train)
	void Badge(Village v, Label3D lb)
	{
		var D = Settings.D; var info = lb.GetNodeOrNull<Label3D>("info");
		lb.Visible = D.TownNames; float px = 0.0012f * Math.Clamp(D.TownLabelSize, 0.2f, 2f), far = Math.Clamp(D.TownLabelRange, 300, 8000);
		lb.PixelSize = px; lb.VisibilityRangeEnd = far; lb.Text = v.Name;
		if (info == null) return;
		var parts = new List<string>();
		if (D.TownShowLevel) parts.Add(Villages.Levels[v.Level].name);
		if (D.TownShowHouses) parts.Add($"{v.Houses.Count(h => !h.Gone && h.Done)} houses");
		if (D.TownShowGrowth) parts.Add(v.Level + 1 < Villages.Levels.Length ? $"growth {v.Gp:0}/{Villages.Levels[v.Level + 1].need:0}" : $"growth {v.Gp:0}");
		if (D.TownShowRiders) parts.Add($"{v.Trans} by train");
		info.Text = string.Join(" · ", parts); info.Visible = parts.Count > 0; info.PixelSize = px; info.VisibilityRangeEnd = far;
	}
	double badgeT;
	/// the badge's two lines as shown now (for the self-test)
	public (string name, string info, float px)? BadgeOf(Village v) { if (!labels.TryGetValue(v, out var lb)) return null; Badge(v, lb); var i = lb.GetNodeOrNull<Label3D>("info"); return (lb.Text, i?.Visible == true ? i.Text : "", lb.PixelSize); }

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Villages");
		if (V == null) return;
		badgeT -= delta; if (badgeT <= 0) { badgeT = 1; foreach (var (v, lb) in labels) Badge(v, lb); }   // growth and settings change while playing
		// building sites move on to their next stage
		foreach (var h in V.Building) { if (h.Gone || !shown.Contains(h.Vil)) continue; int st = Math.Min(2, (int)(h.Prog * 3)); if (!sites.TryGetValue(h, out var s) || s.stage != st) staleHouses.Add(h.Vil); }   // (one in a village out of view had every village made again each frame)
		look -= delta; var cam = GetViewport().GetCamera3D(); if (cam == null) return; var cp = cam.GlobalPosition + Origin.Shift;
		if (look <= 0)
		{
			look = 0.1;   // one new village a round, its houses a few a frame (a grown one: 20 ms and more at once)
			foreach (var v in V.VillagesNear(cp.X, cp.Z, ShowR)) if (v.Ready && !shown.Contains(v) && new Vector2(v.X - cp.X, v.Z - cp.Z).Length() < ShowR) { shown.Add(v); near = near || new Vector2(v.X - cp.X, v.Z - cp.Z).Length() < 1500; Rebuilds++; foreach (var h in v.Houses) toMake.Enqueue((v, h)); toMake.Enqueue((v, null)); SyncSites(v); break; }
			foreach (var v in shown.Where(v => new Vector2(v.X - cp.X, v.Z - cp.Z).Length() > ShowR + 500).ToList()) { Drop(v); shown.Remove(v); }
		}
		if (toMake.Count > 0)
		{
			var sw = System.Diagnostics.Stopwatch.StartNew(); double most = near ? 6 : 2;   // (the camera jumped to it: sooner)
			while (toMake.Count > 0 && sw.Elapsed.TotalMilliseconds < most) { var (v, h) = toMake.Dequeue(); if (!shown.Contains(v)) continue; if (h == null) { if (!streets.ContainsKey(v)) SyncStreets(v); } else SyncHouse(h); }
			if (toMake.Count == 0) near = false;
		}
		if (gone) { gone = false; foreach (var v in shown.Where(v => !V.List.Contains(v)).ToList()) { Drop(v); shown.Remove(v); } LampCount = lamps.Values.Sum(l => l.Multimesh.InstanceCount); }
		if (stale.Count > 0) { foreach (var v in stale) if (shown.Contains(v)) Sync(v); stale.Clear(); }
		if (staleHouses.Count > 0) { foreach (var v in staleHouses) if (shown.Contains(v)) SyncHouses(v); staleHouses.Clear(); }
	}

	/// all villages in view from here at once (behind the loading screen: they stand there when the game starts)
	public void Settle(Vector3 at) { if (V == null) return; foreach (var v in V.VillagesNear(at.X, at.Z, ShowR)) if (v.Ready && !shown.Contains(v) && new Vector2(v.X - at.X, v.Z - at.Z).Length() < ShowR) { shown.Add(v); Sync(v); } }

	void Drop(Village v)
	{
		foreach (var h in v.Houses) { if (houses.Remove(h, out var n)) n.QueueFree(); if (sites.Remove(h, out var s)) s.mi?.QueueFree(); }
		if (streets.Remove(v, out var st)) st.QueueFree(); if (lamps.Remove(v, out var lm)) lm.QueueFree(); if (labels.Remove(v, out var lb)) lb.QueueFree();
	}

	void Sync(Village v) { SyncHouses(v); staleHouses.Remove(v); SyncStreets(v); }
	/// how near the camera a house is still missing (m; far: none)
	public float Missing(Vector3 cp)
	{
		float best = 1e9f; foreach (var v in V.VillagesNear(cp.X, cp.Z, ShowR)) if (v.Ready) foreach (var h in v.Houses) if (!h.Gone && h.Done && !houses.ContainsKey(h)) best = MathF.Min(best, new Vector2(h.X - cp.X, h.Z - cp.Z).Length());
		return best;
	}
	readonly Queue<(Village v, House h)> toMake = new(); bool near;   // a village that came into view: its houses one by one, then its streets (null)
	public int Coming => toMake.Count;
	void SyncHouses(Village v) { Rebuilds++; foreach (var h in v.Houses) SyncHouse(h); SyncSites(v); }
	void SyncHouse(House h)
	{
		bool show = !h.Gone && h.Done;
		if (show && !houses.ContainsKey(h)) { var n = WebModels.Building(Villages.Defs[h.V].Kit, h.Frame, h.Hash); AddChild(n); houses[h] = n; }
		else if (!show && houses.TryGetValue(h, out var n)) { n.QueueFree(); houses.Remove(h); }
	}
	void SyncSites(Village v)
	{
		foreach (var h in v.Houses)
		{
			bool site = !h.Gone && !h.Done; int stage = Math.Min(2, (int)(h.Prog * 3));
			if (sites.TryGetValue(h, out var s) && (!site || s.stage != stage)) { s.mi?.QueueFree(); sites.Remove(h); }
			if (site && !sites.ContainsKey(h))
			{
				float sc = h.V == 2 ? 1.25f : 1; var f = h.Frame; f.Basis = f.Basis.Scaled(new Vector3(sc, sc, sc));
				var mi = WebModels.Place("site" + stage, f, new Color(h.Hash, 0.5f, 0, 0)); if (mi != null) AddChild(mi); sites[h] = (stage, mi);
			}
		}
	}
	void SyncStreets(Village v)
	{
		{
			if (streets.TryGetValue(v, out var old)) old.QueueFree();
			var m = StreetMesh(v); var mi = new MeshInstance3D { Mesh = m, MaterialOverride = streetMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(mi); streets[v] = mi;
			// street lamps (the web's lamp: kind 10, its glass lit at night by uMisc.x)
			if (lamps.TryGetValue(v, out var ol)) { ol.QueueFree(); lamps.Remove(v); }
			var lp = V.Lamps(v); var lm = WebModels.Get("lamp");
			if (lm != null && lp.Count > 0)
			{
				var mm = WebModels.Multi(lm.Mesh, lp.Select(q => new Transform3D(new Basis(Vector3.Up, q.Y * 6.28f), new Vector3(q.X, T.SampleH(q.X, q.Z) - 0.05f, q.Z))).ToList(),
					lp.Select(q => new Color(q.Y, 0.5f, 10, 0)).ToList());
				var li = Detail.Whole(new MultiMeshInstance3D { Multimesh = mm, VisibilityRangeEnd = 1200 }); AddChild(li); lamps[v] = li;
			}
			LampCount = lamps.Values.Sum(l => l.Multimesh.InstanceCount);
			if (!labels.TryGetValue(v, out var lb))
			{
				Label3D L(int font, int outline) => new() { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, FontSize = font, OutlineSize = outline, NoDepthTest = false,
					Modulate = new Color(1, 1, 1), OutlineModulate = new Color(0.1f, 0.12f, 0.1f, 0.85f), VisibilityRangeBegin = 160,
					VisibilityRangeEndMargin = 400, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self };   // (names showed through hills and at any distance: report 12 Dec)
				lb = L(40, 12); var info = L(26, 9); info.Name = "info"; info.Offset = new Vector2(0, -38); info.Modulate = new Color(1, 0.97f, 0.86f); lb.AddChild(info);
				AddChild(lb); labels[v] = lb;
			}
			lb.Position = new Vector3(v.X, T.SampleH(v.X, v.Z) + 38, v.Z); Badge(v, lb);
		}
	}

	/// the streets, paths and square of one village: ribbons sampled every 2 m along and at 5 points across, on the ground
	ArrayMesh StreetMesh(Village v)
	{
		var vs = new List<Vector3>(); var cs = new List<Color>(); var idx = new List<int>();
		float Y(float x, float z) => T.SampleH(x, z) + 0.06f;
		void Ribbon(List<Vector2> P, float w)
		{
			// points every ≤2 m along the polyline
			var pts = new List<Vector2> { P[0] };
			for (int i = 1; i < P.Count; i++) { float L = (P[i] - P[i - 1]).Length(); int n = Math.Max(1, (int)MathF.Ceiling(L / 2)); for (int k = 1; k <= n; k++) pts.Add(P[i - 1].Lerp(P[i], k / (float)n)); }
			if (pts.Count < 2) return;
			int baseI = vs.Count; const int A = 5;
			for (int i = 0; i < pts.Count; i++)
			{
				var t = (pts[Math.Min(i + 1, pts.Count - 1)] - pts[Math.Max(i - 1, 0)]); t = t.LengthSquared() < 1e-6f ? Vector2.Right : t.Normalized(); var n = new Vector2(-t.Y, t.X);
				for (int a = 0; a < A; a++) { float u = -1 + 2f * a / (A - 1); var q = pts[i] + n * u * w; vs.Add(new Vector3(q.X, Y(q.X, q.Y), q.Y)); cs.Add(new Color(1 - MathF.Abs(u), 0, 0)); }
			}
			for (int i = 0; i + 1 < pts.Count; i++) for (int a = 0; a + 1 < A; a++) { int p = baseI + i * A + a, q = p + A; idx.AddRange(new[] { p, q, p + 1, p + 1, q, q + 1 }); }
		}
		foreach (var w in v.Ways) if (w.P.Count >= 2) Ribbon(w.P, w.W);
		if (v.Plaza != null)
		{
			// the square: a disc of rings
			var pz = v.Plaza.Value; int c = vs.Count; const int S = 28, Rg = 4;
			vs.Add(new Vector3(pz.X, Y(pz.X, pz.Y), pz.Y)); cs.Add(new Color(1, 0, 0));
			for (int r = 1; r <= Rg; r++) for (int s = 0; s < S; s++) { float a = s * MathF.Tau / S, rr = pz.Z * r / Rg; float x = pz.X + MathF.Cos(a) * rr, z = pz.Y + MathF.Sin(a) * rr; vs.Add(new Vector3(x, Y(x, z), z)); cs.Add(new Color(r == Rg ? 0.3f : 1, 0, 0)); }
			for (int s = 0; s < S; s++) idx.AddRange(new[] { c, c + 1 + s, c + 1 + (s + 1) % S });
			for (int r = 1; r < Rg; r++) for (int s = 0; s < S; s++) { int p = c + 1 + (r - 1) * S + s, p2 = c + 1 + (r - 1) * S + (s + 1) % S, q = p + S, q2 = p2 + S; idx.AddRange(new[] { p, q, p2, p2, q, q2 }); }
		}
		var m = new ArrayMesh(); if (idx.Count == 0) return m;
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = vs.ToArray(); arr[(int)Mesh.ArrayType.Normal] = vs.Select(_ => Vector3.Up).ToArray(); arr[(int)Mesh.ArrayType.Color] = cs.ToArray(); arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
		m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); return m;
	}
}
