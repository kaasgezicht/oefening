using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// Draws the track (the web version's buildTrackMesh, js/track.js): ballast bed with shoulders, timber sleepers (bevelled), flat-bottom
// rails with a real profile (foot, web, rounded head), the tunnel lining, and a masonry viaduct where a piece runs on a bridge.
// Each piece has two meshes built on worker threads: near (everything) and far (ballast and two rail strips), switched by distance.
// Material per vertex: COLOR.rgb base colour (as on screen), COLOR.a material (0 ballast, 0.25 sleeper, 0.5 rail, 0.75 masonry, 1 lining).
public partial class TrackView : Node3D
{
	TrackNet net;
	ShaderMaterial mat;
	readonly Dictionary<int, (MeshInstance3D near, MeshInstance3D far, int ver)> shown = new();
	readonly Dictionary<int, int> versions = new();
	public float NearEnd = 450f;

	public void Init(TrackNet n)
	{
		net = n; mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/track.gdshader") };
		net.Changed += Sync; Sync();
	}

	static int Hash(Seg s) => HashCode.Combine(s.X0, s.Z0, s.H0, s.K, s.L, s.Y0, s.Y1, s.Prof?.Length ?? 0) ^ (s.Spans?.Count ?? 0) * 7919 ^ (s.Pend ? 1 : 0);

