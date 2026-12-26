using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Trein;

// Gameplay play-throughs (--play=rail): the game played through its own tools, the way a player does it, checking each result and
// taking a picture of each step (one contact sheet). Rail: a route between two villages with the route tool (taps on the screen),
// stations at both ends with the station tool, a train with orders that has to run both ways and carry people, a branch from
// the middle of the line to a third village with its own station, signals, a second train, and both trains finding their way
// through the junction with no deadlock. Also checks the earthworks: no track under water off a bridge, grades within limits.
public partial class Main
{
	readonly List<(string name, Image img)> playShots = new();
	int playFails;
	void PlayCheck(bool ok, string what) { if (!ok) playFails++; Log.Info((ok ? "ok   " : "FAIL ") + "play: " + what); }
	async Task PlayShot(string name, Vector3 at, float dist, float pitch, float yaw)
	{
		Cam.Follow = null; Cam.Goal = null; Cam.Target = at; Cam.Dist = dist; Cam.Pitch = pitch; Cam.Yaw = yaw; await Frames(4); Props.Update(Cam.World, 1, true); await Frames(40);
		playShots.Add((name, GetViewport().GetTexture().GetImage()));
	}
	Vector3 OnGround(Vector2 p) => new(p.X, World.T.SampleH(p.X, p.Y), p.Y);

	async Task TapAt(Vector3 world)
	{
		Cam.Follow = null; Cam.Goal = null; Cam.Target = world; Cam.Dist = 260; Cam.Pitch = 0.9f; await Frames(6);
		Builder.Tap(Cam.Unproject(world)); await Frames(3);
	}

