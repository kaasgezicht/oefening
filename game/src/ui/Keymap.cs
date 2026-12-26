using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Every key and pad button of the game, once. The help screen (Ui.Help.cs) is this table; the small grey keys in the build bar and the
// boat's buttons, the hints ("⏎ builds it") and the plane's line take their names from it (Tag, T); the held keys (camera, helm, flying)
// are read through it (Axis, Held). The self-test ("help") presses every key and button in every situation and compares with this table,
// both ways: a key that does something and is not here fails, and so does one that is here and does nothing.
public static class Keymap
{
	/// Sit: the situations it belongs to; Head: a heading inside one; K and Alt: keys that do the same (pairs: the negative side first)
	public class Row
	{
		public string Id, Head, What, Mouse, KeyText, PadText, Short; public string[] Sit; public Key[] K = Array.Empty<Key>(), Alt = Array.Empty<Key>(); public JoyButton[] P = Array.Empty<JoyButton>();
		public string Keys => KeyText ?? string.Join(" ", K.Select(Name)); public string[] KeyParts => KeyText?.Split("  ") ?? K.Select(Name).ToArray(); public string[] PadParts => PadText?.Split("  ") ?? P.Select(Name).ToArray();
		public string Pads => PadText ?? string.Join(" ", P.Select(Name));
	}
	public static readonly (string id, string title)[] Situations = { ("map", "World"), ("chart", "Map"), ("build", "Building"), ("train", "Trains"), ("orders", "Orders"), ("dive", "Under water"), ("boat", "Boat"), ("sub", "Submarine"), ("plane", "Aircraft"), ("heli", "Helicopter"), ("sheet", "Menus") };

