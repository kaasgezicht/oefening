using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Trein;

// Draws the plane (world/Plane.cs) with the web's Staggerwing (plane_*): the body, the spinning propeller, the pilot and passenger,
// the gear legs folding inward and the tailwheel swinging up as the gear comes up, and the control surfaces turning about their own
// hinge lines (hinges from webmodels/parts.json, written by the exporter): the web's Plane.draw.
public partial class PlaneView : Node3D
{
	Plane PL; readonly Dictionary<string, MultiMeshInstance3D> parts = new(); readonly Dictionary<string, (Vector3 o, Vector3 ax)> hinge = new();
	public bool Cockpit;   // the camera is in the cockpit: no pilot

	public void Init(Plane p)
	{
		PL = p;
		foreach (var n in new[] { "body", "prop", "pilot", "pax", "gearL", "gearR", "tailw", "elev", "rud", "ailL", "ailR", "flapL", "flapR" })
		{
			var mi = WebModels.Place("plane_" + n, Transform3D.Identity, new Color(0, 0, 0.6f, 0)); if (mi == null) continue; mi.Visible = false; AddChild(mi); parts[n] = mi;
		}
		try
		{
			var js = Godot.FileAccess.GetFileAsString(WebModels.Dir + "parts.json");
			foreach (var e in JsonDocument.Parse(js).RootElement.GetProperty("plane").EnumerateObject())
				if (e.Value.TryGetProperty("o", out var o) && e.Value.TryGetProperty("ax", out var ax))
					hinge[e.Name] = (new Vector3(o[0].GetSingle(), o[1].GetSingle(), o[2].GetSingle()), new Vector3(ax[0].GetSingle(), ax[1].GetSingle(), ax[2].GetSingle()));
		}
		catch (Exception ex) { Log.Warn("plane hinges: " + ex.Message); }
	}

	void Put(string n, Vector3 off, Quaternion extra)
	{
		if (!parts.TryGetValue(n, out var mi)) return; var q = PL.Q * extra; mi.Visible = true;
		mi.Transform = new Transform3D(new Basis(q), PL.P + PL.Q * off);
	}

	public override void _Process(double delta)
	{
		bool on = PL != null && PL.On; foreach (var mi in parts.Values) mi.Visible = false; if (!on) return;
		Put("body", Vector3.Zero, Quaternion.Identity);
		Put("prop", new Vector3(Plane.PropX, 0, 0), new Quaternion(Vector3.Right, PL.Prop));
		if (!Cockpit) Put("pilot", Vector3.Zero, Quaternion.Identity); Put("pax", Vector3.Zero, Quaternion.Identity);
		float ga = (1 - PL.GearPos) * MathF.PI / 2;
		Put("gearL", new Vector3(Plane.GearHinge.X, Plane.GearHinge.Y, -Plane.GearZ), new Quaternion(Vector3.Right, -ga));
		Put("gearR", new Vector3(Plane.GearHinge.X, Plane.GearHinge.Y, Plane.GearZ), new Quaternion(Vector3.Right, ga));
		Put("tailw", new Vector3(-4.4f, -0.12f, 0), new Quaternion(Vector3.Back, -(1 - PL.GearPos) * 1.2f));
		void Hg(string n, float a) { if (hinge.TryGetValue(n, out var h)) Put(n, h.o, new Quaternion(h.ax.Normalized(), a)); }
		Hg("elev", -PL.Pitch * 0.35f); Hg("rud", PL.Yaw * 0.4f); Hg("ailL", -PL.Roll * 0.4f); Hg("ailR", -PL.Roll * 0.4f); Hg("flapL", -PL.FlapPos * 0.7f); Hg("flapR", PL.FlapPos * 0.7f);
	}
}
