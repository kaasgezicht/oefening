using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the farmland (world/Farms.cs): every field as a ground mesh coloured by its crop and the season (the web's cropCol, row for
// row: wheat green → gold → stubble, ploughed rows, pasture, tulip bands, maize, rapeseed; green verges at the edges; snow in winter),
// fences round the pastures, the cows, sheep and horses, the farmsteads with their grain towers, and the sawmills with log piles.
public partial class FarmView : Node3D
{
	Farms F; Terrain T; ShaderMaterial mat; readonly Dictionary<string, MultiMesh> beasts = new(); readonly HashSet<Farms.Site> built = new();
	int fieldCount = 0; Mesh fenceMesh; readonly List<Node> fenceNodes = new();   // a fence MultiMesh per pasture, ending at 900 m
	const string FieldShader = @"
shader_type spatial;
render_mode cull_disabled;
global uniform vec4 season;
global uniform vec4 weather;
varying vec2 lp; varying vec2 hs; varying float crop; varying float hsh;
vec3 L(vec3 c) { return c * c * (c * 0.31 + 0.69); }
float hash11(float p) { p = fract(p * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }
void vertex() {
	lp = UV; hs = UV2; crop = COLOR.r * 8.0; hsh = COLOR.g;
	vec4 v = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); v.xyz *= 0.997; POSITION = PROJECTION_MATRIX * v;   // a little toward the eye: never under the ground
}
void fragment() {
	vec4 S = season; float row = step(0.5, fract(lp.x / 3.2)), row2 = step(0.5, fract(lp.x / 2.2)); vec3 c;
	if (crop < 0.5) { c = L(vec3(.56,.76,.30))*S.x + L(vec3(.93,.79,.38))*S.y + L(vec3(.82,.70,.45))*S.z + L(vec3(.56,.44,.32))*S.w; c *= .93 + .1 * row; }
	else if (crop < 1.5) { c = L(vec3(.56,.40,.28)) * (.88 + .14 * row2); c = mix(c, L(vec3(.50,.70,.30)) * (.9 + .1 * row2), S.x * .55 * row2); }
	else if (crop < 2.5) { c = L(vec3(.52,.76,.32))*S.x + L(vec3(.48,.72,.28))*S.y + L(vec3(.62,.66,.34))*S.z + L(vec3(.50,.52,.36))*S.w; }
	else if (crop < 3.5) { float band = floor(lp.x / 5.0); float hb = hash11(band + hsh * 91.0); vec3 tul = hb < .25 ? vec3(.92,.20,.22) : hb < .5 ? vec3(.98,.80,.20) : hb < .75 ? vec3(.96,.48,.66) : vec3(.98,.95,.92);
		vec3 green = vec3(.45,.66,.28); c = L(mix(green, tul, row * .85)) * S.x + L(green) * S.y + L(vec3(.55,.42,.30)) * (S.z + S.w); }
	else if (crop < 4.5) { c = L(vec3(.50,.68,.30))*S.x + L(vec3(.30,.55,.20))*S.y*(.9+.12*row2) + L(vec3(.78,.66,.36))*S.z*(.9+.1*row2) + L(vec3(.55,.45,.33))*S.w; }
	else { c = L(vec3(.98,.86,.18))*S.x*(.92+.1*row) + L(vec3(.44,.66,.28))*S.y + L(vec3(.60,.48,.32))*(S.z+S.w); }
	float edge = min(hs.x - abs(lp.x), hs.y - abs(lp.y)); c = mix(L(vec3(.30,.50,.22)) * (1. - S.w * .3), c, step(1.1, edge));
	c *= 1.0 - weather.z * 0.18; c = mix(c, vec3(0.93, 0.94, 0.96), clamp(weather.w * 1.4 - 0.1, 0.0, 1.0));
	ALBEDO = c; ROUGHNESS = 0.95; SPECULAR = 0.2;
}";

	public void Init(Farms f, Terrain t)
	{
		F = f; T = t; mat = new ShaderMaterial { Shader = new Shader { Code = FieldShader } };
		fenceMesh = WebModels.Get("fence")?.Mesh;
		foreach (var k in new[] { "cow", "sheep", "horse" }) { var m = WebModels.Get(k); if (m == null) continue; var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = m.Mesh }; beasts[k] = mm; AddChild(Detail.Whole(new MultiMeshInstance3D { Multimesh = mm })); }
	}

	/// the fields as one mesh: each a grid of 6 m cells laid on the ground, local coordinates in UV, half sizes in UV2, crop and seed in COLOR
	/// (any thread) these fields as one more mesh, and the fences round the pastures
	(ArrayMesh mesh, List<float[]> fences) FieldMesh(Farms.Field[] fields)
	{
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); var fl = new List<Transform3D>(); var fences = new List<float[]>();
		foreach (var f in fields)
		{
			float c = MathF.Cos(f.A), s = MathF.Sin(f.A); int nu = Math.Max(2, (int)MathF.Ceiling(f.HX * 2 / 6)), nw = Math.Max(2, (int)MathF.Ceiling(f.HZ * 2 / 6));
			Vector3 P(float lx, float lz) { float x = f.X + c * lx - s * lz, z = f.Z + s * lx + c * lz; return new Vector3(x, T.SampleH(x, z) + 0.07f, z); }
			var col = new Color(f.Crop / 8f, f.Seed, 0, 1);
			for (int i = 0; i < nu; i++) for (int j = 0; j < nw; j++)
				{
					float u0 = -f.HX + 2 * f.HX * i / nu, u1 = -f.HX + 2 * f.HX * (i + 1) / nu, w0 = -f.HZ + 2 * f.HZ * j / nw, w1 = -f.HZ + 2 * f.HZ * (j + 1) / nw;
					foreach (var (lx, lz) in new[] { (u0, w0), (u1, w0), (u1, w1), (u0, w0), (u1, w1), (u0, w1) }) { st.SetColor(col); st.SetUV(new Vector2(lx, lz)); st.SetUV2(new Vector2(f.HX, f.HZ)); st.SetNormal(Vector3.Up); st.AddVertex(P(lx, lz)); }
				}
			// a fence round each pasture, 1.5 m outside it, in 3 m lengths
			if (f.Crop == 2 && fenceMesh != null)
			{
				fl.Clear();
				float e = f.HX + 1.5f, q = f.HZ + 1.5f; var C = new[] { (-e, -q), (e, -q), (e, q), (-e, q) };
				for (int k = 0; k < 4; k++)
				{
					var (ax, az) = C[k]; var (bx, bz) = C[(k + 1) % 4]; float len = MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)); int n = Math.Max(1, (int)MathF.Round(len / 3)); float seg = len / n;
					for (int i = 0; i < n; i++)
					{
						float t0 = i / (float)n, t1 = (i + 1) / (float)n; var p0 = P(ax + (bx - ax) * t0, az + (bz - az) * t0); var p1 = P(ax + (bx - ax) * t1, az + (bz - az) * t1);
						var d = p1 - p0; float rot = MathF.Atan2(d.Z, d.X); var X = d.Normalized() * (seg / 3); var Zv = new Vector3(-MathF.Sin(rot), 0, MathF.Cos(rot));
						fl.Add(new Transform3D(new Basis(X, Vector3.Up, Zv), (p0 + p1) / 2 - new Vector3(0, 0.07f, 0)));
					}
				}
				var b = new float[fl.Count * 16]; int o = 0;
				foreach (var x in fl)
				{
					b[o++] = x.Basis.X.X; b[o++] = x.Basis.Y.X; b[o++] = x.Basis.Z.X; b[o++] = x.Origin.X; b[o++] = x.Basis.X.Y; b[o++] = x.Basis.Y.Y; b[o++] = x.Basis.Z.Y; b[o++] = x.Origin.Y;
					b[o++] = x.Basis.X.Z; b[o++] = x.Basis.Y.Z; b[o++] = x.Basis.Z.Z; b[o++] = x.Origin.Z; b[o++] = 0.5f; b[o++] = 0.5f; b[o++] = 16; b[o++] = 0;
				}
				fences.Add(b);
			}
		}
		var mesh = st.Commit(); if (mesh.GetSurfaceCount() > 0) mesh.SurfaceSetMaterial(0, mat);
		return (mesh, fences);
	}
	void ShowFields(ArrayMesh mesh, List<float[]> fences)
	{
		if (mesh.GetSurfaceCount() > 0) AddChild(new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 6000 });
		foreach (var b in fences) soon.Enqueue(() =>
		{
			var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = fenceMesh, InstanceCount = b.Length / 16, Buffer = b };
			var fn = new MultiMeshInstance3D { Multimesh = mm, VisibilityRangeEnd = 900 }; AddChild(fn); fenceNodes.Add(fn);
		});
	}
	/// fields are only ever added: the new ones are made on a worker (the first ones at once, behind the loading screen)
	void NewFields()
	{
		if (fieldCount > F.Fields.Count) fieldCount = F.Fields.Count; if (fieldCount == F.Fields.Count || making) return;
		bool first = fieldCount == 0; var l = F.Fields.GetRange(fieldCount, F.Fields.Count - fieldCount).ToArray(); fieldCount = F.Fields.Count;
		if (first) { var (m, f) = FieldMesh(l); ShowFields(m, f); return; }
		making = true; Jobs.Run(() => { try { return FieldMesh(l); } catch (Exception e) { Log.Error("fields: " + e.Message); return (null, null); } }, r => { making = false; if (r.mesh != null) ShowFields(r.mesh, r.fences); }, meshes: true);
	}
	bool making;
	readonly Queue<Action> soon = new();   // buildings and fences still to put down: a few a frame
	public int Coming => soon.Count + (making ? 1 : 0);

	Node3D Kit(string type, float x, float z, float rot, float u, float w, float hash = 0.5f)
	{
		float c = MathF.Cos(rot), s = MathF.Sin(rot), px = x + c * u - s * w, pz = z + s * u + c * w;
		var fr = new Transform3D(new Basis(new Vector3(c, 0, s), Vector3.Up, new Vector3(-s, 0, c)), new Vector3(px, T.SampleH(px, pz), pz));
		var n = WebModels.Building(type, fr, hash); if (n != null) AddChild(n); return n;
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Farms");
		if (F == null) return; NewFields(); { var sw = System.Diagnostics.Stopwatch.StartNew(); while (soon.Count > 0 && sw.Elapsed.TotalMilliseconds < 2) soon.Dequeue()(); }
		foreach (var s in F.Sites)
		{
			if (!built.Add(s)) continue;
			if (s.Kind == "farm")
			{
				foreach (var (k, u, w) in new[] { ("farmHouse", 11f, 10.5f), ("farmBarn", -7.5f, 12f), ("farmShed", 13f, -9f), ("farmYard", 0f, 0f), ("grainTower", -20f, -14f), ("grainArm", -20f, -14f) }) soon.Enqueue(() => Kit(k, s.X, s.Z, s.Rot, u, w));
			}
			else if (s.Kind == "sawmill")
			{
				soon.Enqueue(() => Kit(((int)(s.X + s.Z) & 1) == 0 ? "sawmillA" : "sawmillB", s.X, s.Z, s.Rot, 0, 0));   // two variants of the mill
				float c = MathF.Cos(s.Rot), sn = MathF.Sin(s.Rot);
				for (int k = 0; k < 3; k++) { float u = -12 + k * 3.2f, w = 10, px = s.X + c * u - sn * w, pz = s.Z + sn * u + c * w; var lr = WebModels.Place("logRow" + k % 3, new Transform3D(new Basis(Vector3.Up, -s.Rot + MathF.PI / 2), new Vector3(px, T.SampleH(px, pz), pz)), new Color(0, 0, 0.6f, 0)); if (lr != null) AddChild(lr); }
			}
		}
		// the animals: graze, walk to another spot in their pasture
		// (only the herds within 1.5 km of the camera, in one pass)
		var cam = GetViewport().GetCamera3D(); var cp = (cam?.GlobalPosition ?? Vector3.Zero) + Origin.Shift; var cnt = new Dictionary<string, int>();
		int nr = 0;
		foreach (var a in F.Animals)
		{
			if (!Speed.Shown(nr++)) continue;
			if (MathF.Abs(a.X - cp.X) > 1500 || MathF.Abs(a.Z - cp.Z) > 1500 || !beasts.TryGetValue(a.Kind, out var mm)) continue;
			int i = cnt.GetValueOrDefault(a.Kind); if (mm.InstanceCount <= i) mm.InstanceCount = i * 2 + 16;
			mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, -a.H), new Vector3(a.X, T.SampleH(a.X, a.Z), a.Z))); mm.SetInstanceCustomData(i, new Color((i * 0.37f) % 1, 0.5f, 0, 0)); cnt[a.Kind] = i + 1;
		}
		foreach (var (k, mm) in beasts) mm.VisibleInstanceCount = cnt.GetValueOrDefault(k);
	}
}