	public async Task PlayRail(string sheet)
	{
		var VL = World.Villages; var net = World.Net; var b = Builder; ui.Visible = true; Clock.Speed = 0;
		// two villages 1.5–3.5 km apart, on land, and a third near the middle of them
		Village A = null, B = null, C = null; float best = 1e9f;
		foreach (var v in VL.List) foreach (var w in VL.List)
			{
				if (v == w || !v.Ready || !w.Ready) continue; float d = new Vector2(v.X - w.X, v.Z - w.Z).Length();
				if (d < 1500 || d > 3500) continue; float sc = MathF.Abs(d - 2300); if (sc < best) { best = sc; A = v; B = w; }
			}
		if (A == null) { PlayCheck(false, "two villages 1.5–3.5 km apart"); return; }
		var mid = new Vector2((A.X + B.X) / 2, (A.Z + B.Z) / 2);
		C = VL.List.Where(v => v != A && v != B && v.Ready).OrderBy(v => new Vector2(v.X - mid.X, v.Z - mid.Y).Length()).FirstOrDefault();
		Log.Info($"play: {A.Name} → {B.Name} ({best + 2300:0} m), branch to {C?.Name}");
		// stops just outside each village, on the side facing the other
		Vector2 Outside(Village v, Village to) { var d = new Vector2(to.X - v.X, to.Z - v.Z).Normalized(); return new Vector2(v.X, v.Z) + d * (v.R + 70); }
		var pA = Outside(A, B); var pB = Outside(B, A);

		// ---- 1. the route tool: tap A, tap B, wait for the search, build it
		OpenBuild(); b.SetTool(BuildTool.Mode.Route); await Frames(2);
		int seg0 = net.Segs.Count; double cash0 = World.Money.Cash;
		await TapAt(OnGround(pA)); await TapAt(OnGround(pB));
		ulong t0 = Time.GetTicksMsec(); while (b.Busy && Time.GetTicksMsec() - t0 < 60000) await Frames(5);
		PlayCheck(b.Plan != null && b.Plan.Ok, $"route A→B found in {(Time.GetTicksMsec() - t0) / 1000.0:0.0} s: {b.Info}");
		if (b.Plan == null || !b.Plan.Ok) { await PlayShot("route failed", OnGround(mid), 1800, 1.1f, 0.3f); SaveSheet(sheet); return; }
		var planLen = b.Plan.Pieces.Sum(p => p.L); b.Confirm(); await Frames(10); World.Money.Check(net, World.Trains);   // (paid as the clock runs: every 10 ticks)
		PlayCheck(net.Segs.Count > seg0 && World.Money.Cash < cash0, $"route built: {net.Segs.Count - seg0} pieces, {planLen:0} m for {(pB - pA).Length():0} m, cost € {Money.F(cash0 - World.Money.Cash)}");
		// earthworks and grades along the new line
		{
			float maxG = 0, wetM = 0; var segs = net.Segs.Skip(seg0).ToList();
			foreach (var s in segs)
				for (float t = 0; t < s.L; t += 5)
				{
					float y0 = TrackGeo.Y(s, t), y1 = TrackGeo.Y(s, Math.Min(s.L, t + 5)); maxG = Math.Max(maxG, MathF.Abs(y1 - y0) / Math.Max(0.01f, Math.Min(5, s.L - t)));
					var q = TrackGeo.Point(s, t); var w = TrackGeo.Water0(q.x, q.z); var sp = TrackGeo.SpanAt(s.Spans, t);
					if (w.presence > 0 && w.surface > y0 - 0.5f && (sp == null || sp.Type != 'b')) wetM += 5;
				}
			PlayCheck(maxG < 0.065f, $"line grades: steepest {maxG * 100:0.0} %");
			PlayCheck(wetM == 0, $"no track in water off a bridge ({wetM:0} m)");
		}
		await PlayShot("1 route A–B", OnGround(mid), (pB - pA).Length() * 0.75f, 1.0f, 0.4f);

		// ---- 2. the station tool: a station on the line near each village
		// like a player: the spot on the new line nearest the village first, then the next ones along it, until one is level enough
		async Task<Station> Build(Vector2 near)
		{
			var spots = new List<(Seg s, float t, float d)>();
			foreach (var s in net.Segs.Skip(seg0)) for (float t = Math.Min(4, s.L / 2); t < s.L - 2; t += 12) { var q = TrackGeo.Point(s, t); spots.Add((s, t, new Vector2(q.x - near.X, q.z - near.Y).Length())); }
			int tries = 0; string why = "";
			foreach (var (s, t, d) in spots.Where(q => q.d < 900).OrderBy(q => q.d))
			{
				if (tries++ > 25) break; var q = TrackGeo.Point(s, t); var at = new Vector3(q.x, TrackGeo.Y(s, t), q.z); int n0 = net.Stations.Count;
				b.SetTool(BuildTool.Mode.Station); Cam.Follow = null; Cam.Goal = null; Cam.Target = at; Cam.Dist = 200; Cam.Pitch = 0.9f; await Frames(6);
				b.Tap(Cam.Unproject(at)); await Frames(2); why = b.Info; b.Confirm(); await Frames(2);
				if (net.Stations.Count > n0) { Log.Info($"play: station after {tries} tries, {d:0} m from the village edge"); return net.Stations.Last(); }
				b.Discard();
			}
			Log.Info($"play: no station spot within 900 m after {tries} tries (last: {why})"); return null;
		}
		var sA = await Build(pA); await Frames(5); var sB = await Build(pB); await Frames(5);
		PlayCheck(sA != null && sB != null, $"stations built: {sA?.Name ?? "none"} and {sB?.Name ?? "none"} ({b.Info})");
		if (sA == null || sB == null) { SaveSheet(sheet); return; }
		{ var f = net.StationFrame(sA).Value; await PlayShot("2 station A", f * new Vector3(0, 3, 8), 90, 0.45f, MathF.Atan2(-f.Basis.Z.X, -f.Basis.Z.Z) + 0.6f); }
		b.Close(); ui.Visible = true;

		// ---- 3. a train with orders A ↔ B: it has to run both ways and carry people
		var pa = TrackGeo.Point(net.SegById(sA.Seg), sA.T); Cam.Target = new Vector3(pa.x, 0, pa.z);
		var tr = World.Trains.Add(Cam.Target, 3); PlayCheck(tr != null, $"a train bought at {sA.Name}");
		if (tr == null) { SaveSheet(sheet); return; }
		tr.Orders = new() { sA.Id, sB.Id }; tr.OrderIdx = 0; World.Trains.Waiting[sA.Id] = 40; World.Trains.Waiting[sB.Id] = 40;
		var visits = new List<int>(); int carried = 0;
		void OnStop(Train t, Station st, int off, int on) { if (t == tr) { visits.Add(st.Id); carried += off; } }
		World.Trains.Stopped += OnStop;
		double sim = 0; for (; sim < 1800 && !(visits.Count(i => i == sB.Id) >= 1 && visits.Count(i => i == sA.Id) >= 2); sim += 0.1) World.Trains.Step(0.1);
		PlayCheck(visits.Contains(sB.Id) && visits.Count(i => i == sA.Id) >= 2, $"the train ran {sA.Name} → {sB.Name} → {sA.Name} in {sim / 60:0.0} game minutes (stops: {string.Join(" → ", visits.Select(i => net.Stations.First(s => s.Id == i).Name))}), status {tr.Status}");
		PlayCheck(carried > 0 && tr.Earned > 0, $"it carried {carried} people and earned € {Money.F(tr.Earned)}");
		await PlayShot("3 train at a station", tr.Pose[0].Origin, 60, 0.5f, MathF.Atan2(-tr.Pose[0].Basis.Z.X, -tr.Pose[0].Basis.Z.Z) - 0.5f);

		// ---- 4. a branch from the middle of the line to a third village, with a station
		if (C != null)
		{
			OpenBuild(); b.SetTool(BuildTool.Mode.Route); await Frames(2); int seg1 = net.Segs.Count, j0 = net.Junctions().Count();
			Seg sm = null; float tm = 0, dm = 1e9f;
			foreach (var s in net.Segs.Skip(seg0)) for (float t = 40; t < s.L - 40; t += 10) { var q = TrackGeo.Point(s, t); float d = new Vector2(q.x - mid.X, q.z - mid.Y).Length(); if (d < dm) { dm = d; sm = s; tm = t; } }
			var qm = TrackGeo.Point(sm, tm); var pC = Outside(C, A);
			await TapAt(new Vector3(qm.x, TrackGeo.Y(sm, tm), qm.z)); await TapAt(OnGround(pC));
			t0 = Time.GetTicksMsec(); while (b.Busy && Time.GetTicksMsec() - t0 < 60000) await Frames(5);
			bool found = b.Plan != null && b.Plan.Ok; PlayCheck(found, $"branch route from the middle of the line to {C.Name}: {b.Info}");
			if (found)
			{
				b.Confirm(); await Frames(10);
				PlayCheck(net.Junctions().Count() > j0, $"the branch makes a junction ({net.Junctions().Count() - j0} new, {net.Segs.Count - seg1} pieces)");
				{ float mg = 0; Vector2 at = default; foreach (var s in net.Segs.Skip(seg1)) for (float t = 0; t + 5 <= s.L; t += 5) { float g = MathF.Abs(TrackGeo.Y(s, t + 5) - TrackGeo.Y(s, t)) / 5; if (g > mg) { mg = g; var q = TrackGeo.Point(s, t); at = new Vector2(q.x, q.z); } }
				  PlayCheck(mg < 0.065f, $"branch grades: steepest {mg * 100:0.0} % (at {at.X:0},{at.Y:0}, {new Vector2(at.X - qm.x, at.Y - qm.z).Length():0} m from the junction)"); }
				int segB = seg1; seg0 = segB; var sC = await Build(pC); await Frames(5);
				PlayCheck(sC != null, $"station at {C.Name}: {sC?.Name ?? b.Info}");
				b.Close(); ui.Visible = true;
				await PlayShot("4 junction", new Vector3(qm.x, TrackGeo.Y(sm, tm), qm.z), 160, 0.9f, 0.5f);
				if (sC != null)
				{
					// ---- 5. a second train A ↔ C through the junction; both run together
					var pc = TrackGeo.Point(net.SegById(sC.Seg), sC.T); var tr2 = World.Trains.Add(new Vector3(pc.x, 0, pc.z), 2); PlayCheck(tr2 != null, $"a second train bought at {sC.Name}");
					if (tr2 != null)
					{
						tr2.Orders = new() { sA.Id, sC.Id }; tr.Orders = new() { sA.Id, sB.Id }; World.Trains.Waiting[sC.Id] = 40;
						var v2 = new List<int>(); visits.Clear(); void OnStop2(Train t, Station st, int off, int on) { if (t == tr2) v2.Add(st.Id); }
						World.Trains.Stopped += OnStop2;
						for (sim = 0; sim < 2400 && !(v2.Contains(sC.Id) && visits.Contains(sB.Id) && v2.Count(i => i == sA.Id) >= 1); sim += 0.1) World.Trains.Step(0.1);
						PlayCheck(v2.Contains(sC.Id), $"train 2 found its way through the junction to {C.Name} ({string.Join(" → ", v2.Select(i => net.Stations.First(s => s.Id == i).Name))})");
						PlayCheck(visits.Contains(sB.Id), $"train 1 still runs to {B.Name} past the junction ({string.Join(" → ", visits.Select(i => net.Stations.First(s => s.Id == i).Name))}), {sim / 60:0} game minutes, statuses: {tr.Status} / {tr2.Status}");
						World.Trains.Stopped -= OnStop2;
					}
				}
			}
			else { b.Discard(); b.Close(); }
		}
		World.Trains.Stopped -= OnStop;
		await PlayShot("5 the network", OnGround(mid), (pB - pA).Length() * 0.8f, 1.2f, 0.4f);
		SaveSheet(sheet);
		GD.Print(playFails == 0 ? "PLAY OK" : $"PLAY FAILED: {playFails}");
	}

	static bool args1280 => OS.GetCmdlineUserArgs().Contains("--sheetbig");   // (one picture above the other, at full size)
	void SaveSheet(string path)
	{
		if (path == null || playShots.Count == 0) return; int w = args1280 ? 1280 : 640, h = w * 5 / 8, cols = args1280 ? 1 : 2, rows = (playShots.Count + cols - 1) / cols;
		var sheet = Image.CreateEmpty(w * cols, h * rows, false, Image.Format.Rgb8);
		for (int i = 0; i < playShots.Count; i++) { var im = (Image)playShots[i].img.Duplicate(); im.Convert(Image.Format.Rgb8); im.Resize(w, h); sheet.BlitRect(im, new Rect2I(0, 0, w, h), new Vector2I(i % cols * w, i / cols * h)); }
		sheet.SavePng(path); Log.Info($"play: sheet {path} ({playShots.Count} pictures)");
	}
}
