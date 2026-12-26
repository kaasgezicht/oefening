using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace Trein;

// The web version's models (tools/export-models.js → res://webmodels/<name>.wm), loaded on first use and kept.
// Kinds: obj (trees, houses, people, boats: the web's FS_OBJ colours, shaders/web_obj.gdshader), veh (rolling stock, planes, road
// vehicles: shaders/web_veh.gdshader; glass on its own surface so solid parts stay opaque), kit (the building kit, four levels of
// detail <type>@0..3: shaders/web_kit.gdshader, the web's brick/stone/slate/timber surfaces text for text).
// Vertex layout in the shaders: CUSTOM0 = colour + material, CUSTOM1 = kit: half size, seed, aux / veh: the moving-part data; UV = kit face coordinates.
// Every shader reads INSTANCE_CUSTOM (x hash, y tint, z kind of object, w kit cross-fade), so models are drawn through MultiMesh (Place / Multi).
public static class WebModels
{
	public enum Kind { Obj, Veh, Kit }
	public sealed class Model { public string Name; public Kind Kind; public ArrayMesh Mesh; public Aabb Box; public int Tris; }
	static readonly Dictionary<string, Model> cache = new();
	static ShaderMaterial objMat, vehMat, vehGlass, kitMat;
	public static ShaderMaterial ObjMat => objMat ??= M("web_obj");
	public static ShaderMaterial VehMat => vehMat ??= M("web_veh");
	public static ShaderMaterial VehGlass => vehGlass ??= M("web_veh_glass");
	public static ShaderMaterial KitMat => kitMat ??= M("web_kit");
	static ShaderMaterial M(string s) => new() { Shader = GD.Load<Shader>($"res://shaders/{s}.gdshader") };
	public static string Dir = "res://webmodels/";

	/// the web shaders' shared inputs (the web set them per frame): uL towards the sun (or the moon at night), uSeason weights,
	/// uMisc.x night lights (windows, lamps); called by Sky3D.Apply about once a game minute
	public static void Sync(Vector3 toLight, float[] season, float night)
	{
		var sv = new Vector4(season[0], season[1], season[2], season[3]); var L = toLight.Normalized();
		foreach (var m in new[] { ObjMat, KitMat }) { m.SetShaderParameter("uL", L); m.SetShaderParameter("uSeason", sv); m.SetShaderParameter("uMisc", new Vector4(night, 0, 0, 0)); }
	}

