using Godot;
using System;
using System.Linq;

namespace Trein;

// Derailment (a setting, off by default; js/train.js step, js/drive.js Rerail): a train driven by hand through a curve faster than
// √(tolerance × radius) leaves the rails, falls over to the outside and grinds to a halt. It lies there, holding its block, until
// it is put back (Rerail). The driver (autopilot) slows down for curves in time and never derails.
public partial class Trains
{
	public static bool DerailOn = false; public static float DerailAccel = 3;   // m/s², sideways
	public event Action<Train> Crash;           // off the rails, into the buffers, into another train: the bang

	public static float CurveSpeed(float k) => MathF.Abs(k) < 1e-6f ? 1e9f : MathF.Sqrt(DerailAccel / MathF.Abs(k));   // m/s

	/// after the speed of this step is known: too fast for the curve under the engine?
	void DerailCheck(Train tr, float v)
	{
		if (!DerailOn || tr.Auto || tr.Derailed != 0 || MathF.Abs(v) <= CurveSpeed(tr.K)) return;
		var p = Advance(tr.Head, -tr.Veh[0].Len / 2).pos; tr.Derailed = tr.K * p.Dir > 0 ? -1 : 1; tr.DerailT = 0; tr.Throttle = 0; tr.Shake = 0.8f;   // the outside of the curve (+1: the train's +z)
		Say?.Invoke($"{tr.Name} derailed! Too fast for a {1 / MathF.Abs(tr.K):0} m curve"); Crash?.Invoke(tr);
		Log.Info($"{tr.Name} derailed at {MathF.Abs(v) * 3.6f:0} km/h, radius {1 / MathF.Abs(tr.K):0} m");
	}

	/// a vehicle off the rails: over on its side, turned about its outer wheels, each a little differently
	static Transform3D Fallen(Transform3D x, int i, Train tr)
	{
		float k = tr.DerailT * tr.DerailT * (3 - 2 * tr.DerailT), s = tr.Derailed, roll = s * k * (0.62f + 0.3f * MathF.Abs(MathF.Sin(i * 2.1f + 1))), yaw = k * 0.05f * (i % 2 == 0 ? 1 : -1); var edge = new Vector3(0, 0, s * 1.3f);
		return x * new Transform3D(Basis.Identity, edge + new Vector3(0, -0.35f * k, s * 0.9f * k)) * new Transform3D(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, roll), Vector3.Zero) * new Transform3D(Basis.Identity, -edge);
	}

	/// back on the rails, standing with the brake on
	public bool Rerail(Train tr)
	{
		if (tr == null || tr.Derailed == 0) return false;
		tr.Derailed = 0; tr.DerailT = 0; tr.V = 0; tr.Throttle = 0; tr.Brake = 1; Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); Say?.Invoke($"{tr.Name} is back on the rails"); return true;
	}

	/// the lowest speed (m/s) the curves allow from the tail to `look` metres ahead, allowing for `dec` m/s² of braking on the way there
	public float CurveCap(Train tr, float look, float dec)
	{
		float cap = 1e9f; for (float d = 0; d < tr.Length; d += 6) { var s0 = net.SegById(Advance(tr.Head, -d).pos.Sid); if (s0 != null) cap = MathF.Min(cap, CurveSpeed(s0.K)); }
		var pos = Lead(tr); var s = net.SegById(pos.Sid); float t = pos.T, a = 0; int dir = pos.Dir, guard = 0;
		while (s != null && a < look && guard++ < 60)
		{
			float c = CurveSpeed(s.K); cap = MathF.Min(cap, MathF.Sqrt(c * c + 2 * dec * MathF.Max(0, a - 5)));
			a += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A; var n = net.Next(s, node, false); if (n == null) break;
			if (n.A == node) { t = 0; dir = 1; } else { t = n.L; dir = -1; } s = n;
		}
		return cap;
	}
	/// for the player at the throttle: the lowest speed (km/h) in a curve under or up to 400 m ahead of the train; null: nothing to slow down for
	public float? CurveWarning(Train tr) { if (!DerailOn || tr.Auto || tr.Derailed != 0) return null; float c = CurveCap(tr, 400, 0) * 3.6f; return c < 160 ? c : null; }
}
