using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The drawn map itself (plan step I4; its frame, buttons and keys: Ui.Map.cs). The land is a texture (MapImage), the track a canvas of its
// own that only moves while you pan; over them the things you can click, with names that never overlap. Nothing of the 3D world is drawn.
public partial class MapView : Control
{
	/// something on the map. Ref: the village, station, train … itself
	public class Item { public string Kind, Name; public Vector2 At; public object Ref; public float Pri, Turn; public Color Col; public bool Say; public string Glyph; }
	public class Placed { public Item I; public Vector2 P; public Rect2? Label; public Vector2 Text; }
	public static readonly (string id, string name)[] Layers = { ("villages", "Villages"), ("rail", "Railway"), ("trains", "Trains"), ("sea", "Sea"), ("air", "Air"), ("needs", "Missions"), ("weather", "Weather") };

	public Main Main; public float S = 1; public HashSet<string> Off; public Action<Item, Vector2> Picked; public Action<Item, Vector2> Go; public Func<List<Rect2>> Covered;
	public Vector2 C; public float K = 0.05f, KTo; Vector2? hold; Vector2 holdW; public Item Sel; public Vector2 SelAt; public bool HasSel;
	Land land; Rails rails; readonly SeaChart sea = new(); List<Item> items = new(); public List<Placed> Shown = new(); double itemT; bool down, moved; Vector2 downAt; public double DrawMs, GatherMs, LayMs;
	GameWorld W => Main.World;

	static Terrain madeFor, making; static ImageTexture tex;
	public static bool Have(Terrain t) => madeFor == t && tex != null;
	/// the land's picture for this world, made on a worker the first time it is wanted
	public static void Prepare(Terrain t, Action then = null)
	{
		if (t == null || Have(t) || making == t) return; making = t;
		Jobs.Run(() => MapImage.Make(t), img => { if (making != t) return; tex = ImageTexture.CreateFromImage(img); madeFor = t; making = null; then?.Invoke(); });
	}
	public static void Forget() { madeFor = making = null; tex = null; }

	public override void _Ready()
	{
		SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop; FocusMode = FocusModeEnum.None; ClipContents = true; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
		land = new Land { V = this, TextureFilter = TextureFilterEnum.LinearWithMipmaps, ShowBehindParent = true, MouseFilter = MouseFilterEnum.Ignore }; AddChild(land); rails = new Rails { V = this, ShowBehindParent = true }; AddChild(rails);
		KTo = K; if (making != W.T) making = null; Prepare(W.T, () => { if (IsInstanceValid(this)) land.QueueRedraw(); }); W.Net.Changed += NetChanged;
	}
	public override void _ExitTree() { if (W?.Net != null) W.Net.Changed -= NetChanged; }
	void NetChanged() { rails.Fresh = false; rails.QueueRedraw(); itemT = 0; }

	public float KMin => MathF.Min(Size.X, Size.Y) / W.T.W * 0.8f; public float KMax => 0.8f * S;
	/// this place in the middle, with r metres round it in view
	public void LookAt(Vector2 w, float r) => Show(w, MathF.Min(GetViewportRect().Size.X, GetViewportRect().Size.Y) / (r * 2.6f));
	public Vector2 ToScreen(Vector2 w) => (w - C) * K + Size / 2; public Vector2 ToWorld(Vector2 p) => (p - Size / 2) / K + C;
	/// zoom by a factor; the place under `at` stays there
	public void Zoom(float f, Vector2 at, bool now = false) { if (hold == null || (hold.Value - at).Length() > 1) { hold = at; holdW = ToWorld(at); } KTo = Math.Clamp(KTo * f, KMin, KMax); if (now) { K = KTo; Keep(); } }
	public void Pan(Vector2 px) { C -= px / K; hold = null; KTo = K; Clamp(); Moved(); }
	public void Show(Vector2 at, float k) { C = at; hold = null; K = KTo = Math.Clamp(k, KMin, KMax); Clamp(); Moved(); }
	void Clamp() { float w = W.T.W; C = C.Clamp(Vector2.Zero, new Vector2(w, w)); }
	void Keep() { if (hold is { } h) C = holdW - (h - Size / 2) / K; Clamp(); Moved(); }
	void Moved() { land.QueueRedraw(); rails.Position = ToScreen(Vector2.Zero); rails.Scale = Vector2.One * (K / rails.K0); QueueRedraw(); }

