using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// One world on screen: generates it on a worker thread, then builds the ground, the water and the vegetation.
public partial class GameWorld : Node3D
{
	public Terrain T;
	public WorldParams P;
	/// the tide goes on (real seconds while the clock runs): the water, the wet sand
	public void StepTide(float dt) { if (Coast?.On != true) return; bool was = Coast.TideOn; Coast.StepTide(Settings.D.Tides, main.Clock.ShownTime, dt);
		if (Coast.TideOn && !was) main.Props.RemoveWhere(new Rect2(0, 0, T.W, T.W), q => q.Y < TideTop, n => !n.StartsWith("rock"));   // no trees or bushes where high water comes (rocks may stand in it)
		Ground.SetTide(Coast.Tide, Coast.TideAmp * Coast.TideMix); }
	public TerrainView Ground;
	public WaterView Water; public UnderView UnderView; public MistView Mist; public static MistView MistNow; public MotorSound Motors;
	public Clouds Clouds;
	public TrackNet Net = new();
	public TrackView Rails;
	public StationView StationsView; public PayView Pays; public WayView Ways; public Alerts Alerts = new(); Goals goals; public Goals Goals => goals ??= new Goals(this);
	public SignalView SignalsView; public Crossings Crossings; public CrossingView CrossingsView;
	public Trains Trains; public TrainView TrainsView; public Money Money = new();
	readonly Main main;
	public bool Ready => T != null;
	public bool UseCache = true, WithVillages = true;
	public Workshop Shop; public Monsters Monsters; public DressView Dress; public Charts Charts; public Contracts Contracts; public MonsterView MonsterView; public FishMonsterView FishBeasts; public Museum Museum; public MuseumView MuseumView; public Villages Villages = new(); public VillageView VillagesView; public People People; public PeopleView PeopleView; public Weather Weather; public WeatherView WeatherView; public GrassView Grass; public Wildlife Wild; public WildView WildView; public Coast Coast; public CoastView CoastView; public Fishing Fishing; public Plane Plane; public PlaneView PlaneView; public Air Air; public AirView AirView; public Sub Sub; public SubView SubView; public Dive Dive; public DiveView DiveView; public PingView PingView; public SubFx SubFx; public bool AtHelm => Plane?.On == true || Fishing?.Drv != null || Sub?.On == true; public Rescue Rescue; public RescueView RescueView; public Fires Fires; public FireView FireView; public Ledger Ledger = new(); public Store Store = new(); public SonarView SonarView; public Farms Farms; public FarmView FarmView;   // the world kept on disk (WorldCache); off for the menu's island and the checks
	public event Action Loaded;

	public GameWorld(Main m) { main = m; }

	/// the models the first village, train and farm need, read while the world is made (WebModels.Ahead), in the order they are likely to be seen
	public static IEnumerable<string> HouseModels() => WebModels.Levels(Villages.Defs.Select(d => d.Kit).Distinct().ToArray()).Concat(new[] { "lamp", "site0", "site1", "site2" });
	static IEnumerable<string> LaterModels() => WebModels.Levels("fishBoatA", "fishBoatB", "fishBoatC", "wreckSail", "wreckSteam", "loco01", "tender01", "loco", "tender", "coachRed", "coachGreen", "coachRoyal", "hopper", "wagon1", "wagon2", "wagon3").Append("lighthouse").Concat(new[] { "loco", "tender", "loco01", "tender01", "coachRed", "coachGreen", "coachRoyal", "hopper", "wagon1", "wagon2", "wagon3" })
		.Concat(WebModels.Levels("farmHouse", "farmBarn", "farmShed", "farmYard", "grainTower", "grainArm", "sawmillA", "sawmillB")).Concat(new[] { "logRow0", "logRow1", "logRow2" })
		.Concat(WebModels.Names.Where(n => n.StartsWith("pp_") || n.StartsWith("wild_") || n.StartsWith("plane_") || n.StartsWith("heli_") || n.StartsWith("cl415_") || n.StartsWith("beaver_")));

