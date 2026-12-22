using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace Trein;

// A tiny per-frame profiler: `using var _ = Prof.S("name");` adds the scope's time to this frame's total for that name;
// Take() hands the frame's totals over (biggest first) and starts the next frame. Main thread only.
public static class Prof
{
	static readonly Dictionary<string, (double ms, double kb, double cpu)> cur = new();
	/// also count the processor time of the main thread per scope (--stalls): what is left when the machine did something else meanwhile, or the garbage collector held everything
	public static bool Fine;
	public readonly struct Scope : IDisposable
	{
		readonly string n; readonly long t0, a0; readonly double c0, g0;
		public Scope(string name) { n = name; a0 = GC.GetAllocatedBytesForCurrentThread(); c0 = Fine ? Cpu() : 0; g0 = Fine ? GC.GetTotalPauseDuration().TotalMilliseconds : 0; t0 = Stopwatch.GetTimestamp(); }
		public void Dispose() { double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency, cpu = Fine ? Math.Max(0, Math.Min(Cpu() - c0, ms - (GC.GetTotalPauseDuration().TotalMilliseconds - g0))) : 0, kb = (GC.GetAllocatedBytesForCurrentThread() - a0) / 1024.0; var c = cur.GetValueOrDefault(n); cur[n] = (c.ms + ms, c.kb + kb, c.cpu + cpu); }
	}
	public static Scope S(string name) => new(name);
	public static List<(string name, double ms)> Take() { var l = cur.Select(q => (q.Key, q.Value.ms)).OrderByDescending(q => q.ms).ToList(); cur.Clear(); return l; }
	/// the same with the garbage each made (KB on the main thread; a scope inside another counts in both)
	public static List<(string name, double ms, double kb)> TakeAll() { var l = cur.Select(q => (q.Key, q.Value.ms, q.Value.kb)).ToList(); cur.Clear(); return l; }
	/// adds this frame's totals to `worst`: the slowest frame of every system in ms (all, processor time) and how many frames were over the limit
	public static void Worst(Dictionary<string, (double ms, double cpu, int over)> worst, double limit)
	{
		foreach (var (k, q) in cur) { double c = Fine ? q.cpu : q.ms; var w = worst.GetValueOrDefault(k); worst[k] = (Math.Max(w.ms, q.ms), Math.Max(w.cpu, c), w.over + (c > limit ? 1 : 0)); }
		cur.Clear();
	}

	/// what the workers did while Fine is on: per kind of job how many, the longest (ms) and how much garbage (MB)
	static readonly Dictionary<string, (int n, double max, double mb)> work = new();
	public static void Job(Type by, double ms, long bytes) { string k = (by?.DeclaringType ?? by)?.Name ?? "?"; lock (work) { var w = work.GetValueOrDefault(k); work[k] = (w.n + 1, Math.Max(w.max, ms), w.mb + bytes / 1048576.0); } }
	public static List<(string name, int n, double max, double mb)> TakeJobs() { lock (work) { var l = work.Select(q => (q.Key, q.Value.n, q.Value.max, q.Value.mb)).OrderByDescending(q => q.mb).ToList(); work.Clear(); return l; } }

	[StructLayout(LayoutKind.Sequential)] struct TimeSpec { public long s, ns; }
	[DllImport("libc")] static extern int clock_gettime(int id, out TimeSpec t);
	static bool noCpu;
	/// the processor time of this thread in ms (Linux, Mac; elsewhere the clock on the wall)
	public static double Cpu()
	{
		if (!noCpu) try { if (clock_gettime(OperatingSystem.IsMacOS() ? 16 : 3, out var t) == 0) return t.s * 1e3 + t.ns / 1e6; } catch (Exception) { }
		noCpu = true; return Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;
	}
}
