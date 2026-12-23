using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;

namespace Trein;

// Background work on a few worker threads. Run(work, done): work runs on a worker, done runs later on the main thread
// (Pump, called once per frame with a time budget), so the frame never waits for heavy work.
public static class Jobs
{
	static readonly BlockingCollection<Action> queue = new();
	static readonly ConcurrentQueue<Action> finished = new();
	static Thread[] workers;
	static int busy;
	public static int Workers => workers?.Length ?? 0;
	public static int Pending => queue.Count + Volatile.Read(ref busy) + finished.Count;

	public static void Start()
	{
		if (workers != null) return;
		int n = Math.Clamp(Environment.ProcessorCount - 2, 2, 6);
		workers = new Thread[n];
		for (int i = 0; i < n; i++)
		{
			workers[i] = new Thread(Loop) { IsBackground = true, Name = "job" + i, Priority = ThreadPriority.BelowNormal };
			workers[i].Start();
		}
	}

	static void Loop()
	{
		foreach (var a in queue.GetConsumingEnumerable())
		{
			Interlocked.Increment(ref busy);
			try { if (!Leaving) a(); }
			catch (Exception e) { try { Log.Error("job: " + e); } catch (ObjectDisposedException) { } }   // (the game is closing: nowhere to write it)
			finally { Interlocked.Decrement(ref busy); }
		}
	}

	/// raised when the scene is replaced (new game, load, back to the menu): results of older jobs are dropped, not delivered
	public static int Epoch;

	/// without a screen (self-test, CI) Godot has a stand-in renderer that breaks when two threads make a mesh at the same moment: once in twenty
	/// runs a model stayed empty. Meshes are then made on the main thread only, a few a frame (the real renderers take them from any thread)
	public static readonly bool Alone = Godot.DisplayServer.GetName() == "headless";
	/// the game closes: nothing new starts, and what a worker is in the middle of may end (a picture half made while Godot takes itself down: a crash)
	public static volatile bool Leaving;
	public static bool Leave(int ms = 3000) { Leaving = true; Epoch++; while (queue.TryTake(out _)) { } var t = Stopwatch.StartNew(); while (Volatile.Read(ref busy) > 0 && t.ElapsedMilliseconds < ms) Thread.Sleep(2); return Volatile.Read(ref busy) == 0; }
	/// something for the main thread to do when it has time (Pump)
	public static void Later(Action a) => finished.Enqueue(a);

	/// meshes: the work makes meshes
	public static void Run<T>(Func<T> work, Action<T> done = null, bool meshes = false)
	{
		Start(); int ep = Epoch; if (meshes && Alone) { Later(() => { if (ep != Epoch) return; var r = work(); done?.Invoke(r); }); return; }
		queue.Add(() =>
		{
			if (ep != Epoch) return;
			long a0 = GC.GetAllocatedBytesForCurrentThread(), t0 = Stopwatch.GetTimestamp(); var r = work();
			if (Prof.Fine) Prof.Job(work.Method.DeclaringType, (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency, GC.GetAllocatedBytesForCurrentThread() - a0);
			if (done != null) { var dt = done.Method.DeclaringType; string nm = "job:" + ((dt?.DeclaringType ?? dt)?.Name ?? "?"); finished.Enqueue(() => { if (ep == Epoch) using (Prof.S(nm)) done(r); }); }
		});
	}

	public static void Run(Action work, Action done = null) => Run<bool>(() => { work(); return true; }, done == null ? null : _ => done());

	/// runs finished callbacks on the main thread for up to budgetMs (at least one)
	public static void Pump(double budgetMs = 3)
	{
		var t = Stopwatch.StartNew();
		while (finished.TryDequeue(out var a))
		{
			try { a(); } catch (Exception e) { Log.Error("job done: " + e); }
			if (t.Elapsed.TotalMilliseconds > budgetMs) break;
		}
	}

	/// splits 0..n into chunks over the workers and waits (for use from a job or at load time, never in a frame)
	public static void For(int n, Action<int> body)
	{
		System.Threading.Tasks.Parallel.For(0, n, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount) }, body);
	}
}
