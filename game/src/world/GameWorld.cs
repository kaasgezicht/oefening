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
	public Clouds Clouds;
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
			Clouds = new Clouds(); AddChild(Clouds); Clouds.Build(T.W, 650f + 0.25f * (P.mapStyle == "peaks" ? P.bigMtnHeight : P.maxHeight), P.seed);
			PlantVegetation();
			main.Cam.Ground = (x, z) => T.Surface(x, z);
			Loaded?.Invoke();
		});
	}

	// the model and its own height in metres for each kind of plant (Veg: 0 spruce, 1 broad-leaved, 2 bush, 3 pine, 4 birch);
	// the generator gives each plant a height, so the model is scaled to it
	static readonly (string model, float height, float sway)[] Kinds =
		{ ("tree_spruce", 10.2f, 0.6f), ("tree_oak", 7.5f, 1f), ("bush", 1.4f, 0.5f), ("tree_pine", 9.7f, 0.8f), ("tree_birch", 9.0f, 1.2f) };

	void PlantVegetation()
	{
		var V = T.Veg; int n = 0;
		for (int type = 0; type < 5; type++)
		{
			var (model, height, sway) = Kinds[type]; var a = V.Trees[type];
			for (int k = 0; k + 7 < a.Count; k += 8)
			{
				float s = a[k + 3] / height, tint = a[k + 5] - 1f;
				var t = new Transform3D(new Basis(Vector3.Up, a[k + 4]).Scaled(new Vector3(s, s, s)), new Vector3(a[k], a[k + 1], a[k + 2]));
				main.Props.Add(model, t, a[k + 6], sway, tint); n++;
			}
		}
		var r = V.Rocks;   // rocks: size is about the boulder's height; squashed and turned by their own random number
		for (int k = 0; k + 7 < r.Count; k += 8)
		{
			float s = r[k + 3] / 0.9f, q = r[k + 6];
			var t = new Transform3D(new Basis(Vector3.Up, r[k + 4]).Scaled(new Vector3(s * (0.8f + 0.4f * q), s * r[k + 5], s)), new Vector3(r[k], r[k + 1], r[k + 2]));
			main.Props.Add("rock", t, q, 0f, 0f); n++;
		}
		Log.Info($"vegetation: {n} plants and rocks placed");
	}

	public override void _Process(double delta)
	{
		if (T == null) return;
		var cam = main.Cam.GlobalPosition;
		Ground.Update(cam); Water.Update(cam); main.Sky.Update(); Water.SetSky(main.Sky);
	}
}
