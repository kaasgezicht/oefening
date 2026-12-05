using Godot;
using System.Collections.Generic;

namespace Trein;

// The models built by art/build.py: game/models/<name>.glb holds <name>, <name>_lod1, <name>_lod2 (finest first).
public class Model
{
	public string Name;
	public Mesh[] Lods;
	public float Radius;   // of the bounding sphere around the origin's vertical axis, metres
	public Aabb Box;
}

public static class Models
{
	static readonly Dictionary<string, Model> cache = new();
	public static ShaderMaterial Material;

	public static Model Get(string name)
	{
		if (cache.TryGetValue(name, out var m)) return m;
		if (Material == null)
		{
			Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/model.gdshader") };
			Material.SetShaderParameter("surf", GD.Load<TextureLayered>("res://textures/surfaces.png"));   // art/textures.py
		}
		var scene = GD.Load<PackedScene>($"res://models/{name}.glb");
		if (scene == null) { Log.Error("missing model " + name); return null; }
		var root = scene.Instantiate();
		var lods = new List<(string, Mesh)>();
		Collect(root, lods);
		root.Free();
		lods.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));   // name, name_lod1, name_lod2
		m = new Model { Name = name, Lods = lods.ConvertAll(x => x.Item2).ToArray() };
		foreach (var mesh in m.Lods)
			for (int s = 0; s < mesh.GetSurfaceCount(); s++) mesh.SurfaceSetMaterial(s, Material);
		m.Box = m.Lods[0].GetAabb();
		var e = m.Box.End; var p = m.Box.Position;
		m.Radius = Mathf.Sqrt(Mathf.Max(e.X * e.X, p.X * p.X) + Mathf.Max(e.Z * e.Z, p.Z * p.Z) + Mathf.Max(e.Y * e.Y, p.Y * p.Y));
		cache[name] = m;
		return m;
	}

	static void Collect(Node n, List<(string, Mesh)> into)
	{
		if (n is MeshInstance3D mi && mi.Mesh != null) into.Add((mi.Name.ToString(), mi.Mesh));
		foreach (var c in n.GetChildren()) Collect(c, into);
	}
}