	static string[] names;
	/// every web model there is (game/webmodels/index.json)
	public static string[] Names
	{
		get
		{
			if (names != null) return names;
			try { using var d = System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString(Dir + "index.json")); names = d.RootElement.EnumerateArray().Select(e => e.GetProperty("name").GetString()).ToArray(); }
			catch (Exception e) { Log.Error("model index: " + e.Message); names = Array.Empty<string>(); }
			return names;
		}
	}
	public static bool Has(string name) => Godot.FileAccess.FileExists(PathOf(name));
	/// the game's own rolling stock (art/trains.py → res://trains, in the same format, with levels @1..@3) goes before the web version's
	static string PathOf(string name) { string f = FileOf(name), own = "res://trains/" + f; return Godot.FileAccess.FileExists(own) ? own : Dir + f; }
	// same rule as tools/export-models.js: other characters → '_', an uppercase letter → '+' + lowercase (case-safe on macOS disks)
	public static string FileOf(string name) {
		var sb = new System.Text.StringBuilder(name.Length + 8);
		foreach (char ch in name) {
			if (ch >= 'A' && ch <= 'Z') sb.Append('+').Append(char.ToLowerInvariant(ch));
			else sb.Append(char.IsAsciiLetterOrDigit(ch) || ch == '_' || ch == '@' || ch == '.' || ch == '-' ? ch : '_');
		}
		return sb.Append(".wm").ToString();
	}

	/// the model, or null when it was not exported (run tools/export-models.js)
	public static Model Get(string name)
	{
		if (cache.TryGetValue(name, out var m)) return m;
		double t0 = Time.GetTicksUsec() / 1000.0; bool ahead = coming.Remove(name, out var c); m = ahead ? c.Value : Load(name); double ms = Time.GetTicksUsec() / 1000.0 - t0;   // (on its way: waited for)
		if (ms > 1) { LateMs += ms; Late.Add((name, ms)); }
		cache[name] = m; return m;
	}
	/// models that kept the main thread waiting: which and how long (ms), since the last Clear
	public static readonly List<(string name, double ms)> Late = new(); public static double LateMs;

	// ---- read ahead: the first house, train or farm in view read its model from disk in the middle of a frame (a village's five kinds of
	// houses: most of a second). A thread of its own reads them one after another while the world is made; Get waits for one that is not there yet
	static readonly Dictionary<string, Lazy<Model>> coming = new();
	static readonly System.Collections.Concurrent.BlockingCollection<Action> line = new(); static Thread reader;
	/// something to be read on the reader's thread, after what was asked before
	public static void Read(Action a)
	{
		if (leaving) return; if (Jobs.Alone) { Jobs.Later(a); return; }
		if (reader == null) { reader = new Thread(() => { foreach (var q in line.GetConsumingEnumerable()) if (!leaving) try { q(); } catch (Exception e) { Log.Error("model reader: " + e); } }) { IsBackground = true, Name = "models", Priority = ThreadPriority.BelowNormal }; reader.Start(); }
		line.Add(a);
	}
	static volatile bool leaving; static readonly int home = Thread.CurrentThread.ManagedThreadId; public static int Elsewhere;   // models made off the main thread where that is not allowed (self-test)
	/// the game closes: not in the middle of a model (Godot takes the renderer down)
	public static void Leave() { leaving = true; line.CompleteAdding(); reader?.Join(500); reader = null; }
	public static int Coming => coming.Count; public static int Reading => coming.Values.Count(l => !l.IsValueCreated);   // asked for and not used yet; not read yet
	/// starts reading these; returns what is not there yet, in the same order (Value waits, or reads it at once: any thread)
	public static List<Lazy<Model>> Ahead(IEnumerable<string> names)
	{
		var todo = new List<Lazy<Model>>();
		_ = (ObjMat, VehMat, VehGlass, KitMat);   // made here: the reader only looks at them
		foreach (var n in names)
		{
			if (cache.ContainsKey(n)) continue; if (!coming.TryGetValue(n, out var l)) { l = new Lazy<Model>(() => Load(n)); coming[n] = l; Read(() => _ = l.Value); }
			todo.Add(l);
		}
		return todo;
	}
	/// the four levels of kit buildings
	public static IEnumerable<string> Levels(params string[] kits) => kits.SelectMany(k => Enumerable.Range(0, 4).Select(l => k + "@" + l)).Where(Has);

	static Model Load(string name)
	{
		Model m = null;
		try { var bytes = Godot.FileAccess.GetFileAsBytes(PathOf(name)); if (bytes != null && bytes.Length > 0) m = Decode(name, bytes); }
		catch (Exception e) { Log.Warn($"web model {name}: {e.Message}"); }
		if (m == null) Log.Warn($"web model {name}: missing");
		return m;
	}

	static Model Decode(string name, byte[] gz)
	{
		using var z = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress); using var ms = new MemoryStream(); z.CopyTo(ms);
		var b = ms.ToArray();
		if (b.Length < 16 || b[0] != 'T' || b[1] != 'R' || b[2] != 'W' || b[3] != 'M') throw new Exception("not a TRWM file");
		var kind = (Kind)b[4]; int S = BitConverter.ToUInt16(b, 6), nv = (int)BitConverter.ToUInt32(b, 8), ni = (int)BitConverter.ToUInt32(b, 12);
		var v = new Vector3[nv]; var nr = new Vector3[nv]; var c0 = new float[nv * 4]; float[] c1 = kind != Kind.Obj ? new float[nv * 4] : null; var uv = kind == Kind.Kit ? new Vector2[nv] : null;
		var mat = new byte[nv]; var box = new Aabb();
		for (int i = 0; i < nv; i++)
		{
			int o = 16 + i * S;
			v[i] = new Vector3(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8));
			var n = new Vector3((sbyte)b[o + 12], (sbyte)b[o + 13], (sbyte)b[o + 14]) / 127f; nr[i] = n.LengthSquared() < 1e-4f ? Vector3.Up : n.Normalized();
			mat[i] = b[o + 15];
			c0[i * 4] = b[o + 16] / 127.5f; c0[i * 4 + 1] = b[o + 17] / 127.5f; c0[i * 4 + 2] = b[o + 18] / 127.5f; c0[i * 4 + 3] = b[o + 15];
			if (kind == Kind.Veh) for (int j = 0; j < 4; j++) c1[i * 4 + j] = BitConverter.ToSingle(b, o + 20 + j * 4);
			if (kind == Kind.Kit)
			{
				uv[i] = new Vector2(BitConverter.ToInt16(b, o + 20) / 32767f, BitConverter.ToInt16(b, o + 22) / 32767f);
				c1[i * 4] = BitConverter.ToUInt16(b, o + 24) / 4096f; c1[i * 4 + 1] = BitConverter.ToUInt16(b, o + 26) / 4096f; c1[i * 4 + 2] = b[o + 28] / 255f; c1[i * 4 + 3] = b[o + 29] / 255f;
			}
			if (i == 0) box = new Aabb(v[0], Vector3.Zero); else box = box.Expand(v[i]);
		}
		int io = 16 + nv * S; var all = new int[ni];
		// the web's front faces turn counter-clockwise, Godot's clockwise: swap two corners of every triangle
		for (int t = 0; t + 2 < ni; t += 3) { all[t] = (int)BitConverter.ToUInt32(b, io + t * 4); all[t + 1] = (int)BitConverter.ToUInt32(b, io + (t + 2) * 4); all[t + 2] = (int)BitConverter.ToUInt32(b, io + (t + 1) * 4); }
		if (Jobs.Alone && Thread.CurrentThread.ManagedThreadId != home) Interlocked.Increment(ref Elsewhere); var mesh = new ArrayMesh();
		var fmt = (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift);
		if (c1 != null) fmt |= (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift);
		void Surface(int[] idx, Material m)
		{
			if (idx.Length == 0) return;
			var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
			arr[(int)Mesh.ArrayType.Vertex] = v; arr[(int)Mesh.ArrayType.Normal] = nr; arr[(int)Mesh.ArrayType.Custom0] = c0; arr[(int)Mesh.ArrayType.Index] = idx;
			if (c1 != null) arr[(int)Mesh.ArrayType.Custom1] = c1;
			if (uv != null) arr[(int)Mesh.ArrayType.TexUV] = uv;
			// (a node that shows a crowd of it: Detail.Whole)
			if (idx.Length > 1800 && !(kind == Kind.Veh && name.Contains('@'))) Detail.AddSurface(mesh, arr, v, idx, fmt, name + (mesh.GetSurfaceCount() > 0 ? "_glass" : "")); else mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, fmt);
			mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, m);
		}
		if (kind == Kind.Veh)
		{
			// glass (2), the propeller disc (12) and cabin glass (13) are see-through: their own surface, drawn after the solid parts
			var solid = new List<int>(ni); var glass = new List<int>();
			for (int t = 0; t + 2 < ni; t += 3) { int m = mat[all[t]]; var l = m == 2 || m == 12 || m == 13 ? glass : solid; l.Add(all[t]); l.Add(all[t + 1]); l.Add(all[t + 2]); }
			Surface(solid.ToArray(), VehMat); Surface(glass.ToArray(), VehGlass);
		}
		else Surface(all, kind == Kind.Kit ? KitMat : ObjMat);
		return new Model { Name = name, Kind = kind, Mesh = mesh, Box = box, Tris = ni / 3 };
	}

	/// one instance of a model as a node (a MultiMesh of one: the shaders read INSTANCE_CUSTOM). custom: x hash, y tint, z kind of object (obj shader)
	public static MultiMeshInstance3D Place(string name, Transform3D at, Color custom = default, bool moves = false)
	{
		var m = Get(name); if (m == null) return null;
		var mm = Multi(m.Mesh, new[] { at }, new[] { custom }); var mi = new MultiMeshInstance3D { Multimesh = mm, Name = name, CustomAabb = at * m.Box };
		return m.Tris <= 600 ? mi : Detail.Follow(mi, at * m.Box, moves);
	}

	public static MultiMesh Multi(Mesh mesh, IList<Transform3D> at, IList<Color> custom = null)
	{
		var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = at.Count };
		for (int i = 0; i < at.Count; i++) { mm.SetInstanceTransform(i, at[i]); mm.SetInstanceCustomData(i, custom != null && i < custom.Count ? custom[i] : new Color(0.5f, 0.5f, 0, 0)); }
		return mm;
	}

	static float houseDetail = 1;
	/// the distances at which buildings lose detail (Settings → Speed), also of those that stand already
	public static void SetHouseDetail(SceneTree tree, float k)
	{
		k = Math.Clamp(k, 0.3f, 1.5f); houseDetail = k;
		foreach (var root in tree.GetNodesInGroup("kit"))
		{
			if ((float)root.GetMeta("detail", 1f) == k) continue; root.SetMeta("detail", k);
			foreach (var c in root.GetChildren()) if (c is MultiMeshInstance3D g && g.HasMeta("range")) Range(g, (Vector2)g.GetMeta("range"));
		}
	}
	static MultiMeshInstance3D Range(MultiMeshInstance3D g, Vector2 full)
	{
		g.SetMeta("range", full); bool shade = g.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly; g.VisibilityRangeBegin = full.X * houseDetail; g.VisibilityRangeEnd = full.Y * houseDetail;
		if (!shade) { g.VisibilityRangeBeginMargin = full.X * houseDetail * 0.1f; g.VisibilityRangeEndMargin = full.Y * houseDetail * 0.1f; } return g;
	}
	/// a kit building with its four levels of detail, switched by distance like the web version (size on screen 150/93/29 px at
	/// the web's pixel scale, the radius clamped to 8–16 m), with Godot's dithered fade between levels
	public static Node3D Building(string type, Transform3D at, float hash = 0.5f, float pxScale = 1150f)
	{
		var root = new Node3D { Name = type, Transform = at };
		var m0 = Get(type + "@0"); if (m0 == null) return root;
		float r = Math.Clamp(m0.Box.Size.Length() / 2, 8, 16); float[] TH = { 150, 93, 29 }; root.AddToGroup("kit"); root.SetMeta("detail", houseDetail);
		float prev = 0, first = 0, near = 0;
		for (int l = 0; l < 4; l++)
		{
			var m = Get(type + "@" + l); if (m == null) continue;
			float end = l < 3 ? r * pxScale / TH[l] : 0;
			var mi = new MultiMeshInstance3D { Multimesh = Multi(m.Mesh, new[] { Transform3D.Identity }, new[] { new Color(hash, 0.5f, 0, 0) }), Name = "lod" + l, CustomAabb = m.Box,
				VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self };
			if (l < 2) mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
			root.AddChild(Detail.Follow(Range(mi, new Vector2(prev, end)), m.Box, part: 0.4f)); if (l == 0) first = end; prev = end; if (l == 1) near = end;   // (four levels of its own; between them an automatic one, off by less than half a pixel: with a whole one the flowers in the garden go)
		}
		// shadows on their own: from level 1 while the picture shows level 0 (as the web does), from level 2 while it shows level 1 (13k triangles for 62k)
		foreach (var (sl, from, to) in new[] { (1, 0f, first), (2, first, near) })
			if (Get(type + "@" + sl) is { } ms) root.AddChild(Detail.Follow(Range(new MultiMeshInstance3D { Multimesh = Multi(ms.Mesh, new[] { Transform3D.Identity }), CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly, Name = "shadow" + sl, CustomAabb = ms.Box }, new Vector2(from, to)), ms.Box, off: 0.2f));
		return root;
	}
}
