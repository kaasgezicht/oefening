using Godot;
using System;
using System.Linq;

namespace Trein;

// The trains sheet: a new train on the track nearest the middle of the view (with how many coaches), and every train with
// what it is doing, its speed, follow (the camera rides along), automatic driver on/off, its line speed, and take off the line.
public partial class Ui
{
	int newCoaches = 3;
	double trainsT;

	public void ShowTrains()
	{
		var T = main.World?.Trains; if (T == null) return;
		var b = Sheet("Trains"); b.Name = "TrainsBody";
		var row = new HFlowContainer(); row.AddThemeConstantOverride("h_separation", (int)(6 * S)); row.AddThemeConstantOverride("v_separation", (int)(6 * S)); b.AddChild(row);
		row.AddChild(Btn("+ New train here", () =>
		{
			var tr = T.Add(main.Cam.Target, newCoaches); if (tr == null) return;
			CloseSheet(); main.Cam.Follow = () => Lead(tr);
		}, primary: true, small: true));
		var g = new HBoxContainer(); g.AddThemeConstantOverride("separation", (int)(4 * S)); row.AddChild(g);
		g.AddChild(Btn("−", () => { newCoaches = Math.Max(0, newCoaches - 1); ShowTrains(); }, small: true));
		g.AddChild(Val($"{newCoaches} coaches"));
		g.AddChild(Btn("+", () => { newCoaches = Math.Min(8, newCoaches + 1); ShowTrains(); }, small: true));
		if (T.List.Count == 0) { b.AddChild(Text("No trains yet. Look at a piece of track and tap \"New train here\": the steam train drives itself, stops at every station and turns back at the end of the line.", 14)); return; }
		foreach (var tr in T.List)
		{
			var t = tr;
			b.AddChild(new HSeparator());
			var name = Text($"{t.Name}: {t.Veh.Count(v => v.Kind == "coach")} coaches, {t.Length:0} m", 15, true); b.AddChild(name);
			var st = Text("", 13); b.AddChild(st); st.SetMeta("train", t.Id);
			var r = new HFlowContainer(); r.AddThemeConstantOverride("h_separation", (int)(6 * S)); r.AddThemeConstantOverride("v_separation", (int)(6 * S)); b.AddChild(r);
			r.AddChild(Btn("Follow", () => { CloseSheet(); main.Cam.Follow = () => Lead(t); if (main.Cam.Dist > 160) main.Cam.Dist = 70; }, small: true));
			var auto = Btn(t.Auto ? "Driver: on" : "Driver: off", () => { t.Auto = !t.Auto; if (!t.Auto) { t.Throttle = 0; t.Brake = 1; } ShowTrains(); }, small: true); r.AddChild(auto);
			var sg = new HBoxContainer(); sg.AddThemeConstantOverride("separation", (int)(4 * S)); r.AddChild(sg);
			sg.AddChild(Btn("−", () => { t.AutoKmh = Math.Max(15, t.AutoKmh - 5); ShowTrains(); }, small: true));
			sg.AddChild(Val($"{t.AutoKmh:0} km/h"));
			sg.AddChild(Btn("+", () => { t.AutoKmh = Math.Min(120, t.AutoKmh + 5); ShowTrains(); }, small: true));
			r.AddChild(Btn("Take off", () => { T.Remove(t); main.Cam.Follow = null; ShowTrains(); }, small: true));
		}
		RefreshTrains(b);
	}

	/// the leading vehicle's position (for following)
	Vector3? Lead(Train t) => main.World?.Trains?.List.Contains(t) == true && t.Pose.Length > 0 ? t.Pose[0].Origin + Vector3.Up * 2 : null;

	void RefreshTrains(Node b)
	{
		var T = main.World?.Trains; if (T == null || b == null) return;
		foreach (var n in b.GetChildren())
			if (n is Label l && l.HasMeta("train")) { int id = (int)l.GetMeta("train"); var t = T.List.FirstOrDefault(q => q.Id == id); if (t != null) l.Text = $"{t.Status} · {t.Kmh:0} km/h"; }
	}

	/// called every frame: keeps the trains sheet's status lines current
	void TrainsTick(double delta)
	{
		if (sheet == null || (trainsT -= delta) > 0) return; trainsT = 0.5;
		var body = sheet.FindChild("TrainsBody", true, false); if (body != null) RefreshTrains(body);
	}
}
