using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// Visitors of the sea museum (world/Museum.cs) travel by train: they wait at the stations from which a train also calls at the museum's village, get on before
// the others, pay their fare like everybody, and wait on the museum's platform again when they have seen it. Without a museum nothing here does anything.
public partial class Trains
{
	/// whether a station serves the museum · passengers a day there, there and back together · people got off for it (how many, at which platform)
	public Func<Station, bool> ForMuseum; public Func<float> MuseumDay = () => 0; public Action<int, int> AtMuseum;
	public readonly Dictionary<int, float> Visitors = new(); public const float VisitorsMax = 14; readonly List<int> from = new(); double fromT;
	/// the stations visitors can come from (looked up every two seconds)
	public IReadOnlyList<int> VisitFrom { get { FindFrom(); return from; } }
	void FindFrom()
	{
		from.Clear(); if (ForMuseum == null) return; var mus = net.Stations.Where(ForMuseum).Select(s => s.Id).ToHashSet(); if (mus.Count == 0) return;
		foreach (var tr in List) { if (tr.Seats == 0) continue; var c = Calls(tr).ToList(); if (!c.Any(s => mus.Contains(s.Id))) continue; foreach (var s in c) if (!mus.Contains(s.Id) && !from.Contains(s.Id)) from.Add(s.Id); }
	}
	void VisitorsStep(float dt)
	{
		float day = MuseumDay(); if (day <= 0) { if (Visitors.Count > 0) Visitors.Clear(); return; }
		if (Now >= fromT || Now < fromT - 2.1) { fromT = Now + 2; FindFrom(); foreach (var k in Visitors.Keys.Where(k => !from.Contains(k)).ToList()) Visitors.Remove(k); } if (from.Count == 0) return;
		float r = day / 2 / 86400 * TimeSpeed() / from.Count * dt; foreach (int id in from) Visitors[id] = MathF.Min(VisitorsMax, Visitors.GetValueOrDefault(id) + r);
	}
	/// the visitors get on first; returns how many
	int BoardVisitors(Train tr, Station st, List<Station> dests)
	{
		if (!Visitors.TryGetValue(st.Id, out float w) || w < 1 || dests.Find(s => ForMuseum(s)) is not { } to) return 0; int n = Math.Min(tr.Seats - tr.OnBoard, (int)w); if (n <= 0) return 0; var here = Where(st);
		tr.Pax.Add(new Pax { From = st.Id, Dest = to.Id, X = here.X, Z = here.Z, T0 = Now, N = n, Visit = true }); Visitors[st.Id] = w - n; return n;
	}
	/// they have seen it: back to the platform (or to another one there, when theirs is gone)
	public void GoHome(int station, int n) { var st = net.Stations.Find(s => s.Id == station) ?? net.Stations.Find(s => ForMuseum?.Invoke(s) == true); if (st != null) Waiting[st.Id] = Waiting.GetValueOrDefault(st.Id) + n; }
}
