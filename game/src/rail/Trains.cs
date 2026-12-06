using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Trains: the web version's js/train.js (Trains: advance, place, step) and the running parts of js/network.js (occupancy, scan,
// sigAhead, autoDrive). A train is its head position on the track (piece, distance, direction) and its vehicles behind it;
// it runs on the game clock's 0.1 s ticks: pull and brakes against gravity on grades, rolling and curve resistance and air;
// the automatic driver keeps to the line speed, stops at stations (dwell), waits at red signals, reverses at the buffers.
// Blocks between signals are occupied by every train standing in them, plus the block an automatic train has committed to.
public class TPos { public int Sid; public float T; public int Dir = 1; public TPos Copy() => new() { Sid = Sid, T = T, Dir = Dir }; }

public class Veh
{
	public string Kind, Model; public float Len, Pf, Pr, M; public bool Drive;
	public static Veh Loco01() => new() { Kind = "loco", Model = "loco01", Len = 15.2f, Pf = 4.95f, Pr = -4.3f, M = 108000, Drive = true };
	public static Veh Tender01() => new() { Kind = "tender", Model = "tender01", Len = 8.0f, Pf = 2.45f, Pr = -2.45f, M = 70000 };
	public static Veh Coach(int livery) => new() { Kind = "coach", Model = livery % 2 == 0 ? "coachRed" : "coachGreen", Len = 15, Pf = 4.9f, Pr = -4.9f, M = 27000 };
}

public class Train
{
	public int Id; public string Name = "";
	public TPos Head = new();
	public float V, Throttle, Brake, Dist; public int Rev = 1;
	public List<Veh> Veh = new();
	public bool Auto = true; public float AutoKmh = 45;
	// the driver's state
	[System.Text.Json.Serialization.JsonIgnore] public string Status = "Standing", Wait = "";
	public int LastStation; [System.Text.Json.Serialization.JsonIgnore] public Station NextStation;
	[System.Text.Json.Serialization.JsonIgnore] public float Dwell, Shake; [System.Text.Json.Serialization.JsonIgnore] public float? RedAt, VCap, StopRem;
	[System.Text.Json.Serialization.JsonIgnore] public int StopId; [System.Text.Json.Serialization.JsonIgnore] public string ResB;
	// placement: each vehicle's transform now and one tick ago (drawn in between), its grade and the curvature under it
	[System.Text.Json.Serialization.JsonIgnore] public Transform3D[] Pose = Array.Empty<Transform3D>(), Prev = Array.Empty<Transform3D>();
	[System.Text.Json.Serialization.JsonIgnore] public float[] Grade = Array.Empty<float>();
	[System.Text.Json.Serialization.JsonIgnore] public float K, PrevDist;
	[System.Text.Json.Serialization.JsonIgnore] public int Beat;
	public float Length => Veh.Sum(v => v.Len + Trains.Couple);
	public float Kmh => MathF.Abs(V) * 3.6f;
}

public class Trains
{
	public const float Couple = 0.7f;
	// the web version's defaults (js/core.js: locoTE 180 kN, locoPower 1100 kW, adhesion 1, brakeStrength 1, rollingRes 0.002,
	// gravityScale 0.5, dwell 30 s); the 01 pulls 1.35× the standard loco
	public static float TE = 180, Power = 1100, Adhesion = 1, BrakeStrength = 1, RollingRes = 0.002f, Gravity = 0.5f, DwellTime = 30, TePull = 1.35f;
	public readonly List<Train> List = new();
	public int NextId = 1;
	public event Action<Train> Puff;            // an exhaust beat (4 per turn of the driving wheels): the view puffs smoke
	public event Action<string> Say;            // a message for the player
	readonly TrackNet net;
	readonly Dictionary<string, HashSet<int>> occ = new();
	readonly Dictionary<int, bool> face = new();   // each signal's lamp as last seen by a train: red?

	public Trains(TrackNet n) { net = n; }

