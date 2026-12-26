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
		p.shoreGen = 1; p.deepGen = 1; p.landGen = NewLand ? 1 : null; var sw = System.Diagnostics.Stopwatch.StartNew(); var T = WorldGen.Generate(p); long t0 = sw.ElapsedMilliseconds; GD.Print(LandLine(T, 5)); GD.Print($"land made in {t0 / 1000.0:0.0} s, measured in {(sw.ElapsedMilliseconds - t0) / 1000.0:0.0} s; {System.Environment.WorkingSet >> 20} MB");
		GD.Print($"land fingerprint {System.Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes<float>(T.H)))[..16]}");
		var places = LandLook.Places(T); foreach (var (n, x, z) in places) GD.Print($"land place {n}: {x:0}, {z:0}, {T.G.Sample0(x, z):0} m");
		if (T.Land != null) { var sh = LandLook.Shores(T, 7); foreach (var q in sh.OrderByDescending(q => q.open).Skip(sh.Count / 40).Take(1)) GD.Print($"land place cape: {q.x:0}, {q.z:0}, {q.open:P0} sea"); foreach (var q in sh.Where(q => q.open > 0.55f && T.Coarse(q.x + 0.64f * 90, q.z + 0.76f * 90) < T.Sea - 2 && T.Coarse(q.x + 0.64f * 250, q.z + 0.76f * 250) < T.Sea - 3).OrderByDescending(q => System.Math.Min(45, T.Coarse(q.x - 0.64f * 30, q.z - 0.76f * 30) - T.Sea.Value)).Take(2)) GD.Print($"land place cliff: {q.x:0}, {q.z:0}, to the south-east"); foreach (var q in sh.OrderBy(q => System.MathF.Abs(q.open - 0.3f)).Take(1)) GD.Print($"land place bay: {q.x:0}, {q.z:0}, {q.open:P0} sea"); }
		if (T.Rivers != null) { foreach (var g in T.Rivers.Segs.Where(g => g.Falls && !g.Brook).OrderByDescending(g => (g.S0 - g.S1) * g.W0).Take(2)) GD.Print($"land place fall: {g.X1:0}, {g.Z1:0}, {g.S0 - g.S1:0} m high, {g.W0:0} wide"); foreach (var g in T.Rivers.Segs.Where(g => g.Brook && g.S1 > (T.Sea ?? 0) + 15 && g.S0 - g.S1 is > 0.3f and < 0.8f).Skip(4000).Take(1)) GD.Print($"land place brook: {g.X0:0}, {g.Z0:0}"); }
		if (T.Land != null && OS.GetCmdlineUserArgs().Contains("--things")) Things(T, p);
		// --covermap=<file>,x:z: wetness, sediment, shore and forest of 1,2 km round a place, side by side in grey (a straight edge shows at once)
		if (T.Cover != null && OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--covermap=")) is { } cq) { var c1 = cq[11..].Split(','); var c2 = c1[1].Split(':'); const int M0 = 400; float cx = c2[0].ToFloat() - 600, cz = c2[1].ToFloat() - 600; var ch = new float[M0 * M0]; for (int i = 0; i < ch.Length; i++) ch[i] = T.SampleH(cx + i % M0 * 3, cz + i / M0 * 3); var mp = T.Cover.Map(cx, cz, 3, M0, ch); var im = Image.CreateEmpty(M0 * 4, M0, false, Image.Format.L8); for (int i = 0; i < ch.Length; i++) for (int k = 0; k < 4; k++) im.SetPixel(i % M0 + k * M0, i / M0, Color.Color8(mp[i * 4 + k], mp[i * 4 + k], mp[i * 4 + k])); im.SavePng(c1[0]); return; }
		// --landmap=<dir>: the whole world, and 4 km round every place, as shaded maps
		if (OS.GetCmdlineUserArgs().FirstOrDefault(q => q.StartsWith("--landmap=")) is not { } o) return; string dir = o[10..]; DirAccess.MakeDirRecursiveAbsolute(dir); LandMap.Draw(T, 0, 0, T.W, 1000, T.Land != null ? (x, z) => T.Height(x, z, T.W / 500) : null, T.Land != null ? (x, z) => T.SampleWater(x, z, plan: true) : null).SavePng($"{dir}/world.png");
		foreach (var (n, x, z) in places) LandMap.Draw(T, Mathf.Clamp(x - 2000, 0, T.W - 4000), Mathf.Clamp(z - 2000, 0, T.W - 4000), 4000, 1000).SavePng($"{dir}/{n}.png");
	}
	/// --land=play: what a player does in a big world, one thing after the other, with every time the main thread had to wait for land; at the end it is saved.
	/// --land=again (with --load=<slot>): that game opened again
	static void LandWaits(string what) { string t = RegionSet.WaitText(); GD.Print($"land play {what}: {(t == "" ? "no waiting" : t.Replace("\n", " | "))}"); RegionSet.Waits.Clear(); }
	string LandState() { var F = World.Fishing; return string.Join(" ", Coast0.H.SelectMany(h => h.Boats.Select(b => (h, s: F.Of(b)))).Where(q => q.s?.Lots.Count > 0).Select(q => $"hold {q.s.Kg:0} kg at {q.h.X:0},{q.h.Z:0}")) + " | wrecks " + string.Join(" ", F.Known.Select(g => $"{g.X:0},{g.Z:0}").OrderBy(q => q)) + " | deep " + string.Join(" ", World.Dive.Sites.Where(q => q.Own && q.Found).Select(q => $"{q.X:0},{q.Z:0},{q.Y:0.0}")) + " | charts " + string.Join(" ", World.Charts.All.Select(q => q == null ? "-" : $"{q.X:0},{q.Z:0},{q.Depth}")); }
	Coast Coast0 => World.Coast;
	async System.Threading.Tasks.Task LandPlay(bool again)
	{
		var T = World.T; var sw = System.Diagnostics.Stopwatch.StartNew(); ui.Visible = false; if (again) { GD.Print($"land state: {LandState()}"); return; }
		async System.Threading.Tasks.Task To(float x, float z, float d, float secs) { Cam.Follow = null; Cam.Target = new Vector3(x, 0, z); Cam.Dist = d; ulong t0 = Time.GetTicksMsec(); while (Time.GetTicksMsec() - t0 < secs * 1000) await Frames(1); }
		Clock.Speed = 1; await Frames(120); LandWaits("start"); var c0 = Cam.Target;
		var li = Coast0.L.OrderBy(l => new Vector2(l.X - c0.X, l.Z - c0.Z).Length()).First(); Clock.TimeOfDay = 23; await To(li.X, li.Z, 400, 9); LandWaits($"night at a lighthouse (on the ground: {Mathf.Abs(li.Y - T.SampleH(li.X, li.Z)) < 4}, set {li.Set})");
		var hb = Coast0.H.OrderBy(h => new Vector2(h.X - c0.X, h.Z - c0.Z).Length()).Skip(20).First(); await To(hb.X, hb.Z, 500, 12); Clock.TimeOfDay = 10; LandWaits($"to a harbour (set {hb.Set}, still there {Coast0.H.Contains(hb)})"); if (!Coast0.H.Contains(hb)) hb = Coast0.H.Where(h => h.Set).OrderBy(h => new Vector2(h.X - hb.X, h.Z - hb.Z).Length()).First();
		foreach (var h in Coast0.H) foreach (var b in h.Boats) if (World.Fishing.Of(b) is { St: "moor" } s) s.Wait = 0; Clock.Speed = 8; await To(hb.X, hb.Z, 500, 12); int outN = Coast0.H.Where(h => h.Set).Sum(h => h.Boats.Count(b => World.Fishing.Of(b)?.St != "moor")); LandWaits($"{outN} boats at sea"); Clock.Speed = 1;
		var bt = World.Sub.Berth(hb); LandWaits($"a berth for the submarine ({bt != null})"); int offers = World.Contracts.Offers(hb).Count; LandWaits($"{offers} jobs offered"); ui.Visible = true; ui.Open("map"); await Frames(20); LandWaits("the map"); ui.CloseSheet(); ui.Visible = false;
		var dv = World.Dive; int hang = 0, tried = 0; string bad = ""; foreach (var q in dv.Sites.Where(q => q.Own).OrderBy(q => q.Ferry ? 0 : q.Ship ? 1 : 2 + new Vector2(q.X - c0.X, q.Z - c0.Z).Length() / 1e5f).Take(5).ToList()) { ulong t0 = Time.GetTicksMsec(); Cam.Target = new Vector3(q.X, 0, q.Z); while (!q.Bedded && Time.GetTicksMsec() - t0 < 15000) await Frames(1); tried++; float g = T.LandAt(q.X, q.Z), up = q.Ship || q.Ferry ? 0 : 2.6f, lo = 1e9f, hi = -1e9f; for (int k = -2; k <= 2; k++) { float h = T.LandAt(q.X + Mathf.Cos(q.W.Rot) * k * 6, q.Z + Mathf.Sin(q.W.Rot) * k * 6); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); } if (!q.Bedded || Mathf.Abs(q.Y - up - g) > 2.5f || hi - lo > 6) { hang++; bad += $" {q.W.Kind} {q.Y - up - g:0.0} off, {hi - lo:0.0} uneven;"; } }
		LandWaits($"{tried} deep wrecks, {hang} not on the floor{bad}");
		int den = 0; float offD = 0; foreach (var q in World.Monsters.All.Take(3)) { await To(q.Den.X, q.Den.Z, 200, 1); for (ulong t0 = Time.GetTicksMsec(); !World.Monsters.Bedded(q) && Time.GetTicksMsec() - t0 < 15000;) await Frames(1); den++; offD = Mathf.Max(offD, Mathf.Abs(q.Den.Y - 9 - T.LandAt(q.Den.X, q.Den.Z))); } LandWaits($"{den} squid dens, at most {offD:0.0} m from 9 m over the floor");
		var ch = World.Charts.All; LandWaits($"charts: {string.Join("; ", ch.Select(q => q == null ? "none" : $"{string.Join(" ", q.Lines)} (there {T.Sea.Value - T.LandAt(q.X, q.Z):0} m)"))}");
		await To(hb.X, hb.Z, 500, 3); var vs = World.Villages.VillagesNear(hb.X, hb.Z, 4000).Where(v => v.Ready).ToList(); var fl = World.Farms.Fields.Where(f => new Vector2(f.X - hb.X, f.Z - hb.Z).Length() < 4000).ToList(); int wetF = fl.Count(f => T.WetAt(f.X, f.Z)); PlantsInFields(new Vector2(hb.X, hb.Z)); World.Money.Cash = 5e6f; int air = 0; string why = ""; foreach (var v in vs.Take(6)) { v.Trans = 99999; World.Villages.AddGrowth(v, 5000); ui.ShowVillage(v); for (ulong t0 = Time.GetTicksMsec(); Time.GetTicksMsec() - t0 < 6000 && !(T.Land.Has(v.X - 1300, v.Z - 1300) && T.Land.Has(v.X + 1300, v.Z - 1300) && T.Land.Has(v.X - 1300, v.Z + 1300) && T.Land.Has(v.X + 1300, v.Z + 1300));) await Frames(1); ui.CloseSheet(); var m = World.Air.Build(v); if (m == null) air++; else why = m; } LandWaits($"{vs.Count} villages with {fl.Count} fields, {wetF} in water; {air} of 6 airstrips built ({why})");
		var an = World.Wild.L.Where(a => a.Dry).ToList(); int wetA = an.Count(a => T.WetAt(a.X, a.Z)); LandWaits($"{an.Count} of {World.Wild.L.Count} animals, {wetA} in water");
		var wk = World.Fishing.G.Where(World.Fishing.IsWreck).OrderBy(g => new Vector2(g.X - hb.X, g.Z - hb.Z).Length()).First(); await To(wk.X, wk.Z, 300, 3); World.Fishing.Known.Add(wk); var dw = World.Dive.Sites.First(q => q.Own && q.Bedded && !q.Ship && !q.Ferry); dw.Found = true; World.Dive.Open(dw); var bs = World.Fishing.Of(hb.Boats[0]); bs.Lots.Add(new Fishing.Lot { Fish = "cod", Kg = 123 });
		GD.Print($"land state: {LandState()}"); GD.Print($"land play saved: {SaveGame("bigplay")} ({sw.ElapsedMilliseconds / 1000} s)");
	}
	/// --land=plants: plants that stand in a field, round the camera
	void PlantsInFields(Vector2 at)
	{
		int n = 0, all = 0; Props.RemoveWhere(new Rect2(at.X - 2500, at.Y - 2500, 5000, 5000), q => { all++; if (World.Farms.FieldAt(q.X, q.Z) is { } o && ++n < 6) GD.Print($"land play plant in field: {new Vector2(q.X - o.V.X, q.Z - o.V.Z).Length() - o.V.R:0} m outside {o.V.Name}, field {o.HX:0}x{o.HZ:0}, crop {o.Crop}"); return false; }); LandWaits($"{n} of {all} plants stand in fields");
	}
	/// --things: how well what is put down all over a new world stands on the fine ground, before and after it got its exact place (Settle.cs)
	static void Things(Terrain T, WorldParams p)
	{
		var sw = System.Diagnostics.Stopwatch.StartNew(); var V = new Villages(); V.Generate(T, p); long tv = sw.ElapsedMilliseconds; sw.Restart(); var C = new Coast(); Terrain.Planning = true; C.Init(T, V, p, 1); Terrain.Planning = false; long tc = sw.ElapsedMilliseconds; V.Shore = C;
		GD.Print($"land things: {V.List.Count} villages in {tv} ms; {C.H.Count} harbours, {C.L.Count} lighthouses, {C.Wrecks.Count} wrecks in {tc} ms; {T.Land.Made} regions made for it");
		var hs = C.H.Where((h, i) => i % (C.H.Count / 60 + 1) == 0).ToList(); var vs = hs.Select(h => h.V).ToList(); T.Land.Get(0, 0); sw.Restart(); var was = vs.Select(v => (v.X, v.Z)).ToList(); Jobs.For(vs.Count, i => T.LandAt(vs[i].X, vs[i].Z)); GD.Print($"land things before: {ThingsOn(T, vs, hs)} ({sw.ElapsedMilliseconds} ms)"); sw.Restart();
		V.SiteNow(vs); long ts = sw.ElapsedMilliseconds; var moved = vs.Select((v, i) => new Vector2(v.X - was[i].X, v.Z - was[i].Z).Length()).OrderBy(q => q).ToList(); GD.Print($"land things after: {ThingsOn(T, vs, hs.Where(C.H.Contains).ToList())}; {ts} ms on {Jobs.Workers} workers; villages moved {moved[moved.Count / 2]:0} m (middle), at most {moved[^1]:0}"); foreach (var h in hs.Where(C.H.Contains).Take(4)) GD.Print($"land place quay: {h.X:0}, {h.Z:0}");
		var ls = C.L.Take(30).ToList(); var o = new (float x, float y, float z, float rot)?[ls.Count]; Jobs.For(ls.Count, i => o[i] = Coast.LightOf(T, ls[i].X, ls[i].Z, ls[i].Rot)); double off = ls.Average(l => System.Math.Abs(l.Y - T.LandAt(l.X, l.Z))); int none = o.Count(q => q == null); foreach (var q in o.Where(q => q is { } v && v.y - T.Sea > 15).Take(2)) GD.Print($"land place light: {q.Value.x:0}, {q.Value.z:0}"); GD.Print($"land things: lighthouses stood {off:0.0} m off the ground; {none} of {ls.Count} find no place; {string.Join(" ", o.Where(q => q != null).Take(12).Select(q => $"{q.Value.y - T.Sea:0}"))} m high");
		var w = C.Wrecks.Where((_, i) => i % (C.Wrecks.Count / 60 + 1) == 0).ToList(); var d = new float[w.Count]; var dn = new float[w.Count]; Jobs.For(w.Count, i => { d[i] = T.Sea.Value - T.LandAt(w[i].X, w[i].Z); dn[i] = T.Sea.Value - Coast.BedOf(T, w[i].X, w[i].Z).Y; }); GD.Print($"land things: wrecks after: under 4.5 m deep {dn.Count(q => q < 4.5f)}, shallowest {dn.Min():0.0}, deepest {dn.Max():0} (was {d.Max():0})"); GD.Print($"land things: wrecks: floor {w.Select((q, i) => System.Math.Abs(T.Sea.Value - d[i] - T.PlanH(q.X, q.Z))).Average():0.0} m off, shallowest {d.Min():0.0} m, under 4.5 m deep {d.Count(q => q < 4.5f)} of {w.Count}");
	}
	/// villages: water within 48 m, how much the ground falls; quays: root on land, water at the end
	static string ThingsOn(Terrain T, System.Collections.Generic.List<Village> vs, System.Collections.Generic.List<Coast.Harbour> hs)
	{
		int wet = 0, steep = 0; foreach (var v in vs) { float a = 1e9f, b = -1e9f; bool w = false; for (int k = 0; k <= 8; k++) { float r = k == 8 ? 0 : 48, x = v.X + Mathf.Cos(k * 0.785f) * r, z = v.Z + Mathf.Sin(k * 0.785f) * r, h = T.LandAt(x, z); a = System.Math.Min(a, h); b = System.Math.Max(b, h); w |= T.WetAt(x, z); } if (w) wet++; if (b - a > 18) steep++; }
		int root = 0, end = 0; foreach (var h in hs) { float At(float d) => T.LandAt(h.X + Mathf.Cos(h.Rot) * d, h.Z + Mathf.Sin(h.Rot) * d) - T.Sea.Value; if (At(-8) > 0.3f && At(-8) < 8) root++; if (At(26) < -1 && At(34) < -1 && At(60) < -1) end++; }
		return $"{wet} of {vs.Count} villages in water, {steep} too steep; of {hs.Count} quays {root} stand on the shore, {end} reach deep water";
	}
	async System.Threading.Tasks.Task LandPictures(string arg)
	{
		var q = arg.Split(','); var T = World.T; var sw = System.Diagnostics.Stopwatch.StartNew();
		if (T.Land == null) GD.Print(LandLine(T, 5));   // (made in regions: --land=numbers measures it)
		var want = q.Skip(1).ToHashSet(); string dir = q[0]; DirAccess.MakeDirRecursiveAbsolute(dir); var vp = GetViewport(); ui.Visible = false; Clock.Speed = 0; Coast.Still = 1000; Settings.D.Clouds = false; ApplySettings(); var ranges = new (string n, float d, float p)[] { ("near", 160, 0.28f), ("play", 900, 0.6f), ("high", 3000, 0.95f) };
		var mine = (OS.GetCmdlineUserArgs().FirstOrDefault(o => o.StartsWith("--places="))?[9..] ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(o => o.Split(':')).Select(o => (name: o[0], x: float.Parse(o[1]), z: float.Parse(o[2]))).ToList();   // (--places=<name>:<x>:<z>,…: only those)
		if (want.Contains("fly") && mine.Count > 0)   // a flight: down from 6 km to the ground at the first place, then 1.5 km past it
		{
			var (_, fx, fz) = mine[0]; vp.Disable3D = true; await ViewAt(new Vector3(fx, T.Surface(fx, fz) + 2, fz), 6000, 1.0f, 0.7f); await Frames(40);
			for (int k = 0; k < 40; k++) { float u = System.Math.Min(1, k / 27f), v = System.Math.Max(0, k - 27) / 12f, px = fx - v * 1100, pz = fz + v * 1000; vp.Disable3D = true; await ViewAt(new Vector3(px, T.Surface(px, pz) + 2, pz), 6000 * Mathf.Pow(200 / 6000f, u), Mathf.Lerp(1.0f, 0.4f, u), 0.7f); await Frames(12); vp.Disable3D = false; await Frames(3); vp.GetTexture().GetImage().SavePng($"{dir}/fly-{k:00}.png"); }
			GD.Print($"land picture fly ({sw.ElapsedMilliseconds / 1000} s)"); return;
		}
		foreach (var (n, x, z) in mine.Count > 0 ? mine : LandLook.Places(T)) foreach (var (r, d, p) in ranges)
			{
				if (mine.Count == 0 && want.Count > 0 && (!want.Overlaps(new[] { n, "all" }) && want.Overlaps(new[] { "mountain", "valley", "plain", "coast", "river", "lake" }) || !want.Contains(r) && want.Overlaps(new[] { "near", "play", "high" }))) continue;
				vp.Disable3D = true; await ViewAt(new Vector3(x, T.Surface(x, z) + 2, z), d, p, 0.7f); await Frames(40); vp.Disable3D = false; await Frames(6); vp.GetTexture().GetImage().SavePng($"{dir}/{n}-{r}.png"); GD.Print($"land picture {n}-{r} ({sw.ElapsedMilliseconds / 1000} s)");
			}
	}

	/// --land=shapes --landmap=<dir>: the big shapes of six seeds, as they were and made in regions (before rain and rivers): maps and numbers
	static void LandShapes(WorldParams p)
	{
		string dir = OS.GetCmdlineUserArgs().First(q => q.StartsWith("--landmap="))[10..]; DirAccess.MakeDirRecursiveAbsolute(dir);
		for (int s = 7; s < 13; s++) foreach (bool isNew in new[] { false, true })
		{
			var q = p.Clone(); q.seed = s; q.landGen = isNew ? 1 : null; var sw = System.Diagnostics.Stopwatch.StartNew(); var T = isNew ? WorldGen.CoarseLand(q, 512) : WorldGen.GenTerrain(q, (_, _) => { }, 512); long ms = sw.ElapsedMilliseconds;
			GD.Print($"land shapes seed {s} {(isNew ? "new" : "old")} ({ms} ms): {LandLook.Shapes(T)}"); LandMap.Draw(T, 0, 0, T.W, 512, T.Coarse, (_, _) => (0, 0)).SavePng($"{dir}/{s}-{(isNew ? "new" : "old")}.png");
		}
	}

	/// --land=regions --places=<name>:<x>:<z>,… [--landmap=<dir>]: the land in regions of BW1b round those places, without the rest of the world: time, numbers, maps
	static void LandRegions(WorldParams p)
	{
		var args = OS.GetCmdlineUserArgs(); string dir = args.FirstOrDefault(q => q.StartsWith("--landmap="))?[10..]; if (dir != null) DirAccess.MakeDirRecursiveAbsolute(dir); var set = new RegionSet(p); var T = new Terrain { N = 64, W = p.worldSize, cs = p.worldSize / 64, H = new float[64 * 64], Sea = WorldGen.SeaLevel };
		foreach (var pl in (args.FirstOrDefault(q => q.StartsWith("--places="))?[9..] ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries).Select(q => q.Split(':')))
		{
			float x = float.Parse(pl[1]), z = float.Parse(pl[2]); int i0 = (int)((x - 2000) / 8) >> 8, j0 = (int)((z - 2000) / 8) >> 8; var sw = System.Diagnostics.Stopwatch.StartNew(); Jobs.For(16, k => set.Get(i0 + k % 4, j0 + k / 4)); long ms = sw.ElapsedMilliseconds;
			GD.Print($"land top island {string.Join(" ", set.Fn.Islands.OrderByDescending(q => q.R).Take(3).Select(q => $"{q.px:0}:{q.pz:0} H{q.H:0}"))}"); GD.Print($"land region {pl[0]}: 16 regions of 2 km in {ms} ms (one: {set.Get(i0 + 1, j0 + 1).MsShape} shape + {set.Get(i0 + 1, j0 + 1).MsRain} rain); {LandLook.Piece(T, x - 1024, z - 1024, set.Height)}");
			if (dir != null) LandMap.Draw(T, x - 2000, z - 2000, 4000, 1000, set.Height, (_, _) => (0, 0)).SavePng($"{dir}/{pl[0]}.png");
		}
	}

	/// self-test "bigland": the regions a big world is made of
	void TestBigLand(System.Action<bool, string> Check)
	{
		var p = new WorldParams { seed = 7, shoreGen = 1, deepGen = 1 }; WorldParams.Presets[5].set(p); p.seed = 7; var a = new RegionSet(p); var b = new RegionSet(p); var isl = a.Fn.Islands.OrderByDescending(q => q.R).First(); const int R = RegionSet.Cells; int i0 = (int)(isl.px / 8) >> 8, j0 = (int)(isl.pz / 8) >> 8;
		// the same land whatever the order they are made in, and whether alone or side by side
		Jobs.For(9, k => a.Get(i0 + k % 3, j0 + k / 3)); foreach (int k in new[] { 7, 0, 4 }) b.Get(i0 + k % 3, j0 + k / 3); bool same = new[] { 7, 0, 4 }.All(k => a.Get(i0 + k % 3, j0 + k / 3).H.SequenceEqual(b.Get(i0 + k % 3, j0 + k / 3).H)); Check(same, "bigland: a region is the same whatever the order or thread");
		// over the edges it is as smooth as elsewhere: the bend of the ground (second difference) right at the edge, beside that of lines 40 to 80 cells away from it
		double Bend(int at, bool up) { double s = 0; int n = 0; for (int q = 20; q < 3 * R - 20; q++) for (int o = -2; o <= 2; o++) { int u = at + o, v = (up ? j0 : i0) * R + q; float H(int d) => up ? a.Cell(u + d, v) : a.Cell(v, u + d); s += System.Math.Abs(H(-1) + H(1) - 2 * H(0)); n++; } return s / n; }
		double Step(int at, bool up) { double s = 0; for (int q = 20; q < 3 * R - 20; q++) { int v = (up ? j0 : i0) * R + q; s = System.Math.Max(s, System.Math.Abs(up ? a.Cell(at, v) - a.Cell(at - 1, v) : a.Cell(v, at) - a.Cell(v, at - 1))); } return s; }
		double edge = 0, open = 0, stepE = 0, stepO = 0; foreach (bool up in new[] { true, false }) for (int e = 1; e <= 2; e++) { int at = (up ? i0 : j0) * R + e * R; edge += Bend(at, up) / 4; stepE = System.Math.Max(stepE, Step(at, up)); foreach (int d in new[] { -80, -40, 40, 80 }) { open += Bend(at + d, up) / 16; stepO = System.Math.Max(stepO, Step(at + d, up)); } }
		double raw = 0; int m = 0; for (int e = 1; e <= 2; e++) for (int q = 0; q < R; q++) { int i = i0 * R + e * R, j = j0 * R + q; raw = System.Math.Max(raw, System.Math.Abs(a.Get(i0 + e - 1, j0).At(i, j) - a.Get(i0 + e, j0).At(i, j))); m++; }
		Check(edge < open * 1.15 && stepE < stepO * 1.3, $"bigland: at the edges of regions the ground bends {edge:0.000} m from cell to cell, elsewhere {open:0.000}; largest step {stepE:0.0} m, elsewhere {stepO:0.0} (before melting two regions are up to {raw:0.0} m apart)");
		// the big shapes: no round islands with one peak each
		bool Good(LandLook.Big g) => g.Land is > 0.35 and < 0.62 && g.Plain > 0.12 && g.Hills > 0.3 && g.Mountains is > 0.15 and < 0.45 && g.Long > 1.5 && g.Coast > 2 && g.Peaks > 4;
		foreach (int sd in new[] { 7, 12 }) { var z7 = p.Clone(); z7.seed = sd; z7.landGen = 1; var gn = LandLook.Shapes(WorldGen.CoarseLand(z7, 512)); z7.landGen = null; var go = LandLook.Shapes(WorldGen.GenTerrain(z7, (_, _) => { }, 512)); Check(Good(gn) && !Good(go), $"bigland: seed {sd}: {gn} (before: {go})"); }
		var isles = WorldGen.Isles(p); Check(isles.Count(o => o.islet) >= 6 && isles.Where(o => !o.islet).All(o => o.sx.Length >= 4) && WorldGen.Isles(p).Zip(isles).All(o => o.First.x == o.Second.x && o.First.H == o.Second.H), $"bigland: {isles.Count(o => !o.islet && !o.arm)} islands with {isles.Count(o => o.arm)} arms and {isles.Count(o => o.islet)} islets, the same every time");
		// a whole world made this way (32 km, cells of 32 m): near, far and coarse are one land
		var wp = p.Clone(); wp.landGen = 1; wp.worldSize = 32768; wp.mapRes = 32; var B = WorldGen.Generate(wp); var L = B.Land; int nr = (int)(B.W / 2048); double off = 0, offFar = 0, worst = 0; int nh = 0; var rnd = new System.Random(3); int made0 = L.Count;
		var picks = Enumerable.Range(0, 4000).Select(_ => (i: rnd.Next(1, nr - 1), j: rnd.Next(1, nr - 1))).Where(o => B.Coarse(o.i * 2048 + 1024, o.j * 2048 + 1024) > B.Sea + 8).Distinct().Take(6).ToList(); Jobs.For(picks.Count, k => L.Get(picks[k].i, picks[k].j));
		foreach (var (i, j) in picks)
		{
			double d = 0, df = 0; int c = 0; for (int o = 0; o < 40; o++) for (int k = 0; k < 40; k++) { float x = i * 2048 + 200 + k * 41.2f, z = j * 2048 + 200 + o * 41.2f; float h = L.Height(x, z), co = B.Coarse(x, z); d += h - co; df += System.Math.Abs(h - L.Far(x, z)); c++; } off += System.Math.Abs(d / c) / picks.Count; worst = System.Math.Max(worst, System.Math.Abs(d / c)); offFar += df / c / picks.Count; nh++;
		}
		Check(made0 == 0 && nh == 6 && worst < 5 && offFar < 8, $"bigland: 32 km made in {B.Stats["total ms"] / 1000:0.0} s without a region ({made0}); over a region the ground is {off:0.0} m from the coarse map on average (at most {worst:0.0}), the far view {offFar:0.0} m from it at a point");
		// the fresh water (plan BW3): it only runs down, the ground lies under it and beside it no lower, the regions cut it alike, no squares in any shore
		{
			var Rv = B.Rivers; int up = 0, loose = 0, dryN = 0, wetN = 0, leak = 0, bankN = 0; double seam = 0, lakeOff = 0; var ends = Rv.Segs.Select(g => (g.X0, g.Z0)).ToHashSet(); float worstUp = 0;
			foreach (var g in Rv.Segs) { if (g.S1 > g.S0 + 1e-3f) { up++; worstUp = System.Math.Max(worstUp, g.S1 - g.S0); } }
			for (int k = 3; k < Rv.Segs.Length; k += 4) { var g = Rv.Segs[k]; if (!ends.Contains((g.X1, g.Z1)) && Rv.InLake(g.X1, g.Z1, out _) < -0.3f && B.Coarse(g.X1, g.Z1) > B.Sea + 4) loose++; }
			var some = Enumerable.Range(0, 60).Select(k => Rv.Segs[(int)((long)k * Rv.Segs.Length / 60)]).ToList(); var wetList = new System.Collections.Generic.List<string>();
			Jobs.For(some.Count, k => { var g = some[k]; float mx = (g.X0 + g.X1) / 2, mz = (g.Z0 + g.Z1) / 2, s = (g.S0 + g.S1) / 2; if (g.Falls || s < B.Sea + 1) return; float h = L.Height(mx, mz); System.Threading.Interlocked.Increment(ref wetN); if (h > s - 0.15f) System.Threading.Interlocked.Increment(ref dryN);
				for (int a = 0; a < 16; a++) { float x = mx + Mathf.Cos(a * Mathf.Tau / 16) * 60, z = mz + Mathf.Sin(a * Mathf.Tau / 16) * 60; if (!Rv.Nearest(x, z, out float e, out float ss, out _, out int sg) || e < 6 || e > (Rv.Segs[sg].Brook ? 13 : 22) || Rv.InLake(x, z, out _) > -0.2f) continue; System.Threading.Interlocked.Increment(ref bankN); if (L.Height(x, z) < ss - 0.05f) System.Threading.Interlocked.Increment(ref leak); } });
			Check(up == 0 && loose == 0 && Rv.Segs.Length > 500, $"bigland: {Rv.Segs.Length} pieces of river: {up} run uphill (at most {worstUp:0.00} m), {loose} end on dry land"); Check(wetN > 20 && dryN == 0 && leak <= bankN / 50, $"bigland: of {wetN} places in rivers {dryN} have no water over the ground; of {bankN} places on their banks {leak} lie lower than the water");
			// what is drawn of a lake ends at its bank, not on a beach below it
			var over = new System.Collections.Generic.List<(float x, float z, float y)>(); for (float zz = 24; zz < B.W; zz += 48) for (float xx = 24; xx < B.W; xx += 48) if (Rv.InLake(xx, zz, out _) is > -0.12f and < 0.05f && Rv.Level(xx, zz, 13, out float yy, out _, out _, out _) && yy > B.Sea + 0.5f) over.Add((xx, zz, yy)); int spill = 0, tryL = System.Math.Min(300, over.Count);
			Jobs.For(tryL, k => { var o = over[(int)((long)k * over.Count / tryL)]; if (Rv.InLake(o.x, o.z, out _) <= 0 && Rv.Nearest(o.x, o.z, out float e, out _, out _, out _) && e < 0) return; if (Rv.InLake(o.x, o.z, out _) <= -0.04f && L.Height(o.x, o.z) < o.y - 0.1f) System.Threading.Interlocked.Increment(ref spill); });
			Check(tryL > 100 && spill <= tryL / 50, $"bigland: of {tryL} places on the shores of lakes {spill} have its water hanging over lower ground");
			// what boats, bridges and planes ask is what is drawn, and a world from disk has the same rivers
			var again = new Rivers(B, Rivers.Unpack(Rivers.Pack(Rv.Segs)), wp); int asked = 0, other = 0; for (int k = 0; k < Rv.Segs.Length; k += 37) { var g = Rv.Segs[k]; float mx = (g.X0 + g.X1) / 2, mz = (g.Z0 + g.Z1) / 2; if (g.S1 < B.Sea + 0.1f) continue; asked++; var w = B.SampleWater(mx, mz); Rv.Level(mx, mz, 13, out float yy, out _, out _, out _, Rv.Nearest(mx, mz, out _, out _, out _, out int sg) && Rv.Segs[sg].Brook ? 2 : 1); if (w.presence <= 0 || System.Math.Abs(w.surface - yy) > 0.01f || again.At(mx, mz) != Rv.At(mx, mz)) other++; }
			Check(asked > 100 && other == 0, $"bigland: at {asked} places in rivers the water asked for is the water drawn, also from disk ({other} differ)");
			// waterfalls: where the land falls steeply the water comes down in one leap, and the ground with it
			var leaps = Rv.Segs.Where(g => g.Falls).ToList(); var tryF = Enumerable.Range(0, System.Math.Min(30, leaps.Count)).Select(k => leaps[(int)((long)k * leaps.Count / System.Math.Min(30, leaps.Count))]).ToList(); int steep = 0; Jobs.For(tryF.Count, k => { var g = tryF[k]; float d = g.S0 - g.S1, gr = L.Height(g.X0, g.Z0) - L.Height(g.X1, g.Z1); if (d > 2.5f && gr > d * 0.5f) System.Threading.Interlocked.Increment(ref steep); });
			Check(tryF.Count > 5 && steep >= tryF.Count * 0.9, $"bigland: {leaps.Count} waterfalls (highest {(leaps.Count > 0 ? leaps.Max(g => g.S0 - g.S1) : 0):0} m); the ground falls with {steep} of {tryF.Count}; {Rv.Segs.Count(g => g.Brook) / 4} pieces of brook");
			// the map (M) shows them; the sounds tell a brook from a river from a lake
			var mapI = MapImage.Make(B); int onMap = 0, ofMap = 0; foreach (var g in Rv.Segs.Where((g, k) => k % 41 == 0 && !g.Brook && g.S1 > B.Sea + 1)) { int px = (int)((g.X0 + g.X1) / 2 / B.cs), pz = (int)((g.Z0 + g.Z1) / 2 / B.cs); bool blue = false; for (int nb = 0; nb < 9; nb++) { var c = mapI.GetPixel(System.Math.Clamp(px + nb % 3 - 1, 0, B.N - 1), System.Math.Clamp(pz + nb / 3 - 1, 0, B.N - 1)); blue |= c.B > c.R * 1.25f && c.B > c.G; } ofMap++; if (blue) onMap++; }
			bool kinds = Rv.Segs.Where(g => g.S1 > B.Sea + 3).Take(3000).All(g => Rv.Kind((g.X0 + g.X1) / 2, (g.Z0 + g.Z1) / 2) is 1 or 2 or 3) && Rv.Segs.Any(g => g.Brook && Rv.Kind(g.X0, g.Z0) == 3); Check(ofMap > 50 && onMap >= ofMap * 0.97 && kinds, $"bigland: {onMap} of {ofMap} places in rivers are blue on the map; river, brook and lake are told apart: {kinds}");
			// no plains that lie at the level of the sea for kilometres, half drowned
			{ int flat = 0, dry = 0; for (int j = 3; j < B.N - 3; j++) for (int i = 3; i < B.N - 3; i++) { int k = j * B.N + i; if (B.H[k] >= B.Sea) dry++; bool f = true; for (int q = -3; q <= 3 && f; q++) f = System.Math.Abs(B.H[k + q] - B.Sea.Value) < 1.2f && System.Math.Abs(B.H[k + q * B.N] - B.Sea.Value) < 1.2f; if (f) flat++; } double part = flat / (double)dry; Check(part < 0.004, $"bigland: {part:P2} as much ground as there is land lies within 1.2 m of the sea for 200 m on end"); }
			// beaches in the bays, cliffs on the capes: how high the ground gets within 70 m of the water
			var shr = LandLook.Shores(B); float RiseOf(System.Func<float, bool> f) { var l = shr.Where(q => f(q.open)).ToList(); var t = Enumerable.Range(0, 30).Select(k => l[k * l.Count / 30]).ToList(); var r = new float[30]; Jobs.For(30, k => r[k] = LandLook.Rise(B, t[k].x, t[k].z, L.Height)); System.Array.Sort(r); return r[15]; }
			float inBay = RiseOf(q => q is > 0.2f and < 0.36f), atCape = RiseOf(q => q > 0.62f); Check(inBay < 5 && atCape > 11, $"bigland: 70 m from the sea the land is {inBay:0.0} m high in a bay and {atCape:0.0} m on a cape (the middle of 30 each)");
			// what lies on the ground: the same from near (per point) and from afar (the coarse map), sand only by the water, and no tree in it
			{
				var C = B.Cover; var vg = new Vegetation(B, wp); var at = Enumerable.Range(0, 12).Select(k => shr[k * shr.Count / 12]).ToList(); var wood = new int[12]; var wetT = new int[12]; var high = new int[12]; var sandy = new int[12];
				Jobs.For(12, k => { int ti = (int)(at[k].x / Vegetation.TS), tj = (int)(at[k].z / Vegetation.TS); var t = vg.Tile(ti, tj); foreach (var l in t.Trees) for (int q = 0; q + 7 < l.Count; q += 8) { wood[k]++; var w = B.SampleWater(l[q], l[q + 2]); if (w.presence > 0 && w.surface > L.Height(l[q], l[q + 2]) + 0.05f) wetT[k]++; }
					for (int q = 0; q < 1024; q++) { float x = at[k].x + (q % 32 - 16) * 16, z = at[k].z + (q / 32 - 16) * 16, h = L.Height(x, z); if (h < B.Sea + 6 || Rv.Outside(x, z, 0) < 45) continue; high[k]++; if (C.Shore(x, z, h) > 0.3f) sandy[k]++; } });
				Check(wood.Sum() > 60 && wetT.Sum() == 0 && high.Sum() > 1000 && sandy.Sum() == 0, $"bigland: on 12 coasts {wetT.Sum()} of {wood.Sum()} trees stand in water; {sandy.Sum()} of {high.Sum()} places more than 6 m up are sand");
				// a beach ends where the beach ends: a plain that lies low is green further inland
				int low = 0, sandIn = 0, coast = 0, sandBy = 0; var rl = new System.Random(8);
				for (int q = 0; q < 60000; q++) { int ci = rl.Next(4, B.N - 4), cj = rl.Next(4, B.N - 4); if (B.H[cj * B.N + ci] < B.Sea.Value + 0.7f) continue; float ch = 0.7f + 2.3f * rl.NextSingle(), x = (ci + rl.NextSingle()) * B.cs, z = (cj + rl.NextSingle()) * B.cs, h = B.Sea.Value + ch; if (Rv.Outside(x, z, 0) < 45 || Rv.InLake(x, z, out _) > -0.42f) continue; float sf = C.SeaFar(x, z); bool sn = C.Shore(x, z, h) > 0.4f; if (sf > 240) { low++; if (sn) sandIn++; } else if (sf < 60) { coast++; if (sn) sandBy++; } }
				Check(low > 100 && sandIn == 0 && coast > 200 && sandBy > coast / 3, $"bigland: ground of 0.7 to 3 m above the sea is sand at {sandBy} of {coast} places by the sea and {sandIn} of {low} further than 240 m from it");
				double nearF = 0, farF = 0, worstF = 0; foreach (var (i, j) in picks) { double a1 = 0, b1 = 0; for (int q = 0; q < 1024; q++) { float x = i * 2048 + (q % 32) * 64 + 32, z = j * 2048 + (q / 32) * 64 + 32, h = L.Height(x, z), gx = (L.Height(x + 8, z) - L.Height(x - 8, z)) / 16, gz = (L.Height(x, z + 8) - L.Height(x, z - 8)) / 16; var so = C.Soil(x, z, h); a1 += C.Forest(x, z, h, Mathf.RadToDeg(Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz))), so.wet, so.shore, so.depth) / 1024; b1 += B.Data[((int)(z / B.cs) * B.N + (int)(x / B.cs)) * 4 + 3] / 255.0 / 1024; } nearF += a1 / picks.Count; farF += b1 / picks.Count; worstF = System.Math.Max(worstF, System.Math.Abs(a1 - b1)); }
				Check(nearF > 0.05 && worstF < 0.12, $"bigland: forest over 6 regions {nearF:P0} from near and {farF:P0} on the coarse map (at most {worstF:P0} apart)");
			}
			// a river that reaches the sea in a narrow inlet goes on to where there is water all round
			var mouths = Rv.Segs.Where((g, k) => k % 4 == 3 && g.S1 < B.Sea + 0.01f && !ends.Contains((g.X1, g.Z1))).ToList(); var tryM = Enumerable.Range(0, System.Math.Min(40, mouths.Count)).Select(k => mouths[k * mouths.Count / System.Math.Min(40, mouths.Count)]).ToList(); int shut = 0;
			Jobs.For(tryM.Count, k => { var g = tryM[k]; int wetR = 0; for (int a = 0; a < 16; a++) if (L.Height(g.X1 + Mathf.Cos(a * Mathf.Tau / 16) * 40, g.Z1 + Mathf.Sin(a * Mathf.Tau / 16) * 40) < B.Sea) wetR++; if (wetR < 7 || L.Height(g.X1, g.Z1) > B.Sea) System.Threading.Interlocked.Increment(ref shut); });
			Check(tryM.Count > 10 && shut <= tryM.Count / 20, $"bigland: of {tryM.Count} river mouths {shut} do not reach open water");
			var w0 = some.First(g => !g.Brook && g.S0 > B.Sea + 5); B.Rivers = new Rivers(B, Rv.Segs.Where(g => !g.Brook).ToArray(), wp); var sh = LandLook.Piece(B, w0.X0 - 1024, w0.Z0 - 1024, L.Height); Check(sh.Straight is > 0 and < 30, $"bigland: the shores of rivers and lakes there go on in a straight line for {sh.Straight:0} m (squares of the coarse map: 64 and more)"); B.Rivers = Rv;
		}
		// levelling beside a railway looks for its earthworks in the fine cells, also in the far corner of the world
		{ var G = B.G; int fc = G.N - 30; var rc = new Rect2I(fc - 4, fc - 4, 8, 8); bool none = !G.AnyMask(rc); G.SetMask(fc, fc, 9); bool there = G.AnyMask(rc), beside = G.AnyMask(new Rect2I(fc + 6, fc, 4, 4)); G.SetMask(fc, fc, 0); Check(none && there && !beside && G.N > B.N, $"bigland: earthworks in the far corner are found where they are ({none}, {there}, {!beside})"); }
		// villages, quays, lighthouses and wrecks: chosen on the coarse map, put on the real ground as the camera comes near, always in the same place
		{
			(Villages, Coast) Make() { var V = new Villages(); V.Generate(B, wp); var C = new Coast(); Terrain.Planning = true; C.Init(B, V, wp, 1); Terrain.Planning = false; V.Shore = C; return (V, C); }
			var (V1, C1) = Make(); var (V2, C2) = Make(); var hs = C1.H.Take(24).ToList(); var vs = hs.Select(h => h.V).ToList(); string before = ThingsOn(B, vs, hs);
			V1.SiteNow(vs); foreach (var v in Enumerable.Reverse(vs)) V2.SiteNow(new[] { V2.List[V1.List.IndexOf(v)] }); var left = hs.Where(C1.H.Contains).ToList(); string afterS = ThingsOn(B, vs, left); bool sameS = vs.All(v => { var o = V2.List[V1.List.IndexOf(v)]; return o.X == v.X && o.Z == v.Z; }) && left.All(h => C2.H.Exists(q => q.X == h.X && q.Z == h.Z && q.Rot == h.Rot));
			Check(!before.StartsWith("0 of") && !before.Contains($"quays {hs.Count} stand") && left.Count >= 12 && afterS == $"0 of {vs.Count} villages in water, 0 too steep; of {left.Count} quays {left.Count} stand on the shore, {left.Count} reach deep water" && sameS, $"bigland: villages by the sea on the coarse map: {before}. Put on the real ground: {afterS}; the same in any order: {sameS}");
			float worstL = 0; int noL = 0; foreach (var l in C1.L.Take(12).ToList()) { var q = Coast.LightOf(B, l.X, l.Z, l.Rot); if (q == null) noL++; C1.Stand(l, q); worstL = System.Math.Max(worstL, System.Math.Abs(l.Y - B.LandAt(l.X, l.Z))); if (B.WetAt(l.X, l.Z)) noL++; }
			var wr = C1.Wrecks.Where((_, k) => k % (C1.Wrecks.Count / 24 + 1) == 0).ToList(); int high0 = wr.Count(w => B.Sea - B.LandAt(w.X, w.Z) < 4.5f); float offW = 0; C1.Sunk += (w, was) => offW = System.Math.Max(offW, new Vector2(w.X - was.X, w.Z - was.Y).Length()); C1.WrecksNow(wr.Select(w => (w.X, w.Z)).ToList()); int high1 = wr.Count(w => B.Sea - B.LandAt(w.X, w.Z) < 4.5f), hang = wr.Count(w => w.Y - B.LandAt(w.X, w.Z) is < -0.5f or > 4);
			Check(noL == 0 && worstL < 4 && wr.All(w => w.Set) && high1 == 0 && hang == 0 && offW <= 421, $"bigland: 12 lighthouses stand on dry rock (at most {worstL:0.0} m off, {noL} without a place); of {wr.Count} wrecks {high0} lay too shallow by the coarse map, now {high1}, {hang} not on the floor (moved at most {offW:0} m)");
		}
		// nothing on the main thread waits for land: a look reads what is known and asks a worker for the rest; what is chosen all over the world comes out the same whatever is made already
		{
			int fi = 0, fj = 0; for (int k = 0; k < 225 && !(fi > 0); k++) { int i = 1 + k % 14, j = 1 + k / 14; if (j < 15 && !B.Known(i * 2048 + 1024, j * 2048 + 1024) && !L.Has(i * 2048 + 1024, j * 2048 + 1024)) (fi, fj) = (i, j); }
			float ax = fi * 2048 + 1024, az = fj * 2048 + 1024; int n0 = L.Count; float look = B.LookH(ax, az), rough = B.Coarse(ax, az); bool none = fi > 0 && L.Count == n0 && look == rough; B.LookH(ax, az, true); for (int k = 0; k < 600 && !B.Known(ax, az); k++) System.Threading.Thread.Sleep(20); bool then = B.Known(ax, az) && System.Math.Abs(B.LookH(ax, az) - L.Height(ax, az)) < 1.5f;
			var vv = new Villages(); vv.Generate(B, wp); var cc = new Coast(); Dive Deep() { var d = new Dive { T = B, C = cc, S = new Sub { T = B, C = cc }, Seed = 5 }; d.Init(); d.Keep = () => System.Array.Empty<Vector3>(); d.PlaceFerry(); return d; }
			Terrain.Planning = true; cc.Init(B, vv, wp, 1); var d1 = Deep(); var own = d1.Sites.Where(q => q.Own).ToList(); foreach (var q in own.Take(6)) B.G.Sample(q.X + 300, q.Z + 100); var d2 = Deep(); Terrain.Planning = false; bool alike = own.Count > 3 && d2.Sites.Where(q => q.Own).Select(q => (q.X, q.Z)).SequenceEqual(own.Select(q => (q.X, q.Z)));
			var some = own.Where(q => q.Ferry || q.Ship).Concat(own).Distinct().Take(6).ToList(); d1.BedNow(some.Select(q => (q.X, q.Z)).ToList()); int hang = some.Count(q => !q.Bedded || System.Math.Abs(q.Y - (q.Ship || q.Ferry ? 0 : 2.6f) - B.LandAt(q.X, q.Z)) > 2.5f); var at = own.Select(q => (q.X, q.Z)).ToList(); d1.Init(); bool stay = d1.Sites.Where(q => q.Own).Select(q => (q.X, q.Z)).SequenceEqual(at);
			Check(none && then, $"bigland: a look at land that is not made waits for nothing ({none}), a worker makes it ({then})"); Check(alike && stay && hang == 0, $"bigland: {own.Count} deep wrecks and the ferry: the same places whatever is made ({alike}), {hang} of {some.Count} not on the real floor, there again when a save is opened ({stay})");
			var rq = new System.Random(4); int other = 0, on = 0; for (int k = 0; k < 4000; k++) { var h = cc.H[rq.Next(cc.H.Count)]; float x = h.X + rq.Next(-40, 40), z = h.Z + rq.Next(-40, 40); bool slow = cc.H.Exists(o => System.Math.Abs(o.X - x) < 20 && System.Math.Abs(o.Z - z) < 20) || cc.L.Exists(o => System.Math.Abs(o.X - x) < 12 && System.Math.Abs(o.Z - z) < 12); if (slow) on++; if (slow != cc.StandsAt(x, z)) other++; }
			Check(on > 300 && other == 0, $"bigland: where quays and lighthouses stand is found by a table ({on} of 4000 places, {other} wrong)");
		}
		// the mountains of a finished big world have slopes, valleys and streams like those of 8 km, not a smooth heap with noise and holes
		foreach (var hi in B.Islands.OrderByDescending(o => o.H).Take(3)) { var big = LandLook.Piece(B, (float)hi.px - 1024, (float)hi.pz - 1024, L.Height); Check(big.S128 is > 0.1 and < 0.4 && big.S512 > 0.08 && big.Sunk < 0.01 && big.Streams > 0.6, $"bigland: 4 km² round a peak of {hi.H:0} m: {big}"); }
		int had = L.Count; Terrain.Planning = true; double gap = 0; int bare = 0; for (int k = 0; k < 500; k++) { float x = 3000 + rnd.NextSingle() * 26000, z = 3000 + rnd.NextSingle() * 26000; if (B.G.HasAt(x, z)) continue; bare++; gap = System.Math.Max(gap, System.Math.Abs(B.SampleH(x, z) - B.Coarse(x, z))); } Terrain.Planning = false; int after = L.Count; float hx = picks[0].i * 2048 + 700, hz = picks[0].j * 2048 + 700; bool exact = System.Math.Abs(B.SampleH(hx, hz) - L.Height(hx, hz)) < 1.5f;
		Check(after == had && gap == 0 && bare > 450 && exact, $"bigland: giving 500 things a place all over the world makes no land ({after - had} regions; {gap:0.0} m from the coarse map); after that the ground is read as it is ({B.SampleH(hx, hz):0.0} m, {L.Height(hx, hz):0.0})");
		var pg = L.Page(picks[0].i * 2048 + 512, picks[0].j * 2048 + 512, 64, 4); double dp = 0; for (int k = 0; k < 64 * 64; k += 7) dp = System.Math.Max(dp, System.Math.Abs(pg[k] - L.Height(picks[0].i * 2048 + 512 + (k % 64 + 0.5f) * 4, picks[0].j * 2048 + 512 + (k / 64 + 0.5f) * 4))); Check(dp < 0.01, $"bigland: the pages to build on are that same ground ({dp:0.0000} m)");
		// from disk: the same to the last bit, and no more kept in memory than the ceiling
		var dir = ProjectSettings.GlobalizePath("user://cache/land-selftest"); try { System.IO.Directory.Delete(dir, true); } catch { } var w1 = new RegionSet(wp, B) { Dir = dir }; var w2 = new RegionSet(wp, B) { Dir = dir }; var (pi, pj) = picks[1]; var m1 = w1.Get(pi, pj); var m2 = w2.Get(pi, pj); long size = System.IO.Directory.Exists(dir) ? new System.IO.DirectoryInfo(dir).GetFiles().Sum(o => o.Length) : 0;
		Check(w1.Made == 1 && w2.Read == 1 && w2.Made == 0 && m1.H.SequenceEqual(m2.H) && m1.H.SequenceEqual(L.Get(pi, pj).H) && size is > 1000 and < 250000, $"bigland: a region from disk is the same as made ({size / 1000} KB)"); try { System.IO.Directory.Delete(dir, true); } catch { }
		var sp = new WorldParams { seed = 7, landGen = 1 }; WorldParams.Presets[5].set(sp); sp.worldSize = 131072; var seaSet = new RegionSet(sp); int[] free = Enumerable.Range(0, 64 * 64).Where(k => seaSet.Fn.At((k % 64 + 0.5) * 2048, (k / 64 + 0.5) * 2048).land <= 0 && (k % 64 is 0 or 63 || k / 64 is 0 or 63)).ToArray(); foreach (int turn in new[] { 0, 1, 2 }) foreach (int k in free) seaSet.Get(k % 64 + turn * 100, k / 64); Check(free.Length > 150 && seaSet.Made > RegionSet.Max && seaSet.Count <= RegionSet.Max, $"bigland: {seaSet.Made} regions made, {seaSet.Count} kept (at most {RegionSet.Max})");
		var js = Saves.ToJson(Capture()); var oldS = Saves.FromJson(js.Replace("\"landGen\":1", "\"other\":1")); bool oldOnes = new WorldParams().landGen == null && World.P.landGen == 1 && World.T.Land == null && Saves.FromJson(js).World.landGen == 1 && oldS.World.landGen == null; var tiny = World.P.Clone(); tiny.worldSize = 2048; var t1 = WorldGen.Generate(tiny); tiny.landGen = null; var t2 = WorldGen.Generate(tiny);
		Check(oldOnes && t1.H.SequenceEqual(t2.H) && t1.Data.SequenceEqual(t2.Data), $"bigland: a new game has the new land, a save from before keeps the old ({oldOnes}); a world with cells of 8 m or less is the same with and without");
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
		{ string sh = FileAccess.GetFileAsString("res://shaders/terrain.gdshaderinc"); int v0 = sh.IndexOf("void vertex()"), v1 = sh.IndexOf("vec3 srgb("); string vx = v0 >= 0 && v1 > v0 ? sh[v0..v1] : ""; Check(vx.Contains("MAIN_CAM_INV_VIEW_MATRIX[3].xyz + world_origin") && !vx.Contains("distance(CAMERA_POSITION_WORLD"), "land: the ground has the same shape in its shadow as in the picture (or it throws shadows on itself)"); }
		var p = LandLook.Places(World.T).Select(q => q.name).ToList(); Check(p.Contains("mountain") && p.Contains("plain") && p.Contains("coast"), $"land: places to look at in this world: {string.Join(", ", p)}");
	}
}
