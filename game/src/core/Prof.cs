using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Trein;

// A tiny per-frame profiler: `using var _ = Prof.S("name");` adds the scope's time to this frame's total for that name;
// Take() hands the frame's totals over (biggest first) and starts the next frame. Main thread only.
public static class Prof
{
	static readonly Dictionary<string, (double ms, double kb)> cur = new();
	public readonly struct Scope : System.IDisposable
	{
		readonly string n; readonly long t0, a0;
		public Scope(string name) { n = name; a0 = System.GC.GetAllocatedBytesForCurrentThread(); t0 = Stopwatch.GetTimestamp(); }
		public void Dispose() { double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency, kb = (System.GC.GetAllocatedBytesForCurrentThread() - a0) / 1024.0; var c = cur.GetValueOrDefault(n); cur[n] = (c.ms + ms, c.kb + kb); }
	}
	public static Scope S(string name) => new(name);
	public static List<(string name, double ms)> Take() { var l = cur.Select(q => (q.Key, q.Value.ms)).OrderByDescending(q => q.ms).ToList(); cur.Clear(); return l; }
	/// the same with the garbage each made (KB on the main thread; a scope inside another counts in both)
	public static List<(string name, double ms, double kb)> TakeAll() { var l = cur.Select(q => (q.Key, q.Value.ms, q.Value.kb)).ToList(); cur.Clear(); return l; }
}
