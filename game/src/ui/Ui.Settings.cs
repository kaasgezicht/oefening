using Godot;
using System;
using System.Linq;

namespace Trein;

// The settings in tabs: Picture (quality, light, distances; the separate light parts under "Fine-tuning"), Speed (core/Speed.cs: what may
// look a little less), Play (rules, new track, time and weather), Sound, Screen (text, measurements, town badges). A change works at once.
public partial class Ui
{
	static readonly float[] GradeSteps = { 0.02f, 0.03f, 0.04f, 0.06f, 0.1f, 0.2f, 0.5f, 1f }, RadiusSteps = { 20, 50, 80, 100, 150, 200, 300, 400 };
	static readonly (string id, string title)[] SettingsTabs = { ("picture", "Picture"), ("speed", "Speed"), ("play", "Play"), ("sound", "Sound"), ("screen", "Screen") };
	string settingsTab = "picture";

	/// tab: one of SettingsTabs, or "light" (the fine-tuning page behind Picture); null: where it was last open
	public void ShowSettings(Action back, string tab = null)
	{
		if (tab == "light" || SettingsTabs.Any(t => t.id == tab)) settingsTab = tab; bool fine = settingsTab == "light"; var D = Settings.D;
		void Again() => ShowSettings(back);
		var page = Sheet("Settings", onClose: fine ? () => ShowSettings(back, "picture") : back, wide: 960, tabs: SettingsTabs, tab: fine ? "picture" : settingsTab, go: t => ShowSettings(back, t)); var (a, b) = Cols(page);
		void Changed(bool drawing) { if (drawing) D.Quality = "custom"; Settings.Save(); main.ApplySettings(); }
		HFlowContainer Row(VBoxContainer to) { var f = Flow(to); f.AddThemeConstantOverride("h_separation", (int)(4 * S)); f.AddThemeConstantOverride("v_separation", (int)(4 * S)); return f; }
		void Pick(HFlowContainer to, string name, bool on, Action set) { var q = Btn(name, set, primary: on, small: true, wrap: false); q.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; to.AddChild(q); }
		void Restart(VBoxContainer to)
		{
			if (!Settings.NeedsRestart) return; to.AddChild(Text(D.BestLight ? "These lighting parts need a different renderer: they start after a restart." : "The faster renderer comes back after a restart.", 13));
			to.AddChild(Btn("Restart now", () => { main.Autosave(); Settings.Restart(GetTree()); }, primary: true));
		}
		switch (settingsTab)
		{
			case "light":
			{
				void Light(Action set) { set(); D.Lighting = -1; D.Quality = "custom"; Settings.SyncRenderer(); Settings.Save(); main.ApplySettings(); Again(); }
				a.AddChild(Text("Fine-tuning: light", 15, true));
				a.AddChild(Choice("Shadow quality", new[] { "Low", "Medium", "High", "Ultra" }, Math.Clamp(D.ShadowQuality, 0, 3), i => Light(() => D.ShadowQuality = i)));
				a.AddChild(Check("Ambient occlusion (shade in corners and under things)", D.Ssao, v => Light(() => D.Ssao = v)));
				a.AddChild(Check("Bounced light, screen space (SSIL)", D.Ssil, v => Light(() => D.Ssil = v)));
				a.AddChild(Check("Bounced light, whole world (SDFGI: heavy)", D.Sdfgi, v => Light(() => D.Sdfgi = v)));
				a.AddChild(Check("Sun rays in the haze (volumetric fog)", D.VolFog, v => Light(() => D.VolFog = v)));
				a.AddChild(Check("Reflections (water, wet ground)", D.Ssr, v => Light(() => D.Ssr = v)));
				b.AddChild(Text("The lighting presets set all of these at once. Everything but the shadow quality needs the better renderer and a fast graphics card.", 13));
				Restart(b); b.AddChild(Btn("Back to the picture", () => ShowSettings(back, "picture"), small: true));
				break;
			}
			case "speed":
			{
				a.AddChild(Text("The first choice of each looks best, the last one is the fastest. If the game runs smoothly, leave them.", 12));
				a.AddChild(Check("Full screen (F11)", main.FullScreen, v => main.FullScreen = v));
				int n = 0, half = (Speed.All.Length - 1) / 2;
				foreach (var c in Speed.All) (n++ < half ? a : b).AddChild(Choice(c.Name, c.Labels, c.Get(), i => { c.Set(i); Changed(!c.Play); if (c.Restart) Again(); }, c.Loses));
				Restart(b);
				break;
			}
			case "play":
			{
				a.AddChild(Text("Rules", 15, true));
				a.AddChild(Check("Rough weather: storms shake aircraft, thick mist slows trains", D.RoughWeather, v => { D.RoughWeather = v; Changed(false); }));
				a.AddChild(Check("Tides (the sea rises and falls twice a day)", D.Tides, v => { D.Tides = v; Changed(false); }));
				a.AddChild(Choice("Sea monsters", new[] { "Only swim by", "Hunt under water", "Under water and while fishing" }, Math.Clamp(D.SeaMonsters, 0, 2), i => { D.SeaMonsters = i; Changed(false); }));
				a.AddChild(Choice("Fright", new[] { "Gentle: more warning, half the harm", "Normal" }, Math.Clamp(D.Fright, 0, 1), i => { D.Fright = i; Changed(false); }));
				a.AddChild(Check("Derail when driven too fast through a curve (the driver never does)", D.Derail, v => { D.Derail = v; Changed(false); }));
				a.AddChild(Slider("Curve speed tolerance", 1, 8, 0.1f, D.DerailAccel, v => $"{v:0.0} m/s² ({MathF.Sqrt(v * 150) * 3.6f:0} km/h at 150 m)", v => { D.DerailAccel = v; Changed(false); }));
				a.AddChild(Check("Sonar points in the water (the sonar screen always has them)", D.SonarWater, v => { D.SonarWater = v; Changed(false); }));
				a.AddChild(Slider("Boat's bridge sways with the waves", 0, 1, 0.1f, D.BoatSway, v => v < 0.05f ? "steady" : $"{v * 100:0} %", v => { D.BoatSway = v; Changed(false); }));
				b.AddChild(Text("Wear", 15, true));
				b.AddChild(Check("Engines wear (a depot makes them as new)", D.EngineWear, v => { D.EngineWear = v; Trains.EngineWear = v; Changed(false); }));
				b.AddChild(Check("Track wear (worn track slows trains until repaired)", D.TrackWear, v => { D.TrackWear = v; Trains.WearOn = v; Changed(false); }));
				if (!main.InGame) { b.AddChild(Text("In a game you also find here: the steepest grade and tightest curve of new track, the time of day, the season and the weather.", 13)); break; }
				b.AddChild(Text("New track (this game)", 15, true));
				int Near(float[] q, float v) => Enumerable.Range(0, q.Length).MinBy(i => Math.Abs(q[i] - v));
				void Limits(float r, float g) { RailSettings.SetLimits(r, g); if (main.Builder?.Active == true) main.Builder.Refresh(); }
				b.AddChild(Choice("Steepest grade", GradeSteps.Select(g => $"{g * 100:0.#} %").ToArray(), Near(GradeSteps, RailSettings.MaxGrade), i => Limits(RailSettings.MinRadius, GradeSteps[i])));
				b.AddChild(Choice("Tightest curve", RadiusSteps.Select(r => $"{r:0} m radius").ToArray(), Near(RadiusSteps, RailSettings.MinRadius), i => Limits(RadiusSteps[i], RailSettings.MaxGrade)));
				b.AddChild(Text("Time and weather", 15, true));
				b.AddChild(Text("A click on the clock opens these, at any time.", 13)); b.AddChild(Btn("Time, season and weather", () => ShowClock(), small: true));
				break;
			}
			case "sound":
			{
				a.AddChild(Slider("Volume", 0, 1, 0.01f, D.Volume, v => $"{v * 100:0} %", v => { D.Volume = v; Settings.Save(); }));
				a.AddChild(Check("Train sounds", D.SoundFx, v => { D.SoundFx = v; Changed(false); }));
				a.AddChild(Check("A soft coin when a station near you earns", D.PayCoin, v => { D.PayCoin = v; Settings.Save(); }));
				a.AddChild(Slider("Sounds of the world (birds, wind, rain, water)", 0, 1, 0.01f, D.AmbVolume, v => $"{v * 100:0} %", v => { D.AmbVolume = v; Settings.Save(); }));
				b.AddChild(Check("Music", D.MusicOn, v => { D.MusicOn = v; Settings.Save(); }));
				b.AddChild(Slider("Music volume", 0, 1, 0.01f, D.MusicVolume, v => $"{v * 100:0} %", v => { D.MusicVolume = v; Settings.Save(); }));
				b.AddChild(Btn("Songs and your own music", () => ShowMusic(() => ShowSettings(back)), small: true));
				b.AddChild(Text("Recordings: Musopen, RandomMind, troubadour, keithpeter, ralph.whitehead, gadzooks and others (free of rights); KandiKlover, amabok, LG (CC BY 4.0). The whole list: audio/SOURCES.md.", 13));
				break;
			}
			case "screen":
			{
				a.AddChild(Slider("Text size", 0.7f, 1.8f, 0.05f, D.TextSize, v => $"{v * 100:0} %", v => { D.TextSize = v; Settings.Save(); }));
				a.AddChild(Btn("Apply text size", () => { Rebuild(); Again(); }, small: true));
				a.AddChild(Check("Frames per second in the bar", D.ShowFps, v => { D.ShowFps = v; Changed(false); }));
				a.AddChild(Check("Performance measurements (with a copy button)", D.ShowPerf, v => { D.ShowPerf = v; Changed(false); ((Control)perf.GetMeta("row")).Visible = v; }));
				a.AddChild(Check("Payments float up from the stations", D.PayFloat, v => { D.PayFloat = v; Settings.Save(); }));
				a.AddChild(Check("Draw a train's way on the track while its card is open", D.TrainWay, v => { D.TrainWay = v; Changed(false); }));
				b.AddChild(Text("Town badges", 15, true));
				b.AddChild(Check("Town names", D.TownNames, v => { D.TownNames = v; Settings.Save(); }));
				b.AddChild(Check("Station names", D.StationNames == true, v => { D.StationNames = v; Settings.Save(); main.World?.StationsView?.Names(); }));
				b.AddChild(Slider("Badge size", 0.2f, 1.5f, 0.05f, D.TownLabelSize, v => $"{v * 100:0} %", v => { D.TownLabelSize = v; Settings.Save(); }));
				b.AddChild(Slider("Badges shown up to", 300, 8000, 100, D.TownLabelRange, v => $"{v / 1000:0.0} km", v => { D.TownLabelRange = v; Settings.Save(); }));
				b.AddChild(Check("Size (hamlet, village, town)", D.TownShowLevel, v => { D.TownShowLevel = v; Settings.Save(); }));
				b.AddChild(Check("Number of houses", D.TownShowHouses, v => { D.TownShowHouses = v; Settings.Save(); }));
				b.AddChild(Check("Growth points (toward the next size)", D.TownShowGrowth, v => { D.TownShowGrowth = v; Settings.Save(); }));
				b.AddChild(Check("People carried by train", D.TownShowRiders, v => { D.TownShowRiders = v; Settings.Save(); }));
				break;
			}
			default:
			{
				a.AddChild(Text("Quality" + (D.Quality == "custom" ? ": changed by hand" : ""), 15, true));
				var q = Row(a); foreach (var name in Settings.Qualities.Append(Settings.Deck)) Pick(q, Settings.NameOf(name), D.Quality == name, () => { Settings.Preset(name); Settings.Save(); main.ApplySettings(); Again(); });
				a.AddChild(Text("Lighting" + (D.Lighting < 0 ? ": changed by hand" : ""), 15, true));
				var l = Row(a); for (int i = 0; i < Settings.LightNames.Length; i++) { int li = i; Pick(l, Settings.LightNames[li], D.Lighting == li, () => { Settings.LightPreset(li); D.Quality = "custom"; Settings.Save(); main.ApplySettings(); Again(); }); }
				a.AddChild(Text(D.Lighting switch { 0 => "Low: plain shadows, the fastest.", 1 => "Medium: sharper shadows.", 2 => "High: soft shadows and shade in corners (ambient occlusion).", 3 => "Ultra: also bounced light, sun rays, reflections and smooth edges.", _ => "Your own mix of the parts under Fine-tuning." }, 12));
				a.AddChild(Btn("Fine-tuning: light", () => ShowSettings(back, "light"), small: true)); Restart(a);
				b.AddChild(Slider("Rendering resolution", 0.4f, 1f, 0.01f, D.RenderScale, v => $"{v * 100:0} % of the screen", v => { D.RenderScale = v; Changed(true); }));
				b.AddChild(Check("Shadows", D.Shadows, v => { D.Shadows = v; Changed(true); }));
				b.AddChild(Slider("Shadow distance", 80, 1000, 10, D.ShadowDistance, v => $"{v:0} m", v => { D.ShadowDistance = v; Changed(true); }));
				b.AddChild(Slider("Trees and rocks drawn up to", 600, 8000, 50, D.TreeDistance, v => $"{v / 1000:0.0} km", v => { D.TreeDistance = v; Changed(true); }));
				b.AddChild(Slider("Mist over land and water", 0, 1.5f, 0.05f, D.Mist, v => v < 0.03f ? "off" : $"{v * 100:0} %", v => { D.Mist = v < 0.03f ? 0 : v; Changed(false); }));
				b.AddChild(Slider("Model detail", 0.4f, 2f, 0.05f, D.Detail, v => $"{v:0.00}×", v => { D.Detail = v; Changed(true); }));
				b.AddChild(Choice("Tall grass", new[] { "Off", "Low", "Medium", "High" }, D.TallGrass, i => { D.TallGrass = i; Changed(true); if (main.World?.Grass != null) { main.World.Grass.Level = i; main.World.Grass.Reset(); } }));
				break;
			}
		}
	}
}
