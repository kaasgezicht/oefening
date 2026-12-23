using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The compass (the web's js/air.js Compass, Fish.marks): one tape at the top of the screen while you steer a boat or fly. It shows 120
// degrees round your heading with N/E/S/W rolling past, and markers for what matters now with their distances: fishing grounds,
// harbours and wrecks at sea; airstrips, helipads, the rescue, fires and scooping water in the air. One of them is the objective: drawn
// larger, named under the tape with its distance and which way to turn. The game picks it (a full hold: the nearest harbour; a mission:
// its place); a click on a marker, N or the D-pad left/right picks another, until that one is reached or gone.
public partial class Ui
{
	public class Mark { public float X, Z; public string Kind, Label, Name; public Color Col; public object Id; public bool Auto; }
	CompassTape tape; object pinned; double markT; Vector2? scoop; double scoopT = -99; List<Mark> marks = new();
	public Mark Goal => marks.FirstOrDefault(m => Equals(m.Id, pinned)) ?? marks.FirstOrDefault(m => m.Auto);
	public IReadOnlyList<Mark> Marks => marks;

	/// heading in degrees: 0 north (−z), 90 east (+x)
	public static float Deg(float dx, float dz) => ((Mathf.RadToDeg(MathF.Atan2(dz, dx)) + 90) % 360 + 360) % 360;
	public static float Turn(float a) => ((a + 540) % 360 + 360) % 360 - 180;   // −180..180
	public static string Dist(float d) => d >= 1000 ? $"{d / 1000:0.0} km" : $"{MathF.Round(d / 10) * 10:0} m";

	static List<T> Near<T>(IEnumerable<T> L, Func<T, float> d, int n) => L.OrderBy(d).Take(n).ToList();
	/// what the compass shows for the boat or aircraft you steer
	public List<Mark> CompassMarks()
	{
		var L = new List<Mark>(); var W = main.World; if (W == null) return L; var F = W.Fishing; var b = F?.Drv; var PL = W.Plane;
		if (b != null)
		{
			float D(float x, float z) => new Vector2(x - b.X, z - b.Z).Length(); var s = F.Of(b); bool full = s.Kg >= F.HoldKg * 0.75f;
			var gs = Near(F.G.Where(g => !F.IsWreck(g)), g => D(g.X, g.Z), 4); var hs = Near(W.Coast.H, h => D(h.X, h.Z), 3); var ws = Near(F.G.Where(F.IsWreck), g => D(g.X, g.Z), 2);
			var best = gs.FirstOrDefault(g => g.Stock > 0.25f) ?? gs.FirstOrDefault();
			foreach (var g in gs) L.Add(new Mark { X = F.Shoal(g).X, Z = F.Shoal(g).Z, Kind = "fish", Name = $"{Cap(g.Fish)} ({(g.Stock > 0.66f ? "plenty" : g.Stock > 0.33f ? "some" : "few")})", Col = new Color("5ad1ff"), Id = g, Auto = !full && g == best });
			foreach (var h in hs) L.Add(new Mark { X = h.X, Z = h.Z, Kind = "anchor", Name = $"Harbour {h.V?.Name}".Trim() + (F.MarketOf(h).O is { } o ? $" (wants {o.Kg:0} kg {o.Fish})" : ""), Col = new Color("f1e7d0"), Id = h, Auto = full && h == hs[0] });
			foreach (var g in ws) L.Add(new Mark { X = F.Shoal(g).X, Z = F.Shoal(g).Z, Kind = "wreck", Name = $"Wreck: {g.Fish}", Col = new Color("d9a441"), Id = g });
			return L;
		}
		if (W.Sub is { On: true } sm)
		{
			float D(float x, float z) => new Vector2(x - sm.X, z - sm.Z).Length(); var DV = W.Dive; bool home = sm.Hull < 0.4f || DV.Used >= DV.Rack - 1; var hs = Near(W.Coast.H, h => D(h.X, h.Z), 3);
			// wrecks with something left; one that is too deep for this hull shows, but does not call
			var ws = Near(DV.Sites.Where(q => q.W != null && q.Left && (!q.Ferry || q.Found) && W.Coast.Level - q.Y < sm.MaxDepth + 50), q => D(q.X, q.Z), 3); var ls = Near(DV.Sites.Where(q => q.W == null && q.Den != "contract" && (q.Den == null || q.Found)), q => D(q.X, q.Z) + (q.Storm ? 1e5f : 0), 3); var goal = ls.FirstOrDefault(q => q.Lost) ?? ls.FirstOrDefault(q => D(q.X, q.Z) < 2500) ?? ws.FirstOrDefault(q => W.Coast.Level - q.Y < sm.MaxDepth + 4); home |= goal == null; var JB = W.Contracts; var jg = JB?.Goal; if (JB?.M != null) { home = jg == null || sm.Hull < 0.4f; if (jg is { } at) L.Add(new Mark { X = at.X, Z = at.Z, Kind = "text", Label = "!", Name = $"{Contracts.Title(JB.M)}, {W.Coast.Level - at.Y:0} m deep", Col = new Color("8fe08a"), Id = JB.M, Auto = !home }); goal = null; }
			foreach (var h in hs) L.Add(new Mark { X = h.X, Z = h.Z, Kind = "anchor", Name = $"Harbour {h.V?.Name}".Trim(), Col = new Color("f1e7d0"), Id = h, Auto = home && h == hs[0] });
			foreach (var q in ws) { float dp = W.Coast.Level - T0(q); L.Add(new Mark { X = q.X, Z = q.Z, Kind = "wreck", Name = $"{q.Name}, {dp:0} m deep{(q.Ferry && q.Raised != 3 ? "" : q.Open ? $", {Many(q.Items.Count, "find")} left" : "")}{(dp > sm.MaxDepth + 4 ? " (needs a stronger hull)" : "")}", Col = new Color("d9a441"), Id = q, Auto = !home && q == goal }); }
			foreach (var q in ls) L.Add(new Mark { X = q.X, Z = q.Z, Kind = "crate", Name = $"{(q.Storm ? q.Name + (q.Off != null ? $" off {q.Off}" : "") : q.Name)}, {Many(q.Items.Count, "find")}", Col = new Color("ff9ad0"), Id = q, Auto = !home && q == goal });
			foreach (var i in Near(DV.Near.Where(i => i.Heard && i.F.What != "contract" && (i.At == null || D(i.X, i.Z) < 60)), i => D(i.X, i.Z), 4)) L.Add(new Mark { X = i.X, Z = i.Z, Kind = "crate", Name = D(i.X, i.Z) < 25 ? i.F.Name : "Something on the sea floor", Col = new Color("ff9ad0"), Id = i });
			for (int i = 0; i < 3; i++) if (W.Charts.Circle(i) is { r: > 0 } ci) L.Add(new Mark { X = ci.at.X, Z = ci.at.Y, Kind = "text", Label = Charts.Names[i], Name = $"Chart {Charts.Names[i]}: somewhere within {ci.r:0} m of here", Col = new Color("ff9ad0"), Id = (W.Charts, i) });
			float T0(Dive.Site q) => W.T.SampleH(q.X, q.Z);
			return L;
		}
		if (PL?.On != true) return L;
		{
			float D(float x, float z) => new Vector2(x - PL.P.X, z - PL.P.Z).Length(); bool heli = PL.K == Plane.Heli, bomber = PL.K == Plane.CL415;
			var A = W.Air; var cargo = A.Cargo; var to = cargo is { } c ? A.List.Where(q => q != c.from).OrderBy(q => D(q.X, q.Z)).FirstOrDefault() : null;
			var strips = Near(A.List, q => D(q.X, q.Z), 6); if (to != null && !strips.Contains(to)) strips.Add(to);
			var fire = bomber ? W.Fires.Nearest(PL.P.X, PL.P.Z) : null; var m = heli ? W.Rescue.M : null; bool home = m != null && m.Need > 0 && m.AboardN >= m.Need;
			var next = strips.FirstOrDefault(q => D(q.X, q.Z) > 500) ?? strips.FirstOrDefault();   // not the one you stand on
			foreach (var q in strips) L.Add(new Mark { X = q.X, Z = q.Z, Kind = "text", Label = heli ? "H" : q.N.ToString(), Name = $"{(heli ? "Helipad" : "Airstrip")} {q.N} {q.V?.Name}".Trim(), Col = heli ? new Color("f5d24a") : Air.Colour(q.N).Lightened(0.25f), Id = q, Auto = fire == null && m == null && (to != null ? q == to : q == next) });
			if (m != null) L.Add(home ? new Mark { X = m.Pad.X, Z = m.Pad.Z, Kind = "text", Label = "+", Name = "Helipad: the ambulance waits", Col = new Color("8fe08a"), Id = (m, "home"), Auto = true }
				: new Mark { X = m.X, Z = m.Z, Kind = m.Type == "supply" ? "crate" : "text", Label = "SOS", Name = Rescue.Title(m), Col = new Color("ff7a5a"), Id = m, Auto = true });
			if (bomber)
			{
				bool dry = PL.WaterKg < PL.K.WaterCap * 0.3f;
				foreach (var f in Near(W.Fires.List.Where(f => !f.Done), f => D(f.X, f.Z), 4)) L.Add(new Mark { X = f.X, Z = f.Z, Kind = "fire", Name = $"Fire {f.Place}".Trim(), Col = new Color("ff8a3a"), Id = f, Auto = !dry && f == fire });
				if (dry && fire != null && ScoopSpot(fire) is { } sp) L.Add(new Mark { X = sp.X, Z = sp.Y, Kind = "drop", Name = "Water: skim it to fill the tanks", Col = new Color("5ab4ff"), Id = "scoop", Auto = true });
			}
			return L;
		}
	}
	public static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s[1..];
	/// the open water nearest to the aeroplane where it can skim 600 m (looked for every 5 s)
	Vector2? ScoopSpot(Fires.Fire f)
	{
		double now = Time.GetTicksMsec() / 1000.0; if (now - scoopT < 5) return scoop; scoopT = now; scoop = null; var PL = main.World.Plane; float w = main.World.T.W;
		bool Wet(Vector2 p) => p.X > 0 && p.Y > 0 && p.X < w && p.Y < w && PL.Water(p.X, p.Y);
		for (float r = 400; r < 9000 && scoop == null; r += 400) for (int k = 0; k < 24 && scoop == null; k++)
			{
				var p = new Vector2(PL.P.X, PL.P.Z) + Vector2.FromAngle(k * MathF.Tau / 24) * r; if (!Wet(p)) continue;
				for (int d = 0; d < 6 && scoop == null; d++) { var u = Vector2.FromAngle(d * MathF.PI / 6); bool ok = true; for (float t = -300; t <= 300 && ok; t += 50) ok = Wet(p + u * t); if (ok) scoop = p; }
			}
		return scoop;
	}

	/// another objective: the next marker clockwise (dir +1) or the one before
	public bool NextGoal(int dir)
	{
		if (tape == null || !tape.Visible || marks.Count == 0) return false; var L = marks.OrderBy(m => Turn(Deg(m.X - tape.Pos.X, m.Z - tape.Pos.Y))).ToList(); int i = Goal == null ? 0 : L.IndexOf(Goal);
		SetGoal(L[((i + dir) % L.Count + L.Count) % L.Count]); return true;
	}
	public void SetGoal(Mark m) { pinned = m.Auto ? null : m.Id; tape?.QueueRedraw(); Toast($"Objective: {m.Name}"); }

	void CompassTick()
	{
		var W = main.World; var b = W?.Fishing?.Drv; var PL = W?.Plane; var sm = W?.Sub; bool on = W?.AtHelm == true;
		if (!on || sheet != null) { if (tape != null) tape.Visible = false; if (!on) { pinned = null; marks.Clear(); } return; }
		if (tape == null || !IsInstanceValid(tape)) { tape = new CompassTape { Ui = this }; hud.AddChild(tape); }
		Vector2 pos; float hd; if (b != null) { pos = new Vector2(b.X, b.Z); hd = Deg(MathF.Cos(b.Hd), MathF.Sin(b.Hd)); } else if (sm?.On == true) { pos = new Vector2(sm.X, sm.Z); hd = Deg(MathF.Cos(sm.Hd), MathF.Sin(sm.Hd)); } else { var f = PL.Q * Vector3.Right; pos = new Vector2(PL.P.X, PL.P.Z); hd = Deg(f.X, f.Z); }
		double now = Time.GetTicksMsec() / 1000.0; if (now - markT > 0.3 || marks.Count == 0) { markT = now; marks = CompassMarks(); if (!Equals(pinned, "map")) mapMark = null; if (mapMark != null) marks.Add(mapMark); if (pinned != null && (!marks.Any(m => Equals(m.Id, pinned)) || Goal is { } g && new Vector2(g.X, g.Z).DistanceTo(pos) < 40)) pinned = null; }
		// under the top bar; on narrow screens under the money too. Messages come below it
		var vp = GetViewport().GetVisibleRect().Size; var safe = SafeInsets(); float w = Math.Min(560 * S, vp.X - 16 * S), top = (vp.X - w) / 2 > 110 * S ? 64 * S : 112 * S;
		tape.Position = new Vector2((vp.X - w) / 2, top + safe.Position.Y); tape.Size = new Vector2(w, 74 * S); tape.S = S; tape.Pos = pos; tape.Hd = hd; tape.Visible = true; tape.QueueRedraw();
		toast.OffsetTop = top + 82 * S; toast.OffsetBottom = toast.OffsetTop + 46 * S; toastLow = true;
	}
	bool toastLow;
	void ToastPlace() { if (toastLow && tape?.Visible != true) { toastLow = false; toast.OffsetTop = 74 * S; toast.OffsetBottom = 120 * S; } }

	public partial class CompassTape : Control
	{
		public Ui Ui; public float S = 1, Hd; public Vector2 Pos; readonly List<(Rect2 r, Mark m)> hit = new();
		const float Span = 120, H = 52;
		public CompassTape() { MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.None; }

		/// where each marker goes on a tape w wide (in 52-high units): on its bearing, or at an edge with an arrow; the objective always,
		/// then the nearest first; one that would cover another is left out
		public static List<(Mark m, float x, float d, bool edge, bool goal)> Layout(IEnumerable<Mark> ms, Mark goal, Vector2 pos, float hd, float w)
		{
			var kept = new List<(Mark m, float x, float d, bool edge, bool goal)>();
			foreach (var (m, d) in ms.Select(m => (m, d: new Vector2(m.X, m.Z).DistanceTo(pos))).OrderBy(q => q.m == goal ? 0 : 1).ThenBy(q => q.d))
			{
				float r = Turn(Deg(m.X - pos.X, m.Z - pos.Y) - hd); bool edge = MathF.Abs(r) > Span / 2 - 5; float half = m == goal ? 22 : 15, x = edge ? (r < 0 ? half + 12 : w - half - 12) : Math.Clamp(w / 2 + r * w / Span, half, w - half);
				bool Clash() => kept.Any(k => MathF.Abs(k.x - x) < half + (k.goal ? 22 : 15) + 2);
				if (edge && Clash()) x += r < 0 ? 50 : -50;   // a second one off to the same side stands next to it
				if (Clash()) continue; kept.Add((m, x, d, edge, m == goal));
			}
			return kept;
		}

		public override void _GuiInput(InputEvent e)
		{
			if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left } mb) return; AcceptEvent(); if (!mb.Pressed) return;
			foreach (var (r, m) in hit) if (r.Grow(4 * S).HasPoint(mb.Position)) { Ui.SetGoal(m); return; }
		}

		public override void _Draw()
		{
			float w = Size.X / S; var font = GetThemeDefaultFont(); var cream = new Color("efe8d6"); hit.Clear(); DrawSetTransform(Vector2.Zero, 0, new Vector2(S, S));
			// text is drawn at the screen's own size (scaled text is blurred)
			void Tx(string s, float x, float y, int size, Color c) { DrawSetTransform(Vector2.Zero, 0, Vector2.One); int fs = (int)(size * S); float tw = font.GetStringSize(s, HorizontalAlignment.Left, -1, fs).X; DrawString(font, new Vector2(x * S - tw / 2, y * S), s, HorizontalAlignment.Left, -1, fs, c); DrawSetTransform(Vector2.Zero, 0, new Vector2(S, S)); }
			DrawStyleBox(new StyleBoxFlat { BgColor = new Color(0.08f, 0.1f, 0.09f, 0.62f), CornerRadiusTopLeft = 10, CornerRadiusTopRight = 10, CornerRadiusBottomLeft = 10, CornerRadiusBottomRight = 10 }, new Rect2(0, 0, w, H));
			for (int d = 0; d < 360; d += 5)
			{
				float r = Turn(d - Hd); if (MathF.Abs(r) > Span / 2 - 1) continue; float x = w / 2 + r * w / Span; DrawLine(new Vector2(x, 1), new Vector2(x, d % 15 == 0 ? 8 : 5), new Color(cream, 0.65f), 1);
				if (d % 45 == 0 && MathF.Abs(r) < Span / 2 - 3) Tx(new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }[d / 45], x, d % 90 == 0 ? 20 : 19, d % 90 == 0 ? 13 : 10, d == 0 ? new Color("ff8a7a") : cream);
			}
			DrawColoredPolygon(new[] { new Vector2(w / 2 - 6, 0), new Vector2(w / 2 + 6, 0), new Vector2(w / 2, 7) }, new Color("ffd27a"));
			var goal = Ui.Goal; var L = Layout(Ui.marks, goal, Pos, Hd, w);
			foreach (var q in Enumerable.Reverse(L))
			{
				float hw = q.goal ? 17 : 12, hh = q.goal ? 11 : 8.5f, cy = q.goal ? 31 : 32; var box = new Rect2(q.x - hw, cy - hh, hw * 2, hh * 2); int rad = 5;
				DrawStyleBox(new StyleBoxFlat { BgColor = q.m.Col, BorderColor = q.goal ? Colors.White : new Color(0, 0, 0, 0.6f), BorderWidthTop = q.goal ? 2 : 1, BorderWidthBottom = q.goal ? 2 : 1, BorderWidthLeft = q.goal ? 2 : 1, BorderWidthRight = q.goal ? 2 : 1, CornerRadiusTopLeft = rad, CornerRadiusTopRight = rad, CornerRadiusBottomLeft = rad, CornerRadiusBottomRight = rad }, box);
				if (q.m.Kind == "text") Tx(q.m.Label, q.x, cy + 4.5f, q.m.Label.Length > 2 ? 10 : 12, new Color(0.07f, 0.07f, 0.07f)); else Icon(q.m.Kind, new Vector2(q.x, cy), q.goal ? 1.25f : 1);
				Tx(Dist(q.d), q.x, H - 1.5f, 9, Colors.White);
				if (q.edge && (q.x < 40 || q.x > w - 40)) { float e = q.x < w / 2 ? -1 : 1, ax = q.x + e * (hw + 4); DrawColoredPolygon(new[] { new Vector2(ax, cy - 6), new Vector2(ax, cy + 6), new Vector2(ax + e * 7, cy) }, q.goal ? Colors.White : q.m.Col); }
				hit.Add((new Rect2(box.Position * S, box.Size * S), q.m));
			}
			hit.Reverse();
			if (goal == null) return;
			float gd = new Vector2(goal.X, goal.Z).DistanceTo(Pos), tr = Turn(Deg(goal.X - Pos.X, goal.Z - Pos.Y) - Hd);
			string way = gd < 40 ? "here" : MathF.Abs(tr) < 4 ? "straight ahead" : MathF.Abs(tr) > 150 ? "behind you" : $"{MathF.Abs(tr):0}° to the {(tr < 0 ? "left" : "right")}";
			string cap = $"{goal.Name} · {Dist(gd)} · {way}"; float cw = font.GetStringSize(cap, HorizontalAlignment.Left, -1, (int)(12 * S)).X / S + 20;
			DrawStyleBox(new StyleBoxFlat { BgColor = new Color(0.08f, 0.1f, 0.09f, 0.62f), CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8 }, new Rect2(w / 2 - cw / 2, H + 3, cw, 18)); Tx(cap, w / 2, H + 16, 12, Colors.White);
		}

		/// small pictures (the font has no fish or flames)
		void Icon(string k, Vector2 c, float s)
		{
			var ink = new Color(0.07f, 0.1f, 0.12f); Vector2 P(float x, float y) => c + new Vector2(x, y) * s; Vector2[] G(params float[] a) { var p = new Vector2[a.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = P(a[i * 2], a[i * 2 + 1]); return p; }
			switch (k)
			{
				case "fish": DrawColoredPolygon(G(-7, 0, -4, -3, 0, -4, 3, -2, 5, 0, 3, 2, 0, 4, -4, 3), ink); DrawColoredPolygon(G(4, 0, 8, -4, 8, 4), ink); DrawCircle(P(-4, -0.8f), 0.8f * s, Colors.White); break;
				case "anchor": DrawArc(P(0, -4.5f), 1.6f * s, 0, MathF.Tau, 12, ink, 1.4f * s); DrawLine(P(0, -3), P(0, 6), ink, 1.8f * s); DrawLine(P(-3, -1), P(3, -1), ink, 1.5f * s); DrawArc(P(0, 1), 5 * s, 0.25f, MathF.PI - 0.25f, 14, ink, 1.8f * s); break;
				case "wreck": DrawColoredPolygon(G(-7, 0, 7, -3, 5, 3, -4, 4.5f), ink); DrawLine(P(-1, 0), P(-3.5f, -6), ink, 1.4f * s); DrawLine(P(3, -1), P(2, -5), ink, 1.2f * s); break;
				case "fire": DrawColoredPolygon(G(0, -7, 3, -2, 4.5f, 2, 3, 5.5f, 0, 6.5f, -3, 5.5f, -4.5f, 2, -2.5f, -1), ink); DrawColoredPolygon(G(0, 0, 2, 3, 0, 5.5f, -2, 3), new Color("ffd27a")); break;
				case "drop": DrawColoredPolygon(G(0, -6.5f, 3, -1, 4, 2, 2.6f, 4.8f, 0, 6, -2.6f, 4.8f, -4, 2, -3, -1), ink); break;
				case "crate": DrawRect(new Rect2(P(-5, -5), new Vector2(10, 10) * s), ink); DrawLine(P(-4, -4), P(4, 4), Colors.White, s); DrawLine(P(4, -4), P(-4, 4), Colors.White, s); break;
			}
		}
	}
}