	public override void _Process(double delta)
	{
		if (W?.T == null) return; float dt = (float)Math.Min(delta, 0.05);
		if (Size.X > 2 && (K < KMin * 0.999f || KTo > KMax * 1.001f)) Show(C, K);
		// held keys, the sticks and triggers
		var mv = new Vector2(Keymap.Axis("chart.pan"), Keymap.Axis("chart.pan", 2)); float zm = Keymap.Axis("chart.zoom");
		static float J(JoyAxis a) { float v = Input.GetJoyAxis(0, a); return MathF.Abs(v) < 0.18f ? 0 : (v - MathF.Sign(v) * 0.18f) / 0.82f; }
		if (Pad.Active) { mv += new Vector2(J(JoyAxis.LeftX) + J(JoyAxis.RightX), J(JoyAxis.LeftY) + J(JoyAxis.RightY)); zm += J(JoyAxis.TriggerLeft) - J(JoyAxis.TriggerRight); }
		if (mv != Vector2.Zero) Pan(-mv.LimitLength(1) * dt * 700 * S * (Input.IsKeyPressed(Key.Shift) ? 2.2f : 1));
		if (zm != 0) Zoom(MathF.Exp(-zm * dt * 2.2f), Size / 2, true);
		if (MathF.Abs(KTo / K - 1) > 0.002f) { K *= MathF.Pow(KTo / K, MathF.Min(1, dt * 14)); Keep(); } else if (K != KTo) { K = KTo; Keep(); hold = null; }
		if (K == KTo && MathF.Abs(K / rails.K0 - 1) > 0.01f) { rails.K0 = K; rails.Scale = Vector2.One; rails.QueueRedraw(); }
		WxStep(); if ((itemT -= delta) <= 0) { if (W.Trains != null && (!ReferenceEquals(linesWas, W.Trains.LineWays()) || (Orders != null) != ordersWas)) { ordersWas = Orders != null; linesWas = W.Trains.LineWays(); rails.QueueRedraw(); } itemT = 0.1; QueueRedraw(); }
	}