	static Key[] K(params Key[] k) => k; static JoyButton[] P(params JoyButton[] p) => p;
	const string Dpad = "D-pad ";
	public static readonly Row[] All =
	{
		new() { Id = "cam.pan", Sit = new[] { "map", "orders" }, What = "Move the view (Shift: faster)", Mouse = "Right drag, screen edge", K = K(Key.A, Key.D, Key.W, Key.S), Alt = K(Key.Left, Key.Right, Key.Up, Key.Down), KeyText = "W A S D  Arrows", PadText = "Left stick" },
		new() { Id = "cam.turn", Sit = new[] { "map", "orders" }, What = "Turn and tilt", Mouse = "Left drag", K = K(Key.Q, Key.E), PadText = "Right stick" },
		new() { Id = "cam.zoom", Sit = new[] { "map", "orders" }, What = "Zoom in and out", Mouse = "Wheel", K = K(Key.R, Key.F), Alt = K(Key.Equal, Key.Minus), PadText = "RT LT" },
		new() { Id = "map.pick", Sit = new[] { "map" }, What = "Choose a train, village, station or boat", Mouse = "Click", P = P(JoyButton.A) },
		new() { Id = "map.build", Sit = new[] { "map", "build" }, What = "Open or leave building", K = K(Key.B), P = P(JoyButton.Back) },
		new() { Id = "map.trains", Sit = new[] { "map", "train" }, What = "The list of trains, and a new train", K = K(Key.T), P = P(JoyButton.Y) },
		new() { Id = "map.need", Sit = new[] { "map", "train" }, What = "Go to what needs you (again: the next)", Mouse = "Click ⚠", K = K(Key.N), P = P(JoyButton.DpadLeft) },
		new() { Id = "map.map", Sit = new[] { "map", "dive", "train" }, What = "The map", K = K(Key.M), P = P(JoyButton.RightStick) },
		new() { Id = "map.vehicles", Sit = new[] { "map", "train" }, What = "Vehicles: boats and aircraft, yours and to buy", K = K(Key.V), P = P(JoyButton.DpadRight) },
		new() { Id = "map.company", Sit = new[] { "map", "train" }, What = "The company: money, statistics, messages", Mouse = "Click the money", K = K(Key.C), P = P(JoyButton.DpadUp) },
		new() { Id = "map.next", Sit = new[] { "map", "train" }, What = "Follow the next train (Shift: the one before)", K = K(Key.Tab) },
		new() { Id = "map.pause", Sit = new[] { "map", "dive", "train" }, What = "Pause", K = K(Key.Space, Key.P), P = P(JoyButton.DpadDown), PadText = Dpad + "▼" },
		new() { Id = "map.speed", Sit = new[] { "map", "dive", "build", "train" }, What = "Time slower, faster", K = K(Key.Comma, Key.Period), P = P(JoyButton.LeftShoulder, JoyButton.RightShoulder) },
		new() { Id = "music.keys", Sit = Situations.Select(q => q.id).ToArray(), What = "Music: play or pause, next, previous", Mouse = "Menu, Music", K = K(Key.Mediaplay, Key.Medianext, Key.Mediaprevious), Alt = K(Key.Mediastop), KeyText = "Media keys", PadText = "Start, then Music" },
		new() { Id = "map.clock", Sit = new[] { "map", "dive", "train" }, What = "Time of day, season and weather", Mouse = "Click the clock", K = K(Key.O), P = P(JoyButton.LeftStick) },
		new() { Id = "map.under", Sit = new[] { "map", "dive" }, What = "Look under water, and come up again", Mouse = "Its button, close to the sea", K = K(Key.U), P = P(JoyButton.X) },
		new() { Id = "map.guide", Sit = new[] { "map" }, What = "During the first steps: show me where", K = K(Key.H), P = P(JoyButton.LeftStick) },
		new() { Id = "map.back", Sit = new[] { "map", "dive", "train" }, What = "One step back, at last the menu", K = K(Key.Escape), P = P(JoyButton.B) },
		new() { Id = "full", Sit = new[] { "map", "dive", "build", "train", "orders", "boat", "plane", "heli", "sheet", "chart", "sub" }, What = "Full screen or window", K = K(Key.F11) },
		new() { Id = "help", Sit = new[] { "map", "dive", "orders", "boat", "plane", "heli", "sheet", "chart", "sub" }, What = "This help", K = K(Key.F1), KeyText = "F1  ?", PadText = "Start, then Help" },

		new() { Id = "build.tool", Sit = new[] { "build" }, What = "Choose a tool", K = K(Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6), KeyText = "1 to 6", P = P(JoyButton.LeftStick, JoyButton.RightStick), PadText = "L3 R3" },
		new() { Id = "build.take", Sit = new[] { "build" }, What = "Take what is lit (hold: a route follows)", Mouse = "Click", P = P(JoyButton.A) },
		new() { Id = "build.ok", Sit = new[] { "build" }, What = "Build what is shown", K = K(Key.Enter), Alt = K(Key.KpEnter), P = P(JoyButton.X) },
		new() { Id = "build.cancel", Sit = new[] { "build" }, What = "Cancel the step", K = K(Key.Escape), P = P(JoyButton.B) },
		new() { Id = "build.undo", Sit = new[] { "build" }, What = "Take up the red piece, else undo", K = K(Key.Backspace), KeyText = "⌫  Ctrl+Z", P = P(JoyButton.B, JoyButton.Y), PadText = "B, else Y" },
		new() { Id = "build.lift", Sit = new[] { "build" }, What = "Raise or lower a ring or junction (Shift: more)", K = K(Key.Pageup, Key.Pagedown), P = P(JoyButton.DpadUp, JoyButton.DpadDown) },
		new() { Id = "build.bar", Sit = new[] { "build" }, What = "The choices in the bar, ◀ ▶ and A; B: out", Mouse = "Click", P = P(JoyButton.DpadUp) },
		new() { Id = "build.junction", Sit = new[] { "build" }, What = "Junction", K = K(Key.J), PadText = "L3 R3" },
		new() { Id = "build.remove", Sit = new[] { "build" }, What = "Remove track, stations, signals", K = K(Key.X), PadText = "L3 R3" },
		new() { Id = "build.bridge", Sit = new[] { "build" }, What = "Kind of bridge", K = K(Key.V) },
		new() { Id = "pieces.curve", Sit = new[] { "build" }, Head = "Pieces", What = "Curve left, right", K = K(Key.Bracketleft, Key.Bracketright), P = P(JoyButton.DpadLeft, JoyButton.DpadRight) },
		new() { Id = "pieces.slope", Sit = new[] { "build" }, Head = "Pieces", What = "Slope", K = K(Key.G) },
		new() { Id = "pieces.len", Sit = new[] { "build" }, Head = "Pieces", What = "Shorter, longer", K = K(Key.K, Key.L) },
		new() { Id = "pieces.new", Sit = new[] { "build" }, Head = "Pieces", What = "Start a new line", K = K(Key.N) },
		new() { Id = "draw.heights", Sit = new[] { "build" }, Head = "Draw and Route", What = "Follow the ground, or one even grade", K = K(Key.G), Alt = K(Key.Bracketleft, Key.Bracketright), P = P(JoyButton.DpadLeft, JoyButton.DpadRight) },
		new() { Id = "station.turn", Sit = new[] { "build" }, Head = "Station", What = "Turn it (away from a line)", K = K(Key.Bracketleft, Key.Bracketright), P = P(JoyButton.DpadLeft, JoyButton.DpadRight) },
		new() { Id = "station.side", Sit = new[] { "build" }, Head = "Station", What = "Other side of the track", K = K(Key.O) },
		new() { Id = "station.grand", Sit = new[] { "build" }, Head = "Station", What = "Grand station", K = K(Key.G) },
		new() { Id = "station.depot", Sit = new[] { "build" }, Head = "Station", What = "A depot instead of a station", K = K(Key.H) },
		new() { Id = "station.len", Sit = new[] { "build" }, Head = "Station", What = "Platform shorter, longer", K = K(Key.K, Key.L), P = P(JoyButton.DpadLeft, JoyButton.DpadRight) },
		new() { Id = "par.side", Sit = new[] { "build" }, Head = "Parallel", What = "Other side of the line", K = K(Key.O) },
		new() { Id = "par.gap", Sit = new[] { "build" }, Head = "Parallel", What = "Closer, further apart", K = K(Key.Bracketleft, Key.Bracketright), P = P(JoyButton.DpadLeft, JoyButton.DpadRight) },
		new() { Id = "par.join", Sit = new[] { "build" }, Head = "Parallel", What = "Which ends join the line", K = K(Key.G) },

		new() { Id = "train.pick", Sit = new[] { "train" }, What = "Choose a train: its card has cab, driver, orders, whistle", Mouse = "Click", P = P(JoyButton.A) },
		new() { Id = "train.orders", Sit = new[] { "train" }, What = "The train's orders: where it goes", Mouse = "Its card", K = K(Key.G), P = P(JoyButton.X) },
		new() { Id = "orders.add", Sit = new[] { "orders" }, What = "The next stop: this station (keys: the marked one)", Mouse = "Click", K = K(Key.Enter), Alt = K(Key.KpEnter), P = P(JoyButton.A) },
		new() { Id = "orders.step", Sit = new[] { "orders" }, What = "Mark the station to the left, right", K = K(Key.Bracketleft, Key.Bracketright), P = P(JoyButton.DpadLeft, JoyButton.DpadRight) },
		new() { Id = "orders.row", Sit = new[] { "orders" }, What = "Choose a stop in the list", K = K(Key.Pageup, Key.Pagedown), P = P(JoyButton.DpadUp, JoyButton.DpadDown) },
		new() { Id = "orders.move", Sit = new[] { "orders" }, What = "The chosen stop earlier, later", Mouse = "Click ▲ ▼", K = K(Key.K, Key.L), P = P(JoyButton.LeftShoulder, JoyButton.RightShoulder) },
		new() { Id = "orders.drop", Sit = new[] { "orders" }, What = "Take the chosen stop off", Mouse = "Click ✕", K = K(Key.Backspace), Alt = K(Key.Delete), P = P(JoyButton.Y) },
		new() { Id = "orders.go", Sit = new[] { "orders" }, What = "Go to the chosen stop next", K = K(Key.G), P = P(JoyButton.X) },
		new() { Id = "orders.side", Sit = new[] { "orders" }, What = "The chosen stop's other platform", K = K(Key.P), PadText = "View, there" },
		new() { Id = "orders.wait", Sit = new[] { "orders" }, What = "The chosen stop: wait until full, for a train, or not", Mouse = "Click", K = K(Key.C), PadText = "View, there" },
		new() { Id = "orders.map", Sit = new[] { "orders" }, What = "The same on the map, and back", K = K(Key.M), P = P(JoyButton.RightStick) },
		new() { Id = "orders.turn", Sit = new[] { "orders" }, What = "There and back, or round and round", K = K(Key.T), P = P(JoyButton.LeftStick) },
		new() { Id = "orders.line", Sit = new[] { "orders" }, What = "Put the train on line 1 to 9, or take it off", Mouse = "Click", K = K(Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9), KeyText = "1 to 9", PadText = "View, there" },
		new() { Id = "orders.newline", Sit = new[] { "orders" }, What = "A new line with these stops", K = K(Key.N), PadText = "View, there" },
		new() { Id = "orders.more", Sit = new[] { "orders" }, What = "Timetable, speed, line, copy the stops", K = K(Key.O), P = P(JoyButton.Back) },
		new() { Id = "orders.done", Sit = new[] { "orders" }, What = "Done", K = K(Key.Escape), P = P(JoyButton.B) },
		new() { Id = "orders.menu", Sit = new[] { "orders" }, What = "The menu: save, settings, help", P = P(JoyButton.Start) },
		new() { Id = "train.look", Sit = new[] { "train" }, What = "Look around in the cab", Mouse = "Drag" , PadText = "Right stick" },
		new() { Id = "train.rerail", Sit = new[] { "train" }, What = "Put a derailed train back", K = K(Key.Enter), Alt = K(Key.KpEnter), P = P(JoyButton.X) },

		new() { Id = "dive.swim", Sit = new[] { "dive" }, What = "Swim where you look (Shift: faster)", Mouse = "Right drag", K = K(Key.A, Key.D, Key.W, Key.S), Alt = K(Key.Left, Key.Right, Key.Up, Key.Down), KeyText = "W A S D", PadText = "Left stick" },
		new() { Id = "dive.rise", Sit = new[] { "dive" }, What = "Up and down", Mouse = "Wheel", K = K(Key.R, Key.F), Alt = K(Key.Equal, Key.Minus), PadText = "RT LT" },
		new() { Id = "dive.look", Sit = new[] { "dive" }, What = "Look round", Mouse = "Left drag", K = K(Key.Q, Key.E), PadText = "Right stick" },

		new() { Id = "boat.engine", Sit = new[] { "boat" }, What = "Engine: a step faster, slower", Mouse = "Click a step", K = K(Key.W, Key.S), Alt = K(Key.Up, Key.Down), P = P(JoyButton.DpadUp, JoyButton.DpadDown), PadText = Dpad + "▲ ▼  RT LT", Short = "engine" },
		new() { Id = "boat.helm", Sit = new[] { "boat" }, What = "Helm left, right", Mouse = "Hold the rudder", K = K(Key.A, Key.D), Alt = K(Key.Left, Key.Right), PadText = "Left stick", Short = "helm" },
		new() { Id = "boat.stop", Sit = new[] { "boat" }, What = "Engine to stop", P = P(JoyButton.B) },
		new() { Id = "boat.act", Sit = new[] { "boat" }, What = "Set or haul the net; sell at a quay", K = K(Key.Space), P = P(JoyButton.A), Short = "net" },
		new() { Id = "boat.depth", Sit = new[] { "boat" }, What = "How deep the net goes", K = K(Key.F), P = P(JoyButton.RightStick) },
		new() { Id = "boat.market", Sit = new[] { "boat" }, What = "What the harbours pay", K = K(Key.M), P = P(JoyButton.LeftStick) },
		new() { Id = "boat.goal", Sit = new[] { "boat", "sub", "plane", "heli" }, What = "Next place for the compass", K = K(Key.N), P = P(JoyButton.DpadLeft, JoyButton.DpadRight), Short = "next objective" },
		new() { Id = "boat.map", Sit = new[] { "boat" }, What = "The map (pad: in the menu)", K = K(Key.Tab), PadText = "Start, then Map" },
		new() { Id = "boat.lights", Sit = new[] { "boat" }, What = "Lights", K = K(Key.L), P = P(JoyButton.X) },
		new() { Id = "boat.cam", Sit = new[] { "boat" }, What = "View: behind, bridge, free", K = K(Key.C), P = P(JoyButton.Y) },
		new() { Id = "boat.sonar", Sit = new[] { "boat" }, What = "Sonar (once fitted)", K = K(Key.R), P = P(JoyButton.LeftShoulder) },
		new() { Id = "boat.up", Sit = new[] { "boat" }, What = "Upgrades, or repair the hull (at a quay)", K = K(Key.U), P = P(JoyButton.RightShoulder) },
		new() { Id = "boat.leave", Sit = new[] { "boat" }, What = "Leave the boat (twice)", K = K(Key.Backspace), P = P(JoyButton.Back) },

		new() { Id = "sub.engine", Sit = new[] { "sub" }, What = "Engine: a step faster, slower", Mouse = "Click a step", K = K(Key.W, Key.S), Alt = K(Key.Up, Key.Down), P = P(JoyButton.DpadUp, JoyButton.DpadDown), PadText = Dpad + "▲ ▼" },
		new() { Id = "sub.helm", Sit = new[] { "sub" }, What = "Helm left, right", Mouse = "Hold the helm", K = K(Key.A, Key.D), Alt = K(Key.Left, Key.Right), PadText = "Left stick" },
		new() { Id = "sub.rise", Sit = new[] { "sub" }, What = "Down, up (hold)", Mouse = "Its buttons", K = K(Key.Ctrl, Key.Shift), PadText = "LT RT" },
		new() { Id = "sub.blow", Sit = new[] { "sub" }, What = "Hold: to the surface at once", K = K(Key.B), P = P(JoyButton.B) },
		new() { Id = "sub.act", Sit = new[] { "sub" }, What = "Hold: the claw. At a quay: unload, repair. A squid near: shock coil", K = K(Key.Space), P = P(JoyButton.A) },
		new() { Id = "sub.ping", Sit = new[] { "sub" }, What = "One ping: what lies around you", K = K(Key.R), P = P(JoyButton.LeftShoulder) },
		new() { Id = "sub.rack", Sit = new[] { "sub" }, What = "The rack, your store of finds, the workshop", Mouse = "Click the rack", K = K(Key.G), P = P(JoyButton.RightShoulder) },
		new() { Id = "sub.box", Sit = new[] { "sub" }, What = "Drop a music box (once fitted): what hunts you listens", K = K(Key.F), P = P(JoyButton.RightStick) },
		new() { Id = "sub.lights", Sit = new[] { "sub" }, What = "Lamps", K = K(Key.L), P = P(JoyButton.X) },
		new() { Id = "sub.cam", Sit = new[] { "sub" }, What = "View: behind, window, free", K = K(Key.C), P = P(JoyButton.Y) },
		new() { Id = "sub.look", Sit = new[] { "sub" }, What = "Look round", Mouse = "Left drag", PadText = "Right stick" },
		new() { Id = "sub.leave", Sit = new[] { "sub" }, What = "Leave it, at the surface (twice)", K = K(Key.Backspace), P = P(JoyButton.Back) },

		new() { Id = "fly.pitch", Sit = new[] { "plane", "heli" }, What = "Nose down, up", K = K(Key.W, Key.S), Alt = K(Key.Up, Key.Down), PadText = "Left stick", Short = "nose" },
		new() { Id = "fly.bank", Sit = new[] { "plane", "heli" }, What = "Bank left, right", K = K(Key.A, Key.D), Alt = K(Key.Left, Key.Right), PadText = "Left stick", Short = "bank" },
		new() { Id = "fly.rudder", Sit = new[] { "plane", "heli" }, What = "Rudder; the helicopter turns", K = K(Key.Q, Key.E), P = P(JoyButton.LeftShoulder, JoyButton.RightShoulder), Short = "rudder" },
		new() { Id = "fly.power", Sit = new[] { "plane", "heli" }, What = "Throttle; the helicopter's lift", K = K(Key.Ctrl, Key.Shift), PadText = "LT RT", Short = "power" },
		new() { Id = "fly.winch", Sit = new[] { "heli" }, What = "Winch down, up", K = K(Key.Z, Key.X), P = P(JoyButton.DpadDown, JoyButton.DpadUp), Short = "winch" },
		new() { Id = "fly.gear", Sit = new[] { "plane" }, What = "Wheels up, down", K = K(Key.G), P = P(JoyButton.A), Short = "gear" },
		new() { Id = "fly.flaps", Sit = new[] { "plane" }, What = "Flaps (slow flying, landing)", K = K(Key.F), P = P(JoyButton.Y), Short = "flaps" },
		new() { Id = "fly.brake", Sit = new[] { "plane", "heli" }, What = "Brakes (hold)", K = K(Key.B), P = P(JoyButton.B), Short = "brakes" },
		new() { Id = "fly.drop", Sit = new[] { "plane" }, What = "Drop water (CL-415)", K = K(Key.Space), P = P(JoyButton.X) },
		new() { Id = "fly.cam", Sit = new[] { "plane", "heli" }, What = "View: behind, cockpit, free", K = K(Key.C), P = P(JoyButton.RightStick), Short = "view" },
		new() { Id = "air.map", Sit = new[] { "plane", "heli", "sub" }, What = "The map (time waits)", K = K(Key.M), P = P(JoyButton.LeftStick) },
		new() { Id = "fly.leave", Sit = new[] { "plane", "heli" }, What = "Land and leave (twice)", K = K(Key.Backspace), P = P(JoyButton.Back) },

		new() { Id = "chart.pan", Sit = new[] { "chart" }, What = "Move the map (Shift: faster)", Mouse = "Drag", K = K(Key.A, Key.D, Key.W, Key.S), Alt = K(Key.Left, Key.Right, Key.Up, Key.Down), KeyText = "W A S D  Arrows", PadText = "Sticks" },
		new() { Id = "chart.zoom", Sit = new[] { "chart" }, What = "Zoom in and out", Mouse = "Wheel", K = K(Key.R, Key.F), Alt = K(Key.Equal, Key.Minus), PadText = "RT LT" },
		new() { Id = "chart.pick", Sit = new[] { "chart" }, What = "What is it? Again: go there", Mouse = "Click", K = K(Key.Enter), Alt = K(Key.KpEnter), P = P(JoyButton.A) },
		new() { Id = "chart.go", Sit = new[] { "chart" }, What = "Go there (at the wheel: the compass leads there)", K = K(Key.G), P = P(JoyButton.X) },
		new() { Id = "chart.layers", Sit = new[] { "chart" }, What = "A layer on or off", Mouse = "Its button", K = K(Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7), KeyText = "1 to 7", P = P(JoyButton.LeftShoulder, JoyButton.RightShoulder, JoyButton.Y), PadText = "LB RB  then Y" },
		new() { Id = "chart.all", Sit = new[] { "chart" }, What = "The whole world", K = K(Key.H), P = P(JoyButton.DpadUp) },
		new() { Id = "chart.here", Sit = new[] { "chart" }, What = "Where you are", K = K(Key.C), P = P(JoyButton.DpadDown) },
		new() { Id = "chart.close", Sit = new[] { "chart" }, What = "Close the map", K = K(Key.M, Key.Escape), P = P(JoyButton.B, JoyButton.RightStick) },

		new() { Id = "sheet.move", Sit = new[] { "sheet" }, What = "From button to button", K = K(Key.Tab), PadText = "D-pad, left stick" },
		new() { Id = "sheet.press", Sit = new[] { "sheet" }, What = "Press it", Mouse = "Click", K = K(Key.Enter), P = P(JoyButton.A) },
		new() { Id = "sheet.scroll", Sit = new[] { "sheet" }, What = "Scroll", Mouse = "Wheel", PadText = "Right stick" },
		new() { Id = "sheet.tab", Sit = new[] { "sheet" }, What = "The tab beside this one", K = K(Key.Comma, Key.Period), P = P(JoyButton.LeftShoulder, JoyButton.RightShoulder) },
		new() { Id = "sheet.back", Sit = new[] { "sheet" }, What = "Close", K = K(Key.Escape), P = P(JoyButton.B) },
		new() { Id = "sheet.menu", Sit = new[] { "map", "dive", "sheet", "boat", "plane", "heli", "chart", "sub" }, What = "The menu: save, settings, help", K = K(Key.Escape), P = P(JoyButton.Start) },
	};
	static readonly Dictionary<string, Row> byId = All.ToDictionary(r => r.Id);
	public static Row Of(string id) => byId[id];

