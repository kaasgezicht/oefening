using System;

namespace Trein;

// The world settings (the web version's "world", "erosion", "water" and "vegetation" tabs), with its defaults.
// New games start from a preset (Presets) laid over these.
public class WorldParams
{
	public int seed = 39536;
	public int villages = 8; public float villageSize = 2.5f, people = 1;   // villages per 4 × 4 km, their size, how many travel
	public float worldSize = 8192;
	public string mapStyle = "peaks";   // land, island, islands, peaks (Mountain islands)
	public int islandGen = 2, mtnGen = 2;
	public int? shoreGen;                // 1: beaches with a slope through the waterline (new games); null: a game from before them, its land stays as it was
	public int? landGen;                 // 1: worlds with cells over 8 m get real land in regions of 2 km (WorldGen.Region.cs); null: a game from before them, its land stays as it was
	public int? deepGen;                 // 1: a deep sea with a slope, basins and trenches (new games); null: a game from before it, its sea floor stays the plain it was
	public float landShare = 0.5f, mapRes = 0, maxHeight = 420, featureScale = 1100;
	public int octaves = 7;
	public float roughness = 0.48f, lacunarity = 2f, warp = 0.55f;
	public float reliefMix = 0.5f, plainsMix = 0.15f, reliefScale = 0.3f, hillHeight = 0.15f, shoreFlat = 0.9f, bays = 1f;
	public float mountains = 0.55f, ridgeSharp = 1.1f, valleyFlat = 1.35f, strata = 0.35f, strataStep = 18, edgeMountains = 0.35f;
	public int bigMtns = 0;
	public float bigMtnHeight = 1000, bigMtnBase = 2400, bigMtnLong = 0.2f, tilt = 0.5f;
	public float[] bigMtnX = new float[4], bigMtnZ = new float[4], bigMtnDir = new float[4];
	// erosion
	public bool erosionOn = true;
	public float dropletsPerCell = 1.2f, erodeRate = 0.4f, depositRate = 0.3f, capacity = 4, evaporation = 0.015f, inertia = 0.05f, gravity = 4;
	public int erosionRadius = 3, maxLife = 45, thermalIter = 15;
	public float talus = 34;
	// water
	public float lakeFill = 0.92f, maxLakeDepth = 14, minLakeArea = 2500, minLakeDepth = 0.8f, riverThreshold = 0.12f, riverWidth = 1, riverDepth = 1.4f;
	public float fallSlope = 0.45f, streams = 1, oceanSwell = 4, lighthouses = 1;   // lighthouses per big island
	// vegetation
	public float snowLine = 0.86f, forestCover = 0.4f, forestScale = 420, treeDensity = 0.34f, coniferShare = 0.5f, treeLine = 0.8f, treeMaxSlope = 38, treeSize = 0.85f;
	public float bushes = 0.6f, rocks = 0.7f;

	public WorldParams Clone() { var c = (WorldParams)MemberwiseClone(); c.bigMtnX = (float[])bigMtnX.Clone(); c.bigMtnZ = (float[])bigMtnZ.Clone(); c.bigMtnDir = (float[])bigMtnDir.Clone(); return c; }

	public static readonly (string name, string about, Action<WorldParams> set)[] Presets =
	{
		("Mountain islands", "A chain of islands, each round a big peak, bays and harbours", p => { p.mapStyle = "peaks"; p.worldSize = 8192; p.landShare = 0.5f; p.maxHeight = 420; p.bigMtnHeight = 1000; p.reliefMix = 0.5f; p.plainsMix = 0.15f; p.bays = 1; p.shoreFlat = 0.9f; }),
		("Big islands", "Fewer, larger islands with wide coastal plains and room for railways", p => { p.mapStyle = "peaks"; p.worldSize = 12288; p.landShare = 0.85f; p.maxHeight = 420; p.bigMtnHeight = 1100; p.bigMtnBase = 4200; p.reliefMix = 0.5f; p.plainsMix = 0.3f; p.bays = 1; p.shoreFlat = 1; }),
		("Scattered isles", "Many small islands far apart, lots of open sea", p => { p.mapStyle = "peaks"; p.worldSize = 8192; p.landShare = 0.25f; p.maxHeight = 380; p.bigMtnHeight = 850; p.reliefMix = 0.5f; p.plainsMix = 0.15f; p.bays = 1; p.shoreFlat = 0.9f; }),
		("High peaks", "Steep volcanic peaks with deep bays and little flat land", p => { p.mapStyle = "peaks"; p.worldSize = 8192; p.landShare = 0.55f; p.maxHeight = 520; p.bigMtnHeight = 1700; p.bigMtnBase = 3600; p.reliefMix = 0.3f; p.plainsMix = 0.08f; p.bays = 1.5f; p.shoreFlat = 0.7f; }),
		("Green isles", "Low, gentle islands with rolling hills and sandy shores", p => { p.mapStyle = "peaks"; p.worldSize = 8192; p.landShare = 0.6f; p.maxHeight = 260; p.bigMtnHeight = 450; p.reliefMix = 0.75f; p.plainsMix = 0.35f; p.hillHeight = 0.15f; p.bays = 1; p.shoreFlat = 1.2f; }),
		("Vast lands (128 km)", "128 × 128 km: big islands with mountain chains, lakes and rivers, thousands of villages; about a minute to make", p => { p.mapStyle = "peaks"; p.worldSize = 131072; p.landShare = 0.8f; p.maxHeight = 420; p.bigMtnHeight = 1100; p.bigMtnBase = 4200; p.reliefMix = 0.5f; p.plainsMix = 0.25f; p.bays = 1; p.shoreFlat = 1; }),
	};
}