	// ---- moving along the track
	/// the position ds metres further on (negative: back); blocked at the end of the line
	public (TPos pos, bool blocked) Advance(TPos p, float ds, bool setSw = false)
	{
		var s = net.SegById(p.Sid); if (s == null) return (p, true);
		float t = p.T + ds * p.Dir; int dir = p.Dir, sg = ds >= 0 ? 1 : -1, guard = 0;
		while ((t > s.L || t < 0) && guard++ < 200)
		{
			bool atB = t > s.L; float ex = atB ? t - s.L : -t; int node = atB ? s.B : s.A;
			var n = net.Next(s, node, setSw);
			if (n == null) return (new TPos { Sid = s.Id, T = atB ? s.L : 0, Dir = dir }, true);
			if (n.A == node) { t = ex; dir = sg; } else { t = n.L - ex; dir = -sg; }
			s = n;
		}
		return (new TPos { Sid = s.Id, T = t, Dir = dir }, false);
	}

	/// point, height and heading (the way the position faces) of a position
	public (Vector3 p, float h, float grade, float k, Seg s)? Info(TPos pos)
	{
		var s = net.SegById(pos.Sid); if (s == null) return null;
		var q = TrackGeo.Point(s, pos.T); float y = TrackGeo.Y(s, pos.T);
		return (new Vector3(q.x, y, q.z), pos.Dir > 0 ? q.h : q.h + MathF.PI, TrackGeo.Grade(s, pos.T) * pos.Dir, s.K, s);
	}

	/// every vehicle's transform from two pivot points on the track (heading and pitch); x forward, y up, z to the side
	public void Place(Train tr)
	{
		int n = tr.Veh.Count; if (tr.Pose.Length != n) { tr.Pose = new Transform3D[n]; tr.Prev = new Transform3D[n]; tr.Grade = new float[n]; }
		float off = 0;
		for (int i = 0; i < n; i++)
		{
			var v = tr.Veh[i]; float c = off + v.Len / 2; off += v.Len + Couple;
			var f = Info(Advance(tr.Head, -(c - v.Pf)).pos); var r = Info(Advance(tr.Head, -(c - v.Pr)).pos);
			if (f == null || r == null) continue;
			var X = f.Value.p - r.Value.p; X = X.LengthSquared() < 1e-8f ? new Vector3(MathF.Cos(f.Value.h), 0, MathF.Sin(f.Value.h)) : X.Normalized();
			var Y = (Vector3.Up - X * X.Y).Normalized(); var Z = X.Cross(Y);
			tr.Pose[i] = new Transform3D(new Basis(X, Y, Z), f.Value.p - X * v.Pf);
			tr.Grade[i] = (f.Value.grade + r.Value.grade) / 2;
			if (i == 0) tr.K = f.Value.k;
		}
	}

