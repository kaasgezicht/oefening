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
		string pre = kind == "beaver" ? "beaver_" : kind == "cl415" ? "cl415_" : "plane_", key = kind == "beaver" ? "beaver" : kind == "cl415" ? "cl415" : "plane";
		if (kind == "heli")
		{
			void Add(string key2, string model) { var mi = WebModels.Place("heli_" + model, Transform3D.Identity, new Color(0, 0, 0.6f, 0), moves: true); if (mi == null) return; mi.Visible = false; AddChild(mi); parts[key2] = mi; }
			foreach (var n in new[] { "body", "pilot", "glass", "hub", "swash", "noseFork", "noseWheel", "door", "beacon" }) Add(n, n);
			for (int k = 0; k < 4; k++) Add("blade" + k, "blade"); for (int k = 0; k < 10; k++) Add("fanB" + k, "fanB"); Add("mainWheel0", "mainWheel"); Add("mainWheel1", "mainWheel");
			return;
		}
		foreach (var n in new[] { "body", "prop", "pilot", "pax", "gearL", "gearR", "tailw", "noseL", "noseR", "mainL", "mainR", "elev", "rud", "ailL", "ailR", "flapL", "flapR" })
		{
			if (!WebModels.Has(pre + n)) continue; var mi = WebModels.Place(pre + n, Transform3D.Identity, new Color(0, 0, 0.6f, 0), moves: true); if (mi == null) continue; mi.Visible = false; AddChild(mi); parts[n] = mi;
		}
		if (kind == "cl415") foreach (var (key2, model) in new[] { ("prop1", "prop"), ("probe1", "probe"), ("noseG", "noseG"), ("probe", "probe"), ("glass", "glass") })
			{ if (parts.ContainsKey(key2)) continue; var mi = WebModels.Place("cl415_" + model, Transform3D.Identity, new Color(0, 0, 0.6f, 0), moves: true); if (mi == null) continue; mi.Visible = false; AddChild(mi); parts[key2] = mi; }
		try
		{
			var js = Godot.FileAccess.GetFileAsString(WebModels.Dir + "parts.json");
			foreach (var e in JsonDocument.Parse(js).RootElement.GetProperty(key).EnumerateObject())
				if (e.Value.TryGetProperty("o", out var o) && e.Value.TryGetProperty("ax", out var ax))
					hinge[e.Name] = (new Vector3(o[0].GetSingle(), o[1].GetSingle(), o[2].GetSingle()), new Vector3(ax[0].GetSingle(), ax[1].GetSingle(), ax[2].GetSingle()));
		}
		catch (Exception ex) { Log.Warn("plane hinges: " + ex.Message); }
	}

	/// the helicopter (the web's Heli.draw): hub, four blades feathering and flapping, the swashplate, the fenestron's ten blades,
	/// the castering nose wheel, rolling main wheels, the sliding door
	void Heli()
	{
		Quaternion Ax(Vector3 v, float a) => new(v, a);
		Put("body", Vector3.Zero, Quaternion.Identity); if (!Cockpit) { Put("pilot", Vector3.Zero, Quaternion.Identity); Put("glass", Vector3.Zero, Quaternion.Identity); }
		Put("beacon", Vector3.Zero, Quaternion.Identity);
		var hub = Plane.Hub; float ro = PL.RotorUp; Put("hub", hub, Ax(Vector3.Up, -PL.Prop));
		float th0 = 0.02f + 0.1f * Math.Clamp(PL.AnColl, 0, 1.8f), cone = -0.06f * (1 - ro * ro) + 0.045f * Math.Clamp(PL.AnColl, 0, 1.8f) * ro * ro;
		for (int k = 0; k < 4; k++)
		{
			float ps = PL.Prop + k * MathF.PI / 2, c = MathF.Cos(ps), sn = MathF.Sin(ps), th = th0 - PL.AnLon * 0.07f * sn + PL.AnLat * 0.07f * c, be = cone + (PL.AnLon * 0.045f * c - PL.AnLat * 0.045f * sn) * ro;
			Put("blade" + k, hub, Ax(Vector3.Up, -ps) * Ax(Vector3.Back, be) * Ax(Vector3.Right, -th));
		}
		Put("swash", new Vector3(hub.X, hub.Y - 0.36f + PL.AnColl * 0.04f, hub.Z), Ax(Vector3.Back, PL.AnLon * 0.08f) * Ax(Vector3.Right, -PL.AnLat * 0.08f));
		for (int k = 0; k < 10; k++) Put("fanB" + k, Plane.Fan, Ax(Vector3.Back, PL.FanA + k * 0.6283f) * Ax(Vector3.Right, 0.25f + PL.AnPed * 0.35f));
		var pv = new Vector3(2.88f, -0.79f, 0); var sw = Ax(Vector3.Up, -PL.AnSw); var ao = sw * new Vector3(0.06f, -0.23f, 0);
		Put("noseFork", pv, sw); Put("noseWheel", pv + ao, sw * Ax(Vector3.Back, -PL.AnWn));
		Put("mainWheel0", new Vector3(-0.95f, -0.96f, -1.14f), Ax(Vector3.Back, -PL.AnWa)); Put("mainWheel1", new Vector3(-0.95f, -0.96f, 1.14f), Ax(Vector3.Back, -PL.AnWa));
		float o = Math.Clamp(PL.AnDoor * 4, 0, 1), sl = Math.Clamp((PL.AnDoor - 0.2f) / 0.8f, 0, 1); Put("door", new Vector3(-1.28f * sl, 0, 0.06f * o), Quaternion.Identity);
	}

	void Put(string n, Vector3 off, Quaternion extra)
	{
		if (!parts.TryGetValue(n, out var mi)) return; var q = PL.Q * extra; mi.Visible = true;
		mi.Transform = new Transform3D(new Basis(q), PL.P + PL.Q * off);
	}

	public override void _Process(double delta)
	{
		using var __prof = Prof.S("Plane");
		bool on = PL != null && PL.On; if (on && kind != PL.K.Kind) Build();
		foreach (var mi in parts.Values) mi.Visible = false; if (!on) return;
		if (PL.K == Plane.Heli) { Heli(); return; }
		if (PL.K == Plane.CL415)
		{
			var C = Plane.CL415; Put("body", Vector3.Zero, Quaternion.Identity); if (!Cockpit) { Put("pilot", Vector3.Zero, Quaternion.Identity); Put("glass", Vector3.Zero, Quaternion.Identity); }
			Put("prop", C.Props[0], new Quaternion(Vector3.Right, -PL.Prop)); Put("prop1", C.Props[1], new Quaternion(Vector3.Right, PL.Prop));
			float gg = 1 - PL.GearPos; Put("noseG", C.NoseHinge, new Quaternion(Vector3.Back, gg * 1.9f));
			Put("mainL", new Vector3(C.MainHinge.X, C.MainHinge.Y, -C.MainHinge.Z), new Quaternion(Vector3.Right, -gg * 1.6f)); Put("mainR", new Vector3(C.MainHinge.X, C.MainHinge.Y, C.MainHinge.Z), new Quaternion(Vector3.Right, gg * 1.6f));
			if (PL.ProbeOut > 0.02f) { Put("probe", new Vector3(C.Probe.X, C.Probe.Y + 0.3f * (1 - PL.ProbeOut), -C.Probe.Z), Quaternion.Identity); Put("probe1", new Vector3(C.Probe.X, C.Probe.Y + 0.3f * (1 - PL.ProbeOut), C.Probe.Z), Quaternion.Identity); }
			void H2(string n, float a) { if (hinge.TryGetValue(n, out var h)) Put(n, h.o, new Quaternion(h.ax.Normalized(), a)); }
			H2("elev", -PL.Pitch * 0.3f); H2("rud", PL.Yaw * 0.35f); H2("ailL", -PL.Roll * 0.35f); H2("ailR", PL.Roll * 0.35f); H2("flapL", PL.FlapPos * 0.6f); H2("flapR", PL.FlapPos * 0.6f);
			return;
		}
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
