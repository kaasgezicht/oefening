using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The choices that trade a little of the picture for speed (Settings → Speed), once: the settings sheet, the self-test ("speed") and the
// measurement of each choice (--bench-options) all read this table. Choice 0 is always the full picture, the last one the cheapest.
public static class Speed
{
	public class Choice
	{
		public string Id, Name, Loses; public string[] Labels; public Func<int> Get; public Action<int> Set;
		public bool Play;        // about the screen and the pace, not about the picture: stays when a quality is chosen
		public bool Restart;     // the last label needs the other renderer
	}
	static SettingsData D => Settings.D;
	static int Near(int[] v, int x) => Math.Max(0, Array.IndexOf(v, x)); static int Close(float[] v, float x) => Enumerable.Range(0, v.Length).MinBy(i => MathF.Abs(v[i] - x));
	static readonly int[] Caps = { 0, 60, 40, 30 }, Autos = { 0, 30, 40, 55 }, Fine = { 40, 28, 18, 12 }; static readonly float[] Houses = { 1, 0.8f, 0.6f, 0.4f };
	public static readonly Choice[] All =
	{
		new() { Id = "cap", Play = true, Name = "Frame limit", Labels = new[] { "Off", "60 fps", "40 fps", "30 fps" }, Get = () => Near(Caps, D.FpsCap), Set = i => D.FpsCap = Caps[i], Loses = "Fewer pictures a second: less smooth, a cooler machine and a longer battery." },
		new() { Id = "vsync", Play = true, Name = "Wait for the screen (V-sync)", Labels = new[] { "On", "Off" }, Get = () => D.VSync ? 0 : 1, Set = i => D.VSync = i == 0, Loses = "Off: quicker controls, but a moving picture can tear." },
		new() { Id = "auto", Play = true, Name = "Automatic resolution", Labels = new[] { "Off", "Keep 30 fps", "Keep 40 fps", "Keep 55 fps" }, Get = () => Near(Autos, D.AutoRes), Set = i => D.AutoRes = Autos[i], Loses = "A little softer while it is busy, at most down to half; sharp again when it can." },
		new() { Id = "clouds", Name = "Clouds", Labels = new[] { "Realistic", "Classic", "Puffs", "None" }, Get = () => !D.Clouds ? 3 : !D.VolClouds ? 2 : D.RealClouds ? 0 : 1, Set = i => { D.Clouds = i < 3; D.VolClouds = i != 2; D.RealClouds = i == 0; }, Loses = "Classic: flatter shapes, no towers. Puffs: simple; none: an empty sky." },
		new() { Id = "lowclouds", Name = "Clouds over the land", Labels = new[] { "On", "Off" }, Get = () => D.LowClouds ? 0 : 1, Set = i => D.LowClouds = i == 0, Loses = "None round the peaks or in the valleys. Only with Realistic clouds." },
		new() { Id = "cloudsteps", Name = "Fineness of the clouds", Labels = new[] { "Best", "High", "Medium", "Low" }, Get = () => Close(Fine.Select(i => (float)i).ToArray(), D.CloudSteps), Set = i => D.CloudSteps = Fine[i], Loses = "Lower: grainier edges." },
		new() { Id = "cloudhalf", Name = "Clouds worked out at", Labels = new[] { "Full size", "Half size" }, Get = () => D.CloudHalf ? 1 : 0, Set = i => D.CloudHalf = i == 1, Loses = "Half: slightly softer clouds." },
		new() { Id = "water", Name = "Water", Labels = new[] { "Full", "Simple" }, Get = () => D.WaterSimple ? 1 : 0, Set = i => D.WaterSimple = i == 1, Loses = "Simple: without the smallest waves and lasting foam. At the wheel of a boat the sea keeps its shape." },
		new() { Id = "plantshadows", Name = "Shadows of plants", Labels = new[] { "All", "Near", "None" }, Get = () => 2 - Math.Clamp(D.PlantShadows, 0, 2), Set = i => D.PlantShadows = 2 - i, Loses = "Woods look flatter further away, or everywhere." },
		new() { Id = "houses", Name = "House detail", Labels = new[] { "Full", "80 %", "60 %", "40 %" }, Get = () => Close(Houses, D.HouseDetail), Set = i => D.HouseDetail = Houses[i], Loses = "Window frames and flower boxes go at a shorter distance." },
		new() { Id = "life", Name = "Animals and people", Labels = new[] { "All", "Half", "Few" }, Get = () => 2 - Math.Clamp(D.Life, 0, 2), Set = i => D.Life = 2 - i, Loses = "Fewer are drawn. Trains still carry everyone." },
		new() { Id = "fx", Name = "Smoke, spray and rain", Labels = new[] { "Full", "Half" }, Get = () => D.FxHalf ? 1 : 0, Set = i => D.FxHalf = i == 1, Loses = "Thinner smoke, fewer drops." },
		new() { Id = "edges", Restart = true, Name = "Smooth edges", Labels = new[] { "MSAA 4×", "MSAA 2×", "Off", "FSR 2" }, Get = () => D.Fsr2 ? 3 : D.Msaa >= 4 ? 0 : D.Msaa >= 2 ? 1 : 2, Set = i => { D.Fsr2 = i == 3; if (i < 3) D.Msaa = new[] { 4, 2, 0 }[i]; D.Lighting = -1; Settings.SyncRenderer(); }, Loses = "Off: jagged edges. FSR 2: no shimmer, a little soft." },
	};
	public static Choice Of(string id) => All.First(c => c.Id == id);

