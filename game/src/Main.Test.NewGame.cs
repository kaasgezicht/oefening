using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step I5, second part: the clock panel, the new-game screen and the tips while loading (self-test "newgame").
public partial class Main
{
	async System.Threading.Tasks.Task TestNewGame(Action<bool, string> Check)
	{
		var win = GetWindow(); var size0 = win.Size; bool vis0 = ui.Visible, pad0 = Pad.Active, guide0 = Guide; string set0 = System.Text.Json.JsonSerializer.Serialize(Settings.D); var c0 = (Clock.Speed, Clock.TimeOfDay, Clock.TimeSpeed, Clock.Season); var WX = World.Weather; var w0 = (WX.Mode, WX.Name);
		win.Size = new Vector2I(1280, 800); Settings.D.TextSize = 1; Clock.Speed = 0; Guide = false; Pad.Active = false; await Frames(3); ui.Visible = true; ui.Rebuild(); ui.ShowHud(true); CloseBuild(); ui.CloseSheet(); await Frames(3);
		IEnumerable<T> In<T>() where T : Control => ui.SheetNode?.FindChildren("*", "", true, false).OfType<T>().Where(c => c.IsVisibleInTree()) ?? Array.Empty<T>(); Button Q(string t) => In<Button>().FirstOrDefault(b => b.Text == t || b.Text.StartsWith(t + "\n")); async System.Threading.Tasks.Task<bool> Press(string t) { var b = Q(t); if (b == null) return false; if (b.ToggleMode) b.ButtonPressed = true; b.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); return true; }
		async System.Threading.Tasks.Task Tap(Vector2 p) { foreach (bool d in new[] { true, false }) { Input.ParseInputEvent(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = d, Position = p, GlobalPosition = p }); await Frames(2); } }

		// the clock: a real click on it, O and L3 open the panel; each choice is there at once, and the panel leaves the middle of the view free
		{
			var pd = GetTree().Root.FindChildren("*", "", true, false).OfType<Pad>().First(); await Tap(ui.ClockButton.GetGlobalRect().GetCenter()); bool click = ui.SheetTitle == "Time and weather"; var pr = click ? In<PanelContainer>().First().GetGlobalRect() : default; bool aside = click && pr.Position.X > 640 && pr.End.X <= 1280 && pr.End.Y <= 800;
			var bad = new List<string>(); if (click) foreach (var (t, ok) in new (string, Func<bool>)[] { ("Night", () => Clock.TimeOfDay == 23), ("Morning", () => Clock.TimeOfDay == 8), ("Autumn", () => Clock.Season == "autumn"), ("Winter", () => Clock.Season == "winter"), ("Storm", () => WX.Mode == "storm" && WX.Name == "storm"), ("Travelling", () => WX.Mode == "moving" && WX.Moving), ("Changing (auto)", () => WX.Mode == "auto") }) if (!await Press(t) || !ok()) bad.Add(t);
			bool one = click && Q("Winter").ButtonPressed && !Q("Autumn").ButtonPressed; Clock.TimeOfDay = 15.25f; for (int i = 0; i < 200 && click && !In<Label>().Any(l => l.Text == "Time of day: 15:15"); i++) await Frames(1); bool along = In<Label>().Any(l => l.Text == "Time of day: 15:15") && Math.Abs(In<HSlider>().First().Value - 15.25) < 0.11;
			ui.CloseSheet(); ui.OnKey(new InputEventKey { Keycode = Key.O, Pressed = true }); bool key = ui.SheetTitle == "Time and weather"; ui.CloseSheet(); pd.Press(JoyButton.LeftStick); bool pad = ui.SheetTitle == "Time and weather"; ui.CloseSheet();
			Check(click && aside && bad.Count == 0 && one && along && key && pad, $"clock panel: a click on the clock {click}, O {key}, L3 {pad}; beside the view {aside}; each choice works{(bad.Count > 0 ? ": NOT " + string.Join(", ", bad) : "")}, one season lit {one}; its slider goes along with the clock {along}");
		}
		(Clock.TimeOfDay, Clock.TimeSpeed, Clock.Season) = (c0.TimeOfDay, c0.TimeSpeed, c0.Season); (WX.Mode, WX.Name) = w0;
		// a new player: every kind of world with its picture, Start in sight on each page, seed and size, the details; what they chose is what starts
		{
			async System.Threading.Tasks.Task<ulong> Picture() { for (int i = 0; i < 3000 && !ui.PreviewReady; i++) await Frames(1); var t = In<TextureRect>().FirstOrDefault()?.Texture as ImageTexture; return t?.GetImage() is { } im ? (ulong)(uint)GD.Hash(im.GetData()) + 1UL : 0UL; }
			bool Start() { var b = Q("Start"); if (b == null) return false; var r = b.GetGlobalRect(); var bar = ((ScrollContainer)ui.SheetBody).GetVScrollBar(); return r.Position.Y > 0 && r.End.Y <= 800 && r.End.X <= 1280 && !ui.SheetBody.IsAncestorOf(b) && bar.MaxValue <= bar.Page + 1; }
			ui.ShowNewGame(); await Frames(4); var seen = new HashSet<ulong>(); bool start = Start(); var bad = new List<string>(); ui.NewWorld.seed = 4242;
			foreach (var (name, _, set) in WorldParams.Presets.Take(5)) { var want = new WorldParams(); set(want); if (!await Press(name)) { bad.Add(name); continue; } start &= Start(); var h = await Picture(); if (h == 0 || !seen.Add(h)) bad.Add(name + "'s picture"); if (ui.NewWorld.seed != 4242 || ui.NewWorld.maxHeight != want.maxHeight || ui.NewWorld.worldSize != want.worldSize) bad.Add(name + "'s values"); }
			var pic = In<TextureRect>().First().GetGlobalRect(); var kinds = Q("Mountain islands").GetGlobalRect(); bool beside = pic.Position.X > kinds.End.X && pic.End.Y < 700 && In<LineEdit>().First().GetGlobalRect().Position.Y >= pic.End.Y;
			int s0 = ui.NewWorld.seed; await Press("Another"); bool seed = ui.NewWorld.seed != s0 && In<LineEdit>().First().Text == ui.NewWorld.seed.ToString(); var le = In<LineEdit>().First(); le.Text = "777"; le.EmitSignal(LineEdit.SignalName.TextChanged, "777"); seed &= ui.NewWorld.seed == 777; var before = await Picture();
			await Press("Details of the land"); start &= Start(); var share = In<HSlider>().First(); share.Value = 0.95; bool details = Math.Abs(ui.NewWorld.landShare - 0.95f) < 0.01f && await Picture() != before; int fields = 0; foreach (var c in WorldMeta.Cats) { ui.SheetPage(0); ui.Open("details:" + c); await Frames(2); start &= Start(); do fields += In<HSlider>().Count() + In<CheckButton>().Count(); while (Q("Next") is { Disabled: false } && await Press("Next")); }
			details &= fields == WorldMeta.All.Length && await Press("Kinds of world") && ui.SheetTitle == "New game" && Math.Abs(ui.NewWorld.landShare - 0.95f) < 0.01f && ui.NewWorld.seed == 777; ui.CloseSheet();
			Check(bad.Count == 0 && start && beside && seed && details, $"new game: {seen.Count} kinds, each with its own picture{(bad.Count > 0 ? ": NOT " + string.Join(", ", bad) : "")}; the picture beside them, seed under it {beside}; Start always in sight, nothing scrolls {start}; seed {seed}; {fields} details, kept on the way back {details}");
		}
		// the tips: only what fits, in plain words, no two the same in a round, and one is there while a world loads
		{
			var land = new WorldParams { mapStyle = "land", worldSize = 4096 }; var isles = new WorldParams(); var vast = new WorldParams(); WorldParams.Presets[5].set(vast); var old = new SaveData(); List<string> Round(WorldParams p, SaveData s) { var f = new Facts(p, s, 5); return Enumerable.Range(0, f.Count).Select(_ => Ui.Fill(f.Next().Text)).ToList(); }
			var a = Round(land, null); var b = Round(isles, null); var c = Round(vast, null); var d = Round(isles, old); string[] wet = { "Fish ", "harbour", "Whales", "lighthouse", "Old ships", "tides" }; bool fits = !a.Any(t => wet.Any(t.Contains)) && wet.All(w => b.Any(t => t.Contains(w))) && !b.Any(t => t.Contains("a minute")) && c.Any(t => t.Contains("a minute")) && d.Any(t => t.Contains("switched on in this game")) && !b.Any(t => t.Contains("switched on in this game")) && !d.Any(t => t.Contains("4 %"));
			bool plain = new[] { a, b, c, d }.All(L => L.Count > 20 && L.Distinct().Count() == L.Count && L.All(t => !t.Contains('{') && t.Length < 150));
			bool hud0 = ui.HudShown; ui.ShowHud(false); ui.TipsFor(isles, null); ui.Loading(0.3f, "Making the land"); await Frames(5); string t0 = ui.TipText; bool shown = t0 != null && b.Contains(t0); ui.Loading(1, null); await Frames(5); bool gone = ui.TipText == null; ui.ShowHud(hud0); Check(fits && plain && shown && gone, $"tips while loading: {a.Count} for a land world, {b.Count} for islands, {c.Count} for a vast one, only what fits {fits}, plain {plain}; shown while loading {shown}, then gone {gone}");
		}
		ui.CloseSheet(); Settings.D = Settings.Parse(set0); win.Size = size0; Pad.Active = pad0; Guide = guide0; Clock.Speed = c0.Speed; await Frames(2); ui.Rebuild(); ui.Visible = vis0; await Frames(2);
	}
}
