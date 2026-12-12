using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Trein;

// Draws the plane (world/Plane.cs) with the web's models: the Staggerwing (plane_*) or the Beaver (beaver_*): the body, the spinning
// propeller, pilot and passenger, the gear (the Staggerwing's legs fold inward, its tailwheel swings up; the Beaver's nose wheels swing
// up into the float bows and its main wheels up and back), and the control surfaces turning about their hinge lines
// (webmodels/parts.json, written by the exporter): the web's Plane.draw and Beaver.draw.
public partial class PlaneView : Node3D
{
	Plane PL; string kind; readonly Dictionary<string, MultiMeshInstance3D> parts = new(); readonly Dictionary<string, (Vector3 o, Vector3 ax)> hinge = new();
	public bool Cockpit;   // the camera is in the cockpit: no pilot

	public void Init(Plane p) { PL = p; }

	void Build()
	{
		foreach (var mi in parts.Values) mi.QueueFree(); parts.Clear(); hinge.Clear(); kind = PL.K.Kind;
		string pre = kind == "beaver" ? "beaver_" : "plane_", key = kind == "beaver" ? "beaver" : "plane";
		foreach (var n in new[] { "body", "prop", "pilot", "pax", "gearL", "gearR", "tailw", "noseL", "noseR", "mainL", "mainR", "elev", "rud", "ailL", "ailR", "flapL", "flapR" })
		{
			if (!WebModels.Has(pre + n)) continue; var mi = WebModels.Place(pre + n, Transform3D.Identity, new Color(0, 0, 0.6f, 0)); if (mi == null) continue; mi.Visible = false; AddChild(mi); parts[n] = mi;
		}
		try
		{
			var js = Godot.FileAccess.GetFileAsString(WebModels.Dir + "parts.json");
			foreach (var e in JsonDocument.Parse(js).RootElement.GetProperty(key).EnumerateObject())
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
		bool on = PL != null && PL.On; if (on && kind != PL.K.Kind) Build();
		foreach (var mi in parts.Values) mi.Visible = false; if (!on) return;
		var K = PL.K; Put("body", Vector3.Zero, Quaternion.Identity);
		Put("prop", new Vector3(K.PropX, K.Kind == "beaver" ? 0.02f : 0, 0), new Quaternion(Vector3.Right, PL.Prop));
		if (!Cockpit) Put("pilot", Vector3.Zero, Quaternion.Identity); Put("pax", Vector3.Zero, Quaternion.Identity);
		float g = 1 - PL.GearPos;
		if (K.Kind == "beaver")
		{
			foreach (int sd in new[] { -1, 1 })
			{
				Put(sd < 0 ? "noseL" : "noseR", new Vector3(K.NoseHinge.X, K.NoseHinge.Y, sd * K.NoseHinge.Z), new Quaternion(Vector3.Back, g * 1.66f));
				Put(sd < 0 ? "mainL" : "mainR", new Vector3(K.MainHinge.X, K.MainHinge.Y, sd * K.MainHinge.Z), new Quaternion(Vector3.Back, -g * 1.75f));
			}
		}
		else
		{
			float ga = g * MathF.PI / 2;
			Put("gearL", new Vector3(Plane.GearHinge.X, Plane.GearHinge.Y, -Plane.GearZ), new Quaternion(Vector3.Right, -ga));
			Put("gearR", new Vector3(Plane.GearHinge.X, Plane.GearHinge.Y, Plane.GearZ), new Quaternion(Vector3.Right, ga));
			Put("tailw", new Vector3(-4.4f, -0.12f, 0), new Quaternion(Vector3.Back, -g * 1.2f));
		}
		float fl = K.Kind == "beaver" ? 0.6f : 0.7f;
		void Hg(string n, float a) { if (hinge.TryGetValue(n, out var h)) Put(n, h.o, new Quaternion(h.ax.Normalized(), a)); }
		Hg("elev", -PL.Pitch * 0.35f); Hg("rud", PL.Yaw * 0.4f); Hg("ailL", -PL.Roll * 0.4f); Hg("ailR", -PL.Roll * 0.4f); Hg("flapL", -PL.FlapPos * fl); Hg("flapR", PL.FlapPos * fl);
	}
}
