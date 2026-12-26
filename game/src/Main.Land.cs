using Godot;
using System.Linq;

namespace Trein;

// --land=<dir>[,mountain|valley|plain|coast|river|lake|near|play|high…]: the same places in any world, from close by, from playing distance and from high up, and the
// numbers of LandLook (plan "Big worlds that look real"); --land=numbers: only those
public partial class Main
{
	static string LandLine(Terrain T, int seed) => $"land {T.W / 1024:0} km, cells of {T.cs:0.#} m: {LandLook.Measure(T, seed)}";
	/// only makes the land (no game), and measures it
	static void LandNumbers(WorldParams p)
	{
		p.shoreGen = 1; p.deepGen = 1; var sw = System.Diagnostics.Stopwatch.StartNew(); var T = WorldGen.Generate(p); long t0 = sw.ElapsedMilliseconds; GD.Print(LandLine(T, 5)); GD.Print($"land made in {t0 / 1000.0:0.0} s, measured in {(sw.ElapsedMilliseconds - t0) / 1000.0:0.0} s; {System.Environment.WorkingSet >> 20} MB");
		var places = LandLook.Places(T); foreach (var (n, x, z) in places) GD.Print($"land place {n}: {x:0}, {z:0}, {T.G.Sample0(x, z):0} m");
		// --landmap=<dir>: the whole world, and 4 km round every place, as shaded maps
		if (OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--landmap=")) is not { } o) return; string dir = o[10..]; DirAccess.MakeDirRecursiveAbsolute(dir); LandMap.Draw(T, 0, 0, T.W, 1000).SavePng($"{dir}/world.png");
		foreach (var (n, x, z) in places) LandMap.Draw(T, Mathf.Clamp(x - 2000, 0, T.W - 4000), Mathf.Clamp(z - 2000, 0, T.W - 4000), 4000, 500).SavePng($"{dir}/{n}.png");
	}
	async System.Threading.Tasks.Task LandPictures(string arg)
	{
		var q = arg.Split(','); var T = World.T; var sw = System.Diagnostics.Stopwatch.StartNew();
		GD.Print(LandLine(T, 5));
		var want = q.Skip(1).ToHashSet(); string dir = q[0]; DirAccess.MakeDirRecursiveAbsolute(dir); var vp = GetViewport(); ui.Visible = false; Clock.Speed = 0; Coast.Still = 1000; Settings.D.Clouds = false; ApplySettings(); var ranges = new (string n, float d, float p)[] { ("near", 160, 0.28f), ("play", 900, 0.6f), ("high", 3000, 0.95f) };
		foreach (var (n, x, z) in LandLook.Places(T)) foreach (var (r, d, p) in ranges)
			{
				if (want.Count > 0 && (!want.Overlaps(new[] { n, "all" }) && want.Overlaps(new[] { "mountain", "valley", "plain", "coast", "river", "lake" }) || !want.Contains(r) && want.Overlaps(new[] { "near", "play", "high" }))) continue;
				vp.Disable3D = true; await ViewAt(new Vector3(x, T.Surface(x, z) + 2, z), d, p, 0.7f); await Frames(40); vp.Disable3D = false; await Frames(6); vp.GetTexture().GetImage().SavePng($"{dir}/{n}-{r}.png"); GD.Print($"land picture {n}-{r} ({sw.ElapsedMilliseconds / 1000} s)");
			}
	}

	/// self-test "land": the ruler itself, on ground of which the answers are known
	void TestLand(System.Action<bool, string> Check)
	{
		var T = new Terrain { N = 64, W = 4096, cs = 64, H = new float[64 * 64] };
		var slope = LandLook.Piece(T, 0, 0, (x, z) => 0.1f * x + 20); Check(System.Math.Abs(slope.S8 - 0.05) < 1e-3 && System.Math.Abs(slope.S512 - 0.05) < 1e-3 && slope.Pits == 0 && slope.Sunk == 0 && slope.Rough < 1e-3 && slope.Streams == 0, $"land: an even slope of 10 % measures as one: {slope}");
		var egg = LandLook.Piece(T, 0, 0, (x, z) => 5 * System.MathF.Sin(x * Mathf.Tau / 256) * System.MathF.Sin(z * Mathf.Tau / 256)); Check(egg.Pits is > 20 and < 40 && egg.Sunk > 0.2, $"land: an egg box is full of hollows (32 per km²): {egg.Pits:0.0}, {egg.Sunk * 100:0} % of the land in them");
		var bed = LandLook.Piece(T, 0, 0, (x, z) => 50 + 0.02f * z + System.Math.Min(20, 0.1f * System.MathF.Abs(x - 1024))); Check(bed.Streams is > 0.3 and < 0.7 && bed.Sunk == 0, $"land: one valley over 2 km has one stream bed (0.49 km per km²): {bed.Streams:0.00}");
		var w = new Terrain { N = 64, W = 4096, cs = 64, H = new float[64 * 64], Water = new float[64 * 64 * 4] }; for (int j = 0; j < 64; j++) for (int i = 0; i < 64; i++) { int k = (j * 64 + i) * 4; w.Water[k] = 5; w.Water[k + 3] = i > j ? 1 : 0; }
		var steps = LandLook.Piece(w, 0, 0, (x, z) => 0); Check(steps.Straight is > 60 and < 68, $"land: water in squares of 64 m has an edge that is straight for {steps.Straight:0} m");
		var p = LandLook.Places(World.T).Select(q => q.name).ToList(); Check(p.Contains("mountain") && p.Contains("plain") && p.Contains("coast"), $"land: places to look at in this world: {string.Join(", ", p)}");
	}
}
