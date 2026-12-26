using Godot;
using System;
using System.Linq;
using System.Collections.Generic;

namespace Trein;

// Draws the coast and the sea life (world/Coast.cs) with the web's models: lighthouses and quays (object models), the moored fishing
// boats (kit models, riding the swell), seagulls with flapping wings, whales with beating flukes, dolphins, fish shoals and leaping fish
// (coast_*, sea_*: vehicle models), spray where a whale blows or crashes back, and at night the lighthouse beams turning (the web's
// Coast.beams: camera-facing additive ribbons along each beam, a glare at the lamp when it points at you).
public partial class CoastView : Node3D
{
	Coast C; Main main; float sea;
	readonly Dictionary<string, MultiMesh> mm = new(); readonly Dictionary<string, List<Transform3D>> buf = new();
	readonly Dictionary<Coast.Harbour, Node3D> quays = new(); readonly Dictionary<Coast.Boat, Node3D> boats = new(); readonly Dictionary<Coast.Wreck, Node3D> wrecks = new(); readonly Dictionary<Coast.Lighthouse, Node3D> lights = new(); double near0;   // made near the camera only (big worlds have thousands)
	static readonly string[] BoatK = { "fishBoatA", "fishBoatB", "fishBoatC" };
	MeshInstance3D beams; ImmediateMesh beamMesh; StandardMaterial3D beamMat;
	float rot;   // the beams' turn (real time)
	public float BeamSpeed = 1.2f, BeamBright = 1f, BeamWidth = 2.6f, BeamRange = 2600f, BeamDiverge = 3.5f;   // the web's defaults
	public const float Lamp = 13.25f;   // the lamp above the tower's foot
	// the searchlight from the workshop, high in the mast of the boat you steer: a long beam over the water when its lights are on and it is dark
	SpotLight3D search; MeshInstance3D searchCone; ShaderMaterial searchMat; float searchK; public float SearchOn => searchK;
	OmniLight3D deckLamp; public bool DeckLit => deckLamp?.Visible == true;
	void Search()
	{
		var FI = main.World.Fishing; var b = FI?.Drv; float dark = Math.Clamp((0.7f - main.Sky.DayF) * 2.5f, 0, 1); bool deck = b != null && dark > 0 && FI.Of(b).Lights;
		// the boat's own lights: a warm glow over its deck
		if (deck && deckLamp == null) AddChild(deckLamp = new OmniLight3D { OmniRange = 13, OmniAttenuation = 1.2f, LightColor = new Color(1f, 0.82f, 0.55f), ShadowEnabled = false }); if (deckLamp != null) { deckLamp.Visible = deck; if (deck) { deckLamp.Position = new Vector3(b.X, b.Y, b.Z) + BoatBasis(b) * new Vector3(0, 5.5f, 2.5f); deckLamp.LightEnergy = 1.6f * dark; } }
		float want = deck && FI.Owns("boatlight") ? dark : 0; if (want == 0 && search == null) return;
		if (search == null)
		{
			search = new SpotLight3D { SpotRange = 150, SpotAngle = 15, SpotAngleAttenuation = 0.8f, SpotAttenuation = 0.3f, LightColor = new Color(1f, 0.95f, 0.8f), ShadowEnabled = false }; AddChild(search); searchMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/lamp_cone.gdshader") };
			searchCone = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 7, BottomRadius = 0.25f, Height = 46, RadialSegments = 24, Rings = 1, CapTop = false, CapBottom = false }, MaterialOverride = searchMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Transform = new Transform3D(new Basis(Vector3.Right, -MathF.PI / 2), new Vector3(0, 0, -23)) }; search.AddChild(searchCone);
		}
		searchK += (want - searchK) * 0.15f; if (want == 0 && searchK < 0.01f) searchK = 0; search.Visible = searchK > 0; if (searchK == 0 || b == null) return;
		var B = BoatBasis(b); search.Transform = new Transform3D(B * new Basis(Vector3.Right, -0.15f), new Vector3(b.X, b.Y, b.Z) + B * new Vector3(0, 7.2f, -3.6f)); search.LightEnergy = 90 * searchK; searchMat.SetShaderParameter("strength", 0.6f * searchK);
	}
	const float DeckU = 4.75f, DeckY = 1.0f;   // where the catch lands: metres astern of the middle, above the waterline
	public int Drawn { get; private set; }

	public void Init(Main m, Coast c)
	{
		main = m; C = c; if (!c.On) return; sea = main.World.T.Sea.Value;
		// the lighthouses (+x toward the sea), each on its own: the ones out of view or far away cost next to nothing
		Transform3D F(float x, float y, float z, float r) => new(new Basis(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r))), new Vector3(x, y, z));
		void Light(Coast.Lighthouse l) { if (lights.Remove(l, out var o)) o.QueueFree(); if (WebModels.Place("lighthouse", F(l.X, l.Y, l.Z, l.Rot), new Color(0.5f, 0.5f, 10, 0)) is { } n) { AddChild(n); lights[l] = n; } }
		foreach (var l in c.L) Light(l); c.Lit += Light; void Off(Coast.Harbour h) { if (quays.Remove(h, out var o)) o.QueueFree(); } c.Moved += (h, _) => Off(h); c.Went += h => { Off(h); foreach (var b in h.Boats) if (boats.Remove(b, out var o)) o.QueueFree(); };
		c.Sunk += (w, _) => { if (wrecks.Remove(w, out var o)) o.QueueFree(); };
		// quays are made near the camera (Local): one MultiMesh of all of them drew 12 M triangles in a 128 km world
		// the boats: kit models (hull by livery)
		// the boats and the wrecks on the sea floor (kit models) are made as the camera comes near (Local)
		// (their models are loaded now: the first boat or wreck in view loaded its model from disk in the middle of a frame, ~60 ms)
		foreach (var k in BoatK.Concat(new[] { "wreckSail", "wreckSteam", "wreckTrawl" })) WebModels.Building(k, Transform3D.Identity, 0.5f)?.Free();
		WebModels.Get("quay");
		// moving: gulls, wings, whales, flukes, dolphins, shoals, fish
		foreach (var k in new[] { "coast_gull", "coast_wing", "sea_whale", "sea_fluke", "sea_dolphin", "sea_shoal", "sea_fish" })
		{
			buf[k] = new(); var mod = WebModels.Get(k); if (mod == null) continue;
			var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mod.Mesh }; mm[k] = multi; AddChild(Detail.Whole(new MultiMeshInstance3D { Multimesh = multi }));
		}
		// the nets' floats and the marker buoy at the end (the web's: orange balls, a stick with a flag)
		{
			var orange = new StandardMaterial3D { AlbedoColor = new Color(1, 0.42f, 0.1f), Roughness = 0.6f }; var dark = new StandardMaterial3D { AlbedoColor = new Color(0.15f, 0.15f, 0.17f) };
			Mesh Ball(float r) => new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 10, Rings = 6, Material = orange };
			var bu = new ArrayMesh(); foreach (var (part, at, mt) in new (Mesh, Vector3, Material)[] { (Ball(0.5f), Vector3.Zero, orange), (new BoxMesh { Size = new Vector3(0.07f, 1.7f, 0.07f) }, new Vector3(0, 1.1f, 0), dark), (new BoxMesh { Size = new Vector3(0.05f, 0.4f, 0.6f) }, new Vector3(0, 1.75f, 0.3f), orange) })
			{ var t = new SurfaceTool(); t.AppendFrom(part, 0, new Transform3D(Basis.Identity, at)); t.SetMaterial(mt); t.Commit(bu); }
			foreach (var (k, ms) in new (string, Mesh)[] { ("net_float", Ball(0.32f)), ("net_buoy", bu) })
			{ buf[k] = new(); var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = ms }; mm[k] = multi; AddChild(Detail.Whole(new MultiMeshInstance3D { Multimesh = multi })); }
		}
		// the beams
		beamMesh = new ImmediateMesh();
		beamMat = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BlendMode = BaseMaterial3D.BlendModeEnum.Add, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			VertexColorUseAsAlbedo = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, NoDepthTest = false, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled };
		beams = new MeshInstance3D { Mesh = beamMesh, MaterialOverride = beamMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 16000 }; AddChild(beams);
		c.Spout += (x, y, z) => Spray(new Vector3(x, y, z), 40, 5.5f, 0.6f);
		main.World.Fishing.BowSpray += (x, y, z, s) => Spray(new Vector3(x, y, z), (int)(14 + 30 * s), 3 + 3.5f * s, 1.3f);
		c.Splash += (x, y, z) => Spray(new Vector3(x, y, z), 90, 8f, 4f);
	}

	/// a puff of white spray (whale's blow: up; a breach: out and up)
	void Spray(Vector3 at, int n, float up, float spread)
	{
		var p = new CpuParticles3D { Amount = Speed.Drops(n), OneShot = true, Explosiveness = 0.85f, Lifetime = 2.2f, Direction = Vector3.Up, Spread = 25, InitialVelocityMin = up * 0.6f, InitialVelocityMax = up, Gravity = new Vector3(0, -6, 0),
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = spread, ScaleAmountMin = 0.6f, ScaleAmountMax = 1.4f,
			Mesh = new QuadMesh { Size = new Vector2(0.9f, 0.9f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(0.95f, 0.97f, 1f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled } },
			Position = at, Emitting = true };
		AddChild(p); p.Finished += p.QueueFree;
	}

	static Transform3D Mat(float x, float y, float z, float h, float pitch, float roll, float s) =>
		new(new Basis(Vector3.Up, -h) * new Basis(Vector3.Back, pitch) * new Basis(Vector3.Right, roll) * Basis.FromScale(new Vector3(s, s, s)), new Vector3(x, y, z));

	/// a boat's frame: x starboard, y up, z aft; pitch lifts the bow, roll the starboard side
	public static Basis BoatBasis(Coast.Boat b)
	{
		float r = b.Hd + MathF.PI / 2;
		return new Basis(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r))) * new Basis(Vector3.Right, b.Pitch) * new Basis(Vector3.Back, b.Roll);
	}

	// ---- weed and wet stone on the quay's walls between low and high water: a skin just outside the stones, there only with tides
	static ArrayMesh weed; static readonly ShaderMaterial weedMat = new() { Shader = GD.Load<Shader>("res://shaders/quay_weed.gdshader") };
	static ArrayMesh QuayWeed()
	{
		if (weed != null) return weed; var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); const float X0 = -6, X1 = 34.03f, Z = 2.55f, Y0 = -1.6f, Y1 = 1.1f;
		void Wall(float ax, float az, float bx, float bz, Vector3 n)
		{
			Vector3 a = new(ax, Y0, az), b = new(bx, Y0, bz), c = new(bx, Y1, bz), d = new(ax, Y1, az);
			foreach (var p in new[] { a, b, c, a, c, d }) { st.SetNormal(n); st.AddVertex(p); }
		}
		Wall(X0, Z, X1, Z, Vector3.Back); Wall(X0, -Z, X1, -Z, Vector3.Forward); Wall(X1, -Z, X1, Z, Vector3.Right);
		return weed = st.Commit();
	}
	void StepWeed()
	{
		if (C.TideMix > 0) { weedMat.SetShaderParameter("level", C.Level); weedMat.SetShaderParameter("mean", sea); weedMat.SetShaderParameter("amp", C.TideAmp * C.TideMix); weedMat.SetShaderParameter("mix_k", C.TideMix); }
		if (weedOn == C.TideMix > 0) return; weedOn = C.TideMix > 0; foreach (var q in quays.Values) if (q.GetNodeOrNull<Node3D>("Weed") is { } n) n.Visible = weedOn;
	}
	bool weedOn;

	/// boats within 2.2 km and wrecks within 1.5 km get their nodes; farther ones are freed
	public bool Shown(Coast.Boat b) => boats.TryGetValue(b, out var n) && n.Visible;
	void Local(Vector3 cp)
	{
		float D(float x, float z) => new Vector2(x - cp.X, z - cp.Z).Length(); int made = 0;   // at most a few new nodes a round
		foreach (var h in C.H)
		{
			float d = D(h.X, h.Z), r = h.Rot;
			if (d < 4000 && !quays.ContainsKey(h) && made++ < 4) { var n = WebModels.Place("quay", new Transform3D(new Basis(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r))), new Vector3(h.X, sea, h.Z)), new Color(0.5f, 0.5f, 10, 0)); if (n != null) { AddChild(n); quays[h] = n; n.AddChild(new MeshInstance3D { Name = "Weed", Transform = n.Multimesh.GetInstanceTransform(0), Mesh = QuayWeed(), MaterialOverride = weedMat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = C.TideMix > 0 }); } }
			else if (d > 4600 && quays.Remove(h, out var o)) o.QueueFree();
		}
		foreach (var h in C.H) foreach (var b in h.Boats)
		{
			float d = Math.Min(D(h.X, h.Z), D(b.X, b.Z));   // (also far from its harbour: the one you steer was gone after 2.6 km)
			if (d < 2200 && !boats.ContainsKey(b) && made++ < 6) { var n = WebModels.Building(BoatK[b.K % 3], Transform3D.Identity, 0.5f); if (n != null) { AddChild(n); boats[b] = n; } }
			else if (d > 2600 && boats.Remove(b, out var o)) o.QueueFree();
		}
		foreach (var w in C.Wrecks)
		{
			float d = D(w.X, w.Z);
			if (d < 1500 && !wrecks.ContainsKey(w) && made++ < 6)
			{
				float r = w.Rot; var bas = new Basis(new Vector3(MathF.Cos(r), 0, MathF.Sin(r)), Vector3.Up, new Vector3(-MathF.Sin(r), 0, MathF.Cos(r))) * new Basis(Vector3.Back, w.Pitch) * new Basis(Vector3.Right, w.Roll);
				var n = WebModels.Building(w.Kind, new Transform3D(bas, new Vector3(w.X, w.Y, w.Z)), w.Hash); if (n != null) { AddChild(n); wrecks[w] = n; }
			}
			else if (d > 1800 && wrecks.Remove(w, out var o)) o.QueueFree();
		}
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Coast");
		if (C == null || !C.On) return; var cam = GetViewport().GetCamera3D(); if (cam == null) return;
		var cp = (cam.GlobalPosition + Origin.Shift); double now = Coast.ShaderTime; float t = (float)now;
		bool Near(float x, float z, float r) => new Vector2(x - cp.X, z - cp.Z).Length() < r;
		foreach (var b in buf.Values) b.Clear();
		// boats: kit frames (x along the hull), pitch and roll on the swell
		near0 -= delta; if (near0 <= 0) { near0 = 0.1; Local(cp); }
		foreach (var (b, n) in boats)
		{
			n.Visible = Near(b.X, b.Z, 1800); if (!n.Visible) continue;
			n.Transform = new Transform3D(BoatBasis(b), new Vector3(b.X, b.Y, b.Z));
		}
		// the hulls and wakes in the water
		{
			var FI = main.World.Fishing; var PL = main.World.Plane; WakeMap.Mover? pm = null;
			if (PL?.On == true && PL.OnWater) { var f = PL.Q * Vector3.Right; pm = new WakeMap.Mover { Id = PL, X = PL.P.X, Z = PL.P.Z, Hd = MathF.Atan2(f.Z, f.X), V = PL.Speed, Bow = 2.5f, Stern = 3, Beam = 2.6f }; }
			if (main.World.Sub is { On: true, Under: false } sm) pm = new WakeMap.Mover { Id = sm, X = sm.X, Z = sm.Z, Hd = sm.Hd, V = sm.V, Bow = 4.4f, Stern = 5, Beam = 3.3f };
			main.World.Water?.SetBoats(cp, boats.Keys.Select(b => (b, FI?.Of(b)?.V ?? 0)), FI?.Drv, pm);
		}
		// nets: a curve of floats astern of every boat that has them out; the last haul lies on deck for a while, then goes into the hold
		var FS = main.World.Fishing;
		foreach (var (b, n) in boats)
		{
			if (!n.Visible || FS?.Of(b) is not { } st) continue; float c = MathF.Cos(b.Hd), s = MathF.Sin(b.Hd);
			if (st.Net > 0.02f && Near(b.X, b.Z, 900))
			{
				int k = Math.Max(2, (int)MathF.Round(16 * st.Net));
				for (int i = 1; i <= k; i++) { float d = 6.8f + i * 3.2f, w = (MathF.Sin(i * 0.35f + t * 0.2f) * 0.35f + 0.6f) * i * 0.6f, x = b.X - c * d - s * w, z = b.Z - s * d + c * w; buf[i == k ? "net_buoy" : "net_float"].Add(Mat(x, C.Height(x, z, now) + (i == k ? 0.2f : 0.05f), z, b.Hd, 0, 0, 1)); }
			}
			if (st.DeckT < 30 && Near(b.X, b.Z, 300))
			{
				float k = Math.Clamp((30 - st.DeckT) / 6, 0, 1); var bb = BoatBasis(b); var o = new Vector3(b.X, b.Y, b.Z);
				for (int i = 0; i < 46; i++)
				{
					float h1 = i * 0.618f % 1, h2 = i * 0.382f * 1.7f % 1, h3 = i * 0.271f % 1, r = MathF.Sqrt(h1), fall = Math.Clamp(st.DeckT * 1.6f - h3, 0, 1), an = h2 * MathF.Tau;
					var at = o + bb.Z * (DeckU + MathF.Sin(an) * r * 0.8f) + bb.X * (MathF.Cos(an) * r * 1.2f) + bb.Y * (DeckY + (1 - r) * 0.4f * k + (1 - fall) * 2);
					if (st.DeckT > h3) buf["sea_fish"].Add(new Transform3D(bb * new Basis(Vector3.Up, h3 * 40) * new Basis(Vector3.Right, 1.45f + 0.25f * MathF.Sin(t * 9 + i * 3) * Math.Clamp(1 - st.DeckT / 14, 0, 1)) * Basis.FromScale(Vector3.One * 1.1f * k), at));
				}
			}
		}
		// the nearest shoal: dark water, and fish that leap out of it
		if (FS?.NearestShoal(cp.X, cp.Z) is { } sq)
		{
			float vis = Math.Clamp((900 - sq.d) / 300, 0, 1); var FB = FS.Beasts; main.World.Water?.SetShoal(FB?.St is "signs" or "hold" or "off" ? new Vector4(FB.P.X, FB.P.Z, 0.85f * (FB.St == "signs" ? Math.Min(1, FB.T0 / 5) : FB.St == "off" ? FB.Out : 1), 21) : new Vector4(sq.at.X, sq.at.Z, vis * (0.25f + 0.4f * sq.g.Stock), 34));
			if (sq.d < 500) for (int i = 0; i < 7; i++)
				{
					double cyc = now / 2.3 + i * 0.37; float u = (float)(cyc % 1) * 2.6f; if (u > 1) continue; int m = (int)(Math.Floor(cyc) * 7 % 100000) + i; float a = m * 2.399f % MathF.Tau, r = 26 * MathF.Sqrt(m * 0.618f % 1), hd = m * 1.7f % MathF.Tau;
					float x = sq.at.X + MathF.Cos(a) * r + MathF.Cos(hd) * (u - 0.5f) * 1.6f, z = sq.at.Z + MathF.Sin(a) * r + MathF.Sin(hd) * (u - 0.5f) * 1.6f; buf["sea_fish"].Add(Mat(x, C.Height(x, z, now) + MathF.Sin(MathF.PI * u) * 0.9f - 0.1f, z, hd, MathF.Cos(MathF.PI * u) * 0.9f, 0, 1.5f));
				}
		}
		else main.World.Water?.SetShoal(Vector4.Zero);
		// gulls
		int gn = 0;
		foreach (var g in C.Gulls)
		{
			if (!Speed.Shown(gn++)) continue;
			if (g.Sit != null ? !Near(g.Sit.X, g.Sit.Z, 760) : !Near(g.Cx, g.Cz, 700 + g.R)) continue;   // far: not worked out at all
			float x, y, z, hd, bank = 0, fl;
			if (g.Sit != null) { var h = g.Sit; float c = MathF.Cos(h.Rot), s = MathF.Sin(h.Rot), lz = g.Side * 2.1f; x = h.X + c * g.At - s * lz; z = h.Z + s * g.At + c * lz; y = sea + 1.62f; hd = h.Rot + g.Side * 1.4f + MathF.Sin(t * 0.2f + g.Ph) * 0.6f; fl = -1.3f; }
			else { x = g.Cx + MathF.Cos(g.A) * g.R; z = g.Cz + MathF.Sin(g.A) * g.R; y = sea + g.Y + MathF.Sin(g.A * 2 + g.Ph) * 3; hd = g.A + (g.W > 0 ? MathF.PI / 2 : -MathF.PI / 2); bank = (g.W > 0 ? 1 : -1) * 0.35f; float cc = g.Ph % 9; fl = cc < 1.4f ? MathF.Sin(cc * 14) * 0.7f : 0.12f; }
			if (!Near(x, z, 700)) continue; var F = Mat(x, y, z, hd, 0, -bank, 1.6f); buf["coast_gull"].Add(F);
			foreach (int e in new[] { -1, 1 }) buf["coast_wing"].Add(new Transform3D(F.Basis * new Basis(Vector3.Right, -e * fl) * Basis.FromScale(new Vector3(1, 1, e)), F.Origin));
		}
		Search();
		// whales with their flukes, dolphins, shoals and leaping fish
		StepWeed();
		foreach (var w in C.Whales)
		{
			if (!Near(w.X, w.Z, 3000) || w.Y < -6.5f) continue; float y = C.Level + w.Y; var F = Mat(w.X, y, w.Z, w.H, w.Pitch, w.Roll, 1); buf["sea_whale"].Add(F);
			var tail = F.Basis * new Vector3(-6.6f, 0, 0); float fa = MathF.Sin(w.Fl * 2) * 0.35f + w.FlUp * 0.9f;
			buf["sea_fluke"].Add(new Transform3D(F.Basis * new Basis(Vector3.Back, fa), F.Origin + tail));
		}
		foreach (var d in C.Pods) foreach (var m in d.M)
			{
				float x = d.X + MathF.Cos(d.H) * m.ox - MathF.Sin(d.H) * m.oz, z = d.Z + MathF.Sin(d.H) * m.ox + MathF.Cos(d.H) * m.oz; if (!Near(x, z, 3000)) continue;
				buf["sea_dolphin"].Add(Mat(x, C.Height(x, z, now) + m.y - 0.3f, z, d.H, m.pitch, 0, 1));
			}
		foreach (var s in C.Schools)
		{
			if (!Near(s.X, s.Z, 3000)) continue;
			buf["sea_shoal"].Add(Mat(s.X, C.Height(s.X, s.Z, now) - 1.3f + MathF.Sin(t * 0.7f + s.Hash * 9) * 0.2f, s.Z, s.H + MathF.Sin(t * 0.3f) * 0.2f, 0, 0, 1));
			foreach (var j in s.Jumps) { float u = j.T / j.D, x = j.X + MathF.Cos(j.H) * (u - 0.5f) * 1.6f, z = j.Z + MathF.Sin(j.H) * (u - 0.5f) * 1.6f; buf["sea_fish"].Add(Mat(x, C.Height(x, z, now) + MathF.Sin(MathF.PI * u) * j.Hgt - 0.1f, z, j.H, MathF.Cos(MathF.PI * u) * 0.9f, 0, 1.4f)); }
		}
		Drawn = 0;
		foreach (var (k, multi) in mm)
		{
			var b = buf[k]; if (multi.InstanceCount < b.Count) multi.InstanceCount = b.Count * 2 + 8;
			for (int i = 0; i < b.Count; i++) { multi.SetInstanceTransform(i, b[i]); multi.SetInstanceCustomData(i, new Color(0, 0, 0.6f, 0)); }
			multi.VisibleInstanceCount = b.Count; Drawn += b.Count;
		}
		Beams(cp, (float)delta);
	}

	/// the turning beams at dusk and night: ribbons along each beam (widening, fading), stopped where a hill stands in the way
	void Beams(Vector3 cp, float dt)
	{
		rot += Math.Min(dt, 0.1f) * BeamSpeed * MathF.Tau / 60; beamMesh.ClearSurfaces();
		float nk = Math.Clamp(main.Sky.Night * 1.3f, 0, 1); if (nk < 0.02f || C.L.Count == 0) return;
		var T = main.World.T; var e = main.World.Weather?.Eff();
		float I0 = BeamBright * nk * (1 + 0.6f * (e?.storm ?? 0) + 1.5f * (e?.mist ?? 0) + 0.8f * (e?.rain ?? 0)) * 0.35f, w0 = BeamWidth / 2, dv = MathF.Tan(BeamDiverge * MathF.PI / 360);
		var bv = new List<Vector3>(); var bc = new List<Color>(); int verts = 0;
		foreach (var l in C.L)
		{
			var L = new Vector3(l.X, l.Y + Lamp, l.Z); if (L.DistanceTo(cp) > BeamRange + 9000) continue;
			float a = rot + l.Ph; var d = new Vector3(MathF.Cos(a), -0.004f, MathF.Sin(a));
			float re = BeamRange; for (int i = 1; i <= 48; i++) { float s = i * BeamRange / 48; var q = L + d * s; if (q.X < 0 || q.Z < 0 || q.X >= T.W || q.Z >= T.W) break; if (T.SampleH(q.X, q.Z) > q.Y + 0.5f) { re = Math.Max(8, s - BeamRange / 96); break; } }
			Vector3? pa = null, pb = null; float pal = 0; const int n = 14;
			for (int i = 0; i <= n; i++)
			{
				float u = i / (float)n, s = re * u * u; var P = L + d * s; var m = P - cp; var side = d.Cross(m).Normalized(); float w = w0 + s * dv, dist = m.Length();
				float al = I0 * MathF.Pow(1 - s / BeamRange, 1.3f) * Math.Clamp(dist / 25, 0, 1) * (0.4f + 0.6f * Math.Clamp(w0 * 2 / w, 0, 1));
				Vector3 A = P - side * w, B = P + side * w;
				if (pa != null)
				{
					var c0 = new Color(1f, 0.85f, 0.5f, pal); var c1 = new Color(1f, 0.85f, 0.5f, al); var cE = new Color(1f, 0.85f, 0.5f, 0);
					// soft edges: middle bright, sides clear (two strips from the centre line out)
					var M0 = (pa.Value + pb.Value) / 2; var M1 = (A + B) / 2;
					foreach (var (o0, o1) in new[] { (pa.Value, A), (pb.Value, B) })
					{
						bc.Add(c0); bv.Add(M0); bc.Add(cE); bv.Add(o0); bc.Add(cE); bv.Add(o1);
						bc.Add(c0); bv.Add(M0); bc.Add(cE); bv.Add(o1); bc.Add(c1); bv.Add(M1); verts += 6;
					}
				}
				pa = A; pb = B; pal = al;
			}
			// the glare: bright when the beam points at the camera
			float dc = L.DistanceTo(cp); var tc = (cp - L) / dc; float fa = Math.Max(0, d.Dot(tc)), gI = BeamBright * nk * (0.45f + 3.2f * MathF.Exp(-(1 - fa) * 60)) * 0.5f, gs = 2.2f + dc * 0.006f + gI * dc * 0.0015f;
			if (gI > 0.003f)
			{
				var rt = new Vector3(tc.Z, 0, -tc.X).Normalized(); var up = tc.Cross(rt); var gc = new Color(1f, 0.9f, 0.65f, Math.Min(1, gI)); var g0 = new Color(1f, 0.9f, 0.65f, 0);
				for (int k = 0; k < 8; k++)
				{
					float a0 = k * MathF.Tau / 8, a1 = (k + 1) * MathF.Tau / 8;
					bc.Add(gc); bv.Add(L); bc.Add(g0); bv.Add(L + (rt * MathF.Cos(a0) + up * MathF.Sin(a0)) * gs);
					bc.Add(g0); bv.Add(L + (rt * MathF.Cos(a1) + up * MathF.Sin(a1)) * gs); verts += 3;
				}
			}
		}
		if (verts == 0) return;
		beamMesh.SurfaceBegin(Mesh.PrimitiveType.Triangles); for (int i = 0; i < bv.Count; i++) { beamMesh.SurfaceSetColor(bc[i]); beamMesh.SurfaceAddVertex(bv[i]); } beamMesh.SurfaceEnd();
	}
}
