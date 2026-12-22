using System;

namespace Trein;

// The garbage collector stops the whole game while it clears the young memory, and the longer it waited the longer that takes: left to
// itself it came every ~70 MB and stood still for 20–60 ms. A small round after every 2 MB (every third also over what the last ones left)
// takes a fraction of that each time.
public static class Tidy
{
	public const long Every = 2L << 20;
	static long last;
	public static int Rounds { get; private set; }
	/// once a frame on the main thread
	public static void Step()
	{
		long a = GC.GetTotalAllocatedBytes(); if (a - last < Every) return; last = a; GC.Collect(Rounds++ % 3 == 2 ? 1 : 0, GCCollectionMode.Forced, true);
	}
}
