using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace TreinBench;

// The benchmark world exported from the web version (tools/export-bench-world.js → data/world.json + world.bin.gz):
// terrain chunks with the web version's four levels of detail and distances, water, track, and per benchmark place exactly the
// instanced draws the web version makes there (same meshes, levels of detail, instances). Instances are grouped per 256 m cell so
// Godot can skip groups outside the view (the web version culls each instance on the CPU).
public partial class World : Node3D
{
	public JsonElement Meta;
	byte[] bin;
	public readonly List<string> PlaceNames = new();
	readonly Dictionary<string, ArrayMesh> meshes = new();
	Node3D placeRoot;
	public Camera3D Cam;
	public DirectionalLight3D Sun;
	public WorldEnvironment Env;
	public int Place = -1;
	public int Instances, Groups;
	public bool GodotLook;
	int N; float cs; float[] H; float[] Wl;
	ShaderMaterial matKit, matObj; StandardMaterial3D matTerrain, matTrack, matWater;

	public double LoadMs, BuildMs;

	public void Load()
	{
		var t0 = Time.GetTicksUsec();
		Meta = JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://data/world.json")).RootElement;
		var gz = Godot.FileAccess.GetFileAsBytes("res://data/world.bin.gz");
		using (var ms = new MemoryStream(gz)) using (var z = new GZipStream(ms, CompressionMode.Decompress)) using (var o = new MemoryStream()) { z.CopyTo(o); bin = o.ToArray(); }
		foreach (var p in Meta.GetProperty("places").EnumerateArray()) PlaceNames.Add(p.GetProperty("name").GetString());
		LoadMs = (Time.GetTicksUsec() - t0) / 1000.0;
		t0 = Time.GetTicksUsec();
		Materials();
		var w = Meta.GetProperty("world");
		N = w.GetProperty("N").GetInt32(); cs = w.GetProperty("cs").GetSingle();
		H = Floats(w.GetProperty("heights")); Wl = Floats(w.GetProperty("water"));
		BuildTerrain(w); BuildWater(); BuildTrack(w);
		foreach (var m in Meta.GetProperty("meshes").EnumerateArray()) meshes[m.GetProperty("key").GetString()] = m.GetProperty("kind").GetString() == "kit" ? MakeMesh(Floats(m.GetProperty("data")), 16, matKit) : MakeMesh(Floats(m.GetProperty("data")), 10, matObj);
		Lighting();
		Cam = new Camera3D { KeepAspect = Camera3D.KeepAspectEnum.Height, Current = true };
		AddChild(Cam);
		BuildMs = (Time.GetTicksUsec() - t0) / 1000.0;
	}

	public float[] Floats(JsonElement range)
	{
		int off = range[0].GetInt32(), len = range[1].GetInt32();
		var a = new float[len / 4];
		Buffer.BlockCopy(bin, off, a, 0, len);
		return a;
	}

	static Vector3 V3(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());
	static Vector4 V4(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle(), e[3].GetSingle());
	static Color C3(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(), e[2].GetSingle());

	void Materials()
	{
		StandardMaterial3D M(BaseMaterial3D.CullModeEnum cull) => new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f, CullMode = cull };
		// buildings and objects: the web version's own material and colour code (shaders/*.gdshader, tools/export-bench-shaders.js)
		var s = Meta.GetProperty("sky");
		ShaderMaterial S(string f)
		{
			var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/" + f + ".gdshader") };
			if (s.TryGetProperty("uSunDir", out var sd)) m.SetShaderParameter("uL", V3(sd).Normalized());
			if (s.TryGetProperty("uSeason", out var se)) m.SetShaderParameter("uSeason", V4(se));
			if (s.TryGetProperty("uMisc", out var mi)) m.SetShaderParameter("uMisc", V4(mi));
			if (s.TryGetProperty("uLook", out var lk)) m.SetShaderParameter("uLook", V4(lk));
			return m;
		}
		matKit = S("kit"); matObj = S("obj");
		matTerrain = M(BaseMaterial3D.CullModeEnum.Back);
		matTrack = M(BaseMaterial3D.CullModeEnum.Disabled);
		matWater = new StandardMaterial3D { AlbedoColor = new Color(0.13f, 0.30f, 0.33f, 0.9f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Metallic = 0.1f, Roughness = 0.15f };
	}

