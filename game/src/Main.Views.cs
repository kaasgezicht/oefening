using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// --views=<dir>[,<name>…]: six fixed views of the busy game (village, harbour, station, forest, mountain, plane), each saved as <dir>/<name>.png with its triangles.
// Wind, waves and swell stand still at a fixed moment, so the pictures of two versions can be compared pixel by pixel (tools/views.py).
public partial class Main
{
	async System.Threading.Tasks.Task Views(string arg)
	{
		var q = arg.Split(','); string dir = q[0]; var want = q.Skip(1).ToHashSet(); DirAccess.MakeDirRecursiveAbsolute(dir); var vp = GetViewport(); ulong t0 = Time.GetTicksMsec();
		vp.Disable3D = true;   // nothing to see yet: a picture takes the software renderer half a second
		ui.Visible = false; await BusyWorld(); Clock.Speed = 0; Coast.Still = 1000; ProjectSettings.SetSetting("rendering/limits/time/time_rollover_secs", 1e-4);
		foreach (var (name, at, dist, pitch, yaw) in FixedViews())
		{
			if (want.Count > 0 && !want.Contains(name)) continue;
			await ViewAt(at, dist, pitch, yaw); await Frames(60); for (int i = 0; i < 1200 && (Props.Pending > 0 || Props.Missing(Cam.World) < 1e8f); i++) await Frames(1); Props.Update(Cam.World, 1, true); while (World.Water?.Freeze() == false) await Frames(1); vp.Disable3D = false; await Frames(vp.Scaling3DMode == Viewport.Scaling3DModeEnum.Fsr2 ? 16 : 4);
			long P(RenderingServer.ViewportRenderInfoType t) => (long)RenderingServer.ViewportGetRenderInfo(vp.GetViewportRid(), t, RenderingServer.ViewportRenderInfo.PrimitivesInFrame);
			vp.GetTexture().GetImage().SavePng($"{dir}/{name}.png"); GD.Print($"views {name}: picture {P(RenderingServer.ViewportRenderInfoType.Visible) / 1000}k, shadows {P(RenderingServer.ViewportRenderInfoType.Shadow) / 1000}k ({(Time.GetTicksMsec() - t0) / 1000} s)"); GD.Print($"views {name}: counted {TrisLine()}"); vp.Disable3D = true;
		}
	}
	/// goes there and waits until everything that belongs there stands; false when plants stayed away
	async System.Threading.Tasks.Task<bool> ViewAt(Vector3 at, float dist, float pitch, float yaw)
	{
		Cam.Follow = null; Cam.Goal = null; Cam.Target = at; Cam.Dist = dist; Cam.Pitch = pitch; Cam.Yaw = yaw; await Frames(30);
		for (int i = 0; i < 1200 && (Jobs.Pending > 1 || Props.Pending > 0 || Props.Missing(Cam.World) < 1e8f || !Props.Resting || World.VillagesView.Coming > 0 || World.FarmView.Coming > 0); i++) await Frames(1);
		return Props.Missing(Cam.World) >= 1e8f;
	}
	/// where the six views are, the same in every version of the game (they follow from the world alone)
	List<(string name, Vector3 at, float dist, float pitch, float yaw)> FixedViews()
	{
		var W = World; var T = W.T; var l = new List<(string, Vector3, float, float, float)>(); Vector3 On(float x, float z) => new(x, MathF.Max(T.SampleH(x, z), T.Sea ?? -1e9f), z);
		var v = W.Villages.List.OrderByDescending(q => q.Houses.Count(h => !h.Gone)).First(); l.Add(("village", On(v.X, v.Z), 130, 0.45f, 0.6f));
		if (W.Coast?.H.OrderByDescending(h => h.Boats.Count).FirstOrDefault() is { } hb) l.Add(("harbour", On(hb.X, hb.Z), 90, 0.32f, 1.2f));
		// the first station on gentle ground with a train beside it
		foreach (var s in W.Net.Stations)
		{
			var p = TrackGeo.Point(W.Net.SegById(s.Seg), s.T); var at = On(p.x, p.z); if (at.Y < (T.Sea ?? 0) + 2 || MathF.Abs(TrackGeo.Y(W.Net.SegById(s.Seg), s.T) - at.Y) > 3 || !W.Trains.List.Any(t => new Vector2(p.x - t.Pose[0].Origin.X, p.z - t.Pose[0].Origin.Z).Length() < 150)) continue;
			float hi = 0; for (int k = 0; k < 8; k++) hi = MathF.Max(hi, On(p.x + 60 * MathF.Cos(k * 0.785f), p.z + 60 * MathF.Sin(k * 0.785f)).Y - at.Y); if (hi > 14) continue;
			l.Add(("station", at, 60, 0.3f, 0.9f)); break;
		}
		// the thickest wood of a coarse search
		(int n, float x, float z) best = (-1, 0, 0); for (int j = 1; j < 12; j++) for (int i = 1; i < 12; i++) { float x = T.W * i / 12, z = T.W * j / 12; int n = 0; for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) n += W.Veg.TreesAt((int)(x / 16) + a, (int)(z / 16) + b); if (n > best.n) best = (n, x, z); }
		l.Add(("forest", On(best.x, best.z), 60, 0.35f, 2.1f));
		if (T.BigMtns != null) { float bh = -1; Vector3 at = default; foreach (var b in T.BigMtns) if (b.H > bh) { bh = (float)b.H; at = On((float)b.x, (float)b.z); } l.Add(("mountain", at, 1500, 0.35f, 0.4f)); }
		l.Add(("plane", On(v.X, v.Z), 700, 0.4f, 2.6f));
		return l;
	}
}
