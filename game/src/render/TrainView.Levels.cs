using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Our own rolling stock (art/trains.py) comes in four levels: whole, without what is smaller than 4 cm, without what is smaller than 15 cm, the outline.
// A vehicle takes the next one when what it leaves out is about a drawn pixel. Close by every vehicle is a node of its own, with a shadow from level 2; far
// off all vehicles of one model are drawn together, in one call however many trains there are. The web version's models (no levels) stay as they were.
public partial class TrainView
{
	/// metres a drawn pixel covers from which level 1, 2 and 3 are good enough
	static readonly float[] From = { 0.06f, 0.18f, 0.55f };
	/// (pictures: one level for all; the distance at which level l + 1 begins)
	public static int Only = -1; public static float Border(int l) => From[l] / Detail.PixelOff;
	/// the level for something `near` metres away; it keeps the one it has until it is well past the border
	public static int LevelAt(float near, int now) { if (Only >= 0) return Only; float px = MathF.Max(near, 0.5f) * Detail.PixelOff; int l = 0; while (l < 3 && px > From[l] * (now > l ? 0.93f : 1.0f)) l++; return l; }

	readonly Dictionary<string, WebModels.Model[]> levels = new();
	/// the four levels of a model, or null when it has only one
	public WebModels.Model[] LevelsOf(string model)
	{
		if (levels.TryGetValue(model, out var l)) return l;
		return levels[model] = WebModels.Has(model + "@3") ? new[] { model, model + "@1", model + "@2", model + "@3" }.Select(WebModels.Get).ToArray() : null;
	}
	MultiMeshInstance3D DarkOf(string model, MultiMeshInstance3D mi)
	{
		if (mi == null || LevelsOf(model) is not { } l) return null; mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		var n = new MultiMeshInstance3D { Multimesh = WebModels.Multi(l[2].Mesh, new[] { Transform3D.Identity }), Name = model + "_shadow", CustomAabb = l[2].Box, CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly }; AddChild(n); return n;
	}

	// ---- far off: one MultiMesh per model and level
	sealed class Crowd { public MultiMeshInstance3D N; public List<float> New = new(); public float[] Had = Array.Empty<float>(); public Aabb Box; public bool Any; }
	readonly Dictionary<(string, int), Crowd> far = new(); Vector3 eye;
	/// vehicles drawn together now, and in how many groups
	public (int vehicles, int groups) Far => (far.Values.Sum(c => c.New.Count / 16), far.Values.Count(c => c.New.Count > 0));
	public int LevelOf(Train tr, int i) => shown.TryGetValue(tr, out var s) && LevelsOf(s.Names[i]) != null ? s.Lv[i] : -1;
	void FarStart() { eye = GetViewport().GetCamera3D()?.GlobalPosition + Origin.Shift ?? Vector3.Zero; foreach (var c in far.Values) { c.New.Clear(); c.Any = false; } }
	/// the vehicle's level for this frame; true: it is drawn with the far ones (its own node sleeps). The train under the pointer keeps its own nodes, for its shine
	bool Level(Shown s, int i, Transform3D x, Color col)
	{
		if (LevelsOf(s.Names[i]) is not { } lv) return false;
		int l = LevelAt(x.Origin.DistanceTo(eye) - 8, s.Lv[i]); bool own = l < 2 || s.T == lit; var mi = s.Cars[i];
		if (l != s.Lv[i]) { s.Lv[i] = l; s.Mm[i].Mesh = lv[l].Mesh; }
		if (mi.Visible != own) { mi.Visible = own; if (s.Dark[i] != null) s.Dark[i].Visible = own; if (own) { mi.Transform = x; if (s.Dark[i] != null) s.Dark[i].Transform = x; s.C[i] = new Color(-1, 0, 0, 0); } }
		if (own) return false;
		if (!far.TryGetValue((s.Names[i], l), out var c))
		{
			var n = new MultiMeshInstance3D { Name = $"{s.Names[i]}_far{l}", Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = lv[l].Mesh } };
			AddChild(Detail.Whole(n)); far[(s.Names[i], l)] = c = new Crowd { N = n };
		}
		var o = x.Origin - Origin.Shift; var b = x.Basis;   // (from the floating origin: whole metres would shiver far out in a big world)
		c.New.AddRange(new[] { b.X.X, b.Y.X, b.Z.X, o.X, b.X.Y, b.Y.Y, b.Z.Y, o.Y, b.X.Z, b.Y.Z, b.Z.Z, o.Z, col.R, col.G, col.B, col.A });
		var bx = new Aabb(o - Vector3.One * 9, Vector3.One * 18); c.Box = c.Any ? c.Box.Merge(bx) : bx; c.Any = true; return true;
	}
	void FarEnd()
	{
		foreach (var c in far.Values)
		{
			c.N.Visible = c.Any; if (!c.Any) continue; c.N.GlobalPosition = Vector3.Zero;
			if (c.New.Count == c.Had.Length && System.Runtime.InteropServices.CollectionsMarshal.AsSpan(c.New).SequenceEqual(c.Had)) continue;
			c.Had = c.New.ToArray(); if (c.N.Multimesh.InstanceCount != c.Had.Length / 16) c.N.Multimesh.InstanceCount = c.Had.Length / 16; c.N.Multimesh.Buffer = c.Had; c.N.CustomAabb = c.Box;
		}
	}
}