	// web meshes (counter-clockwise front faces; Godot's are clockwise): obj = pos3 nrm3 col3 mat (10 floats), kit = the same + uv2 halfSize2 seed aux (16).
	// CUSTOM0 = colour (unclamped: tree tints go above 1) + material, CUSTOM1 = half size, seed, aux, UV = the face coordinates
	static ArrayMesh MakeMesh(float[] d, int st, Material mat)
	{
		int n = d.Length / st; bool kit = st >= 16;
		var v = new Vector3[n]; var nr = new Vector3[n]; var c0 = new float[n * 4]; var c1 = kit ? new float[n * 4] : null; var uv = kit ? new Vector2[n] : null;
		for (int i = 0; i < n; i++)
		{
			int s = (i % 3 == 1) ? i + 1 : (i % 3 == 2) ? i - 1 : i;
			int k = s * st;
			v[i] = new Vector3(d[k], d[k + 1], d[k + 2]); nr[i] = new Vector3(d[k + 3], d[k + 4], d[k + 5]);
			if (nr[i].LengthSquared() < 1e-6f) nr[i] = Vector3.Up; else nr[i] = nr[i].Normalized();
			c0[i * 4] = d[k + 6]; c0[i * 4 + 1] = d[k + 7]; c0[i * 4 + 2] = d[k + 8]; c0[i * 4 + 3] = d[k + 9];
			if (kit) { uv[i] = new Vector2(d[k + 10], d[k + 11]); c1[i * 4] = d[k + 12]; c1[i * 4 + 1] = d[k + 13]; c1[i * 4 + 2] = d[k + 14]; c1[i * 4 + 3] = d[k + 15]; }
		}
		// some web meshes have normals pointing inwards (the web shader turns them to the camera); Godot's shadow bias follows the normal,
		// so turn every normal to the side its triangle faces (Godot: clockwise = front, normal = (b - a) × (c - a) reversed)
		for (int t = 0; t + 2 < n; t += 3)
		{
			var fn = (v[t + 2] - v[t]).Cross(v[t + 1] - v[t]);
			if (fn.LengthSquared() < 1e-12f) continue;
			for (int q = t; q < t + 3; q++) if (nr[q].Dot(fn) < 0) nr[q] = -nr[q];
		}
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nr; arr[(int)Mesh.ArrayType.Custom0] = c0;
		var fmt = (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
		if (kit) { arr[(int)Mesh.ArrayType.TexUV] = uv; arr[(int)Mesh.ArrayType.Custom1] = c1; fmt |= (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift); }
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, fmt); m.SurfaceSetMaterial(0, mat);
		return m;
	}

	// the web version's sampleH: heights at cell centres, bilinear
	public float Height(float x, float z)
	{
		float fx = Math.Clamp(x / cs - 0.5f, 0, N - 1.001f), fz = Math.Clamp(z / cs - 0.5f, 0, N - 1.001f);
		int i = (int)fx, j = (int)fz; float u = fx - i, w = fz - j; int k = j * N + i;
		return H[k] * (1 - u) * (1 - w) + H[k + 1] * u * (1 - w) + H[k + N] * (1 - u) * w + H[k + N + 1] * u * w;
	}

