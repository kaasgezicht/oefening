using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The weather on the map (plan step 13M): where it rains, snows or storms now, as soft patches with a name and an arrow the way they go. Only when the weather travels.
public partial class MapView
{
	public const int WN = 96; public sealed record WxSpot(string Name, Vector2 At, int Cells);
	ImageTexture wxTex; double wxAt = -1e9; bool wxBusy; public List<WxSpot> WxSpots { get; private set; } = new(); public bool WxShown => wxTex != null && On("weather") && W.Weather?.Moving == true && Orders == null;
	/// the kinds of falling weather in a square of n × n places, and the biggest patches of each
	public static (byte[] rgba, List<WxSpot> spots) Falling(WeatherMap m, double t, float[] season, float day, float from, float size, int n = WN)
	{
		var by = new byte[n * n * 4]; var kind = new byte[n * n]; var st = new Weather.State(); float c = size / n;
		for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
		{
			m.Get(from + (i + 0.5f) * c, from + (j + 0.5f) * c, t, season, day, st); float f = Math.Clamp(Math.Max(st.Rain * 1.1f, st.Snow), 0, 1), s = Math.Clamp(st.Storm, 0, 1), w = st.Snow > st.Rain ? 1 : 0; int k = (j * n + i) * 4;
			by[k] = (byte)(255 * Mathf.Lerp(Mathf.Lerp(0.20f, 0.22f, s), 0.97f, w)); by[k + 1] = (byte)(255 * Mathf.Lerp(Mathf.Lerp(0.38f, 0.16f, s), 0.98f, w)); by[k + 2] = (byte)(255 * Mathf.Lerp(Mathf.Lerp(0.72f, 0.42f, s), 1f, w)); by[k + 3] = (byte)(255 * (0.42f * f + 0.2f * s));
			if (st.Storm > 0.5f) kind[j * n + i] = 3; else if (st.Rain > 0.35f) kind[j * n + i] = 1; else if (st.Snow > 0.35f) kind[j * n + i] = 2;
		}
		var o = new List<WxSpot>(); var q = new Queue<int>();
		for (int a = 0; a < kind.Length; a++)
		{
			byte K = kind[a]; if (K == 0) continue; var cells = new List<Vector2I>(); kind[a] = 0; q.Enqueue(a); while (q.Count > 0) { int b = q.Dequeue(), x = b % n, y = b / n; cells.Add(new(x, y)); foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) { int u = x + dx, v = y + dy; if (u < 0 || v < 0 || u >= n || v >= n || kind[v * n + u] != K) continue; kind[v * n + u] = 0; q.Enqueue(v * n + u); } }
			if (cells.Count < 12) continue; var mean = new Vector2((float)cells.Average(e => e.X), (float)cells.Average(e => e.Y)); var at = cells.MinBy(e => (new Vector2(e.X, e.Y) - mean).LengthSquared()); o.Add(new(K == 3 ? "Storm" : K == 2 ? "Snow" : "Rain", new Vector2(from + (at.X + 0.5f) * c, from + (at.Y + 0.5f) * c), cells.Count));
		}
		return (by, o.OrderByDescending(e => e.Cells * (e.Name == "Storm" ? 4 : 1)).Take(5).ToList());
	}
	void WxStep()
	{
		var X = W.Weather; if (X?.Moving != true || !On("weather") || wxBusy || Math.Abs(X.T - wxAt) < 1 && wxTex != null) return; wxBusy = true; double t = X.T; var M = X.Map; var se = (float[])X.SeasonW.Clone(); float day = X.DayPart, w = W.T.W;
		Jobs.Run(() => Falling(M, t, se, day, 0, w), r => { wxBusy = false; if (!IsInstanceValid(this)) return; wxAt = t; var im = Image.CreateFromData(WN, WN, false, Image.Format.Rgba8, r.rgba); if (wxTex == null) wxTex = ImageTexture.CreateFromImage(im); else wxTex.Update(im); WxSpots = r.spots; QueueRedraw(); });
	}
	void WxDraw()
	{
		if (!WxShown) return; float w = W.T.W; DrawTextureRect(wxTex, new Rect2(ToScreen(Vector2.Zero), Vector2.One * w * K), false); var d = W.Weather.Map.Wind.Normalized();
		foreach (var s in WxSpots)
		{
			var p = ToScreen(s.At); if (p.X < 0 || p.Y < 0 || p.X > Size.X || p.Y > Size.Y) continue; var col = s.Name == "Snow" ? new Color(0.25f, 0.35f, 0.5f) : new Color(0.13f, 0.18f, 0.42f); float r = 13 * S; var n = d.Rotated(MathF.PI / 2);
			foreach (var (c, g) in new[] { (col, 3f), (Colors.White, 0f) }) { DrawLine(p - d * r, p + d * r * 0.4f, c, (3 + g) * S, true); DrawColoredPolygon(new[] { p + d * (r + g * S), p + (n * (6 + g) - d * g) * S, p - (n * (6 + g) + d * g) * S }, c); }
			var z = p + new Vector2(-Measure(s.Name).X / 2, (d.Y > 0 ? -1 : 1) * 24 * S + 4 * S); DrawStringOutline(font, z, s.Name, HorizontalAlignment.Left, -1, fs, (int)(5 * S), new Color(1, 1, 1, 0.85f)); DrawString(font, z, s.Name, HorizontalAlignment.Left, -1, fs, col);
		}
	}
}