	// ---- what the views ask
	/// the share of animals and people that is drawn: those whose number (0..1, always the same one) lies below it
	public static float Life => D.Life >= 2 ? 1 : D.Life == 1 ? 0.5f : 0.2f;
	public static bool Shown(float hash) => D.Life >= 2 || hash < Life;
	/// the same for the i-th of a list
	public static bool Shown(int i) => D.Life >= 2 || i * 0.61803399f % 1 < Life;
	public static int Drops(int n) => D.FxHalf ? Math.Max(1, n / 2) : n;

	// ---- particles: how many there are at full strength is kept with each, so the choice works at once
	const string FxGroup = "fx"; const string FullKey = "fx_full";
	public static T Fx<T>(T p) where T : Node
	{
		int n = p is GpuParticles3D g ? g.Amount : ((CpuParticles3D)(Node)p).Amount; p.SetMeta(FullKey, n); p.AddToGroup(FxGroup); SetFx(p); return p;
	}
	static void SetFx(Node p)
	{
		int n = Drops((int)p.GetMeta(FullKey)); if (p is GpuParticles3D g) { if (g.Amount != n) g.Amount = n; } else if (p is CpuParticles3D c && c.Amount != n) c.Amount = n;   // (setting it starts the cloud anew)
	}
	/// puts the choices into effect that live in nodes all over the world
	public static void Apply(SceneTree tree) { foreach (var p in tree.GetNodesInGroup(FxGroup)) SetFx(p); WebModels.SetHouseDetail(tree, D.HouseDetail); }
}

// Automatic resolution (Settings.AutoRes; the web's AutoRes): when the pictures come too slowly the 3D picture is drawn smaller, 5 % at a time and at
// most down to half; when it has kept up for a while it tries a step up, and waits longer each time that was too much. When smaller
// pictures don't help (the processor is what is slow) it goes back to the sharp picture and leaves it alone for a minute.
public class AutoRes
{
	public const float Least = 0.5f, Down = 0.05f; public float K = 1; public int Drops;
	readonly List<float> ms = new(); double sum, good, rest, patience = 6; float startMs, startK = 1; bool tried;
	public void Reset() { K = 1; ms.Clear(); sum = good = rest = 0; patience = 6; startK = 1; startMs = 0; tried = false; }
	/// one picture took dt seconds; want: pictures a second to keep, cap: the most the screen or the limit gives (0: no limit). True when K changed
	public bool Step(float dt, float want, float cap = 0)
	{
		if (want <= 0) { if (K == 1) return false; Reset(); return true; }
		if (rest > 0) { rest -= dt; return false; }
		if (cap > 0) want = MathF.Min(want, cap * 0.97f);
		ms.Add(dt * 1000); sum += dt; if (sum < 1.5 || ms.Count < 12) return false;
		// the middle one of a second and a half: a single slow frame is no reason
		ms.Sort(); float mid = ms[ms.Count / 2], fps = 1000 / MathF.Max(mid, 0.1f), was = K; double span = sum; ms.Clear(); sum = 0;
		if (fps < want * 0.95f)
		{
			good = 0;
			if (tried) { tried = false; patience = Math.Min(patience * 2, 120); }   // the step up was too much
			if (startMs == 0) { startMs = mid; startK = K; }
			if (startK - K > 0.18f && mid > startMs * 0.96f) { K = startK; startMs = 0; rest = 60; }   // four steps smaller and no faster
			else if (K > Least) { K = MathF.Max(Least, K - Down); Drops++; }
		}
		else
		{
			startMs = 0; good += span; if (tried && good > 6) { tried = false; patience = Math.Max(6, patience / 2); }
			if (K < 1 && good >= patience) { K = MathF.Min(1, K + Down); good = 0; tried = true; }
		}
		return K != was;
	}
}
