using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Trein;

// A tiny per-frame profiler: `using var _ = Prof.S("name");` adds the scope's time to this frame's total for that name;
// Take() hands the frame's totals over (biggest first) and starts the next frame. Main thread only.
public static class Prof
{
	static readonly Dictionary<string, double> cur = new();
	public readonly struct Scope : System.IDisposable
	{
		readonly string n; readonly long t0;
		public Scope(string name) { n = name; t0 = Stopwatch.GetTimestamp(); }
		public void Dispose() { double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; cur[n] = cur.GetValueOrDefault(n) + ms; }
	}
	public static Scope S(string name) => new(name);
	public static List<(string name, double ms)> Take() { var l = cur.Select(q => (q.Key, q.Value)).OrderByDescending(q => q.Value).ToList(); cur.Clear(); return l; }
}
