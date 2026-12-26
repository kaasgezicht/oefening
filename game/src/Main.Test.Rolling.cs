using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Plan step 13C: the rolling stock of art/trains.py (self-test "rolling"; pictures: --build=loco-green --black --view=close|front|zoom|cab): the sizes of the real
// engine (docs/trains.md), lamps, smoke and driver where the model has them, levels of detail without a jump, and many trains for no more than before
public partial class Main
{
	/// trains that only stand to be looked at: engine and tender (and cars), one every `at`
	List<Train> Fleet(int n, Func<int, Vector3> at, string loco = null, int coaches = 0)
	{
		var o = new List<Train>();
		for (int i = 0; i < n; i++)
		{
			var t = new Train { Id = 900000 + i, Name = "Fleet" }; t.Veh.AddRange(LocoKind.Of(loco).Pair()); for (int k = 0; k < coaches; k++) t.Veh.Add(Veh.Coach(k)); float off = 0; var p = at(i);
			t.Pose = t.Veh.Select(v => { float c = off + v.Front; off += v.Len + Trains.Couple; return new Transform3D(Basis.Identity, p - new Vector3(c, 0, 0)); }).ToArray(); t.Prev = t.Pose.ToArray(); t.Grade = new float[t.Veh.Count]; o.Add(t);
		}
		return o;
	}
	static List<Vector3> PointsOf(ArrayMesh m) => Enumerable.Range(0, m.GetSurfaceCount()).SelectMany(k => m.SurfaceGetArrays(k)[(int)Mesh.ArrayType.Vertex].AsVector3Array()).ToList();

