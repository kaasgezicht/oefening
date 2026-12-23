using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Money you can see (plan step I2): what a train earns floats up from the station ("+ € 320") and fades, with a soft coin that is only
// heard from near by. Payments shortly after each other at the same place are added together. Two settings (Screen, Sound), both on.
public partial class PayView : Node3D
{
	public const float Life = 3.6f, Join = 2f, Near = 90; const int Max = 12;
	sealed class Pay { public Label3D L; public Vector3 At; public double Sum; public float Age = 1e9f; }
	readonly List<Pay> pays = new(); Main main; double coinT; static AudioStreamWav coin;
	public double Shown { get; private set; }   // every euro that has been on the screen (the self-test compares it with what was paid)
	public int Coins { get; private set; }
	/// what floats now: text and place
	public IEnumerable<(string text, Vector3 at, float alpha, float rise)> Now => pays.Where(p => p.Age < Life).Select(p => (p.L.Text, p.L.GlobalPosition + Origin.Shift, p.L.Modulate.A, p.L.Offset.Y));

	public void Init(Main m, Trains T, TrackNet net)
	{
		main = m; T.Paid += (tr, sum, st) => { if (net.StationFrame(T.Home(st)) is { } f) Show(f * new Vector3(0, st.Town ? 20 : 15, 9), sum); };
	}

	public void Show(Vector3 at, double sum)
	{
		if (Settings.D.PayCoin && coinT <= 0 && main.World?.TrainsView?.Sfx is { } sfx) { coinT = 0.7; coin ??= Sfx.Coin(); if (sfx.Play(coin, at, -7, 0.97f + 0.06f * GD.Randf())) Coins++; }
		if (!Settings.D.PayFloat) return;
		var p = pays.Find(q => q.Age < Join && q.At.DistanceTo(at) < Near);
		if (p != null) { p.Sum += sum; p.Age = Math.Min(p.Age, 0.5f); }
		else
		{
			p = pays.Find(q => q.Age >= Life);
			if (p == null && pays.Count < Max)
			{
				p = new Pay { L = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, FontSize = 40, OutlineSize = 14, PixelSize = 0.0007f, OutlineModulate = new Color(0.13f, 0.20f, 0.08f), VisibilityRangeEnd = 2500, RenderPriority = 2, OutlineRenderPriority = 1 } };
				AddChild(p.L); pays.Add(p);
			}
			p ??= pays.MaxBy(q => q.Age); p.At = at; p.Sum = sum; p.Age = 0;
		}
		Shown += sum; p.L.Text = $"+ € {Money.F(p.Sum)}"; Put(p);
	}
	void Put(Pay p)
	{
		float t = p.Age / Life, up = 1 - (1 - t) * (1 - t), a = Math.Min(1, p.Age * 6 + 0.2f) * Math.Clamp((1 - t) * 3, 0, 1); p.L.Visible = p.Age < Life;
		p.L.Position = p.At; p.L.Offset = new Vector2(0, 44 + 120 * up);   // (pixels: above the name board, and seen to rise from any distance)
		p.L.Modulate = new Color(1f, 0.93f, 0.55f, a); p.L.OutlineModulate = new Color(0.13f, 0.20f, 0.08f, a * 0.9f);
	}
	public bool Hold;   // pictures: nothing moves
	public override void _Process(double delta)
	{
		if (Hold) return;
		coinT -= delta; foreach (var p in pays) if (p.Age < Life) { p.Age += (float)delta; Put(p); }
	}
}
