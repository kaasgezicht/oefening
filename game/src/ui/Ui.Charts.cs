using Godot;
using System;
using System.Linq;

namespace Trein;

// The page "Charts" in the submarine's sheet (plan step SUB6): three papers in a wooden tray, each torn in three; what you have shows, what is missing is a hole. Below it the
// words of the riddle, and a button to the map.
public partial class Ui
{
	void ChartPage(VBoxContainer b)
	{
		var CH = main.World.Charts; int n = Enumerable.Range(0, 3).Sum(i => CH.Done[i] ? 0 : CH.Have(i)); b.AddChild(Text(CH.Done.All(q => q) ? "All three charts are solved." : "Torn sea charts lie in the wrecks: three pieces make one. Each piece gives a line of the riddle, about places on your own map. Look there with a ping.", 13));
		var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; row.AddThemeConstantOverride("separation", (int)(14 * S)); b.AddChild(row);
		for (int i = 0; i < 3; i++)
		{
			int k = i; var q = CH.All[i]; var col = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(10, 0) }; col.AddThemeConstantOverride("separation", (int)(5 * S)); row.AddChild(col); bool done = CH.Done[i], whole = CH.Whole(i);
			col.AddChild(Text($"Chart {Charts.Names[i]}" + (done ? " · found ✔" : whole ? " · whole" : $" · {CH.Have(i)} of 3 pieces"), 15, true)); col.AddChild(new ChartPaper { Q = q, Has = new[] { CH.Has(i, 0), CH.Has(i, 1), CH.Has(i, 2) }, Done = done, K = S, CustomMinimumSize = new Vector2(10, 190 * S), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
			string words = q == null ? "The ink has run: nothing to be made of it in this sea." : string.Join("\n", Enumerable.Range(0, 3).Select(j => CH.Has(k, j) ? q.Lines[j] : j == 0 ? "(the first line is missing)" : j == 1 ? "(the second line is missing)" : "(how deep, is missing)")); var t = Text(words, 14); t.CustomMinimumSize = new Vector2(10, 66 * S); col.AddChild(t); var c = CH.Circle(i);
			if (q == null || done) continue; col.AddChild(Text(!whole ? CH.Have(i) == 2 ? "Two pieces, and a sharp eye, can be enough." : "" : c.r > 0 ? c.r > Charts.Small ? "The crew has drawn a circle on the map." : "The crew has made the circle small." : $"Look on the map for these names. The crew thinks along: a circle after {Math.Max(1, MathF.Ceiling((Charts.Help1 - CH.Time[i]) / 60)):0} more min on board.", 12));
			if (whole) col.AddChild(Btn(c.r > 0 ? "Show the circle" : "Open the map", () => { CloseSheet(); ShowMap(); if (c.r > 0) MapNow?.LookAt(c.at, c.r); else MapNow?.LookAt(new Vector2(((q.B ?? q.A).X + q.A.X) / 2, ((q.B ?? q.A).Z + q.A.Z) / 2), 2600); }, primary: true, small: true));
		}		// what the finds tell about the royal train: a line for each, the last one by the train itself
		var D = main.World.Dive; int told = Enumerable.Range(0, Dive.Story.Length).Count(D.Tells); b.AddChild(Text($"What became of the royal train? {told} of {Dive.Story.Length}", 15, true)); b.AddChild(Text(told == 0 ? "Bottles, letters and jewels from the sea may tell." : string.Join(" ", Enumerable.Range(0, Dive.Story.Length).Select(i => D.Tells(i) ? Dive.Story[i].text : "…")), 13));

	}
}

public partial class ChartPaper : Control
{
	public Charts.Riddle Q; public bool[] Has; public bool Done; public float K = 1;
	static readonly Color Paper = new("ecdcb0"), Ink = new("5a4632"), Red = new("b8392c"), Tray = new("4a3626"), Hole = new("3a2a1d");
	float Tear(int k, float y) => Size.X * k / 3 + K * (5 * MathF.Sin(y / K * 0.21f + k * 2) + 3.2f * MathF.Sin(y / K * 0.63f + k * 5));
	Vector2[] Strip(int k, float m)
	{
		var L = new System.Collections.Generic.List<Vector2>(); float H = Size.Y; for (int i = 0; i <= 24; i++) { float y = m + (H - 2 * m) * i / 24; L.Add(new Vector2(k == 0 ? m + K * MathF.Sin(y / K * 0.3f) : Tear(k, y), y)); } for (int i = 24; i >= 0; i--) { float y = m + (H - 2 * m) * i / 24; L.Add(new Vector2(k == 2 ? Size.X - m + K * MathF.Sin(y / K * 0.4f) : Tear(k + 1, y), y)); } return L.ToArray();
	}
	public override void _Draw()
	{
		var font = GetThemeDefaultFont(); int fs = (int)(11 * K); DrawRect(new Rect2(Vector2.Zero, Size), Tray); float m = 7 * K; for (int k = 0; k < 3; k++) if (Has[k]) DrawColoredPolygon(Strip(k, m), Paper);
		if (Q != null && Has.Any(q => q))
		{
			// the places, as they lie: north up, the whole riddle inside the paper
			var a = new Vector2(Q.A.X, Q.A.Z); var b = Q.B != null ? new Vector2(Q.B.X, Q.B.Z) : a; var x = new Vector2(Q.X, Q.Z); var lo = a.Min(b).Min(x); var hi = a.Max(b).Max(x); var box = Size - new Vector2(96, 78) * K; float s = Math.Min(box.X / Math.Max(hi.X - lo.X, 1), box.Y / Math.Max(hi.Y - lo.Y, 1)); Vector2 P(Vector2 w) => (w - (lo + hi) / 2) * s + Size / 2;
			for (int i = 0; i < 9; i++) { var p = new Vector2((i * 0.618f % 1) * (Size.X - 40 * K) + 20 * K, (i * 0.381f % 1) * (Size.Y - 40 * K) + 20 * K); DrawArc(p, 4 * K, MathF.PI, MathF.Tau, 8, new Color(Ink, 0.22f), K); DrawArc(p + new Vector2(8 * K, 0), 4 * K, MathF.PI, MathF.Tau, 8, new Color(Ink, 0.22f), K); }
			var r = new Vector2(Size.X - 24 * K, 27 * K); DrawLine(r + Vector2.Down * 9 * K, r + Vector2.Up * 9 * K, Ink, 1.5f * K); DrawLine(r + Vector2.Left * 6 * K, r + Vector2.Right * 6 * K, Ink, K); DrawString(font, r + new Vector2(-4, -11) * K, "N", HorizontalAlignment.Left, -1, fs, Ink);
			DrawDashedLine(P(a), P(x), Red, 2 * K, 6 * K); if (Q.B != null) DrawDashedLine(P(b), P(x), Red, 2 * K, 6 * K); Place(font, fs, P(a), Q.A); if (Q.B != null) Place(font, fs, P(b), Q.B); var c = P(x); float w = 7 * K; DrawLine(c - new Vector2(w, w), c + new Vector2(w, w), Red, 3.5f * K); DrawLine(c - new Vector2(w, -w), c + new Vector2(w, -w), Red, 3.5f * K); if (Done) DrawArc(c, 13 * K, 0, MathF.Tau, 28, Red, 2 * K, true);
		}
		for (int k = 0; k < 3; k++) if (!Has[k]) { DrawColoredPolygon(Strip(k, 0), Hole); var at = new Vector2(Size.X * (k + 0.5f) / 3 - 6 * K, Size.Y / 2 + 9 * K); DrawString(font, at, "?", HorizontalAlignment.Left, -1, (int)(26 * K), new Color(Paper, 0.35f)); }
		for (int k = 1; k < 3; k++) if (Has[k - 1] || Has[k]) { var L = new Vector2[25]; for (int i = 0; i < 25; i++) { float y = m + (Size.Y - 2 * m) * i / 24; L[i] = new Vector2(Tear(k, y), y); } DrawPolyline(L, Has[k - 1] && Has[k] ? new Color(Ink, 0.45f) : new Color(1, 0.97f, 0.86f), (Has[k - 1] && Has[k] ? 1.2f : 2.4f) * K, true); }
		DrawRect(new Rect2(Vector2.Zero, Size), new Color("2c1f15"), false, 3 * K);
	}
	void Place(Font f, int fs, Vector2 p, Charts.Mark m)
	{
		if (m.Light) { DrawColoredPolygon(new[] { p + new Vector2(-4, 6) * K, p + new Vector2(-2.4f, -9) * K, p + new Vector2(2.4f, -9) * K, p + new Vector2(4, 6) * K }, Ink); DrawRect(new Rect2(p + new Vector2(-3, -4) * K, new Vector2(6, 4) * K), Paper); DrawCircle(p + new Vector2(0, -11) * K, 3 * K, Red); }
		else { DrawRect(new Rect2(p + new Vector2(-8, -2) * K, new Vector2(16, 8) * K), Ink); DrawColoredPolygon(new[] { p + new Vector2(-10, -2) * K, p + new Vector2(-1, -8) * K, p + new Vector2(10, -2) * K }, Ink); DrawColoredPolygon(new[] { p + new Vector2(-8, -2) * K, p + new Vector2(-5, -15) * K, p + new Vector2(-2, -2) * K }, Ink); }
		string t = m.Light ? m.Name[14..] : m.Name; float w = f.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X; var at = new Vector2(Math.Clamp(p.X - w / 2, 11 * K, Math.Max(11 * K, Size.X - w - 11 * K)), Math.Min(p.Y + 18 * K, Size.Y - 11 * K)); DrawStringOutline(f, at, t, HorizontalAlignment.Left, -1, fs, (int)(4 * K), Paper); DrawString(f, at, t, HorizontalAlignment.Left, -1, fs, Ink);
	}
}