	/// makes the drawn pieces match the track: new or changed pieces are built (in the background), removed ones go
	public void Sync()
	{
		var live = new HashSet<int>();
		foreach (var s in net.Segs)
		{
			live.Add(s.Id); int h = Hash(s);
			if (versions.TryGetValue(s.Id, out var v) && v == h) continue;
			versions[s.Id] = h;
			var seg = s; var T = TrackGeo.T; var all = net;
			Jobs.Run(() => (Build(seg, true, all), Build(seg, false, all)), r =>
			{
				if (!versions.TryGetValue(seg.Id, out var cur) || cur != h) return;   // changed again meanwhile
				if (shown.TryGetValue(seg.Id, out var old)) { old.near.QueueFree(); old.far.QueueFree(); }
				var near = new MeshInstance3D { Mesh = r.Item1, MaterialOverride = mat, VisibilityRangeEnd = NearEnd, VisibilityRangeEndMargin = 20, VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Disabled };
				var far = new MeshInstance3D { Mesh = r.Item2, MaterialOverride = mat, VisibilityRangeBegin = NearEnd, VisibilityRangeBeginMargin = 20, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
				AddChild(near); AddChild(far); shown[seg.Id] = (near, far, h);
			});
		}
		foreach (var id in new List<int>(shown.Keys)) if (!live.Contains(id)) { shown[id].near.QueueFree(); shown[id].far.QueueFree(); shown.Remove(id); versions.Remove(id); }
	}

	class Buf
	{
		public List<Vector3> V = new(), N = new(); public List<Color> C = new(); public List<Vector2> UV = new(); public List<int> I = new();
		public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col, Vector2 uva, Vector2 uvc)
		{
			int o = V.Count; V.Add(a); V.Add(b); V.Add(c); V.Add(d);
			for (int k = 0; k < 4; k++) { N.Add(n); C.Add(col); }
			UV.Add(uva); UV.Add(new Vector2(uvc.X, uva.Y)); UV.Add(uvc); UV.Add(new Vector2(uva.X, uvc.Y));
			I.Add(o); I.Add(o + 2); I.Add(o + 1); I.Add(o); I.Add(o + 3); I.Add(o + 2);
		}
		/// a strip between two cross-sections with per-vertex normals (smooth shading round a profile)
		public void Strip(Vector3[] a, Vector3[] b, Vector3[] na, Vector3[] nb, Color col, float ta, float tb)
		{
			int o = V.Count;
			for (int k = 0; k < a.Length; k++) { V.Add(a[k]); N.Add(na[k]); C.Add(col); UV.Add(new Vector2(k, ta)); }
			for (int k = 0; k < b.Length; k++) { V.Add(b[k]); N.Add(nb[k]); C.Add(col); UV.Add(new Vector2(k, tb)); }
			int m = a.Length;
			for (int k = 0; k < m - 1; k++) { I.Add(o + k); I.Add(o + m + k + 1); I.Add(o + k + 1); I.Add(o + k); I.Add(o + m + k); I.Add(o + m + k + 1); }
		}
		public ArrayMesh Mesh()
		{
			var arr = new Godot.Collections.Array(); arr.Resize((int)Godot.Mesh.ArrayType.Max);
			arr[(int)Godot.Mesh.ArrayType.Vertex] = V.ToArray(); arr[(int)Godot.Mesh.ArrayType.Normal] = N.ToArray();
			arr[(int)Godot.Mesh.ArrayType.Color] = C.ToArray(); arr[(int)Godot.Mesh.ArrayType.TexUV] = UV.ToArray(); arr[(int)Godot.Mesh.ArrayType.Index] = I.ToArray();
			var m = new ArrayMesh(); if (V.Count > 0) m.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arr); return m;
		}
	}

	struct Q { public float t, x, z, h, y; }
	static Q At(Seg s, float t) { var p = TrackGeo.Point(s, t); return new Q { t = t, x = p.x, z = p.z, h = p.h, y = TrackGeo.Y(s, t) }; }
	static Vector3 Wp(Q q, float la, float dy) => new(q.x - MathF.Sin(q.h) * la, q.y + dy, q.z + MathF.Cos(q.h) * la);
	static Vector3 Lat(Q q, float e) => new(-MathF.Sin(q.h) * e, 0, MathF.Cos(q.h) * e);
	static Color Col(float r, float g, float b, float m) => new(r, g, b, m);

	// cross-sections (lateral offset, height below the rail top)
	static readonly Vector2[] Ballast = { new(-3.8f, -2.66f), new(-2.0f, -0.42f), new(-1.75f, -0.36f), new(1.75f, -0.36f), new(2.0f, -0.42f), new(3.8f, -2.66f) };
	static readonly Vector2[] Rail =   // flat-bottom rail, left to right round the top
	{
		new(-0.068f, -0.172f), new(-0.068f, -0.160f), new(-0.012f, -0.140f), new(-0.009f, -0.050f), new(-0.034f, -0.038f), new(-0.036f, -0.012f),
		new(-0.026f, -0.001f), new(0f, 0.002f), new(0.026f, -0.001f), new(0.036f, -0.012f), new(0.034f, -0.038f), new(0.009f, -0.050f),
		new(0.012f, -0.140f), new(0.068f, -0.160f), new(0.068f, -0.172f),
	};

	static ArrayMesh Build(Seg s, bool near, TrackNet net)
	{
		var B = new Buf();
		float step = Math.Min(near ? 1.5f : 6f, MathF.Abs(s.K) > 1e-7f ? (near ? 0.05f : 0.12f) / MathF.Abs(s.K) : 6f);
		int cnt = Math.Max(1, (int)MathF.Ceiling(s.L / step));
		var st = new Q[cnt + 1]; for (int i = 0; i <= cnt; i++) st[i] = At(s, s.L * i / cnt);
		var ballastC = Col(0.56f, 0.52f, 0.47f, 0f); var railC = Col(0.42f, 0.33f, 0.27f, 0.5f); var sleeperC = Col(0.40f, 0.30f, 0.22f, 0.25f);
		var lineC = Col(0.62f, 0.58f, 0.52f, 1f);
		// lateral normals of a cross-section, smooth: from the neighbouring points
		Vector3[] Normals(Q q, Vector2[] prof, float off)
		{
			var n = new Vector3[prof.Length];
			for (int k = 0; k < prof.Length; k++)
			{
				var a = prof[Math.Max(0, k - 1)]; var b = prof[Math.Min(prof.Length - 1, k + 1)];
				float dl = b.X - a.X, dy = b.Y - a.Y, l = MathF.Sqrt(dl * dl + dy * dy);
				float nl = -dy / l, ny = dl / l;   // (lateral, up), rotated left of the direction of travel
				n[k] = (Lat(q, nl) + new Vector3(0, ny, 0)).Normalized();
			}
			return n;
		}
		Vector3[] Section(Q q, Vector2[] prof, float off) { var p = new Vector3[prof.Length]; for (int k = 0; k < prof.Length; k++) p[k] = Wp(q, off + prof[k].X, prof[k].Y); return p; }
		for (int i = 0; i < cnt; i++)
		{
			var a = st[i]; var b = st[i + 1]; var sp = TrackGeo.SpanAt(s.Spans, (a.t + b.t) / 2); bool inT = sp != null && sp.Type == 't', onB = sp != null && sp.Type == 'b';
			// ballast (on a bridge: only the top between the parapets)
			var bp = onB ? new[] { new Vector2(-2.3f, -0.36f), new Vector2(2.3f, -0.36f) } : Ballast;
			B.Strip(Section(a, bp, 0), Section(b, bp, 0), Normals(a, bp, 0), Normals(b, bp, 0), ballastC, a.t * 0.5f, b.t * 0.5f);
			// rails
			foreach (int side in new[] { -1, 1 })
			{
				float c = side * (TrackGeo.Gauge / 2 + 0.036f);
				if (near) B.Strip(Section(a, Rail, c), Section(b, Rail, c), Normals(a, Rail, c), Normals(b, Rail, c), railC, a.t, b.t);
				else B.Quad(Wp(a, c - 0.05f, 0), Wp(b, c - 0.05f, 0), Wp(b, c + 0.05f, 0), Wp(a, c + 0.05f, 0), Vector3.Up, railC, new Vector2(0, a.t), new Vector2(1, b.t));
			}
			if (inT && near)
			{
				// the tunnel tube: a horseshoe lining facing inwards, walls down to the floor, the floor beside the ballast
				const int seg = 16;
				for (int k = 0; k < seg; k++)
				{
					float a0 = -0.25f + (Mathf.Pi + 0.5f) * k / seg, a1 = -0.25f + (Mathf.Pi + 0.5f) * (k + 1) / seg, am = (a0 + a1) / 2;
					Vector3 P(Q q, float an) => Wp(q, MathF.Cos(an) * TrackGeo.TunR, TrackGeo.TunCy + MathF.Sin(an) * TrackGeo.TunR);
					var nm = new Vector3(MathF.Sin(a.h) * MathF.Cos(am), -MathF.Sin(am), -MathF.Cos(a.h) * MathF.Cos(am));
					B.Quad(P(a, a1), P(a, a0), P(b, a0), P(b, a1), nm, lineC, new Vector2(k / (float)seg * 6, a.t * 0.3f), new Vector2((k + 1) / (float)seg * 6, b.t * 0.3f));
				}
				foreach (int e in new[] { -1, 1 })
				{
					float x = e * MathF.Cos(-0.25f) * TrackGeo.TunR, yt = TrackGeo.TunCy + MathF.Sin(-0.25f) * TrackGeo.TunR;
					if (e < 0) B.Quad(Wp(a, x, yt), Wp(a, x, -1.45f), Wp(b, x, -1.45f), Wp(b, x, yt), Lat(a, -e), lineC, new Vector2(0, a.t * 0.3f), new Vector2(1, b.t * 0.3f));
					else B.Quad(Wp(b, x, yt), Wp(b, x, -1.45f), Wp(a, x, -1.45f), Wp(a, x, yt), Lat(a, -e), lineC, new Vector2(0, a.t * 0.3f), new Vector2(1, b.t * 0.3f));
				}
			}
		}
		if (near)
		{
			// sleepers every 0.62 m: bevelled timber blocks
			for (float t = 0.31f; t < s.L; t += 0.62f)
			{
				var q = At(s, t); float fx = MathF.Cos(q.h), fz = MathF.Sin(q.h);
				Vector3 A(float la, float dy, float f) { var w = Wp(q, la, dy); return new Vector3(w.X + fx * f, w.Y, w.Z + fz * f); }
				const float top = -0.17f, bot = -0.36f, hl = 1.3f, hw = 0.12f, bv = 0.025f;
				var fwd = new Vector3(fx, 0, fz); var lat = Lat(q, 1);
				B.Quad(A(-hl + bv, top, -hw + bv), A(-hl + bv, top, hw - bv), A(hl - bv, top, hw - bv), A(hl - bv, top, -hw + bv), Vector3.Up, sleeperC, new Vector2(0, 0), new Vector2(1, 0.2f));
				foreach (int f in new[] { -1, 1 })
				{
					var nb = (fwd * f + Vector3.Up).Normalized(); var ns = fwd * f;
					if (f > 0)
					{
						B.Quad(A(-hl + bv, top, hw - bv), A(-hl, top - bv, hw), A(hl, top - bv, hw), A(hl - bv, top, hw - bv), nb, sleeperC, Vector2.Zero, new Vector2(1, 0.05f));
						B.Quad(A(-hl, top - bv, hw), A(-hl, bot, hw), A(hl, bot, hw), A(hl, top - bv, hw), ns, sleeperC, Vector2.Zero, new Vector2(1, 0.1f));
					}
					else
					{
						B.Quad(A(hl - bv, top, -hw + bv), A(hl, top - bv, -hw), A(-hl, top - bv, -hw), A(-hl + bv, top, -hw + bv), nb, sleeperC, Vector2.Zero, new Vector2(1, 0.05f));
						B.Quad(A(hl, top - bv, -hw), A(hl, bot, -hw), A(-hl, bot, -hw), A(-hl, top - bv, -hw), ns, sleeperC, Vector2.Zero, new Vector2(1, 0.1f));
					}
					// ends
					var ne = lat * -f;
					float la = f * -hl;
					B.Quad(A(la, top - bv, -hw), A(la, top - bv, hw), A(la, bot, hw), A(la, bot, -hw), (lat * (f > 0 ? 1 : -1)).Normalized(), sleeperC, Vector2.Zero, new Vector2(0.2f, 0.1f));
				}
			}
		}
		if (s.Spans != null) foreach (var sp in s.Spans) if (sp.Type == 'b') Viaduct(B, s, sp, near, net);
		return B.Mesh();
	}

	/// a stone viaduct under a bridge span: deck walls with a coping, round arches between tapered piers down to the ground
	static void Viaduct(Buf B, Seg s, Span sp, bool near, TrackNet net)
	{
		var T = TrackGeo.T; float len = sp.T1 - sp.T0;
		var stone = Col(0.70f, 0.64f, 0.55f, 0.75f);
		var mid = At(s, (sp.T0 + sp.T1) / 2); float hMid = mid.y - T.SampleH(mid.x, mid.z);
		int nSp = Math.Max(1, (int)MathF.Round(len / Math.Clamp(hMid * 0.9f, 9, 22))); float spanL = len / nSp;
		float rise = Math.Min(spanL * 0.42f, Math.Max(0, hMid - 3) * 0.6f);
		float Under(float t) { float f = (t - sp.T0) / spanL; float u = Math.Clamp(f - MathF.Floor(Math.Min(f, nSp - 1e-6f)), 0, 1); return -1.6f - rise * (2 * u - 1) * (2 * u - 1); }
		int m = Math.Max(4, (int)MathF.Ceiling(len / (near ? 1.0f : 3f)));
		for (int i = 0; i < m; i++)
		{
			var a = At(s, sp.T0 + len * i / m); var b = At(s, sp.T0 + len * (i + 1) / m); float ua = Under(a.t), ub = Under(b.t);
			foreach (int e in new[] { -1, 1 })
			{
				float o = e * 2.75f;
				if (e > 0)
				{
					B.Quad(Wp(a, o, 0.65f), Wp(b, o, 0.65f), Wp(b, o, ub), Wp(a, o, ua), Lat(a, 1), stone, new Vector2(a.t * 0.5f, 0.65f), new Vector2(b.t * 0.5f, ua));
					B.Quad(Wp(a, o - 0.4f, 0.65f), Wp(a, o - 0.4f, -0.36f), Wp(b, o - 0.4f, -0.36f), Wp(b, o - 0.4f, 0.65f), Lat(a, -1), stone, new Vector2(a.t * 0.5f, 0.65f), new Vector2(b.t * 0.5f, -0.3f));
				}
				else
				{
					B.Quad(Wp(a, o, 0.65f), Wp(a, o, ua), Wp(b, o, ub), Wp(b, o, 0.65f), Lat(a, -1), stone, new Vector2(a.t * 0.5f, 0.65f), new Vector2(b.t * 0.5f, ua));
					B.Quad(Wp(a, o + 0.4f, 0.65f), Wp(b, o + 0.4f, 0.65f), Wp(b, o + 0.4f, -0.36f), Wp(a, o + 0.4f, -0.36f), Lat(a, 1), stone, new Vector2(a.t * 0.5f, 0.65f), new Vector2(b.t * 0.5f, -0.3f));
				}
				// coping on the parapet
				B.Quad(Wp(a, o - e * 0.45f, 0.75f), Wp(a, o + e * 0.05f, 0.75f), Wp(b, o + e * 0.05f, 0.75f), Wp(b, o - e * 0.45f, 0.75f), Vector3.Up, Col(0.78f, 0.74f, 0.66f, 0.75f), Vector2.Zero, Vector2.One);
			}
			// the arch soffit
			B.Quad(Wp(a, -2.75f, ua), Wp(b, -2.75f, ub), Wp(b, 2.75f, ub), Wp(a, 2.75f, ua), Vector3.Down, stone, new Vector2(-1.4f, a.t * 0.5f), new Vector2(1.4f, b.t * 0.5f));
		}
		// piers between the arches, tapered (batter) down into the ground
		for (int k = 0; k <= nSp; k++)
		{
			var q = At(s, sp.T0 + spanL * k); float top = q.y - 1.6f - rise, g = T.SampleH(q.x, q.z) - 1.5f, h = top - g; if (h < 1.0f) continue;
			float hl = (k == 0 || k == nSp) ? 2.2f : 1.4f, hw = 2.75f, kb = 1 + h * 0.03f / Math.Max(hw, hl);
			var f = new Vector3(MathF.Cos(q.h), 0, MathF.Sin(q.h)); var l = Lat(q, 1);
			Vector3 Pt(float a2, float b2, float y, float kk) => new(q.x + f.X * a2 * hl * kk + l.X * b2 * hw * kk, y, q.z + f.Z * a2 * hl * kk + l.Z * b2 * hw * kk);
			var Bt = new[] { Pt(-1, -1, g, kb), Pt(1, -1, g, kb), Pt(1, 1, g, kb), Pt(-1, 1, g, kb) };
			var Tp = new[] { Pt(-1, -1, top, 1), Pt(1, -1, top, 1), Pt(1, 1, top, 1), Pt(-1, 1, top, 1) };
			for (int e = 0; e < 4; e++)
			{
				var a2 = Bt[e]; var b2 = Bt[(e + 1) % 4]; var c2 = Tp[(e + 1) % 4]; var d2 = Tp[e];
				var nrm = (b2 - a2).Cross(d2 - a2).Normalized();
				B.Quad(a2, d2, c2, b2, -nrm, stone, new Vector2(0, a2.Y * 0.5f), new Vector2((b2 - a2).Length() * 0.5f, d2.Y * 0.5f));
			}
		}
	}
}