	public override void _GuiInput(InputEvent e)
	{
		switch (e)
		{
			case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp, Pressed: true } b: Zoom(1.25f, b.Position); break;
			case InputEventMouseButton { ButtonIndex: MouseButton.WheelDown, Pressed: true } b: Zoom(0.8f, b.Position); break;
			case InputEventMouseButton { ButtonIndex: MouseButton.Left or MouseButton.Right } b:
				if (b.Pressed) { down = true; moved = false; downAt = b.Position; }
				else { if (down && !moved && b.ButtonIndex == MouseButton.Left) Click(b.Position); down = false; }
				break;
			case InputEventMouseMotion m when down: if ((m.Position - downAt).Length() > 5 * S) moved = true; if (moved) Pan(m.Relative); break;
			case InputEventPanGesture g: Pan(-g.Delta * 9 * S); break;
			case InputEventMagnifyGesture g: Zoom(g.Factor, g.Position, true); break;
			default: return;
		}
		AcceptEvent();
	}

	/// what is it? A click on the same thing (or the same bare place) again: go there
	public void Click(Vector2 p)
	{
		if (Orders != null) { if (StopAt(p) is { } stop) Main.UiNode.AddOrder(stop); else Main.UiNode.Toast("Click a station to make it the next stop"); return; }
		var i = Hit(p); var w = i?.At ?? ToWorld(p); if (w.X < 0 || w.Y < 0 || w.X > W.T.W || w.Y > W.T.W) return;
		bool again = HasSel && (i != null ? Sel?.Ref != null && Equals(Sel.Ref, i.Ref) : Sel == null && ToScreen(SelAt).DistanceTo(p) < 16 * S);
		if (again) { Go?.Invoke(Sel, SelAt); return; }
		Sel = i; SelAt = w; HasSel = true; QueueRedraw(); Picked?.Invoke(i, w);
	}
	/// the train whose stops are being chosen (Ui.Orders.cs): only what matters for that is shown, and a click on a station adds it
	Train Orders => Main.UiNode.OrdersOf;
	public Station StopAt(Vector2 p) => Shown.Where(q => q.I.Ref is Station { Depot: false }).Select(q => (q, d: q.Label is { } r && r.HasPoint(p) ? 0 : q.P.DistanceTo(p))).Where(q => q.d < 22 * S).OrderBy(q => q.d).Select(q => (Station)q.q.I.Ref).FirstOrDefault();
	void DrawOrders()
	{
		var U = Main.UiNode; foreach (var (c, w) in new[] { (new Color(0.35f, 0.2f, 0.02f, 0.9f), 6.5f), (Orders.Line?.Color ?? new Color(1f, 0.76f, 0.2f), 4f) }) foreach (var q in U.OrdersWay.line)
		{
			if (q.Len < 0.2f) continue; int n = q.S.K == 0 ? 1 : Math.Max(1, (int)MathF.Ceiling(q.Len / 15)); var pts = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { var e = TrackGeo.Point(q.S, Mathf.Lerp(q.A, q.B, i / (float)n)); pts[i] = ToScreen(new Vector2(e.x, e.z)); }
			DrawPolyline(pts, c, w * S, true);
		}
		if (U.Marked is { } m && W.Net.StationFrame(m) is { } f) DrawArc(ToScreen(new Vector2(f.Origin.X, f.Origin.Z)), 15 * S, 0, MathF.Tau, 32, new Color(0.85f, 0.35f, 0.05f), 3 * S, true);
	}
	/// the thing drawn at this point of the screen: its sign or its name
	public Item Hit(Vector2 p)
	{
		Placed best = null; float bd = 16 * S; foreach (var q in Shown) { float d = q.P.DistanceTo(p); if (d < bd) { bd = d; best = q; } }
		return best?.I ?? Shown.FirstOrDefault(q => q.Label is { } r && r.HasPoint(p))?.I;
	}

	bool On(string layer) => !Off.Contains(layer);
	/// everything there is to show, the most wanted first
	public List<Item> Gather()
	{
		var L = new List<Item>(); var TR = W.Trains; var F = W.Fishing; var CO = W.Coast; var PL = W.Plane; Vector2 V(float x, float z) => new(x, z); bool far = K < 0.1f * S;   // from far away you find your way by the villages, near by by the stations
		void Add(string kind, string name, Vector2 at, object r, float pri, Color col, float turn = 0, bool say = true, string glyph = null) => L.Add(new Item { Kind = kind, Name = name, At = at, Ref = r, Pri = pri, Col = col, Turn = turn, Say = say, Glyph = glyph });
		if (Orders is { } ot)
		{
			var bad = Main.UiNode.OrdersWay.bad; foreach (var s in W.Net.Stations) if (s.TwinOf == 0 && W.Net.StationFrame(s) is { } sf)
			{
				var P = TR.Platforms(s).Select(q => q.Id).ToHashSet(); var at = Enumerable.Range(0, ot.Orders.Count).Where(i => P.Contains(ot.Orders[i])).ToList(); bool no = at.Any(i => i < bad.Length && bad[i] != null);
				Add("station", (at.Count > 0 ? string.Join(" · ", at.Select(i => i + 1)) + (no ? " ⚠" : "") + "  " : "") + s.Name, V(sf.Origin.X, sf.Origin.Z), s, at.Count > 0 ? 0 : 1, at.Count == 0 ? new Color("fff6e0") : no ? new Color("ff7a5a") : new Color("ffc94a"));
			}
			if (ot.Pose.Length > 0) { var o = ot.Pose[0].Origin; var f = ot.Pose[0].Basis.X * (ot.V < 0 ? -1 : 1); Add("train", ot.Name, V(o.X, o.Z), ot, 6, Ui.DotRun, MathF.Atan2(f.Z, f.X), false); }
			foreach (var v in W.Villages.List) Add("village", v.Name, V(v.X, v.Z), v, 8, new Color("fff1d0"), v.Level); return L;
		}
		if (PL?.On == true) { var f = PL.Q * Vector3.Right; Add("plane", "You", V(PL.P.X, PL.P.Z), PL, 0, new Color("ffd27a"), MathF.Atan2(f.Z, f.X)); }
		if (W.Sub is { On: true } sm) Add("boat", "You", V(sm.X, sm.Z), sm, 0, new Color("ffd27a"), sm.Hd); else if (W.SubView?.Parked is { } pk) Add("boat", "Your submarine", V(pk.X, pk.Z), W.Sub, 5, new Color("f5c542"), W.SubView.ParkedHd);
		if (F?.Drv is { } mine) Add("boat", "You", V(mine.X, mine.Z), mine, 0, new Color("ffd27a"), mine.Hd);
		if (On("needs"))
		{
			if (W.Rescue?.M is { } m) Add("sos", Rescue.Title(m), V(m.X, m.Z), m, 1, new Color("ff7a5a")); else if (PL?.On == true && W.Rescue != null) foreach (var o in W.Rescue.Offers) Add("sos", Rescue.Title(o), V(o.X, o.Z), o, 2, new Color("ffb09a"));
			if (W.Fires != null) foreach (var f in W.Fires.List) if (!f.Done) Add("fire", $"Fire {f.Place}".Trim(), V(f.X, f.Z), f, 1, new Color("ff8a3a"));
		}
		if (On("trains") && TR != null) foreach (var t in TR.List) if (t.Pose.Length > 0)
				{
					var o = t.Pose[0].Origin; var f = t.Pose[0].Basis.X * (t.V < 0 ? -1 : 1); int st = W.Alerts.State(t); Add("train", t.Name, V(o.X, o.Z), t, st == 2 ? 3 : 6, st == 2 ? Ui.DotBad : st == 1 ? Ui.DotWait : Ui.DotRun, MathF.Atan2(f.Z, f.X), K > 0.08f * S || st == 2);
				}
		if (On("rail")) foreach (var s in W.Net.Stations) if (s.TwinOf == 0 && W.Net.StationFrame(s) is { } fr) Add("station", s.Name, V(fr.Origin.X, fr.Origin.Z), s, far ? 9 : 5, new Color("fff6e0"), 0, !far);
		if (On("rail")) foreach (var s in W.Net.Depots) if (W.Net.StationFrame(s) is { } df) Add("depot", s.Name, V(df.Origin.X, df.Origin.Z), s, far ? 10 : 6, new Color("e8b98a"), 0, !far);
		if (On("villages")) foreach (var v in W.Villages.List) Add("village", v.Name, V(v.X, v.Z), v, (far ? 5 : 8) - Math.Min(2, v.Level) * 0.3f, new Color("fff1d0"), v.Level);
		if (On("air") && W.Air != null) foreach (var a in W.Air.List) Add("strip", $"Airstrip {a.N}", V(a.X, a.Z), a, 9, Air.Colour(a.N), a.H, K > 0.02f * S, a.N.ToString());
		if (On("villages") && W.Museum?.Site is { } mu) Add("museum", "Sea museum", V(mu.X, mu.Z), W.Museum, 5, new Color("ffe2a0"), 0, K > 0.02f * S);
		if (On("sea") && CO?.On == true)
		{
			foreach (var h in CO.H) Add("harbour", $"Harbour {h.V?.Name}".Trim(), V(h.X, h.Z), h, 10, new Color("bfe3ee"), 0, K > 0.02f * S);
			if (F != null) foreach (var g in F.Known) Add("wreck", W.Dive?.Sites.Find(q => q.W != null && q.Open && q.X == g.X && q.Z == g.Z) is { } st ? st.Items.Count > 0 ? $"{st.Name}: {Ui.Many(st.Items.Count, "find")} left" : $"{st.Name}, empty" : $"Wreck: {g.Fish}", V(g.X, g.Z), g, 11, new Color("d9a441"), 0, K > 0.02f * S);
			if (W.Dive != null) foreach (var q in W.Dive.Sites) if (q.W == null) { if (q.Den != "contract" && (q.Den == null || q.Found)) Add("wreck", q.Name, V(q.X, q.Z), q, 4, new Color("ff9ad0")); } else if (q.Own && q.Found) Add("wreck", !q.Open || q.Ferry && q.Raised != 3 ? q.Name : q.Items.Count > 0 ? $"{q.Name}: {Ui.Many(q.Items.Count, "find")} left" : $"{q.Name}, empty", V(q.X, q.Z), q, 5, new Color("d9a441"));
			if (K > 0.03f * S) foreach (var h in CO.H) foreach (var b in h.Boats) if (b != F?.Drv && !(F?.Of(b)?.St == "moor")) Add("boat", "Fishing boat", V(b.X, b.Z), b, 12, new Color("e8f4f7"), b.Hd, false);
			if (W.Contracts is { M: { } job } jobs && jobs.Goal is { } jg) Add("sos", Contracts.Title(job), V(jg.X, jg.Z), job, 1, new Color("ffd27a"));
			if (W.Charts != null) for (int i = 0; i < 3; i++) if (W.Charts.Circle(i) is { r: > 0 } ci) Add("wreck", $"Chart {Charts.Names[i]}: somewhere in this circle", ci.at, (W.Charts, i), 3, new Color("ff9ad0"));
			foreach (var l in CO.L) Add("light", Ui.Cap(Charts.LightName(W.Villages, l) ?? "Lighthouse"), V(l.X, l.Z), l, 13, new Color("fff3b0"), 0, false);
		}
		return L;
	}

	/// where every sign and every name goes. Two signs on one spot: the more wanted one; a name stands beside its sign where nothing is, or not at all
	public static List<Placed> Lay(List<Item> L, Func<Vector2, Vector2> at, Vector2 size, List<Rect2> covered, Func<string, Vector2> measure, float s, object sel, float gap = 13)
	{
		var o = new List<Placed>(); var seen = new Rect2(Vector2.Zero, size); var names = new List<Rect2>(); var edge = seen.Grow(-4 * s); float g2 = gap * gap * s * s;   // (plain loops: a big world has thousands of things)
		bool In(List<Rect2> R, Vector2 p) { foreach (var r in R) if (r.HasPoint(p)) return true; return false; }
		bool Hits(List<Rect2> R, Rect2 q) { foreach (var r in R) if (r.Intersects(q)) return true; return false; }
		// the signs by squares of 64 pixels: only the neighbours are looked at
		float cell = 64 * s; int cw = (int)(size.X / cell) + 1, ch = (int)(size.Y / cell) + 1; var cells = new List<Placed>[cw * ch]; int Cx(float x) => Math.Clamp((int)(x / cell), 0, cw - 1); int Cy(float y) => Math.Clamp((int)(y / cell), 0, ch - 1);
		bool Near(bool train, Vector2 p) { float g = gap * s; for (int y = Cy(p.Y - g); y <= Cy(p.Y + g); y++) for (int x = Cx(p.X - g); x <= Cx(p.X + g); x++) if (cells[y * cw + x] is { } l) foreach (var q in l) if ((q.I.Kind == "train") == train && q.P.DistanceSquaredTo(p) < g2) return true; return false; }
		bool OnSign(Placed me, Rect2 r) { float h = 8 * s; for (int y = Cy(r.Position.Y - h); y <= Cy(r.End.Y + h); y++) for (int x = Cx(r.Position.X - h); x <= Cx(r.End.X + h); x++) if (cells[y * cw + x] is { } l) foreach (var q in l) if (q != me && q.P.X + h > r.Position.X && q.P.X - h < r.End.X && q.P.Y + h > r.Position.Y && q.P.Y - h < r.End.Y) return true; return false; }
		var view = new List<(Item i, Vector2 p, float k)>(); foreach (var i in L) { var p = at(i.At); if (edge.HasPoint(p) && !In(covered, p)) view.Add((i, p, sel != null && Equals(i.Ref, sel) ? -1 : i.Pri)); }
		foreach (var (i, p, _) in view.OrderBy(q => q.k)) if (!Near(i.Kind == "train", p)) { var q = new Placed { I = i, P = p }; o.Add(q); (cells[Cy(p.Y) * cw + Cx(p.X)] ??= new()).Add(q); }
		foreach (var q in o)
		{
			if (names.Count >= 90) break; if (!q.I.Say && !(sel != null && Equals(q.I.Ref, sel))) continue; var m = measure(q.I.Name) + new Vector2(4, 2) * s; float g = 10 * s;
			for (int k = 0; k < 4; k++)
			{
				var r = new Rect2(q.P + (k == 0 ? new Vector2(g, -m.Y / 2) : k == 1 ? new Vector2(-g - m.X, -m.Y / 2) : k == 2 ? new Vector2(-m.X / 2, g) : new Vector2(-m.X / 2, -g - m.Y)), m);
				if (!seen.Encloses(r) || Hits(covered, r) || Hits(names, r) || OnSign(q, r)) continue; q.Label = r; names.Add(r); break;
			}
		}
		return o;
	}

	Font font; int fs; readonly Dictionary<string, Vector2> widths = new();
	Vector2 Measure(string t) { if (!widths.TryGetValue(t, out var v)) widths[t] = v = font.GetStringSize(t, HorizontalAlignment.Left, -1, fs); return v; }
	public override void _Draw()
	{
		if (W?.T == null) return; ulong t0 = Time.GetTicksUsec(); font ??= GetThemeDefaultFont(); if (fs != (int)(13 * S)) { fs = (int)(13 * S); widths.Clear(); }
		if (K > 0.12f * S) Near(); WxDraw();
		items = Gather(); GatherMs = (Time.GetTicksUsec() - t0) / 1000.0; Shown = Lay(items, ToScreen, Size, Covered?.Invoke() ?? new(), Measure, S, HasSel ? Sel?.Ref : null, Math.Clamp(26 - K / S * 500, 13, 26)); LayMs = (Time.GetTicksUsec() - t0) / 1000.0;   // (from far away fewer signs, with more room for their names)
		// where the crew thinks a chart leads
		if (W.Charts != null && On("sea")) for (int i = 0; i < 3; i++) if (W.Charts.Circle(i) is { r: > 0 } ci) { var p = ToScreen(ci.at); DrawCircle(p, ci.r * K, new Color(1, 0.45f, 0.7f, 0.16f)); DrawArc(p, ci.r * K, 0, MathF.Tau, 72, new Color("c2286e"), 2.5f * S, true); }
		// what you were looking at before the map opened
		if (!W.AtHelm && Orders == null)
		{
			var cam = Main.Cam; var p = ToScreen(new Vector2(cam.Target.X, cam.Target.Z)); var a = new Vector2(-MathF.Sin(cam.Yaw), -MathF.Cos(cam.Yaw)); float r = Math.Clamp(cam.Dist * K, 26 * S, 220 * S);
			DrawColoredPolygon(new[] { p - a * r * 0.5f, p + a.Rotated(0.42f) * r, p + a.Rotated(-0.42f) * r }, new Color(1, 0.93f, 0.5f, 0.55f)); DrawArc(p, 4 * S, 0, MathF.Tau, 16, new Color(0.45f, 0.3f, 0.05f), 2 * S, true);
		}
		if (Orders != null) DrawOrders();
		else if (HasSel) { if (Sel != null && items.Find(i => Equals(i.Ref, Sel.Ref)) is { } now) { Sel = now; SelAt = now.At; } DrawArc(ToScreen(SelAt), 15 * S, 0, MathF.Tau, 32, new Color(0.85f, 0.35f, 0.05f), 3 * S, true); }
		foreach (var q in Shown) if (q.I.Kind != "train") Sign(q); foreach (var q in Enumerable.Reverse(Shown)) if (q.I.Kind == "train") Sign(q);   // trains over the stations they stand at
		foreach (var q in Shown) if (q.Label is { } l)
			{
				var at = new Vector2(l.Position.X + 2 * S, l.Position.Y + S + font.GetAscent(fs)); DrawStringOutline(font, at, q.I.Name, HorizontalAlignment.Left, -1, fs, (int)(5 * S), new Color(1, 0.98f, 0.9f, 0.85f)); DrawString(font, at, q.I.Name, HorizontalAlignment.Left, -1, fs, q.I.Kind == "train" && q.I.Pri == 3 ? new Color(0.65f, 0.1f, 0.06f) : new Color(0.14f, 0.12f, 0.1f));
			}
		Scale0();
		if (Pad.Active) { var m = Size / 2; foreach (var (c, w) in new[] { (new Color(0, 0, 0, 0.5f), 4f), (Colors.White, 2f) }) foreach (var d in new[] { Vector2.Right, Vector2.Left, Vector2.Up, Vector2.Down }) DrawLine(m + d * 5 * S, m + d * 14 * S, c, w * S); }
		DrawMs = (Time.GetTicksUsec() - t0) / 1000.0;
	}

	/// from near by: fields, streets and houses of the villages in view
	void Near()
	{
		var see = new Rect2(ToWorld(Vector2.Zero), Size / K).Grow(150); void Block(Vector2 c, float a, float hx, float hz, Color col) { DrawSetTransform(ToScreen(c), a, Vector2.One); DrawRect(new Rect2(-hx * K, -hz * K, hx * 2 * K, hz * 2 * K), col); }
		if (W.Farms != null) foreach (var f in W.Farms.Fields) if (see.HasPoint(new Vector2(f.X, f.Z))) Block(new Vector2(f.X, f.Z), f.A, f.HX, f.HZ, f.Crop % 2 == 0 ? new Color(0.9f, 0.8f, 0.42f, 0.8f) : new Color(0.62f, 0.72f, 0.3f, 0.8f));
		DrawSetTransform(Vector2.Zero, 0, Vector2.One);
		foreach (var v in W.Villages.List)
		{
			if (!see.Grow(v.R).HasPoint(new Vector2(v.X, v.Z))) continue;
			foreach (var s in v.Streets) DrawLine(ToScreen(new Vector2(s.X, s.Y)), ToScreen(new Vector2(s.Z, s.W)), new Color(0.9f, 0.84f, 0.7f), MathF.Max(2, 5 * K), true);
			foreach (var h in v.Houses) if (!h.Gone && h.Done) Block(new Vector2(h.X, h.Z), h.Rot, 4.5f, 4, new Color(0.72f, 0.36f, 0.26f)); DrawSetTransform(Vector2.Zero, 0, Vector2.One);
		}
	}

	/// the length of a round number of metres, and which way north is
	void Scale0()
	{
		float m = 1; foreach (float q in new[] { 50f, 100, 200, 500, 1000, 2000, 5000, 10000, 20000, 50000 }) if (q * K < 170 * S) m = q; float w = m * K; var o = new Vector2(Size.X - 24 * S - w, Size.Y - 22 * S); var ink = new Color(0.12f, 0.12f, 0.12f);
		foreach (var (c, t) in new[] { (new Color(1, 0.98f, 0.9f, 0.85f), 7f), (ink, 3f) }) { DrawLine(o, o + new Vector2(w, 0), c, t * S); foreach (float x in new[] { 0f, w }) DrawLine(o + new Vector2(x, -5 * S), o + new Vector2(x, 5 * S), c, t * S); }
		string s = m >= 1000 ? $"{m / 1000:0} km" : $"{m:0} m"; var z = o + new Vector2(w / 2 - Measure(s).X / 2, -9 * S); DrawStringOutline(font, z, s, HorizontalAlignment.Left, -1, fs, (int)(5 * S), new Color(1, 0.98f, 0.9f, 0.85f)); DrawString(font, z, s, HorizontalAlignment.Left, -1, fs, ink);
	}

	/// a round spot, as a picture: hundreds of drawn circles cost more than all the rest of the map
	static ImageTexture dot;
	static ImageTexture Dot
	{
		get
		{
			if (dot != null) return dot; const int n = 64; var img = Image.CreateEmpty(n, n, false, Image.Format.Rgba8); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) img.SetPixel(x, y, new Color(1, 1, 1, Math.Clamp(n / 2f - new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).Length(), 0, 1)));
			img.GenerateMipmaps(); return dot = ImageTexture.CreateFromImage(img);
		}
	}

	/// the little sign of a thing: a coloured badge with an ink picture; what moves points where it goes
	void Sign(Placed q)
	{
		var c = q.P; var i = q.I; float s = S; var ink = new Color(0.14f, 0.12f, 0.1f); var edge = new Color(0.16f, 0.13f, 0.1f, 0.9f);
		void G(Color col, params float[] a) { var p = new Vector2[a.Length / 2]; for (int k = 0; k < p.Length; k++) p[k] = c + new Vector2(a[k * 2], a[k * 2 + 1]) * s; DrawColoredPolygon(p, col); }
		void Disc(float r) { Round(r + 1.5f, edge); Round(r, i.Col); } void Round(float r, Color col) => DrawTextureRect(Dot, new Rect2(c - Vector2.One * r * s, Vector2.One * 2 * r * s), false, col);
		void Dart(float l) { foreach (var (k, col) in new[] { (1.35f, edge), (1f, i.Col) }) { Vector2 P(float x, float y) => c + new Vector2(x, y).Rotated(i.Turn) * s * l * k; DrawColoredPolygon(new[] { P(1.1f, 0), P(-0.75f, 0.75f), P(-0.4f, 0) }, col); DrawColoredPolygon(new[] { P(1.1f, 0), P(-0.4f, 0), P(-0.75f, -0.75f) }, col); } }
		switch (i.Kind)
		{
			case "train": Dart(9); break;
			case "boat": Dart(i.Name == "You" ? 11 : 6); break;
			case "plane": Dart(12); break;
			case "depot": Disc(7); DrawRect(new Rect2(c + new Vector2(-3.8f, -1.5f) * s, new Vector2(7.6f, 5) * s), ink); G(ink, -4.4f, -1.5f, 0, -4.8f, 4.4f, -1.5f); DrawRect(new Rect2(c + new Vector2(-1.6f, 0) * s, new Vector2(3.2f, 3.5f) * s), new Color("fff6e0")); break;   // (a shed with its door)
			case "station": Disc(7); G(ink, -4, -1, 0, -4.5f, 4, -1); DrawRect(new Rect2(c + new Vector2(-3, -1) * s, new Vector2(6, 4.5f) * s), ink); break;
			case "village": { float r = 5 + i.Turn * 1.2f; Disc(r); G(new Color(0.72f, 0.36f, 0.26f), -4, 0.5f, 0, -3.6f, 4, 0.5f); DrawRect(new Rect2(c + new Vector2(-2.8f, 0.5f) * s, new Vector2(5.6f, 3) * s), new Color(0.72f, 0.36f, 0.26f)); break; }
			case "harbour": Disc(7); DrawLine(c + new Vector2(0, -4) * s, c + new Vector2(0, 4) * s, ink, 1.6f * s, true); DrawLine(c + new Vector2(-2.5f, -2) * s, c + new Vector2(2.5f, -2) * s, ink, 1.4f * s, true); DrawArc(c, 4 * s, 0.3f, MathF.PI - 0.3f, 12, ink, 1.6f * s, true); break;
			case "wreck": Disc(7); G(ink, -5, 0, 5, -2, 3.5f, 2.4f, -3, 3.4f); DrawLine(c + new Vector2(-1, 0) * s, c + new Vector2(-2.6f, -4.6f) * s, ink, 1.3f * s, true); break;
			case "museum": Disc(6); G(new Color(0.25f, 0.42f, 0.5f), -4.5f, -1.2f, 0, -4.4f, 4.5f, -1.2f); foreach (float cx in new[] { -3f, 0f, 3f }) G(new Color(0.25f, 0.42f, 0.5f), cx - 0.8f, -0.4f, cx + 0.8f, -0.4f, cx + 0.8f, 3.6f, cx - 0.8f, 3.6f); break;
			case "light": Disc(5); G(new Color(0.8f, 0.25f, 0.2f), -1.6f, 4, -1, -3.5f, 1, -3.5f, 1.6f, 4); break;
			case "strip": Disc(7); { float w = Measure(i.Glyph).X * 0.8f; DrawString(font, c + new Vector2(-w / 2, 4 * s), i.Glyph, HorizontalAlignment.Left, -1, (int)(fs * 0.8f), Colors.White); } break;
			case "fire": Disc(8); G(ink, 0, -6, 3, -1, 3.6f, 2, 2, 5, -2, 5, -3.6f, 2, -2, -1); break;
			case "sos": Disc(8); DrawRect(new Rect2(c + new Vector2(-1.4f, -4.5f) * s, new Vector2(2.8f, 6) * s), ink); DrawCircle(c + new Vector2(0, 4) * s, 1.6f * s, ink); break;
		}
	}

	partial class Land : Control
	{
		public MapView V;
		/// only the part in view: from near by the whole land would be a rectangle of a hundred thousand pixels
		public override void _Draw()
		{
			DrawRect(new Rect2(Vector2.Zero, V.Size), MapImage.Deep.Darkened(0.07f)); if (!Have(V.W.T)) return; float w = V.W.T.W, c = V.W.T.cs * 4;
			var a = (V.ToWorld(Vector2.Zero) - Vector2.One * c).Clamp(Vector2.Zero, new Vector2(w, w)); var b = (V.ToWorld(V.Size) + Vector2.One * c).Clamp(Vector2.Zero, new Vector2(w, w)); if (b.X <= a.X || b.Y <= a.Y) return;
			float k = tex.GetWidth() / w; DrawTextureRectRegion(tex, new Rect2(V.ToScreen(a), (b - a) * V.K), new Rect2(a * k, (b - a) * k)); if (V.On("sea")) V.sea.Draw(this, V, V.W, a, b);
		}
	}

	/// the lines, drawn once per zoom and moved along while you pan
	partial class Rails : Node2D
	{
		/// the lines like on a metro map: each in its colour, side by side where they share the track, with its number halfway
		void Lines(List<(Line l, List<Trains.Stretch> way)> L)
		{
			float S = V.S, w = 4 * S; var on = new Dictionary<int, (int dir, List<Line> who)>(); foreach (var (l, way) in L) foreach (var q in way) { if (q.Len < 1) continue; if (!on.TryGetValue(q.S.Id, out var e)) on[q.S.Id] = e = (q.Dir, new()); if (!e.who.Contains(l)) e.who.Add(l); }
			V.LinesBeside = on.Values.Count(e => e.who.Count > 1); Vector2? Tag = null; var tags = new List<Vector2>(); var font = V.GetThemeDefaultFont(); int fs = (int)(12 * S);
			foreach (var (l, way) in L)
			{
				// every piece once, over its whole run
				var parts = way.Where(q => q.Len >= 1).GroupBy(q => q.S).Select(g => new Trains.Stretch(g.Key, g.Min(q => MathF.Min(q.A, q.B)), g.Max(q => MathF.Max(q.A, q.B)))).ToList(); float all = parts.Sum(q => q.Len), half = 0, want = all * (0.35f + 0.13f * (l.No % 3)); Tag = null; if (parts.Count == 0) continue; V.LinesDrawn++;
				foreach (var (c, ww) in new[] { (new Color(1, 0.98f, 0.92f), w + 2 * S), (l.Color, w) }) foreach (var q in parts)
				{
					var (dir, who) = on[q.S.Id]; float off = (who.IndexOf(l) - (who.Count - 1) / 2f) * (w + 1.2f * S) * dir; int n = q.S.K == 0 ? 1 : Math.Clamp((int)MathF.Ceiling(q.Len * MathF.Abs(q.S.K) / 0.12f), 2, 60); var p = new Vector2[n + 1];
					for (int i = 0; i <= n; i++) { var e = TrackGeo.Point(q.S, Mathf.Lerp(q.A, q.B, i / (float)n)); p[i] = new Vector2(e.x, e.z) * K0 + new Vector2(-MathF.Sin(e.h), MathF.Cos(e.h)) * off; } DrawPolyline(p, c, ww, true);
				}
				foreach (var q in parts) { if (half + q.Len >= want) { var e = TrackGeo.Point(q.S, q.A + want - half); Tag = new Vector2(e.x, e.z) * K0; break; } half += q.Len; }
				if (Tag is { } at && all * K0 > 60 * S) { for (int g = 0; g < 6 && tags.Any(o => o.DistanceTo(at) < 20 * S); g++) at += new Vector2(20 * S, 0); tags.Add(at); }
				else tags.Add(new Vector2(float.NaN, 0));
			}
			int k = 0; foreach (var (l, way) in L) { if (!way.Any(q => q.Len >= 1)) continue; var at = tags[k++]; if (float.IsNaN(at.X)) continue; DrawCircle(at, 10 * S, new Color(1, 0.98f, 0.92f), antialiased: true); DrawCircle(at, 8.5f * S, l.Color, antialiased: true); string s = l.No.ToString(); var z = font.GetStringSize(s, HorizontalAlignment.Left, -1, fs); DrawString(font, at + new Vector2(-z.X / 2, font.GetAscent(fs) - z.Y / 2), s, HorizontalAlignment.Left, -1, fs, Colors.White); }
		}
		public MapView V; public float K0 = 0.05f; public bool Fresh; readonly List<Vector2[]> ways = new();
		public override void _Draw()
		{
			if (!V.On("rail")) return; var net = V.W.Net;
			if (!Fresh)
			{
				Fresh = true; ways.Clear();
				foreach (var s in net.Segs) { if (s.Pend) continue; int n = s.K == 0 ? 1 : Math.Clamp((int)MathF.Ceiling(s.L * MathF.Abs(s.K) / 0.12f), 2, 60); var p = new Vector2[n + 1]; for (int i = 0; i <= n; i++) { var q = TrackGeo.Point(s, s.L * i / n); p[i] = new Vector2(q.x, q.z); } ways.Add(p); }
			}
			var scr = ways.Select(p => p.Select(q => q * K0).ToArray()).ToList(); float w = Math.Clamp(3 * K0, 2.2f, 4) * V.S;
			foreach (var p in scr) DrawPolyline(p, new Color(1, 0.97f, 0.88f, 0.9f), w + 2.5f * V.S, true); foreach (var p in scr) DrawPolyline(p, new Color(0.3f, 0.2f, 0.16f), w, true);
			V.LinesDrawn = V.LinesBeside = 0; if (V.Orders == null && V.W.Trains?.LineWays() is { Count: > 0 } L) Lines(L);
		}
	}
	object linesWas; bool ordersWas; public int LinesDrawn, LinesBeside;
	public void Relayer() { rails.QueueRedraw(); QueueRedraw(); }
}
