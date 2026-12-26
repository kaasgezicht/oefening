using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13M: what the weather does (self-test "forecast")
public partial class Main
{
	async System.Threading.Tasks.Task TestForecast(Action<bool, string> Check)
	{
		var W = World.Weather; var M = W.Map; var saved = W.Save(); var cur = W.Cur.Copy(); float wet0 = W.Wet, h0 = Clock.TimeOfDay, ts0 = Clock.TimeSpeed; string se0 = Clock.Season; var sw0 = (float[])W.SeasonW.Clone(); int sp0 = Clock.Speed; double t0 = W.T; Clock.Speed = 0; Clock.Season = "summer"; W.SeasonW = new float[] { 0, 1, 0, 0 };
		var at = new Vector3(World.T.W / 2, 0, World.T.W / 2);
		async System.Threading.Tasks.Task Upto(Func<bool> f) { for (ulong t = Time.GetTicksMsec(); !f() && Time.GetTicksMsec() - t < 3000;) await Frames(1); }
		// ---- the forecast against what comes, played second by second with the clock
		W.Mode = "moving"; int right = 0, all = 0, changed = 0; string wrong = null;
		foreach (float rate in new[] { 30f, 120f }) foreach (var (_, h) in Ui.ForecastHours) for (int k = 0; k < 6; k++)
		{
			W.T = 5000 + k * 7777 + h * 321; Clock.TimeSpeed = rate; float from = k * 4 + 1.3f; Clock.TimeOfDay = from; W.Look(at, 1000); string said = W.Forecast(at.X, at.Z, h), was = W.Name; float secs = h * 3600 / rate; int n = (int)MathF.Ceiling(secs / 2); for (int i = 1; i <= n; i++) { Clock.TimeOfDay = (from + h * i / n) % 24; W.Step(secs / n); }
			all++; if (W.Name == said) right++; else wrong ??= $"{h} h at {rate}×: said {said}, came {W.Name}"; if (W.Name != was) changed++;
		}
		Check(right >= all - 1 && changed > all / 4, $"forecast: right {right} of {all} times ({changed} times something else than before){(wrong == null ? "" : ": " + wrong)}");
		// ---- in the clock's panel: there, right, and other words when nothing can be told
		Clock.TimeSpeed = 30; ui.CloseSheet(); bool vis = ui.Visible; ui.Visible = true; ui.ShowClock(); await Frames(3); string Line() => ui.FindChildren("*", "Label", true, false).OfType<Label>().Select(l => l.Text).FirstOrDefault(t => t.StartsWith("In 3 hours") || t.StartsWith("No ")) ?? "none"; bool Right() => Ui.ForecastHours.All(q => Line().Contains($"{q.name} {W.Forecast(W.Here.X, W.Here.Z, q.h)}")); await Upto(Right); string l1 = Line(); bool ok = Right(); W.Mode = "auto"; await Upto(() => Line() != l1); string l2 = Line(); W.Mode = "rain"; W.Name = "rain"; await Upto(() => Line() != l2); string l3 = Line(); ui.CloseSheet(); ui.Visible = vis;
		Check(ok && l2.StartsWith("No forecast") && l3.StartsWith("No change"), $"forecast: the clock's panel says \"{l1}\"; changing by itself \"{l2}\"; fixed \"{l3}\"");
		// ---- the map: patches where it rains and nowhere else, a name on the big ones; they move with the wind
		{
			float size = World.T.W; var st = new Weather.State(); double t = 0; List<MapView.WxSpot> spots = null; byte[] px = null; for (t = 3000; t < 400000; t += 500) { (px, spots) = MapView.Falling(M, t, W.SeasonW, 1, 0, size); if (spots.Count > 0) break; } int off = 0, N = MapView.WN; for (int i = 0; i < N * N; i += 7) { M.Get((i % N + 0.5f) * size / N, (i / N + 0.5f) * size / N, t, W.SeasonW, 1, st); bool wet = st.Rain > 0.1f || st.Snow > 0.1f; if (wet != px[i * 4 + 3] > 10) off++; }
			bool named = spots.Count > 0 && spots.All(s => { M.Get(s.At.X, s.At.Y, t, W.SeasonW, 1, st); return s.Name == "Rain" ? st.Rain > 0.3f : s.Name == "Storm" ? st.Storm > 0.4f : st.Snow > 0.3f; });
			W.Mode = "moving"; W.T = t; ui.ShowMap(); await Frames(3); for (ulong q = Time.GetTicksMsec(); ui.MapNow?.WxSpots.Count == 0 && Time.GetTicksMsec() - q < 6000;) await Frames(1); bool shown = ui.MapNow?.WxShown == true && ui.MapNow.WxSpots.Count > 0; ui.OnKey(new InputEventKey { Keycode = Key.Key7, Pressed = true }); await Frames(2); bool hid = ui.MapNow?.WxShown == false; ui.OnKey(new InputEventKey { Keycode = Key.Key7, Pressed = true }); await Frames(2); bool again = ui.MapNow?.WxShown == true; W.Mode = "fair"; await Frames(2); bool none = ui.MapNow?.WxShown == false; ui.CloseSheet(); await Frames(2);
			Check(off == 0 && named && shown && hid && again && none, $"forecast: on the map {spots.Count} named patches ({string.Join(", ", spots.Select(s => s.Name))}), {off} places wrong; shown {shown}, 7 hides it {hid} and brings it back {again}; not with weather that is the same everywhere {none}");
		}
		// ---- a rainbow after a shower that has moved on, with a low sun
		{
			W.Mode = "moving"; for (float h = 13; h < 22; h += 0.1f) { Sky.TimeOfDay = Clock.TimeOfDay = h; if (W.SunY() < 0.35f) break; } double wet = -1; for (double t = 1000; t < 600000 && wet < 0; t += 30) { var a = new Weather.State(); var b = new Weather.State(); M.Get(at.X, at.Z, t, W.SeasonW, 1, a); M.Get(at.X, at.Z, t + 100, W.SeasonW, 1, b); if (a.Rain > 0.6f && b.Rain < 0.03f && b.Overcast < 0.6f) wet = t; }
			await Frames(3);
			W.T = wet - 20; W.Look(at, 1000); W.Rainbow = 0; float best = 0; for (int i = 0; i < 260; i++) { W.Step(1); best = Math.Max(best, W.Rainbow); } Check(wet > 0 && best > 0.4f, $"forecast: a rainbow ({best:0.00}) when a shower has passed and the sun stands low (from {wet:0} s, sun {World.Weather.SunY():0.00})");
		}
		W.Load(saved); W.Cur = cur; W.Wet = wet0; W.T = t0; Clock.Season = se0; W.SeasonW = sw0; Clock.TimeOfDay = h0; Clock.TimeSpeed = ts0; Clock.Speed = sp0; await Frames(2);
	}