	Color Ground(float y, Vector3 n, float x, float z)
	{
		float wl = WaterNear(x, z);
		// sRGB, picked from the web version's pictures of the same places; rock where the slope passes the web version's rock slope (uLook.y = 1 - cos)
		var grass = new Color(0.45f, 0.66f, 0.22f); var rock = new Color(0.76f, 0.66f, 0.54f); var sand = new Color(0.86f, 0.79f, 0.60f); var snow = new Color(0.93f, 0.94f, 0.96f);
		var c = grass.Lerp(new Color(0.55f, 0.66f, 0.28f), Math.Clamp((y - 60) / 200f, 0, 1));
		c = c.Lerp(rock, Math.Clamp((0.84f - n.Y) * 8f, 0, 1));
		if (!float.IsNaN(wl)) c = c.Lerp(sand, Math.Clamp(1 - (y - wl) / 2.5f, 0, 1));
		return c.Lerp(snow, Math.Clamp((y - 420) / 60f, 0, 1) * Math.Clamp((n.Y - 0.7f) * 4, 0, 1));
	}

	float WaterNear(float x, float z)
	{
		int i = Math.Clamp((int)(x / cs), 0, N - 1), j = Math.Clamp((int)(z / cs), 0, N - 1);
		for (int dj = -2; dj <= 2; dj++) for (int di = -2; di <= 2; di++)
		{
			int a = Math.Clamp(i + di, 0, N - 1), b = Math.Clamp(j + dj, 0, N - 1); float l = Wl[b * N + a];
			if (!float.IsNaN(l)) return l;
		}
		return float.NaN;
	}

