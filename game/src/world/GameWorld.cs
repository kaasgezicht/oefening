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
	public TrackNet Net = new();
	public TrackView Rails;
	public StationView StationsView;
	public SignalView SignalsView;
	public Trains Trains; public TrainView TrainsView; public Money Money = new();
	readonly Main main;
	public bool Ready => T != null;
	public bool UseCache = true;   // the world kept on disk (WorldCache); off for the menu's island and the checks
	public event Action Loaded;

	public GameWorld(Main m) { main = m; }

	public void Generate(WorldParams p, Action<float, string> progress)
	{
		P = p;
		Jobs.Run(() =>
		{
			var c = UseCache ? WorldCache.Read(p) : null;
			if (c != null) { progress?.Invoke(0.95f, "Reading the world"); return c; }
			var g = WorldGen.Generate(p, (f, l) => progress?.Invoke(f, l));
			if (UseCache) { var h = (float[])g.H0.Clone(); Jobs.Run(() => WorldCache.Write(p, g, h)); }
			return g;
		}, t =>
		{
			T = t;
			Log.Info("world: " + string.Join(", ", T.Stats.Select(kv => $"{kv.Key} {kv.Value:0}")));
			Ground = new TerrainView(); AddChild(Ground); Ground.Build(T, P); Log.Info($"ground built ({T.N}² cells)");
			Water = new WaterView(); AddChild(Water); Water.Build(T, P); Log.Info("water built");
			Clouds = new Clouds(); AddChild(Clouds); Clouds.Build(T.W, 650f + 0.25f * (P.mapStyle == "peaks" ? P.bigMtnHeight : P.maxHeight), P.seed); Log.Info("clouds built");
			PlantVegetation(); Log.Info($"plants placed ({main.Props.Count} props)");
			TrackGeo.T = T;
			Net.Changed += () =>
			{
				var r = Net.Carve(T); Ground.Refresh(r);
				// clear trees, bushes and rocks off the bed and its slopes (and out of tunnel mouths)
				int N = T.N;
				main.Props.RemoveWhere(new Rect2(r.Position.X * T.cs, r.Position.Y * T.cs, (r.Size.X + 1) * T.cs, (r.Size.Y + 1) * T.cs), p =>
				{
					int i = Math.Clamp((int)(p.X / T.cs), 0, N - 1), j = Math.Clamp((int)(p.Z / T.cs), 0, N - 1), k = j * N + i;
					return T.TrackMask[k] > 20 || T.Hole[k] > 0;
				});
			};
			Rails = new TrackView(); AddChild(Rails); Rails.Init(Net); StationsView = new StationView(); AddChild(StationsView); StationsView.Init(Net); SignalsView = new SignalView(); AddChild(SignalsView); SignalsView.Init(Net); Log.Info("track view ready");
			Trains = new Trains(Net); TrainsView = new TrainView(); AddChild(TrainsView); TrainsView.Init(main, Trains, SignalsView);
			Net.Changed += Trains.TrackChanged; Trains.Say += main.Toast; Trains.Money = Money; Net.PointsChanged += SignalsView.Sync;
			main.Cam.Ground = (x, z) => T.Surface(x, z);
			Loaded?.Invoke(); Log.Info("world loaded");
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

	/// lays a demo line (checks and screenshots): from near (x, z) towards (tx, tz), a curve then a straight, following the ground
	/// within a 2.5 % grade, with bridges and tunnels where the ground is too far below or above
	public bool DemoLine(float x, float z, float tx, float tz)
	{
		float h0 = MathF.Atan2(tz - z, tx - x) + 0.6f;
		var pieces = TrackGeo.CurveStraight(x, z, h0, tx, tz, 300);
		if (pieces == null) { Log.Warn("demo line: no route"); return false; }
		float y0 = TrackGeo.Ground0(x, z) + TrackGeo.FormationDrop + 1;
		if (!TrackGeo.ProfileFollow(pieces, y0, null, 0.025f, null)) { Log.Warn("demo line: profile failed"); return false; }
		var st = TrackGeo.Classify(pieces);
		Net.AddPieces(null, pieces);
		Log.Info($"demo line: {pieces.Sum(p => p.L):0} m, bridges {st.Bridge:0} m, tunnels {st.Tunnel:0} m, max cut {st.MaxCut:0.0} m, fill {st.MaxFill:0.0} m");
		return true;
	}

	public override void _Process(double delta)
	{
		if (T == null) return;
		var cam = main.Cam.GlobalPosition;
		Ground.Update(cam); Water.Update(cam); main.Sky.Update(); Water.SetSky(main.Sky);
	}
}
