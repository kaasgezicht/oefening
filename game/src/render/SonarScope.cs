using Godot;
using System;

namespace Trein;

// The little sonar screen: the seabed round the boat as a tilted hologram (orthographic, from about 33° above), a cloud of glowing
// points that slides under the boat as it sails, sways slowly from side to side (so the relief shows) and carries a pulse outward.
// Height is drawn as height and as colour: pale green at the surface, through cyan and blue to violet and pink at the deepest; land is
// sand, the shoal a swarm of orange points at its own depth. The scale follows the deepest water in reach, so flat ground reads too.
// One mesh drawn in the canvas by a vertex shader (no second viewport): the C# side only gives it the three axes on the screen.
public partial class SonarScope : Control
{
	public const float Aspect = 0.82f;                 // height / width
	const float Tilt = 0.58f, Relief = 0.55f;          // camera height (rad); the deepest water in radii
	const int Fish = 150;
	Fishing F; MeshInstance2D mi; ShaderMaterial mat; Over over; float scale = 30, yaw; double t; Vector2 ax, ay, az; Vector4 shoal; float under;
	public int Points { get; private set; }

	const string Code = @"shader_type canvas_item;
render_mode unshaded;   // (not additive: overlapping points would turn white and lose their depth colour)
uniform sampler2D depth_map : filter_nearest, repeat_disable;
uniform vec2 mid; uniform vec2 ax; uniform vec2 ay; uniform vec2 az;   // where the boat is, and one metre east, down and south on the screen
uniform vec2 off;       // the boat from the middle of the grid (m)
uniform vec2 cell;      // the grid's middle in cells, small numbers (each world cell keeps its own points)
uniform float deep = 30.0; uniform float relief = 0.6; uniform float radius = 144.0; uniform float dot_px = 1.2;
uniform vec4 shoal;     // from the boat x, z (m), its depth (m), how far it reaches
varying vec4 vc;
float h1(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
vec3 ramp(float k) {
	vec3 c = mix(vec3(0.75, 1.0, 0.45), vec3(0.10, 0.95, 0.80), smoothstep(0.0, 0.22, k));
	c = mix(c, vec3(0.12, 0.50, 1.0), smoothstep(0.22, 0.50, k)); c = mix(c, vec3(0.50, 0.22, 1.0), smoothstep(0.50, 0.78, k));
	return mix(c, vec3(1.0, 0.25, 0.75), smoothstep(0.78, 1.0, k));
}
void vertex() {
	vec2 q = VERTEX; int k = VERTEX_ID & 3; vec2 cn = vec2((k == 1 || k == 2) ? 1.0 : -1.0, k > 1 ? 1.0 : -1.0); UV = cn;
	vec2 p; float d; float a = 1.0; vec3 col; float size = dot_px;
	if (COLOR.r > 0.5) {
		// a fish of the shoal: swims round in it
		float r = sqrt(q.x) * shoal.w, sp = 0.35 + q.y * 0.5, an = q.y * 40.0 + TIME * sp;
		p = shoal.xy + vec2(cos(an), sin(an)) * r; d = max(0.5, shoal.z + sin(q.x * 50.0 + TIME * 0.9) * deep * 0.05);
		col = vec3(1.0, 0.50, 0.10) * 1.3; size *= 1.35; a = shoal.w > 0.0 ? 1.0 : 0.0;
	} else {
		vec2 id = mod(q + cell, 512.0); float h = h1(id), g = h1(id + 71.3);
		d = texture(depth_map, (q + 48.0 + 0.5) / 96.0).r;
		p = (q + 0.5 + (vec2(h, g) - 0.5) * 0.7) * 3.0 - off;
		if (h1(id + 17.7) > 0.62) a = 0.0;   // a cloud, not a grid
		if (d < 0.4) { d = max(d, -deep * 0.16); col = vec3(0.80, 0.55, 0.28); a *= 0.55; }
		else { d += sin(TIME * 1.6 + h * 6.28) * deep * 0.008; col = ramp(clamp(d / deep, 0.0, 1.0)); }
		size *= 0.8 + 0.5 * g;
	}
	float r = length(p) / radius, ph = fract(TIME * 0.33) * 1.15;
	float pulse = exp(-pow((r - ph) * 13.0, 2.0)), trail = smoothstep(ph - 0.4, ph, r) * step(r, ph);
	a *= 1.0 - smoothstep(0.90, 1.0, r);
	vec2 s = mid + ax * p.x + az * p.y + ay * min(d, deep) / deep * relief * radius;
	float near = clamp(dot(ax * p.x + az * p.y, vec2(0.0, 1.0)) / (abs(ax.x) + abs(az.x)) / radius + 0.5, 0.0, 1.0);   // nearer: brighter and larger
	vc = vec4(mix(col, vec3(0.9, 1.0, 0.95), pulse * 0.25) * (0.34 + 0.34 * near + 0.22 * trail + 0.45 * pulse), a);
	size *= (0.8 + 0.5 * near) * (1.0 + 0.3 * pulse);
	VERTEX = a > 0.01 ? s + cn * size : vec2(-9999.0);
}
void fragment() { float r2 = dot(UV, UV); if (r2 > 1.0) discard; COLOR = vec4(vc.rgb * (1.5 - 0.5 * r2), vc.a * smoothstep(1.0, 0.35, r2)); }";
	static Color Ramp(float k)
	{
		static float St(float a, float b, float x) { x = Math.Clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); }
		var c = new Color(0.75f, 1, 0.45f).Lerp(new Color(0.10f, 0.95f, 0.80f), St(0, 0.22f, k)); c = c.Lerp(new Color(0.12f, 0.50f, 1), St(0.22f, 0.50f, k));
		return c.Lerp(new Color(0.50f, 0.22f, 1), St(0.50f, 0.78f, k)).Lerp(new Color(1, 0.25f, 0.75f), St(0.78f, 1, k));
	}