	public void Generate(WorldParams p, Action<float, string> progress)
	{
		Models.Ahead("signal", "station", "stationT", "plat0", "plat1", "plat2", "plat3", "plat4", "plat5", "platEa", "platEb", "footbr", "footbrB", "shelter");
		P = p; var homes = WebModels.Ahead(HouseModels()); WebModels.Ahead(LaterModels());
		Jobs.Run(() =>
		{
			var g = UseCache ? WorldCache.Read(p) : null;
			if (g != null) progress?.Invoke(0.95f, "Reading the world");
			else
			{
				g = WorldGen.Generate(p, (f, l) => progress?.Invoke(f, l));
				if (UseCache) { var h = (float[])g.H.Clone(); var g2 = g; Jobs.Run(() => WorldCache.Write(p, g2, h)); }
			}
			if (UseCache && g.Land != null) g.Land.Dir = WorldCache.UseLand(p);
			// the villages: laid out on the generated land (the same every time for the same world), plots levelled
			if (WithVillages) { progress?.Invoke(0.97f, "Laying out the villages"); var t0 = Time.GetTicksMsec(); Villages.Generate(g, p); Log.Info($"villages laid out in {Time.GetTicksMsec() - t0} ms"); }
			if (WithVillages && !Jobs.Alone && homes.Exists(l => !l.IsValueCreated)) { progress?.Invoke(0.98f, "Building the houses"); var t0 = Time.GetTicksMsec(); Jobs.For(homes.Count, i => { _ = homes[i].Value; }); Log.Info($"house models read in {Time.GetTicksMsec() - t0} ms"); }
			return g;
		}, t =>
		{
			T = t; Terrain.Planning = true;
			Log.Info("world: " + string.Join(", ", T.Stats.Select(kv => $"{kv.Key} {kv.Value:0}")));
			Ground = new TerrainView(); AddChild(Ground); Ground.Build(T, P); Log.Info($"ground built ({T.N}² cells)");
			Water = new WaterView(); AddChild(Water); Water.Build(T, P); Ground.Changed = Water.GroundMoved; Ground.Changed += _ => { FarmView?.GroundMoved(); Dress?.GroundMoved(); }; Log.Info("water built");
			Clouds = new Clouds { SunDir = () => main.Sky.SunState().sun, Flying = () => Plane?.On == true }; AddChild(Clouds); Clouds.Land = (x, z) => T.SampleH(x, z); Clouds.SeaY = T.Sea ?? 0; Net.Changed += () => Clouds.LandAgain();
			Clouds.Air = () => { var w = Weather; if (w == null) return (0, 0); var e = w.Eff(); float h = main.Clock.ShownTime, dawn = Mathf.SmoothStep(3.5f, 5.5f, h) * (1 - Mathf.SmoothStep(8, 10.5f, h)); return (w.Cur.Low * (1 - 0.8f * Math.Min(1, w.Cur.Mist)), Math.Clamp(Math.Max(dawn * (0.75f + Math.Min(0.25f, w.Cur.Low)), w.Wet * 0.75f * (1 - Math.Min(1, e.rain * 1.6f))) * (1 - 0.35f * Math.Min(1, e.wind)), 0, 1)); };
			Clouds.Clear = () => { bool b = main.Builder?.Active == true; return (main.Cam.Target, b ? Math.Max(700, main.Cam.Dist * 1.5f) : Math.Clamp(main.Cam.Dist * 1.3f, 150, 450), b ? 0.06f : 0.16f); };
			Clouds.Build(T.W, Math.Max(1300f, 900f + 0.5f * (P.mapStyle == "peaks" ? P.bigMtnHeight : P.maxHeight)), P.seed);   // cumulus base 1.3–1.8 km: over the peaks, and the map view stays clear Log.Info("clouds built");
			Veg = new Vegetation(T, P); main.Props.Kinds = PlantModels; main.Props.Source = PlantsOf; main.Props.Cleared += r => Veg.ForgetIn(r);   // plants per tile, made as the camera comes near
			TrackGeo.T = T; Net.Settle = () => { if (Trains != null) Money.Check(Net, Trains); }; Net.Undone = (c, st) => Money.Undone(Net, c, st);
			void Works()
			{
				var r = Net.Carve(T); Ground.Openings(Net.Portals); Ground.Refresh(r); lastCarve = new Rect2(r.Position.X * T.G.cs, r.Position.Y * T.G.cs, (r.Size.X + 1) * T.G.cs, (r.Size.Y + 1) * T.G.cs);
				// clear trees, bushes and rocks off the bed and its slopes (and out of tunnel mouths)
				var GG = T.G;
				main.Props.RemoveWhere(new Rect2(r.Position.X * GG.cs, r.Position.Y * GG.cs, (r.Size.X + 1) * GG.cs, (r.Size.Y + 1) * GG.cs), p => GG.MaskAt(p.X, p.Z) > 20 || GG.HoleAt(p.X, p.Z) > 0);
			}
			Net.Changed += Works;
			// ground levelled for an airstrip or a farm: where a railway's earthworks lie in it they are cut again (they had only been moved up or down with it)
			void Levelled(Rect2I r) { Ground.Refresh(r); if (T.G.AnyMask(r)) Works(); }
			Rails = new TrackView(); AddChild(Rails); Rails.Init(Net); StationsView = new StationView(); AddChild(StationsView); StationsView.Init(Net); SignalsView = new SignalView(); AddChild(SignalsView); SignalsView.Init(Net); Log.Info("track view ready");
			Trains = new Trains(Net) { Fitted = id => Store?.Has(id) == true }; StationsView.Trains = Trains; TrainsView = new TrainView(); AddChild(TrainsView); TrainsView.Init(main, Trains, SignalsView); Pays = new PayView(); AddChild(Pays); Pays.Init(main, Trains, Net); Ways = new WayView(); AddChild(Ways); Ways.Init(main);
			Net.Changed += Trains.TrackChanged; Trains.Say += main.Toast; Trains.Money = Money; Net.PointsChanged += SignalsView.Sync;
			// villages: the ground under new plots, trees off them, passengers from the houses, growth from the trains
			VillagesView = new VillageView(); AddChild(VillagesView); VillagesView.Init(Villages, T);
			Villages.Levelled += r => Ground.Refresh(r);
			Villages.HouseAdded += h => main.Props.RemoveWhere(new Rect2(h.X - h.R - 3, h.Z - h.R - 3, 2 * h.R + 6, 2 * h.R + 6), q => h.Rect.In(q.X, q.Z, 2));
			Villages.LevelUp += (v, lv) => main.Toast($"{v.Name} is a {Villages.Levels[lv].name.ToLower()} now");
			Net.Changed += () => { Villages.TrackChanged(lastCarve); if (lastCarve is { } lc) VillagesView.GroundMoved(lc); };
			Villages.Attractors = v => Net.Stations.Select(st => { var s = Net.SegById(st.Seg); if (s == null) return (0f, 0f, 0f); var q = TrackGeo.Point(s, st.T); return (q.x, q.z, new Vector2(q.x - v.X, q.z - v.Z).Length() < v.R0 * 3 + 300 ? 0.9f : 0f); }).Where(a => a.Item3 > 0).ToList();
			Village VillageOf(Station st) { var s = Net.SegById(st.Seg); if (s == null) return null; var q = TrackGeo.Point(s, st.T); return Villages.Nearest(q.x, q.z); }
			Trains.Supply = st => { var v = VillageOf(st); float pp = P.people; return v == null ? (0.01f, 16) : (0.05f * pp * (1 + v.Level * 0.9f), 16 + v.Level * 12); };
			Trains.Moved += (st, n) => { var v = VillageOf(st); if (v == null) return; v.Trans += n; Villages.AddGrowth(v, n * 0.5f); };
			// people: strollers in the streets, passengers walking to the station, waiting on the platform, boarding, getting off
			People = new People(Villages) { Ground = (x, z) => T.SampleH(x, z), Night = () => main.Sky.Night, Waiting = id => (Trains.Waiting.TryGetValue(id, out var w) ? w : 0) + (Trains.Visitors.TryGetValue(id, out var vi) ? vi : 0), PeopleF = P.people };
			// level crossings: where the streets and the track meet, with barriers for the trains and people who wait there
			Crossings = new Crossings(Net, Villages, Trains, (x, z) => T.SampleH(x, z)); Crossings.Sync(); Net.Changed += Crossings.Sync; Villages.Changed += Crossings.Forget; Villages.LaidOut += Crossings.Forget; Planner.Streets = Crossings.Count;
			CrossingsView = new CrossingView(); AddChild(CrossingsView); CrossingsView.Init(main, Crossings, (x, z) => T.SampleH(x, z), VillagesView.StreetMat); People.Ground = Crossings.Height; People.Stop = (w, x, z) => Crossings.Stops(w.X, w.Z, x, z, w.Hash);
			void Spots()
			{
				People.Stations = Net.Stations.Select(st => { var f = Net.StationFrame(st); return f == null ? null : new StationSpot { Id = st.Id, F = f.Value, Half = TrackNet.PlatformHalf(st), V = VillageOf(st), Building = st.TwinOf == 0 }; }).Where(q => q != null).ToList();
				People.StationsChanged();
			}
			Spots(); Net.Changed += Spots; Villages.Changed += _ => Spots();
			Trains.Stopped += (tr, st, off, on) => People.Stopped(st.Id, tr.Length, off, on);
			PeopleView = new PeopleView(); AddChild(PeopleView); PeopleView.Init(main, People);
			// the weather: wanders with the season; rain, snow, mist, storms with lightning and thunder
			Weather = new Weather { Season = () => main.Clock.Season, Hour = () => main.Clock.ShownTime, HourRate = () => main.Clock.TimeSpeed / 3600, SunY = () => main.Sky.SunState().sun.Y, World = T.W };
			Trains.MistAt = (x, z) => Weather.At(x, z).Mist;
			Weather.Map = new WeatherMap(P.seed, Clouds?.Wind ?? new Vector2(5.2f, 1.8f), T.W, (x, z) => T.SampleH(x, z) - (T.Sea ?? 0)); Weather.T = Weather.Map.Begin(T.W / 2, T.W / 2, Weather.SeasonW);
			Weather.FarFlash += (x, z, d) => { if (Clouds != null) Clouds.Bolt = new Vector4(x, Clouds.Base + 600, z, 1); if (d < 7000) main.Audio?.Lightning(false, d); };
			Weather.Strike += (bolt, d) => main.Audio?.Lightning(bolt, d);
			WeatherView = new WeatherView(); AddChild(WeatherView); WeatherView.Init(main, Weather);
			// tall grass round the camera (verges, woodland edges, meadows); made again when the track or the villages change
			Grass = new GrassView { Level = Settings.D.TallGrass }; AddChild(Grass); Grass.Init(main, T, Villages, P); Net.Changed += () => Grass.Reset(lastCarve); Villages.Changed += v => { float r = (v?.R ?? 0) + 130; Grass.Reset(v == null ? null : new Rect2(v.X - r, v.Z - r, 2 * r, 2 * r)); };
			// wildlife: deer, boar, foxes, rabbits in the woods, crows over them; they run from trains
			Wild = new Wildlife { Meadow = (x, z) => Grass.Dens(x, z, true) > 0.4f,
				Threats = () => Trains.List.Where(tr => tr.Pose.Length > 0).Select(tr => new Vector2(tr.Pose[0].Origin.X, tr.Pose[0].Origin.Z)).ToList() };
			Wild.Init(T, Villages, P.seed); WildView = new WildView(); AddChild(WildView); WildView.Init(Wild, T);
			// the coast and the sea (island maps): lighthouses, fishing harbours, gulls, whales, dolphins, fish
			Coast = new Coast(); Coast.Init(T, Villages, P, Coast.Amp(P.oceanSwell, 0.55f, 0)); Water.Coast = Coast; Coast.Wind = Water.WaveAt; Water.Afloat = () => Fishing?.Drv != null || Sub is { On: true, Under: false } || Rescue?.M != null || Plane is { On: true, OnWater: true };
			Fishing = new Fishing { Money = Money, Gear = Store, Say = main.Toast, Night = () => main.Sky.Night > 0.35f, Days = () => main.Clock.Day + main.Clock.TimeOfDay / 24.0, Rough = () => Math.Clamp(((Water?.WindSpeed ?? 6) - 6) / 10, 0, 1) }; Fishing.Beasts = new FishMonsters(P.seed) { F = Fishing, T = T, C = Coast, Days = () => main.Clock.Day + main.Clock.TimeOfDay / 24.0, Slow = () => { if (main.Clock.Speed > 1) main.Clock.Speed = 1; } }; Fishing.Init(Coast, T, P.seed); CoastView = new CoastView(); AddChild(CoastView); CoastView.Init(main, Coast);
			if (T.Sea is float seaLv) { SonarView = new SonarView(); AddChild(SonarView); SonarView.Init(Fishing, seaLv); SonarView.Level = () => Coast.Level; }   // the boat's sonar point cloud
			// the plane: on the ground or the water surface, bridges from the track's bridge spans (every 6 m along the deck)
			Plane = new Plane { Storminess = () => Weather?.At(Plane.P.X, Plane.P.Z).Storm ?? 0, T = T, Money = Money, Say = main.Toast, Fitted = Store.Has,
				Ground = (x, z) => { float g = T.SampleH(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W)); var w = T.WaterNow(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W), Coast?.Tide ?? 0); return w.presence > 0 ? Math.Max(g, w.surface) : (T.Sea is float sl && (x < 0 || z < 0 || x > T.W || z > T.W) ? Math.Max(g, sl) : g); },
				Water = (x, z) => { var w = T.WaterNow(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W), Coast?.Tide ?? 0); return w.presence > 0 && w.surface > T.SampleH(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W)) - 0.2f; },
				BridgeDecks = () => { var L = new System.Collections.Generic.List<(Vector3, Vector3)>(); foreach (var sg in Net.Segs) { if (sg.Spans == null) continue; foreach (var sp in sg.Spans) { if (sp.Type != 'b') continue; Vector3? prev = null; for (float t = sp.T0; t <= sp.T1 + 0.01f; t += Math.Max(2, Math.Min(6, (sp.T1 - sp.T0) / 2))) { float tt = Math.Min(t, sp.T1); var q = TrackGeo.Point(sg, tt); var cur = new Vector3(q.x, TrackGeo.Y(sg, tt), q.z); if (prev != null) L.Add((prev.Value, cur)); prev = cur; } } } return L; } };
			PlaneView = new PlaneView(); AddChild(PlaneView); PlaneView.Init(Plane);
			Plane.WaterY = (x, z) => { float cx = Math.Clamp(x, 0, T.W), cz = Math.Clamp(z, 0, T.W); var w = T.WaterNow(cx, cz, Coast?.Tide ?? 0); bool outside = x < 0 || z < 0 || x > T.W || z > T.W;
				if (!(w.presence > 0 && w.surface > T.SampleH(cx, cz) + 0.05f) && !(outside && T.Sea != null)) return null;
				return T.Sea is float sl && (outside || MathF.Abs(T.SampleWater(cx, cz).surface - sl) < 0.6f) && Coast?.On == true ? Coast.Height(x, z, Coast.ShaderTime) : w.surface; };
			// airstrips: a village upgrade; cargo flights between them
			Air = new Air { T = T, Vil = Villages, Money = Money, Say = main.Toast, OnTrack = (x, z) => T.G.MaskAt(x, z) > 0 || Museum?.At(x, z, 3) == true };
			Air.Levelled += r => { Levelled(r); main.Props.RemoveWhere(new Rect2(r.Position.X * T.G.cs, r.Position.Y * T.G.cs, r.Size.X * T.G.cs, r.Size.Y * T.G.cs), q => Air.At(q.X, q.Z) != null || Air.List.Exists(s => new Vector2(q.X - s.X, q.Z - s.Z).Length() < 340 && MathF.Abs(-(q.X - s.X) * MathF.Sin(s.H) + (q.Z - s.Z) * MathF.Cos(s.H)) < 60)); Grass?.Reset(); };
			AirView = new AirView(); AddChild(AirView); AirView.Init(Air); AirView.Wind = () => (Clouds?.Wind ?? Vector2.Right, Weather?.Eff().wind ?? 0.5f);
			Plane.Strip = c => Air.SpawnSpot(c) is { } q ? (q.x, q.z, q.h) : null;
			Grass.Blocked = (x, z) => Air.At(x, z) != null || Museum?.At(x, z) == true;
			Rescue = new Rescue { PL = Plane, T = T, Coast = Coast, Vil = Villages, Money = Money, Say = main.Toast }; RescueView = new RescueView(); AddChild(RescueView); RescueView.Init(Rescue);
			Plane.Pad = c => { if (Air.List.Count == 0) return null; var st = Air.List.OrderBy(q => new Vector2(q.X - c.X, q.Z - c.Z).Length()).First(); float cc = MathF.Cos(st.H), sn = MathF.Sin(st.H); return (st.X + cc * -200 - sn * -40, st.Z + sn * -200 + cc * -40, st.H); };   // on the apron side
			Rescue.Pad = Plane.Pad;
			// forest fires for the CL-415: water from its tanks knocks them back; burnt forest loses its trees
			Fires = new Fires { T = T, Veg = Veg, Vil = Villages, Air = Air, Money = Money, Say = main.Toast, Water = Plane.Water, Ground = Plane.Ground, Rain = (x, z) => Weather.Eff(x, z).rain,
				KillTrees = r => main.Props.RemoveWhere(r, q => true) };
			// the books: the company's money flows, cash and loan sampled every minute of play
			Alerts.Trains = Trains; Alerts.Net = Net; Alerts.Money = Money; Alerts.Fishing = Fishing; Alerts.Coast = Coast; Alerts.Village = st => VillageOf(st) != null;
			Store.Money = Money; Store.Say = main.Toast;
			// farmland: fields round the villages (trees and tall grass off them), farms and sawmills as village upgrades, goods by their rules
			Farms = new Farms { T = T, Vil = Villages, Money = Money, Say = main.Toast, OnTrack = Air.OnTrack };
			Farms.Levelled += Levelled; Farms.Cleared += r => main.Props.RemoveWhere(r, q => true);
			Farms.TreesNear = main.Props.CountNear; Farms.Generate(P.seed);
			foreach (var f in Farms.Fields) { float rr = f.HX + f.HZ + 4; main.Props.RemoveWhere(new Rect2(f.X - rr, f.Z - rr, 2 * rr, 2 * rr), q => Farms.FieldAt(q.X, q.Z) == f); }
			var gb = Grass.Blocked; Grass.Blocked = (x, z) => gb(x, z) || Farms.FieldAt(x, z) is { Crop: not 2 }; Grass.Reset();
			FarmView = new FarmView(); AddChild(FarmView); FarmView.Init(Farms, T); Dress = new DressView(); AddChild(Dress); Dress.Init(Net, T, Farms, (x, z) => Villages.HousesNear(x, z, 16).Any(h => !h.Gone && h.Rect.In(x, z, 3)));
			Vector2 StPos(Station st) { var sg = Net.SegById(st.Seg); if (sg == null) return Vector2.Zero; var q = TrackGeo.Point(sg, st.T); return new Vector2(q.x, q.z); }
			Trains.GoodsSupply = st => Farms.Supply(StPos(st)); Trains.GoodsAccepts = (st, c) => Farms.Accepts(StPos(st), c);
			Ledger.Current = Ledger; Money.Changed += (v, why) => { if (v > 0) Ledger.Add("company", "Company", "company", "inc", v); else if (v < 0) Ledger.Add("company", "Company", "company", "exp", -v); };
			Ledger.LevelsNow = () => new() { ["company"] = new() { ["cash"] = Money.Cash, ["loan"] = Money.Loan } };
			Plane.Splash = Fires.Splash; FireView = new FireView(); AddChild(FireView); FireView.Init(Fires, Plane, T); FireView.Wind = () => (Clouds?.Wind ?? Vector2.Right).Normalized() * (0.4f + 2.6f * Math.Min(1.5f, Weather?.Eff().wind ?? 0.5f));
			foreach (var h in Coast.H) main.Props.RemoveWhere(new Rect2(h.X - 20, h.Z - 20, 40, 40), q => true);
			foreach (var l in Coast.L) main.Props.RemoveWhere(new Rect2(l.X - 12, l.Z - 12, 24, 24), q => true);
			// plants: what the track, plots, fields, runways, sites, harbours and fires cleared stays clear when a tile is made again;
			// the tiles in view are made now (on all workers), the rest as the camera comes near
			// big worlds: villages are laid out near the camera (round the start now, then on the workers as it moves); each brings its
			// fields, and the plants and grass on its ground go
			Villages.LaidOut += v =>
			{
				int nf; using (Prof.S("c:fields")) nf = Farms?.FieldsFor(v) ?? 0; float r = v.R + 320;
				using (Prof.S("c:plants")) main.Props.RemoveWhere(new Rect2(v.X - r, v.Z - r, 2 * r, 2 * r), q => !KeepPlant(q.X, q.Z, 0)); using (Prof.S("c:grass")) Grass?.Reset();
			};
			Villages.Shore = Coast; void Clear1(float x, float z, float r) => main.Props.RemoveWhere(new Rect2(x - r, z - r, 2 * r, 2 * r), q => true);
			Coast.Moved += (h, _) => { Fishing.Moved(h); Sub?.Forget(h); Clear1(h.X, h.Z, 20); }; Coast.Went += h => { Fishing.Moved(h); Sub?.Forget(h); }; Coast.Lit += l => Clear1(l.X, l.Z, 12); Coast.Sunk += (w, was) => { if (Dive?.Sites.Find(s => s.W == w) is { } s) (s.X, s.Y, s.Z) = (w.X, w.Y, w.Z); if (Fishing.G.Find(g => Fishing.IsWreck(g) && g.X == was.X && g.Z == was.Y) is { } g) (g.X, g.Z) = (w.X, w.Z); };
			{ var c0 = main.Cam.World; Villages.EnsureNow(c0.X, c0.Z, 3000); }
			Veg.Keep = KeepPlant; var swp = System.Diagnostics.Stopwatch.StartNew(); main.Props.Prefill(main.Cam.World); Log.Info($"plants placed ({main.Props.Count} props in {main.Props.Tiles} tiles, {swp.ElapsedMilliseconds} ms)");
			main.Cam.Bed = (x, z) => T.LookH(Math.Clamp(x, 0, T.W), Math.Clamp(z, 0, T.W), true);   // (a jump over the map doesn't wait for the land there)
			main.Cam.Sea = (x, z) => Coast?.On != true || x < 20 || z < 20 || x > T.W - 20 || z > T.W - 20 || T.SampleWater(x, z, plan: true) is var w && !(w.presence > 0 && MathF.Abs(w.surface - T.Sea.Value) < 0.6f) ? null : Coast.Height(x, z, Coast.ShaderTime);
			Mist = new MistView { Strength = Settings.D.Mist }; AddChild(Mist); Mist.Init(main); MistNow = Mist; Net.Changed += () => Mist.Again();
			UnderView = new UnderView(); AddChild(UnderView); UnderView.Init(main, this); Motors = new MotorSound(); AddChild(Motors); Motors.Init(main);
			Sub = new Sub { T = T, C = Coast, Money = Money, Gear = Store, Say = main.Toast }; SubView = new SubView(); AddChild(SubView); SubView.Init(main, Sub); PingView = new PingView(); AddChild(PingView); PingView.Init(main, Sub); SubFx = new SubFx(); AddChild(SubFx); SubFx.Init(main, Sub);
			Dive = new Dive { T = T, C = Coast, S = Sub, Money = Money, Say = main.Toast, Seed = P.seed, Seen = w => { if (Fishing?.G.Find(g => Fishing.IsWreck(g) && g.X == w.X && g.Z == w.Z) is { } g) Fishing.Known.Add(g); } }; Dive.StormNow = () => Weather?.Cur.Storm ?? 0; Dive.Init(); Sub.Solid = Dive.Solid; Sub.Hold = Dive.InHold; DiveView = new DiveView(); AddChild(DiveView); DiveView.Init(main, Dive);
			Dive.Charts = Charts = new Charts { T = T, C = Coast, S = Sub, D = Dive, Vil = Villages, Say = main.Toast, Seed = P.seed }; Charts.Start();
			Dive.Shop = Shop = new Workshop { Gear = Store, D = Dive, Money = Money, Say = main.Toast }; Sub.Around = Echoes;
			Monsters = new Monsters { T = T, C = Coast, S = Sub, D = Dive, Gear = Store, Say = main.Toast, Seed = P.seed, Day = () => main.Sky.DayF }; Monsters.Init(); Dive.Keep = () => Monsters.Lairs.Select(l => l.At); Dive.PlaceFerry(); MonsterView = new MonsterView(); AddChild(MonsterView); MonsterView.Init(main, Monsters); if (Fishing?.Beasts != null) { FishBeasts = new FishMonsterView(); AddChild(FishBeasts); FishBeasts.Init(main, Fishing.Beasts); }
			Dive.Jobs = Contracts = new Contracts { T = T, C = Coast, S = Sub, D = Dive, Net = Net, Vil = Villages, Money = Money, Say = main.Toast, Sing = () => Monsters.Songs++, Day = () => main.Clock.Day, Seed = P.seed };
			Dive.Museum = Museum = new Museum { D = Dive, F = Farms, C = Coast, Money = Money, Gear = Store, Trains = Trains, Say = main.Toast }; MuseumView = new MuseumView(); AddChild(MuseumView); MuseumView.Init(main, Museum);
			Trains.ForMuseum = st => Museum.Site is { } ms && VillageOf(st) == ms.V; Trains.MuseumDay = () => Museum.PerDay; Trains.AtMuseum = (n, id) => Museum.Came(n, id); Villages.OnTrack = (x, z) => Museum.At(x, z, 3); Planner.Blocked = (x, z) => Museum.At(x, z, 3) ? "The sea museum is in the way" : null;
			main.Cam.Ground = (x, z) => T.LookSurface(x, z); main.Cam.Waves = (x, z) => Coast?.On == true ? Coast.Height(x, z, Coast.ShaderTime) : -1e9f;
			Terrain.Planning = false; Loaded?.Invoke(); RegionSet.MainId = System.Environment.CurrentManagedThreadId; RegionSet.Waits.Clear(); Log.Info("world loaded");
		});
	}

	// the model and its own height in metres for each kind of plant (Veg: 0 spruce, 1 broad-leaved, 2 bush, 3 pine, 4 birch);
	// the generator gives each plant a height, so the model is scaled to it
	static readonly (string model, float height, float sway)[] Kinds =
		{ ("tree_spruce", 10.2f, 0.6f), ("tree_oak", 7.5f, 1f), ("bush", 1.4f, 0.5f), ("tree_pine", 9.7f, 0.8f), ("tree_birch", 9.0f, 1.2f) };

	static readonly string[] PlantModels = Kinds.Select(k => k.model).Append("rock").ToArray();
	[ThreadStatic] static Veg tileVeg;   // each worker's own lists, used for every tile it makes

	public Vegetation Veg;
	/// the camera's first place is known: lay out the villages and make the plants round it now
	public void Settle(Vector3 at) { var sw = System.Diagnostics.Stopwatch.StartNew(); Villages?.EnsureNow(at.X, at.Z, 3000); VillagesView?.Settle(at); main.Props.Prefill(at); Log.Info($"settled round the start in {sw.ElapsedMilliseconds} ms ({main.Props.Count} props)"); }
	Rect2? lastCarve;   // the ground the last track change touched
	/// a tile's plants as props (worker thread): the generator gives each plant a height, so the model is scaled to it
	public List<Props.Plant> PlantsOf(int ti, int tj)
	{
		var V = tileVeg ??= new Veg(); var o = Props.Rent(); Veg.Make(ti, tj, V);
		for (int type = 0; type < 5; type++)
		{
			var (_, height, sway) = Kinds[type]; var a = V.Trees[type];
			for (int k = 0; k + 7 < a.Count; k += 8)
			{
				float s = a[k + 3] / height, tint = a[k + 5] - 1f;
				o.Add(new Props.Plant { K = (byte)type, T = new Transform3D(new Basis(Vector3.Up, a[k + 4]).Scaled(new Vector3(s, s, s)), new Vector3(a[k], a[k + 1], a[k + 2])), Rnd = a[k + 6], Sway = sway, Tint = tint });
			}
		}
		var r = V.Rocks;   // rocks: size is about the boulder's height; squashed and turned by their own random number
		for (int k = 0; k + 7 < r.Count; k += 8)
		{
			float s = r[k + 3] / 0.9f, q = r[k + 6];
			o.Add(new Props.Plant { K = 5, T = new Transform3D(new Basis(Vector3.Up, r[k + 4]).Scaled(new Vector3(s * (0.8f + 0.4f * q), s * r[k + 5], s)), new Vector3(r[k], r[k + 1], r[k + 2])), Rnd = q });
		}
		return o;
	}
	/// whether a plant may stand here (worker thread; the lists it reads may change meanwhile: a failed tile is made again)
	/// plants stand above this with tides on: high water and the wash of the waves
	public float TideTop => Coast?.TideOn == true ? T.Sea.Value + Coast.TideAmp + 0.1f : -1e9f;
	bool KeepPlant(float x, float z, int kind)
	{
		if (kind != Vegetation.Rock && Coast?.TideOn == true && T.SampleH(x, z) < TideTop + 0.25f) return false;
		var GG = T.G; if (GG.MaskAt(x, z) > 20 || GG.HoleAt(x, z) > 0) return false;
		if (Villages.List.Count > 0 && Villages.Blocks(x, z)) return false;
		// (plain loops: a lambda here made an object for every plant asked about)
		if (Air != null) { if (Air.At(x, z) != null) return false; foreach (var s in Air.List) if (new Vector2(x - s.X, z - s.Z).Length() < 340 && MathF.Abs(-(x - s.X) * MathF.Sin(s.H) + (z - s.Z) * MathF.Cos(s.H)) < 60) return false; }
		if (Farms != null) { if (Farms.FieldAt(x, z) != null) return false; foreach (var s in Farms.Sites) { float r = Farms.HalfOf(s.Kind) + 4; if (MathF.Abs(s.X - x) < r && MathF.Abs(s.Z - z) < r) return false; } }
		if (Fires != null && Fires.BurntAt(x, z)) return false;
		if (Coast?.StandsAt(x, z) == true) return false;
		return true;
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
		Net.AddPieces(null, pieces); if (Trains != null) Money.Baseline(Net, Trains);   // (a present: not paid)
		Log.Info($"demo line: {pieces.Sum(p => p.L):0} m, bridges {st.Bridge:0} m, tunnels {st.Tunnel:0} m, max cut {st.MaxCut:0.0} m, fill {st.MaxFill:0.0} m");
		return true;
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("World");
		if (T == null) return;
		var cam = main.Cam.World;
		using (Prof.S("Detail")) Detail.Fit(GetViewport()); Detail.Step(cam);
		using (Prof.S("Ground")) Ground.Update(cam);
		using (Prof.S("VillageLayout")) { Villages?.Ensure(cam.X, cam.Z); Coast?.SettleStep(cam.X, cam.Z, (float)delta); Dive?.BedStep(cam.X, cam.Z, (float)delta); Monsters?.BedStep(cam.X, cam.Z, (float)delta); }
		using (Prof.S("Water")) Water.Update(cam);
		using (Prof.S("Sky")) { main.Sky.Update(); Water.SetSky(main.Sky); Clouds?.SetSky(main.Sky); main.Sky.SetCirrus(Clouds); }
	}

	/// what a ping of the submarine hears: wrecks, and the nearest shoal
	IEnumerable<Sub.Echo> Echoes(float x, float z, float r)
	{
		foreach (var w in Coast.Wrecks) if (MathF.Abs(w.X - x) < r && MathF.Abs(w.Z - z) < r) yield return new Sub.Echo { At = new Vector3(w.X, w.Y, w.Z), R = 13, Kind = 1, Name = "Wreck" };
		if (Dive != null) foreach (var e in Dive.Echoes(x, z, r)) yield return e; if (Monsters != null) foreach (var e in Monsters.Echoes(x, z, r)) yield return e;
		if (Fishing?.NearestShoal(x, z) is { } q && q.d < r) yield return new Sub.Echo { At = new Vector3(q.at.X, Coast.Level - q.at.Y * Fishing.SeaDepth(q.at.X, q.at.Z), q.at.Z), R = 16, Kind = 2, Name = "Fish" };
	}
}
