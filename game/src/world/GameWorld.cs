using Godot;
using System;
using System.Linq;

namespace Trein;

// One world on screen: generates it on a worker thread, then builds the ground, the water and the vegetation.
public partial class GameWorld : Node3D
{
	public Terrain T;
	public WorldParams P;
	public TerrainView Ground;
	public WaterView Water;
	readonly Main main;
	public bool Ready => T != null;
	public event Action Loaded;

	public GameWorld(Main m) { main = m; }

	public void Generate(WorldParams p, Action<float, string> progress)
	{
		P = p;
		Jobs.Run(() => WorldGen.Generate(p, (f, l) => progress?.Invoke(f, l)), t =>
		{
			T = t;
			Log.Info("world: " + string.Join(", ", T.Stats.Select(kv => $"{kv.Key} {kv.Value:0}")));
			Ground = new TerrainView(); AddChild(Ground); Ground.Build(T, P);
			Water = new WaterView(); AddChild(Water); Water.Build(T, P);
			PlantVegetation();
			main.Cam.Ground = (x, z) => T.Surface(x, z);
			Loaded?.Invoke();
		});
	}

	void PlantVegetation()
	{
		var V = T.Veg; int n = 0;
		for (int type = 0; type < 5; type++)
		{
			if (type == Veg.Bush) continue;   // bushes and conifers get their own models next
			var a = V.Trees[type];
			for (int k = 0; k + 7 < a.Count; k += 8)
			{
				float s = a[k + 3] / 7.5f;
				var t = new Transform3D(new Basis(Vector3.Up, a[k + 4]).Scaled(new Vector3(s, s * (type == Veg.Birch ? 1.15f : 1f), s)), new Vector3(a[k], a[k + 1], a[k + 2]));
				main.Props.Add("tree_oak", t, a[k + 6], 1f); n++;
			}
		}
		Log.Info($"vegetation: {n} trees placed");
	}

	public override void _Process(double delta)
	{
		if (T == null) return;
		var cam = main.Cam.GlobalPosition;
		Ground.Update(cam); Water.Update(cam);
	}
}