	public SonarScope() { }
	public SonarScope(Fishing f, Texture2D depths)
	{
		F = f; MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; int N = Fishing.SonarN, n = N * N + Fish; Points = n;
		var v = new Vector2[n * 4]; var c = new Color[n * 4]; var ix = new int[n * 6]; var rng = new Random(7);
		for (int q = 0; q < n; q++)
		{
			bool fish = q >= N * N; var p = fish ? new Vector2((float)rng.NextDouble(), (float)rng.NextDouble()) : new Vector2(q % N - N / 2, q / N - N / 2);
			for (int k = 0; k < 4; k++) { v[q * 4 + k] = p; c[q * 4 + k] = fish ? Colors.White : Colors.Black; }
			int b = q * 4; ix[q * 6] = b; ix[q * 6 + 1] = b + 1; ix[q * 6 + 2] = b + 2; ix[q * 6 + 3] = b; ix[q * 6 + 4] = b + 2; ix[q * 6 + 5] = b + 3;
		}
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Color] = c; arr[(int)Mesh.ArrayType.Index] = ix;
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
		mat = new ShaderMaterial { Shader = new Shader { Code = Code } }; mat.SetShaderParameter("depth_map", depths); mat.SetShaderParameter("relief", Relief); mat.SetShaderParameter("radius", Fishing.SonarR);
		mi = new MeshInstance2D { Mesh = m, Material = mat }; AddChild(mi);
		over = new Over { S = this, MouseFilter = MouseFilterEnum.Ignore }; over.SetAnchorsPreset(LayoutPreset.FullRect); AddChild(over);
	}

	/// a place on the screen: metres east and south of the boat, and below the surface
	public Vector2 At(float x, float z, float depth) => Mid + ax * x + az * z + ay * (Math.Min(depth, scale) / scale * Relief * Fishing.SonarR);
	Vector2 Mid => new(Size.X * 0.5f, Size.Y * 0.375f);
	public float DepthScale => scale;

	/// every frame while the sonar is on
	public void Step(double delta)
	{
		if (F?.Drv is not { } b) return; t += delta;
		float R = Fishing.SonarR, m = Size.X * 0.47f / R;
		// ahead of the boat is up and a little to the right; the whole view sways round that
		yaw = b.Hd - 0.55f + 0.42f * MathF.Sin((float)t * 0.28f);
		Vector2 fwd = new(MathF.Cos(yaw), MathF.Sin(yaw)), right = new(-fwd.Y, fwd.X); float st = MathF.Sin(Tilt), ct = MathF.Cos(Tilt);
		ax = new Vector2(right.X, -fwd.X * st) * m; az = new Vector2(right.Y, -fwd.Y * st) * m; ay = new Vector2(0, ct) * m;
		// the depth scale follows the deepest water in reach
		if (F.SonarVer != ver) { ver = F.SonarVer; float d = 6; foreach (float q in F.SonarDepth) d = Math.Max(d, q); goal = MathF.Ceiling(d * 1.15f / 5) * 5;   // (a flat bottom is violet; pink is for the holes)
			 if (first) { scale = goal; first = false; } int N = Fishing.SonarN; under = Math.Max(0, F.SonarDepth[N / 2 * N + N / 2]); }
		scale += (goal - scale) * Math.Min(1, (float)delta * 1.5f);
		shoal = F.NearestShoal(b.X, b.Z) is { } s && s.d < R + 20 ? new Vector4(s.at.X - b.X, s.at.Z - b.Z, s.at.Y * Math.Max(1, F.SeaDepth(s.at.X, s.at.Z)), 24) : Vector4.Zero;
		mat.SetShaderParameter("mid", Mid); mat.SetShaderParameter("ax", ax); mat.SetShaderParameter("ay", ay); mat.SetShaderParameter("az", az); mat.SetShaderParameter("deep", scale);
		mat.SetShaderParameter("off", new Vector2(b.X - F.SonarX, b.Z - F.SonarZ)); mat.SetShaderParameter("shoal", shoal); mat.SetShaderParameter("dot_px", Math.Max(0.9f, Size.X * 0.0040f));
		mat.SetShaderParameter("cell", new Vector2(Mathf.PosMod(MathF.Round(F.SonarX / Fishing.SonarStep), 512), Mathf.PosMod(MathF.Round(F.SonarZ / Fishing.SonarStep), 512)));
		QueueRedraw(); over.QueueRedraw();
	}
	int ver = -1; float goal = 30; bool first = true;

	public override void _Draw()
	{
		float k = Size.X / 260; var sb = new StyleBoxFlat { BgColor = new Color(0.01f, 0.05f, 0.075f, 0.88f), BorderColor = new Color(0.2f, 0.85f, 0.8f, 0.55f) }; sb.SetCornerRadiusAll((int)(14 * k)); sb.SetBorderWidthAll(Math.Max(1, (int)(1.5f * k)));
		DrawStyleBox(sb, new Rect2(Vector2.Zero, Size)); if (F?.Drv == null) return;
		// the surface: the edge and half-way ring, faint
		var sea = new Color(0.25f, 0.9f, 0.85f); float R = Fishing.SonarR;
		foreach (var (r, a) in new[] { (R, 0.5f), (R / 2, 0.22f) }) { var p = new Vector2[65]; for (int i = 0; i < 65; i++) { float an = i * Mathf.Tau / 64; p[i] = At(MathF.Cos(an) * r, MathF.Sin(an) * r, 0); } DrawPolyline(p, sea with { A = a }, Math.Max(1, k), true); }
	}

	partial class Over : Control
	{
		public SonarScope S;
		public override void _Draw()
		{
			if (S?.F?.Drv is not { } b) return; float k = Size.X / 260; var st = S.F.Of(b); var font = GetThemeDefaultFont(); int fs = Math.Max(8, (int)(10 * k)); float c = MathF.Cos(b.Hd), s = MathF.Sin(b.Hd);
			Vector2 P(float ahead, float side, float d) => S.At(c * ahead - s * side, s * ahead + c * side, d);
			// a plumb line to the seabed under the boat
			for (int i = 0; i < 10; i++) DrawLine(P(0, 0, S.under * i / 10), P(0, 0, S.under * (i + 0.55f) / 10), new Color(1, 1, 1, 0.55f), Math.Max(1, k)); DrawArc(P(0, 0, S.under), 3 * k, 0, Mathf.Tau, 12, Colors.White, Math.Max(1, k), true);
			// the net: its cable and mouth at the depth it is at now
			if (st.Net > 0.02f) { float back = -12 - 40 * st.Net, d = st.NetY * Math.Max(1, S.under) * st.Net; var am = new Color("ffc24a"); DrawLine(P(-5, 0, 0), P(back, 0, d), am with { A = 0.7f }, Math.Max(1, k), true); DrawPolyline(new[] { P(back, -9, d), P(back - 24, 0, d), P(back, 9, d), P(back, -9, d) }, am, 1.5f * k, true); }
			// something big and slow, that is no fish
			if (S.F.Beasts is { St: "signs" or "hold" or "off" } fb && new Vector2(fb.P.X - b.X, fb.P.Z - b.Z).Length() < Fishing.SonarR) { float bx = fb.P.X - b.X, bz = fb.P.Z - b.Z, bd = Math.Max(1, S.F.C0.Level - fb.P.Y); var q = new Vector2[17]; var side = new Vector2(-fb.Dir.Z, fb.Dir.X); for (int i = 0; i < 17; i++) { float an = i * Mathf.Tau / 16, l = MathF.Cos(an) * (MathF.Cos(an) > 0 ? 22 : 14), w = MathF.Sin(an) * 8; q[i] = S.At(bx + fb.Dir.X * l + side.X * w, bz + fb.Dir.Z * l + side.Y * w, bd); } var bc = new Color(1, 0.55f, 0.6f, 0.75f + 0.25f * MathF.Sin(fb.T0 * 4)); DrawColoredPolygon(q[..16], bc with { A = bc.A * 0.5f }); DrawPolyline(q, bc, Math.Max(1, 1.5f * k), true); }
			// the boat, larger than life, on the surface
			var hull = new[] { P(17, 0, 0), P(6, 6, 0), P(-11, 6, 0), P(-11, -6, 0), P(6, -6, 0) }; DrawColoredPolygon(hull, Colors.White); DrawPolyline(new[] { hull[0], hull[1], hull[2], hull[3], hull[4], hull[0] }, new Color(0.02f, 0.1f, 0.14f), Math.Max(1, k), true);
			// north on the edge; the colour scale with its depths
			void Tx(string t, Vector2 at, Color col) { DrawStringOutline(font, at, t, HorizontalAlignment.Left, -1, fs, (int)(3 * k), new Color(0, 0.04f, 0.06f, 0.9f)); DrawString(font, at, t, HorizontalAlignment.Left, -1, fs, col); }
			var n = S.At(0, -Fishing.SonarR * 0.94f, 0); Tx("N", n + new Vector2(-3.5f * k, 3.5f * k), new Color(1, 0.55f, 0.45f));
			float x = 10 * k, y0 = Size.Y - 60 * k, h = 48 * k; for (int i = 0; i < 24; i++) DrawRect(new Rect2(x, y0 + h * i / 24, 5 * k, h / 24 + 0.5f), Ramp((i + 0.5f) / 24));
			var dim = new Color(0.8f, 0.95f, 0.95f, 0.85f); Tx("0", new Vector2(x + 8 * k, y0 + 7 * k), dim); Tx($"{S.scale:0} m", new Vector2(x + 8 * k, y0 + h), dim);
			float u = S.under / S.scale; DrawColoredPolygon(new[] { new Vector2(x - 1 * k, y0 + h * u), new Vector2(x - 6 * k, y0 + h * u - 3 * k), new Vector2(x - 6 * k, y0 + h * u + 3 * k) }, Colors.White);
			string ut = $"{S.under:0} m below"; Tx(ut, new Vector2(Size.X - 10 * k - font.GetStringSize(ut, HorizontalAlignment.Left, -1, fs).X, Size.Y - 11 * k), Colors.White);
		}
	}
}