	public static string Name(Key k) => k switch
	{
		Key.Enter or Key.KpEnter => "⏎", Key.Backspace => "⌫", Key.Escape => "Esc", Key.Bracketleft => "[", Key.Bracketright => "]", Key.Pageup => "PgUp", Key.Pagedown => "PgDn",
		Key.Comma => ",", Key.Period => ".", Key.Equal => "=", Key.Minus => "-", >= Key.Key0 and <= Key.Key9 => ((char)('0' + (int)(k - Key.Key0))).ToString(), _ => k.ToString()
	};
	public static string Name(JoyButton b) => b switch
	{
		JoyButton.Back => "View", JoyButton.Start => "Start", JoyButton.LeftStick => "L3", JoyButton.RightStick => "R3", JoyButton.LeftShoulder => "LB", JoyButton.RightShoulder => "RB",
		JoyButton.DpadUp => "✚▲", JoyButton.DpadDown => "✚▼", JoyButton.DpadLeft => "✚◀", JoyButton.DpadRight => "✚▶", _ => b.ToString()
	};

	/// the short name for a button's corner or a hint: the first key, or one of a pair (i: 0, 1); with the pad in use its button (null: it has none)
	public static string Tag(string id, int i = 0) { var r = Of(id); return Pad.Active ? r.P.Length == 0 ? null : Name(r.P[Math.Min(i, r.P.Length - 1)]) : r.K.Length == 0 ? null : Name(r.K[Math.Min(i, r.K.Length - 1)]); }
	/// the same for a sentence: all of a pair, and the key when the pad has no button for it
	public static string T(string id) { var r = Of(id); return Pad.Active && r.Pads != "" ? r.Pads : r.Keys; }

	/// a held pair: −1, 0 or 1 (keys, their second set, pad buttons); at: the first of the two in the list
	public static int Axis(string id, int at = 0, bool pad = true) => (Side(id, at + 1, pad) ? 1 : 0) - (Side(id, at, pad) ? 1 : 0);
	public static bool Held(string id) { var r = Of(id); for (int i = 0; i < Math.Max(r.K.Length, r.P.Length); i++) if (Side(id, i, true)) return true; return false; }
	static bool Side(string id, int i, bool pad)
	{
		var r = Of(id); return i < r.K.Length && Input.IsKeyPressed(r.K[i]) || i < r.Alt.Length && Input.IsKeyPressed(r.Alt[i]) || pad && i < r.P.Length && Input.IsJoyButtonPressed(0, r.P[i]);
	}
}