	async System.Threading.Tasks.Task TestRough(Action<bool, string> Check)
	{
		bool m0 = Trains.MistOn, r0 = Plane.RoughOn;
		// ---- trains in thick mist: slower, says why; crackers once before a red signal; nothing of it with the setting off
		{
			(float top, string says, int bangs, bool stood) Ride(bool on, float mist)
			{
				Trains.MistOn = on; var (n, T) = PassingLine(2400, new[] { (1000f, 1400f) }, new[] { 60f, 2300f }); T.MistAt = (_, _) => mist; int bangs = 0; T.Crackers += _ => bangs++;
				var o = T.Add(new Vector3(1900, 0, 0), 1); o.Auto = false; o.Throttle = 0; o.Brake = 1; var t = T.Add(new Vector3(300, 0, 0), 2); T.AddStop(t, n.Stations[0]); T.AddStop(t, n.Stations[1]); t.LastStation = n.Stations[0].Id; t.OrderIdx = 1; t.AutoKmh = 60; float top = 0; string says = ""; bool stood = false;
				for (int i = 0; i < 2400; i++) { T.Step(0.1); top = Math.Max(top, t.Kmh * (i > 200 ? 1 : 0)); if (t.Status.Contains("mist")) says = t.Status; stood |= i > 300 && t.Status.Contains("Waiting") && t.Kmh < 0.1f; } return (top, says, bangs, stood);
			}
			var clear = Ride(true, 0); var thick = Ride(true, 1); var off = Ride(false, 1);
			Check(thick.top < clear.top * 0.7f && thick.top > clear.top * 0.5f && thick.says != "" && thick.bangs == 1 && thick.stood && clear.bangs == 0 && clear.says == "" && MathF.Abs(off.top - clear.top) < 0.5f && off.bangs == 0 && off.says == "", $"rough: in thick mist {thick.top:0} km/h where it did {clear.top:0} (\"{thick.says}\"), {thick.bangs} time crackers before the red signal it stops at ({thick.stood}); with the setting off {off.top:0} km/h and {off.bangs}");
		}
		// ---- aircraft in a storm: thrown about, but it stays up by itself with easy controls; calm with the setting off, in fair weather and on the ground
		{
			var PL = World.Plane; var T = World.T; var st0 = PL.Storminess; var was = (PL.K, PL.P, PL.Q, PL.V, PL.W, PL.On, PL.Thr, PL.Gear, PL.GearPos, PL.Crashed, PL.Easy, PL.OnWater); PL.On = true; PL.Easy = true; PL.OnWater = false;
			(float sway, float drop, bool crash, float gust) Fly(bool on, float storm, Plane.Spec k)
			{
				Plane.RoughOn = on; PL.Storminess = () => storm; PL.K = k; PL.P = new Vector3(T.W / 2, 1500, T.W / 2); PL.Q = Quaternion.Identity; PL.V = new Vector3(60, 0, 0); PL.W = Vector3.Zero; PL.Gear = 0; PL.GearPos = 0; PL.Crashed = false; PL.Thr = 0.7f; PL.Pitch = PL.Roll = PL.Yaw = 0; PL.OnG = 0; float a = 0, g = 0, lo = 1e9f; for (int i = 0; i < 300; i++) PL.Update(0.02f); Vector3 v = PL.V; for (int i = 0; i < 2000; i++) { PL.Update(0.02f); a += (PL.V - v).Length(); v = PL.V; g = Math.Max(g, PL.Gust.Length()); lo = Math.Min(lo, PL.P.Y); } return (a / 40, 1500 - lo, PL.Crashed, g);
			}
			var calm = Fly(true, 0, Plane.CL415); var storm = Fly(true, 1, Plane.CL415); var off = Fly(false, 1, Plane.CL415);
			Check(storm.gust is > 3 and < 14 && storm.sway > calm.sway + 0.8f && !storm.crash && storm.drop < calm.drop + 250 && off.gust == 0 && MathF.Abs(off.sway - calm.sway) < 0.01f && calm.gust == 0, $"rough: in a storm gusts up to {storm.gust:0.0} m/s shake the plane ({storm.sway:0.0} m/s², calm {calm.sway:0.0}), it stays up with hands off (lowest {storm.drop:0} m below where it began, calm {calm.drop:0}); with the setting off {off.gust:0}");
			(PL.K, PL.P, PL.Q, PL.V, PL.W, PL.On, PL.Thr, PL.Gear, PL.GearPos, PL.Crashed, PL.Easy, PL.OnWater) = was; PL.OnG = 0; PL.Storminess = st0;
		}
		// ---- the wind: smoke, the smoke of fires and the windsock go the way it blows, further when it blows harder
		{
			var w = new Vector2(3, -4); var a = TrainView.SmokeDrift(w, 0.3f); var b = TrainView.SmokeDrift(w, 1.4f); bool way = b.X > 0 && b.Z < 0 && MathF.Abs(b.X / b.Z + 0.75f) < 0.01f && new Vector2(b.X, b.Z).Length() > 2.5f * new Vector2(a.X, a.Z).Length();
			var W = World.Weather; string md = W.Mode, nm = W.Name; W.SetNow("storm"); W.Mode = "storm"; await Frames(3); var s1 = World.TrainsView.SmokePull; W.SetNow("clear"); W.Mode = "clear"; await Frames(3); var s2 = World.TrainsView.SmokePull; W.Mode = md; W.SetNow(nm); W.Mode = md; float f1 = new Vector2(s1.X, s1.Z).Length(), f2 = new Vector2(s2.X, s2.Z).Length();
			var T0 = World.T; var av = World.AirView; var strip = new Air.Strip { X = T0.W / 2, Z = T0.W / 2, H = 0.7f, M = 900, C = 60, N = 9 }; World.Air.List.Add(strip); av._Process(0); int socks = 0, strips = World.Air.List.Count; foreach (var k in av.FindChildren("Sock", "", true, false).OfType<Node3D>()) { var d = k.GlobalBasis * Vector3.Right; var c = World.Clouds.Wind.Normalized(); if (new Vector2(d.X, d.Z).Normalized().Dot(c) > 0.99f) socks++; } World.Air.List.Remove(strip); av._Process(0);
			Check(way && f1 > 1.5f * f2 && socks == strips && strips > 0, $"rough: smoke goes with the wind ({f1:0.0} in a storm, {f2:0.0} in clear weather); {socks} of {strips} windsocks point down the wind");
		}
		Trains.MistOn = m0; Plane.RoughOn = r0;
	}
}