	// 256 m chunks at 32/16/8/4 quads a side; switched by distance like the web version's chunkLod (its distances are to the chunk's
	// nearest point, Godot's to the chunk's centre: half a chunk's diagonal added)
	void BuildTerrain(JsonElement w)
	{
		float cw = w.GetProperty("chunkW").GetSingle(), lod = w.GetProperty("terrainLod").GetSingle(), half = cw * 0.7071f;
		int baseQ = w.GetProperty("gridBase").GetInt32(), nc = (int)Math.Round(N * cs / cw);
		float[] edge = { 0, lod + half, lod * 2.2f + half, lod * 5 + half, 1e9f };
		var root = new Node3D { Name = "Terrain" }; AddChild(root);
		for (int cz = 0; cz < nc; cz++) for (int cx = 0; cx < nc; cx++)
			for (int l = 0; l < 4; l++)
			{
				int q = Math.Max(2, baseQ >> l); float st = cw / q, x0 = cx * cw, z0 = cz * cw;
				var v = new Vector3[(q + 1) * (q + 1)]; var nr = new Vector3[v.Length]; var col = new Color[v.Length];
				for (int j = 0; j <= q; j++) for (int i = 0; i <= q; i++)
				{
					float x = x0 + i * st, z = z0 + j * st, y = Height(x, z);
					var n = new Vector3(Height(x - 4, z) - Height(x + 4, z), 8, Height(x, z - 4) - Height(x, z + 4)).Normalized();
					int k = j * (q + 1) + i; v[k] = new Vector3(x - x0 - cw / 2, y, z - z0 - cw / 2); nr[k] = n; col[k] = Ground(y, n, x, z);
				}
				var idx = new int[q * q * 6]; int o = 0;
				for (int j = 0; j < q; j++) for (int i = 0; i < q; i++)
				{
					int a = j * (q + 1) + i, b = a + 1, c = a + q + 1, d = c + 1;
					idx[o++] = a; idx[o++] = b; idx[o++] = c; idx[o++] = b; idx[o++] = d; idx[o++] = c;
				}
				var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
				arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nr; arr[(int)Mesh.ArrayType.Color] = col; arr[(int)Mesh.ArrayType.Index] = idx;
				var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); m.SurfaceSetMaterial(0, matTerrain);
				root.AddChild(new MeshInstance3D { Mesh = m, Position = new Vector3(x0 + cw / 2, 0, z0 + cw / 2), VisibilityRangeBegin = edge[l], VisibilityRangeEnd = l == 3 ? 0 : edge[l + 1] });
			}
	}

	void BuildWater()
	{
		var v = new List<Vector3>();
		for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
		{
			float l = Wl[j * N + i]; if (float.IsNaN(l)) continue;
			float x = i * cs, z = j * cs;
			v.Add(new(x, l, z)); v.Add(new(x + cs, l, z)); v.Add(new(x, l, z + cs));
			v.Add(new(x + cs, l, z)); v.Add(new(x + cs, l, z + cs)); v.Add(new(x, l, z + cs));
		}
		if (v.Count == 0) return;
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max); arr[(int)Mesh.ArrayType.Vertex] = v.ToArray();
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); m.SurfaceSetMaterial(0, matWater);
		AddChild(new MeshInstance3D { Mesh = m, Name = "Water", CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
	}

	void BuildTrack(JsonElement w)
	{
		var d = Floats(w.GetProperty("track")); int n = d.Length / 7; if (n == 0) return;
		var v = new Vector3[n]; var nr = new Vector3[n]; var c = new Color[n];
		Color[] pal = { new(0.42f, 0.39f, 0.35f), new(0.30f, 0.22f, 0.15f), new(0.55f, 0.55f, 0.58f), new(0.36f, 0.33f, 0.30f), new(0.48f, 0.45f, 0.40f) };
		for (int i = 0; i < n; i++)
		{
			int s = (i % 3 == 1) ? i + 1 : (i % 3 == 2) ? i - 1 : i, k = s * 7;
			v[i] = new(d[k], d[k + 1], d[k + 2]); nr[i] = new(d[k + 3], d[k + 4], d[k + 5]); c[i] = pal[Math.Clamp((int)d[k + 6], 0, pal.Length - 1)];
		}
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nr; arr[(int)Mesh.ArrayType.Color] = c;
		var m = new ArrayMesh(); m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); m.SurfaceSetMaterial(0, matTrack);
		AddChild(new MeshInstance3D { Mesh = m, Name = "Track" });
	}

	void Lighting()
	{
		var s = Meta.GetProperty("sky");
		var key = V3(s.GetProperty("key")).Normalized(); var kc = C3(s.GetProperty("keyC"));
		float e = Math.Max(kc.R, Math.Max(kc.G, kc.B));
		Sun = new DirectionalLight3D { LightColor = new Color(kc.R / e, kc.G / e, kc.B / e), LightEnergy = e * 0.8f, ShadowEnabled = true };
		AddChild(Sun);
		Sun.LookAtFromPosition(Vector3.Zero, -key, Mathf.Abs(key.Y) > 0.99f ? Vector3.Forward : Vector3.Up);
		var sky = new ProceduralSkyMaterial { SkyTopColor = C3(s.GetProperty("zen")), SkyHorizonColor = C3(s.GetProperty("hor")), GroundHorizonColor = C3(s.GetProperty("hor")), GroundBottomColor = C3(s.GetProperty("gndA")) };
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky },
			AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = C3(s.GetProperty("skyA")), AmbientLightEnergy = 0.8f,
			FogEnabled = true, FogLightColor = C3(s.GetProperty("fog")), FogDensity = 0.0001f,
			GlowEnabled = true, GlowIntensity = 0.45f, TonemapMode = Godot.Environment.ToneMapper.Filmic,
		};
		Env = new WorldEnvironment { Environment = env };
		AddChild(Env);
		SetLook(false);
	}

	// the web look (one shadow map, no bounce light) or Godot's lighting (bounce light, ambient occlusion, volumetric fog, softer shadows)
	public void SetLook(bool godot)
	{
		GodotLook = godot; var env = Env.Environment;
		Sun.DirectionalShadowMode = godot ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
		Sun.DirectionalShadowMaxDistance = godot ? 1500 : 800;
		Sun.ShadowBlur = godot ? 1.5f : 1.0f;
		env.SdfgiEnabled = godot; env.SsaoEnabled = godot; env.SsilEnabled = godot; env.VolumetricFogEnabled = godot;
		if (godot) { env.VolumetricFogDensity = 0.004f; env.VolumetricFogAlbedo = env.FogLightColor; env.AmbientLightSource = Godot.Environment.AmbientSource.Sky; }
		else env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
	}

	// what the web version draws at place p, and its camera
	public void ShowPlace(int p)
	{
		if (Place == p) { SetCamera(p, 0); return; }
		placeRoot?.QueueFree();
		placeRoot = new Node3D { Name = "Place" }; AddChild(placeRoot);
		Place = p; Instances = 0; Groups = 0;
		var pl = Meta.GetProperty("places")[p];
		var kinds = new Dictionary<string, bool>();
		foreach (var m in Meta.GetProperty("meshes").EnumerateArray()) kinds[m.GetProperty("key").GetString()] = m.GetProperty("kind").GetString() == "obj";
		foreach (var d in pl.GetProperty("draws").EnumerateArray())
		{
			string key = d.GetProperty("mesh").GetString(); var inst = Floats(d.GetProperty("inst")); int n = d.GetProperty("n").GetInt32();
			float kind = d.TryGetProperty("kind", out var kd) ? kd.GetSingle() : -1;
			bool obj = kinds[key];
			var cells = new Dictionary<long, List<int>>();
			for (int i = 0; i < n; i++) { long c = (((long)Math.Floor(inst[i * 8] / 256) << 20) ^ (long)Math.Floor(inst[i * 8 + 2] / 256)) + (inst[i * 8 + 7] < 0 ? 1L << 44 : 0); if (!cells.TryGetValue(c, out var L)) cells[c] = L = new(); L.Add(i); }
			foreach (var L in cells.Values)
			{
				var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = meshes[key], UseCustomData = true, InstanceCount = L.Count };
				var buf = new float[L.Count * 16];
				for (int q = 0; q < L.Count; q++)
				{
					int i = L[q] * 8; float s = obj && inst[i + 3] > 0 ? inst[i + 3] : 1, c = MathF.Cos(inst[i + 4]), sn = MathF.Sin(inst[i + 4]);
					int b = q * 16;
					buf[b] = s * c; buf[b + 1] = 0; buf[b + 2] = -s * sn; buf[b + 3] = inst[i];
					buf[b + 4] = 0; buf[b + 5] = s; buf[b + 6] = 0; buf[b + 7] = inst[i + 1];
					buf[b + 8] = s * sn; buf[b + 9] = 0; buf[b + 10] = s * c; buf[b + 11] = inst[i + 2];
					buf[b + 12] = inst[i + 6]; buf[b + 13] = inst[i + 5]; buf[b + 14] = kind; buf[b + 15] = inst[i + 7]; // hash, tint, kind, fade
				}
				mm.Buffer = buf;
				// two detail levels of a building cross-fade (fade +f and -f, dithered): only one of them casts a shadow, or they shadow each other
				placeRoot.AddChild(new MultiMeshInstance3D { Multimesh = mm, CastShadow = inst[L[0] * 8 + 7] < 0 ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On });
				Instances += L.Count; Groups++;
			}
		}
		SetCamera(p, 0);
	}

	public void SetCamera(int p, float yaw)
	{
		var c = Meta.GetProperty("places")[p].GetProperty("cam");
		// the web camera turns round its target (Cam.yaw), so the view orbits
		var tg = V3(c.GetProperty("target")); var pos = tg + (V3(c.GetProperty("pos")) - tg).Rotated(Vector3.Up, -yaw); var fwd = V3(c.GetProperty("fwd")).Rotated(Vector3.Up, -yaw);
		Cam.Fov = c.GetProperty("fovy").GetSingle() * 180 / MathF.PI; Cam.Near = c.GetProperty("near").GetSingle(); Cam.Far = Math.Min(c.GetProperty("far").GetSingle(), 26000);
		Cam.LookAtFromPosition(pos, pos + fwd, Vector3.Up);
	}

	public JsonElement WebStats(int p) => Meta.GetProperty("places")[p].GetProperty("web");
}
