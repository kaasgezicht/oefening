using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step SUB1: the deep sea (self-test "deep").
public partial class Main
{
	/// every height to the centimetre, as one number
	static long HeightSum(Terrain T) { long h = 17; foreach (float v in T.H) h = h * 31 + (long)MathF.Round(v * 100); return h; }
	// the five worlds below as the version before the deep sea made them (Linux x86_64; elsewhere sine and power differ in their last digits)
	static readonly long[] Before = { 8426538186499062724, -2848192289496658129, -3979425718462573558, 5566424127819849744, -5244893691769592531 };

	async System.Threading.Tasks.Task TestDeep(Action<bool, string> Check)
	{
		await System.Threading.Tasks.Task.CompletedTask;
		// each kind of world made twice from the same seed, once as before: only sea far from land differs, it only goes down, and what stands on land stays
		var notes = new List<string>(); bool plain = true, same = true, zones = true, places = true, edge = true, bridge = false; int made = 0;
		foreach (var (name, _, set) in WorldParams.Presets.Take(5))
		{
			var p = new WorldParams(); set(p); p.seed = 4711; p.mapRes = 16; p.shoreGen = 1; var a = WorldGen.Generate(p.Clone()); p.deepGen = 1; var b = WorldGen.Generate(p.Clone()); int n = a.N; float sea = a.Sea.Value; var D = WorldGen.ToLand(a);
			var area = new int[4]; float deepA = 0, deepB = 0, nearest = 1e9f, up = 0, rim = 0; int wet = 0, moved = 0;
			for (int k = 0; k < n * n; k++)
			{
				float da = sea - a.H[k], db = sea - b.H[k]; deepA = Math.Max(deepA, da); deepB = Math.Max(deepB, db); up = Math.Max(up, da - db); if (da > 0) { wet++; area[WorldGen.Zone(db)]++; } if (Math.Abs(da - db) > 0.005f) { moved++; nearest = Math.Min(nearest, D[k]); }
				int i = k % n, j = k / n; if (Math.Min(Math.Min(i, j), Math.Min(n - 1 - i, n - 1 - j)) * a.cs < 230) rim = Math.Max(rim, db);
			}
			var va = new Villages(); va.Generate(a, p); var vb = new Villages(); vb.Generate(b, p); var ca = new Coast(); ca.Init(a, va, p, 1); var cb = new Coast(); cb.Init(b, vb, p, 1); var fb = new Fishing(); fb.Init(cb, b, p.seed); var fa = new Fishing(); fa.Init(ca, a, p.seed);
			bool pl = va.List.Count == vb.List.Count && va.List.Zip(vb.List).All(q => q.First.X == q.Second.X && q.First.Z == q.Second.Z && q.First.Name == q.Second.Name) && ca.H.Count == cb.H.Count && ca.H.Zip(cb.H).All(q => q.First.X == q.Second.X && q.First.Z == q.Second.Z) && ca.L.Zip(cb.L).All(q => q.First.X == q.Second.X);
			float gd = fb.G.Count == 0 ? 0 : fb.G.Max(g => sea - b.SampleH(g.X, g.Z)); bool full = area.All(q => q > 0) && deepB > 225 && deepB <= 240.1f; int gr = fb.G.Count(g => g.H != null), gr0 = fa.G.Count(g => g.H != null); if (moved > 0) made++;
			plain &= deepA < 40.01f && (!OperatingSystem.IsLinux() || System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture != System.Runtime.InteropServices.Architecture.X64 || HeightSum(a) == Before[notes.Count]); same &= up < 0.005f && nearest >= WorldGen.DeepFrom - 25; zones &= full; places &= pl && gd <= WorldGen.ShelfDeep + 5.5f && cb.Wrecks.Count >= ca.Wrecks.Count * 0.8f && gr >= gr0 * 0.8f; edge &= rim < 45;
			// a line right over the deepest place: a bridge all the way, for the usual price, and the label says how deep it stands
			if (notes.Count == 0)
			{
				int kd = Array.IndexOf(b.H, b.H.Min()); float x = (kd % n + 0.5f) * b.cs, z = (kd / n + 0.5f) * b.cs; var T0 = TrackGeo.T; TrackGeo.T = b;
				try { var pc = new Piece { X0 = x - 150, Z0 = z, H0 = 0, K = 0, L = 300 }; var ps = new List<Piece> { pc }; TrackGeo.ProfileGrade(ps, sea + 6, sea + 6, null, null); int kind0 = RailSettings.BridgeType; RailSettings.BridgeType = 0; var st = TrackGeo.Classify(ps); bridge = st.Bridge > 299 && st.Deep > 200 && Money.Cost(300, pc.Spans) <= 300 * 1150 * 1.01;
					// by the land: steel, for what 300 m of the same steel costs over a pond
					RailSettings.BridgeType = Viaduct.ByLand; TrackGeo.Classify(ps); RailSettings.BridgeType = kind0; int steel = pc.Spans[0].Style; bridge &= steel is 2 or 3 && Money.Cost(300, pc.Spans) <= Money.Cost(300, new List<Span> { new() { T0 = 0, T1 = 300, Type = 'b', Style = steel } }) + 1; Log.Info($"deep: bridge {st.Bridge:0} m, {st.Deep:0} m deep, € {Money.Cost(300, pc.Spans):0}"); }
				finally { TrackGeo.T = T0; }
			}
			notes.Add($"{name}: {deepA:0.00}→{deepB:0} m, {string.Join("/", area.Select(q => $"{100f * q / wet:0}"))} %, nearest {nearest:0} m, {b.Stats["trenches"]} trenches, {b.Stats["deep ms"]} ms, grounds {gr0}→{gr} to {gd:0} m, wrecks {ca.Wrecks.Count}→{cb.Wrecks.Count}");
		}
		// the biggest worlds have pits deeper than any trench, dug by the rain: they stay, and a world without the new floor keeps its places over them
		{
			int n = 512; Terrain Pits() { var q = new Terrain { N = n, W = n * 16, cs = 16, H = new float[n * n], Sea = 40 }; for (int k = 0; k < n * n; k++) { int i = k % n, j = k / n; q.H[k] = M.Hypot(i - 90, j - 90) < 40 ? 60 : i % 64 < 6 && j % 64 < 6 ? -214 : 0.5f; } return q; }
			var q0 = Pits(); var q1 = Pits(); int tr = WorldGen.DeepSea(new WorldParams { seed = 3, worldSize = n * 16 }, q1); bool pits = tr > 0; for (int k = 0; k < n * n; k++) if (q0.H[k] < -200 && q1.H[k] != q0.H[k] || q1.H[k] > q0.H[k]) pits = false;
			Check(pits && !q0.DeepSea, $"deep sea: pits deeper than its trenches stay as they are ({pits})");
		}
		foreach (var s in notes) Log.Info("deep: " + s);
		Check(plain && same && made == 5, $"deep sea: without it every height is what it was before, to the centimetre ({plain}); with it the sea only gets deeper, never within {WorldGen.DeepFrom} m of land ({same}), in {made} of 5 kinds of world");
		Check(zones && edge, $"deep sea: shelf, slope, basin and trench in every kind of world ({zones}), no cliff at the map's edge ({edge})");
		Check(places, $"deep sea: villages, harbours and lighthouses where the seed always put them, fishing grounds and wrecks at the depth they had ({places})");
		Check(bridge, $"deep sea: a bridge can cross a trench for the price of any bridge ({bridge})");
		var old = Saves.FromJson(Saves.ToJson(Capture()).Replace("\"deepGen\":1", "\"other\":1")); Check(World.P.deepGen == 1 && old.World.deepGen == null, "deep sea: a new game has it, a save from before keeps its sea");
	}
}