	// ---- adding and removing
	public Train Add(Vector3 near, int coaches = 3, bool auto = true)
	{
		// the nearest point of track to `near`, then a way round that has room for the whole train behind the head
		(Seg s, float t, float d)? best = null;
		foreach (var s in net.Segs)
		{
			if (s.Pend) continue; var (t, _) = TrackGeo.Nearest(s, near.X, near.Z); t = Math.Clamp(t, 0, s.L);
			var q = TrackGeo.Point(s, t); float d = new Vector2(q.x - near.X, q.z - near.Z).Length();
			if (best == null || d < best.Value.d) best = (s, t, d);
		}
		if (best == null) { Say?.Invoke("Build some track first"); return null; }
		var veh = new List<Veh> { Veh.Loco01(), Veh.Tender01() }; for (int i = 0; i < coaches; i++) veh.Add(Veh.Coach(List.Count));
		float L = veh.Sum(v => v.Len + Couple); TPos head = null;
		foreach (int dir in new[] { 1, -1 })
		{
			var h = new TPos { Sid = best.Value.s.Id, T = best.Value.t, Dir = dir };
			var back = Advance(h, -L); if (!back.blocked) { head = h; break; }
			var fwd = Advance(back.pos, L + 1); if (!fwd.blocked && !Advance(fwd.pos, -L).blocked) { head = fwd.pos; break; }
		}
		if (head == null) { Say?.Invoke($"Not enough track here: this train needs {L:0} m"); return null; }
		if (Overlaps(head, L, null)) { Say?.Invoke("Another train stands there"); return null; }
		var tr = new Train { Id = NextId++, Head = head, Veh = veh, Auto = auto, Name = $"Train {List.Count + 1}" };
		List.Add(tr); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length);
		Log.Info($"{tr.Name} added: {veh.Count} vehicles, {L:0} m"); Say?.Invoke($"{tr.Name} is on the line");
		return tr;
	}

	bool Overlaps(TPos head, float L, Train skip)
	{
		var pts = new List<Vector3>(); for (float d = 0; d <= L; d += 6) { var i = Info(Advance(head, -d).pos); if (i != null) pts.Add(i.Value.p); }
		foreach (var o in List) { if (o == skip) continue; foreach (var p in o.Pose) foreach (var q in pts) if (p.Origin.DistanceTo(q) < 9) return true; }
		return false;
	}

	public void Remove(Train tr) { List.Remove(tr); Log.Info($"{tr.Name} removed"); }

	/// the track changed: trains whose piece is gone leave the line
	public void TrackChanged()
	{
		int before = List.Count;
		List.RemoveAll(t => net.SegById(t.Head.Sid) == null || Advance(t.Head, -t.Length + Couple).blocked && net.SegById(Advance(t.Head, -t.Length + Couple).pos.Sid) == null);
		if (List.Count < before) Say?.Invoke("A train lost its track and was taken off");
		foreach (var t in List) Place(t);
	}

	// ---- blocks and signals
	void UpdateOcc()
	{
		occ.Clear(); if (net.Signals.Count == 0) return;
		foreach (var tr in List)
		{
			float off = 0;
			foreach (var v in tr.Veh) { foreach (var d in new[] { off, off + v.Len * 0.5f, off + v.Len }) { var p = Advance(tr.Head, -d).pos; AddOcc(net.BlockAt(p.Sid, p.T), tr.Id); } off += v.Len + Couple; }
		}
		foreach (var tr in List) if (tr.ResB != null) AddOcc(tr.ResB, tr.Id);
	}
	void AddOcc(string b, int id) { if (b == null) return; if (!occ.TryGetValue(b, out var s)) occ[b] = s = new(); s.Add(id); }
	bool RedFor(string b, int id) => b != null && occ.TryGetValue(b, out var s) && s.Any(q => q != id);

	/// is this signal showing red (the block beyond it, seen by the last train that looked, holds another train)
	public bool SignalRed(Signal g) => face.TryGetValue(g.Id, out var r) && r;

	public record Ev(string Type, float D, object O, int Sid, float T, int Dir);

	/// what lies ahead of the train's leading end: signals, stations and the end of the line, nearest first
	public List<Ev> Scan(Train tr, float maxD)
	{
		var pos = tr.Rev < 0 ? Advance(tr.Head, -tr.Length + Couple).pos : tr.Head.Copy(); if (tr.Rev < 0) pos.Dir = -pos.Dir;
		var s = net.SegById(pos.Sid); float t = pos.T, d = 0; int dir = pos.Dir, guard = 0; var ev = new List<Ev>();
		while (s != null && d < maxD && guard++ < 40)
		{
			foreach (var g in net.Signals) if (g.Seg == s.Id) { float dd = dir > 0 ? g.T - t : t - g.T; if (dd > 0.5f) ev.Add(new("signal", d + dd, g, s.Id, g.T, dir)); }
			foreach (var st in net.Stations) if (st.Seg == s.Id) { float dd = dir > 0 ? st.T - t : t - st.T; if (dd > 0.5f) ev.Add(new("station", d + dd, st, s.Id, st.T, dir)); }
			d += dir > 0 ? s.L - t : t; int node = dir > 0 ? s.B : s.A;
			var n = net.Next(s, node, false); if (n == null) { ev.Add(new("end", d, null, s.Id, 0, dir)); break; }
			if (n.A == node) { t = 0; dir = 1; } else { t = n.L; dir = -1; }
			s = n;
		}
		ev.Sort((a, b) => a.D.CompareTo(b.D)); return ev;
	}

	(Ev e, string b, bool red)? SigAhead(Train tr, List<Ev> ev)
	{
		foreach (var e in ev)
		{
			if (e.Type == "end") break; if (e.Type != "signal") continue;
			var b = net.BlockAt(e.Sid, e.T + e.Dir * 0.2f); bool red = RedFor(b, tr.Id);
			var g = (Signal)e.O; face[g.Id] = red; return (e, b, red);
		}
		return null;
	}

	// ---- the simulation
	public void Step(double dtD)
	{
		float dt = (float)dtD;
		UpdateOcc();
		foreach (var tr in List) StepOne(tr, dt);
		Collisions();
	}

	void StepOne(Train tr, float dt)
	{
		Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length); tr.PrevDist = tr.Dist;
		float g = 9.81f * Gravity, M = tr.Veh.Sum(v => v.M), v = tr.V;
		if (tr.Auto) AutoDrive(tr, dt);
		else
		{
			tr.Status = MathF.Abs(v) < 0.1f ? "Standing" : "Driven by you"; tr.ResB = null; tr.RedAt = null; tr.VCap = null;
			if (net.Signals.Count > 0) { var sa = SigAhead(tr, Scan(tr, v * v / 1.2f + 40)); if (sa != null && sa.Value.red) tr.RedAt = sa.Value.e.D; }
		}
		float Fg = 0; for (int i = 0; i < tr.Veh.Count && i < tr.Grade.Length; i++) { float gr = tr.Grade[i]; Fg -= tr.Veh[i].M * g * gr / MathF.Sqrt(1 + gr * gr); }
		float vs = MathF.Max(MathF.Abs(v), 1.2f);
		float Ft = tr.Throttle * MathF.Min(TE * 1000, Power * 1000 / vs) * tr.Rev * TePull;
		float adh = 0.26f * (tr.Veh[0].M + 10000) * 9.81f * Adhesion; if (MathF.Abs(Ft) > adh) Ft = MathF.Sign(Ft) * adh * 0.75f;
		float Rr = MathF.Abs(tr.K) > 1e-6f ? 1 / MathF.Abs(tr.K) : 1e9f;
		float resist = M * g * RollingRes + M * g * MathF.Min(0.012f, 0.5f / MathF.Max(Rr, 60)) + tr.Brake * 0.14f * M * g * BrakeStrength;
		float Fa = 0.5f * 1.2f * (9 + 2.5f * (tr.Veh.Count - 2)) * v * MathF.Abs(v), Fn = Ft + Fg - Fa;
		float nv;
		if (MathF.Abs(v) < 0.05f && MathF.Abs(Fn) <= resist) nv = 0;
		else
		{
			float dir = MathF.Abs(v) < 0.05f ? MathF.Sign(Fn) : MathF.Sign(v); nv = v + (Fn - dir * resist) / M * dt;
			if (MathF.Sign(nv) != MathF.Sign(v) && MathF.Abs(v) >= 0.05f && MathF.Abs(Fn) < resist) nv = 0;
		}
		if (tr.Auto && tr.VCap != null && MathF.Abs(nv) > tr.VCap + 0.05f) nv = MathF.Sign(nv) * MathF.Max(tr.VCap.Value, MathF.Abs(v) - 1.4f * dt);
		// a red signal is never passed: when the brakes are not enough to stop 3 m before it, brake as hard as it takes
		if (tr.RedAt != null)
		{
			float s = tr.RedAt.Value - 3, av = MathF.Abs(v);
			if (s <= 0.3f) nv = 0;
			else { float need = av * av / (2 * s); if (need > 0.9f && MathF.Abs(nv) > 0) { nv = MathF.Sign(nv) * MathF.Max(0, av - need * 1.08f * dt); tr.Status = "Emergency stop: red signal"; tr.Throttle = 0; tr.Brake = 1; } }
		}
		tr.V = nv;
		float ds = tr.V * dt;
		if (MathF.Abs(ds) > 0)
		{
			var front = ds > 0 ? tr.Head : Advance(tr.Head, -tr.Length + Couple).pos;
			var a = Advance(front, ds, true);
			if (a.blocked) { if (MathF.Abs(tr.V) > 2.5f) { Say?.Invoke($"{tr.Name} hit the buffers at {MathF.Abs(tr.V) * 3.6f:0} km/h"); tr.Shake = 0.6f; } tr.V = 0; }
			else { tr.Head = ds > 0 ? a.pos : Advance(a.pos, tr.Length - Couple).pos; tr.Dist += ds; }
		}
		Place(tr); tr.Shake = MathF.Max(0, tr.Shake - dt);
		// exhaust beats: four per turn of the 2 m driving wheels
		int b = (int)MathF.Floor(MathF.Abs(tr.Dist) / (2 * MathF.PI * 1.0f / 4));
		if (b != tr.Beat) { tr.Beat = b; Puff?.Invoke(tr); }
	}

	void AutoDrive(Train tr, float dt)
	{
		float v = MathF.Abs(tr.V), look = v * v / (2 * 0.55f) + 60; var ev = Scan(tr, look); float stop = 1e9f; string why = ""; float L = tr.Length;
		var sa = SigAhead(tr, ev); tr.ResB = null; tr.RedAt = sa != null && sa.Value.red ? sa.Value.e.D : null;
		if (sa != null && !sa.Value.red && sa.Value.b != null && sa.Value.e.D < v * v / 1.2f + 25) { tr.ResB = sa.Value.b; AddOcc(sa.Value.b, tr.Id); }
		foreach (var e in ev)
		{
			if (e.Type == "end") { if (e.D - 6 < stop) { stop = e.D - 6; why = "end"; } break; }
			if (e.Type == "signal") { var b = net.BlockAt(e.Sid, e.T + e.Dir * 0.2f); if (RedFor(b, tr.Id)) { if (e.D - 8 < stop) { stop = e.D - 8; why = "signal"; } break; } }
			if (e.Type == "station")
			{
				var st = (Station)e.O; if (tr.LastStation == st.Id) continue;
				// the head stops a little short of the platform's far end (the train stands along it)
				float sd = e.D + MathF.Min(st.Len / 2 - 3, L / 2);
				if (sd < stop) { stop = sd; why = "station"; tr.NextStation = st; tr.StopId = st.Id; tr.StopRem = sd; }
				break;
			}
		}
		// the stop point lies beyond the station's marker: keep braking for it after the head has passed the marker
		if (why != "station" && tr.StopRem != null && tr.LastStation != tr.StopId)
		{
			tr.StopRem -= v * dt; if (tr.StopRem < stop) { stop = tr.StopRem.Value; why = "station"; tr.NextStation = net.Stations.Find(s => s.Id == tr.StopId); }
			if (tr.StopRem < -20 || tr.NextStation == null) { tr.StopRem = null; if (why == "station") { why = ""; stop = 1e9f; } }
		}
		float vmax = tr.AutoKmh / 3.6f, vt = MathF.Min(vmax, MathF.Sqrt(2 * 0.6f * MathF.Max(0, stop - 1.5f)));
		tr.Wait = why; tr.VCap = why != "" ? vt : null;
		if (stop < 2.5f && v < 0.3f)
		{
			tr.Throttle = 0; tr.Brake = 1; tr.V = 0;
			if (why == "station")
			{
				tr.Dwell += dt; tr.Status = $"At {tr.NextStation?.Name}";
				if (tr.Dwell > DwellTime) { tr.LastStation = tr.StopId; tr.Dwell = 0; tr.StopRem = null; Log.Info($"{tr.Name} leaves {tr.NextStation?.Name}"); }
			}
			else if (why == "end")
			{
				// at the buffers alongside a platform (a terminus: the platform was already under the train when it stopped): a station stop first
				var under = StationUnder(tr);
				if (under != null && under.Id != tr.LastStation)
				{
					tr.Dwell += dt; tr.NextStation = under; tr.Status = $"At {under.Name}";
					if (tr.Dwell > DwellTime) { tr.LastStation = under.Id; tr.Dwell = 0; Log.Info($"{tr.Name} leaves {under.Name}"); }
					return;
				}
				tr.Dwell += dt; tr.Status = "Reversing"; if (tr.Dwell > 3) { tr.Rev = -tr.Rev; tr.Dwell = 0; if (net.Stations.Count < 2) tr.LastStation = 0; }
			}
			else tr.Status = why == "signal" ? "Waiting at a red signal" : "Stopped";
			return;
		}
		tr.Dwell = 0;
		tr.Status = why == "signal" ? "Slowing for a red signal" : why == "station" ? $"Arriving at {tr.NextStation?.Name}" : "Running";
		float vn = MathF.Abs(tr.V), err = vt - vn;
		tr.Throttle = why != "" && vn > vt - 0.4f ? 0 : Math.Clamp(err * 0.4f + 0.12f, 0, 1);
		tr.Brake = Math.Clamp(-err * 0.35f - 0.05f, 0, 1); if (tr.Brake > 0.02f) tr.Throttle = 0;
	}

	/// a station whose marker lies under the train (between its two ends)
	public Station StationUnder(Train tr)
	{
		if (net.Stations.Count == 0) return null;
		for (float d = 0; d <= tr.Length; d += 2)
		{
			var p = Advance(tr.Head, -d).pos;
			foreach (var st in net.Stations) if (st.Seg == p.Sid && MathF.Abs(st.T - p.T) < 1.1f) return st;
		}
		return null;
	}

	void Collisions()
	{
		for (int a = 0; a < List.Count; a++)
			for (int b = a + 1; b < List.Count; b++)
			{
				var A = List[a]; var B = List[b];
				foreach (var pa in A.Pose) foreach (var pb in B.Pose)
						if (pa.Origin.DistanceTo(pb.Origin) < 9)
						{
							if (MathF.Abs(A.V) + MathF.Abs(B.V) > 1.5f) { Say?.Invoke($"{A.Name} and {B.Name} collided!"); A.Shake = B.Shake = 0.8f; }
							A.V = B.V = 0; goto next;
						}
				next:;
			}
	}

	// ---- saving
	public class Saved { public TPos Head { get; set; } public int Coaches { get; set; } public int Livery { get; set; } public bool Auto { get; set; } = true; public float AutoKmh { get; set; } = 45; public string Name { get; set; } public int Rev { get; set; } = 1; public int LastStation { get; set; } }
	public List<Saved> Save() => List.Select(t => new Saved { Head = t.Head, Coaches = t.Veh.Count(v => v.Kind == "coach"), Livery = t.Veh.FirstOrDefault(v => v.Kind == "coach")?.Model == "coachGreen" ? 1 : 0,
		Auto = t.Auto, AutoKmh = t.AutoKmh, Name = t.Name, Rev = t.Rev, LastStation = t.LastStation }).ToList();
	public void Load(List<Saved> d)
	{
		List.Clear(); if (d == null) return;
		foreach (var o in d)
		{
			if (o.Head == null || net.SegById(o.Head.Sid) == null) continue;
			var veh = new List<Veh> { Veh.Loco01(), Veh.Tender01() }; for (int i = 0; i < o.Coaches; i++) veh.Add(Veh.Coach(o.Livery));
			var tr = new Train { Id = NextId++, Head = o.Head, Veh = veh, Auto = o.Auto, AutoKmh = o.AutoKmh, Name = o.Name ?? $"Train {List.Count + 1}", Rev = o.Rev == 0 ? 1 : o.Rev, LastStation = o.LastStation };
			List.Add(tr); Place(tr); Array.Copy(tr.Pose, tr.Prev, tr.Pose.Length);
		}
	}
}