	async System.Threading.Tasks.Task TestRolling(Action<bool, string> Check)
	{
		var V = World.TrainsView; var L = World.Trains.List; var list0 = L.ToList(); int sp0 = Clock.Speed; var cam0 = (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch); var win = GetWindow(); var size0 = win.Size; win.Size = new Vector2I(1280, 800); Clock.Speed = 0; Cam.Follow = null; Cam.Goal = null; await Frames(2);
		// ---- the real sizes, within 2 % (docs/trains.md)
		foreach (var (k, name, realLen, realHigh, wall, realWall) in new[] { (LocoKind.Black, "the class 01", 23.75f, 4.55f, 1.2f, 3.95f), (LocoKind.Green, "the NS 3700", 18.48f, 4.52f, 1.39f, 3.3f) })
		{
			var e = WebModels.Get(k.Model); var t = WebModels.Get(k.Tender); var (vl, vt) = (k.Loco(), k.Tend()); float gap = vl.Len - vl.Front + Trains.Couple + vt.Front; var pe = PointsOf(e.Mesh); var pt = PointsOf(t.Mesh);
			float front = e.Box.End.X, rear = -gap + t.Box.Position.X, len = front - rear, high = e.Box.End.Y, tank = pt.Where(q => q.X is > -3 and < 1.6f && MathF.Abs(MathF.Abs(q.Z) - wall) < 0.1f).Max(q => q.Y); bool Near(float a, float b) => MathF.Abs(a - b) <= b * 0.02f;
			Check(Near(len, realLen) && Near(high, realHigh) && Near(tank, realWall), $"rolling: {name} with its tender is {len:0.00} m over buffers ({realLen}), its chimney {high:0.00} m high ({realHigh}), the coal walls {tank:0.00} m ({realWall})");
			// the driving wheels as big as the engine's steps of steam say, one behind the other, on the rail; the bogies where the track is read
			var wheels = new List<(float x, float r)>(); foreach (var m in new[] { e.Mesh }) for (int q = 0; q < m.GetSurfaceCount(); q++) { var c1 = m.SurfaceGetArrays(q)[(int)Mesh.ArrayType.Custom1].AsFloat32Array(); for (int i = 0; i < c1.Length; i += 4) if (c1[i] == 1 && !wheels.Any(w => MathF.Abs(w.x - c1[i + 1]) < 0.01f)) wheels.Add((c1[i + 1], c1[i + 3])); }
			var drive = wheels.Where(w => w.r > 0.8f).ToList(); float bogie = wheels.OrderByDescending(w => w.x).Take(2).Average(w => w.x); Check(drive.Count == 3 && drive.All(w => MathF.Abs(w.r - k.R) < 0.001f) && MathF.Abs(bogie - vl.Pf) < 0.05f, $"rolling: {name} has {drive.Count} driving axles of {drive[0].r * 2:0.00} m, steam and wheels agree ({k.R * 2:0.00}), its bogie at {bogie:0.00} m follows the track ({vl.Pf})");
			// what hangs on the model: smoke from the chimney's top, the whistle on a pipe, water out of the cocks, the driver inside the cab with nothing in the face
			float top = pe.Where(q => new Vector2(q.X - k.Chim.X, q.Z).Length() < 0.4f).Max(q => q.Y), wh = pe.Min(q => q.DistanceTo(k.WhistleAt)), dr = pe.Min(q => q.DistanceTo(k.Drain)), eye = pe.Min(q => q.DistanceTo(k.Eye)); bool roof = pe.Any(q => q.Y > k.Eye.Y + 0.2f && MathF.Abs(q.X - k.Eye.X) < 1.4f && MathF.Abs(q.Z) < 1.6f);
			float coach = -gap - (vt.Len - vt.Front) - Trains.Couple - Veh.Coach(0).Len / 2 + WebModels.Get("coachRed").Box.End.X, touch = rear - coach;
			Check(MathF.Abs(top - k.Chim.Y) < 0.05f && wh < 0.15f && dr < 0.25f && eye > 0.2f && roof && touch is > -0.05f and < 0.3f, $"rolling: {name}: chimney {top:0.00}, whistle {wh:0.00} m off, cocks {dr:0.00}, the driver has {eye:0.00} m of room under a roof ({roof}); between tender and coach {touch:0.00} m");
		}
		// ---- the coaches: buffers that meet, and glass where the shader puts the people (web_veh.gdshaderinc: bays of 1.74 m from -6.1, 2.55 up, farther out than 1.39)
		foreach (string c in new[] { "coachRed", "coachGreen", "coachRoyal" })
		{
			var m = WebModels.Get(c); float apart = Veh.Coach(0).Len + Trains.Couple - (m.Box.End.X - m.Box.Position.X), low = m.Box.Position.Y; var panes = new HashSet<(int, int, int)>(); int off = 0;
			for (int q = 0; q < m.Mesh.GetSurfaceCount(); q++)
			{
				var arr = m.Mesh.SurfaceGetArrays(q); var vs = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var cs = arr[(int)Mesh.ArrayType.Custom0].AsFloat32Array(); var ix = arr[(int)Mesh.ArrayType.Index].AsInt32Array();
				for (int i = 0; i < ix.Length; i += 3) { var mid = (vs[ix[i]] + vs[ix[i + 1]] + vs[ix[i + 2]]) / 3; if (MathF.Abs(mid.Z) < 1.391f || MathF.Abs(mid.Z) > 1.43f || mid.Y is < 2.2f or > 2.9f || cs[ix[i] * 4 + 3] != 2) continue; int bay = (int)MathF.Floor((mid.X + 6.97f) / 1.74f); float d = MathF.Abs(MathF.Abs(mid.X + 6.1f - bay * 1.74f) - 0.31f); if (d > 0.3f) off++; panes.Add((bay, mid.Z > 0 ? 1 : 0, mid.X > -6.1f + bay * 1.74f ? 1 : 0)); }
			}
			Check(MathF.Abs(apart) < 0.03f && MathF.Abs(low) < 0.04f && panes.Count == 32 && off == 0, $"rolling: {c}: {apart:0.00} m between the buffers of two coaches, wheels {low:0.00} m over the rail, {panes.Count} of 32 windows where the people sit ({off} elsewhere)");
		}
		// ---- the goods wagons: buffers that meet, axles where the game puts them, and a load that follows how full they are, on every level, inside the wagon
		foreach (string cargo in Veh.Cargos)
		{
			var v = Veh.Wagon(cargo); var m = WebModels.Get(v.Model); float apart = v.Len + Trains.Couple - (m.Box.End.X - m.Box.Position.X); var axles = new HashSet<float>(); bool inside = true, all = true; int layers = 0, rows = 0; float low = 9, high = 0;
			foreach (var (l, k) in V.LevelsOf(v.Model).Select((l, k) => (l, k)))
			{
				var at = new HashSet<float>(); int loose = 0;
				for (int q = 0; q < l.Mesh.GetSurfaceCount(); q++)
				{
					var arr = l.Mesh.SurfaceGetArrays(q); var vs = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var c1 = arr[(int)Mesh.ArrayType.Custom1].AsFloat32Array();
					for (int i = 0; i < vs.Length; i++)
					{
						float ty = c1[i * 4], a = c1[i * 4 + 1], b = c1[i * 4 + 2]; if (ty == 1) axles.Add(MathF.Round(a, 2)); if (ty == 13) { at.Add(a); inside &= MathF.Abs(vs[i].Z) < 1.23f && vs[i].Y > 1.2f; }
						if (ty != 12) continue; loose++; for (float f = 0; f <= 1; f += 0.25f) { float y = MathF.Max(a - 0.02f, Mathf.Lerp(b, vs[i].Y, f)); if (f == 0) low = MathF.Min(low, y - a); if (f == 1) high = MathF.Max(high, y); inside &= y >= a - 0.021f && (MathF.Abs(vs[i].Z) <= 1.151f || y > 2.42f); }   // (as the shader does: art/trains.py, hopper)
					}
				}
				if (k == 0) { layers = at.Count; rows = loose; } all &= at.Count == layers && loose > 0 == rows > 0;
			}
			bool right = cargo switch { "wood" => layers == 3 && rows == 0, "grain" => rows > 100 && layers == 0 && low < 0 && high > 3.6f, _ => rows == 0 && layers == 0 };
			Check(MathF.Abs(apart) < 0.03f && axles.Count == 2 && axles.Contains(v.Pf) && axles.Contains(v.Pr) && inside && all && right, $"rolling: {v.Model} ({cargo}): {apart:0.00} m between buffers, axles at {string.Join(" and ", axles)} m ({v.Pf}), {layers} layers, {rows} points of loose cargo, inside the wagon ({inside}), on every level ({all})");
		}
		{
			var keep = L.ToList(); var c = Cam.Target; L.Clear(); L.AddRange(Fleet(1, i => new Vector3(c.X, 60, c.Z))); var t = L[0]; t.Veh.RemoveAt(1); t.Veh.Add(Veh.Wagon("wood")); t.Veh.Add(Veh.Wagon("mail")); t.Veh.RemoveAt(0); t.Pose = t.Prev = new[] { new Transform3D(Basis.Identity, new Vector3(c.X, 60, c.Z - 500)), new Transform3D(Basis.Identity, new Vector3(c.X - 11, 60, c.Z - 500)) }; t.Grade = new float[2]; var got = new List<float>();
			foreach (float load in new[] { 0f, 9f, 20f }) { t.Veh[0].Load = t.Veh[1].Load = load; await Frames(3); var n = V.FindChildren("wagon3_far*", "MultiMeshInstance3D", true, false).OfType<MultiMeshInstance3D>().FirstOrDefault(q => q.Visible); if (n != null) got.Add(n.Multimesh.Buffer[14]); }
			Check(got.Count == 3 && got[0] == 0 && MathF.Abs(got[1] - 0.45f) < 0.02f && got[2] > 0.98f && TrainView.Fill(t.Veh[1]) == 0, $"rolling: a timber wagon with 0, 9 and 20 t is drawn {string.Join(", ", got.Select(q => $"{q:0.00}"))} full; a mail van shows nothing of it"); L.Clear(); L.AddRange(keep); await Frames(2);
		}
		// ---- four levels, each much lighter; what is left has the same outline
		foreach (var name in new[] { "loco01", "tender01", "loco", "tender", "coachRed", "coachGreen", "coachRoyal", "wagon1", "wagon2", "wagon3", "hopper" })
		{
			var lv = V.LevelsOf(name); var tris = lv?.Select(m => m.Tris).ToArray(); if (tris == null) { Check(false, $"rolling: {name} has no levels"); continue; }
			float Off(int l) { var (a, b) = (lv[0].Box, lv[l].Box); return MathF.Max((a.Position - b.Position).Abs()[(int)(a.Position - b.Position).Abs().MaxAxisIndex()], (a.End - b.End).Abs()[(int)(a.End - b.End).Abs().MaxAxisIndex()]); }
			Check(tris[0] > (name[0] is 'w' or 'h' ? 9000 : 18000) && tris[0] < (name[0] is 'w' or 'h' ? 14000 : 60000) && tris[1] < tris[0] * 0.5f && tris[2] < tris[0] * 0.2f && tris[3] < tris[0] * 0.05f && Off(1) < 0.1f && Off(2) < 0.4f && Off(3) < 0.8f, $"rolling: {name} in four levels: {string.Join(", ", tris)} triangles, the outline {Off(1):0.00}, {Off(2):0.00}, {Off(3):0.00} m off");
		}
		// ---- the level goes with the distance, one at a time, and does not flutter on a border
		{
			int now = 0, steps = 0, back = 0; bool one = true; for (float d = 1; d < 4000; d *= 1.01f) { int l = TrainView.LevelAt(d, now); if (l != now) { one &= l == now + 1; steps++; } now = l; }
			for (int b = 1; b <= 3; b++) { float d = 1; while (TrainView.LevelAt(d, 0) < b) d *= 1.005f; int was = b, turns = 0; for (int i = 0; i < 40; i++) { int l = TrainView.LevelAt(d * (1 + 0.02f * MathF.Sin(i * 2.4f)), was); if (l != was) turns++; was = l; } back = Math.Max(back, turns); }
			Check(one && steps == 3 && back <= 1, $"rolling: three changes from 1 m to 4 km ({steps}), shaking on a border turns it {back} times");
		}
		// ---- 1, 10 and 50 trains seen from playing height: triangles and draws. Before (the web version's engine with automatic levels): the second numbers
		{
			var c = Cam.Target; var said = new List<string>(); bool fewer = true, all = true; var old = new Dictionary<int, (long pic, long shadow, int nodes)> { [1] = (34000, 34000, 2), [10] = (170000, 341000, 20), [50] = (1492000, 741000, 100) };
			foreach (int n in new[] { 1, 10, 50 })
			{
				L.Clear(); L.AddRange(Fleet(n, i => new Vector3(c.X + 12 - i % 5 * 40, 60, c.Z - 20 - i / 5 * 45))); Cam.Target = new Vector3(c.X, 60, c.Z); Cam.Dist = 60; Cam.Pitch = 0.35f; Cam.Yaw = 0; await Frames(12);
				var t = CountTris()["TrainView"]; int nodes = V.GetChildren().OfType<MultiMeshInstance3D>().Count(q => q.Visible && q.Multimesh.InstanceCount > 0 && !q.IsQueuedForDeletion()), near = L.Sum(q => Enumerable.Range(0, 2).Count(i => V.LevelOf(q, i) is 0 or 1)); said.Add($"{n}: {t.pic / 1000}k + {t.shadow / 1000}k shadow, {nodes} nodes (before {old[n].pic / 1000}k + {old[n].shadow / 1000}k, {old[n].nodes})");
				if (n == 50) fewer = t.pic + t.shadow <= old[n].pic + old[n].shadow && nodes <= old[n].nodes; all &= V.Far.vehicles + near == n * 2 && V.Vehicles == n * 2;
			}
			Check(fewer && all, $"rolling: engines with tender {string.Join(" · ", said)}; every vehicle drawn once ({all})");
			// and whole trains with three coaches each
			var said3 = new List<string>(); bool fewer3 = true; var old3 = new Dictionary<int, (long pic, long shadow, int nodes)> { [1] = (45000, 23000, 7), [10] = (231000, 237000, 40), [50] = (657000, 350000, 162) };
			foreach (int n in new[] { 1, 10, 50 })
			{
				L.Clear(); L.AddRange(Fleet(n, i => new Vector3(c.X + 36 - i % 3 * 80, 60, c.Z - 20 - i / 3 * 45), null, 3)); await Frames(12); var t = CountTris()["TrainView"]; int nodes = V.GetChildren().OfType<MultiMeshInstance3D>().Count(q => q.Visible && q.Multimesh.InstanceCount > 0 && !q.IsQueuedForDeletion());
				said3.Add($"{n}: {t.pic / 1000}k + {t.shadow / 1000}k shadow, {nodes} nodes (before {old3[n].pic / 1000}k + {old3[n].shadow / 1000}k, {old3[n].nodes})"); if (n == 50) fewer3 = t.pic + t.shadow <= old3[n].pic + old3[n].shadow && nodes <= old3[n].nodes;
			}
			Check(fewer3, $"rolling: trains with three coaches {string.Join(" · ", said3)}");
			// one far off stands where it is, turns its wheels, and shines when pointed at
			L.Clear(); L.AddRange(Fleet(2, i => new Vector3(c.X, 60, c.Z - 400 - i * 60))); Cam.Dist = 60; await Frames(4); var far = V.FindChildren("*", "MultiMeshInstance3D", true, false).OfType<MultiMeshInstance3D>().FirstOrDefault(q => q.Visible && ((string)q.Name).StartsWith("loco01_far")); bool place = false, run = false, shine = false;
			if (far != null) { L[0].Dist = L[0].PrevDist = 7; await Frames(3); var b = far.Multimesh.Buffer; var o = new Vector3(b[3], b[7], b[11]) + Origin.Shift; place = b.Length == 32 && L.Any(q => q.Pose[0].Origin.DistanceTo(o) < 0.02f); run = b[12] == 7 || b[28] == 7; V.Light(L[0]); await Frames(3); shine = V.IsLit(L[0]) && V.CarAt(L[0], 0).DistanceTo(L[0].Pose[0].Origin) < 0.01f && far.Multimesh.InstanceCount == 1; V.Light(null); await Frames(2); shine &= far.Multimesh.InstanceCount == 2; }
			Check(far != null && place && run && shine, $"rolling: a train far off is drawn with the others ({far != null}) in its place ({place}), its wheels turn ({run}), and pointed at it gets its own nodes back ({shine})");
		}
		L.Clear(); L.AddRange(list0); win.Size = size0; Clock.Speed = sp0; (Cam.Target, Cam.Dist, Cam.Yaw, Cam.Pitch) = cam0; await Frames(3);
	}
}
