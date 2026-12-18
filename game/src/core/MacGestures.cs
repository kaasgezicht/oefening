using Godot;
using System;
using System.Runtime.InteropServices;

namespace Trein;

// The trackpad's two-finger twist on macOS. Godot sends pinch (magnify) and two-finger scroll (pan) but no rotation, so this asks
// AppKit directly: a local event monitor for NSEventTypeRotate (an Objective-C block made by hand: a global block whose invoke
// pointer is a C# callback). Rotation (degrees, counter-clockwise positive) adds up in Pending until the camera takes it. The
// event is passed on unchanged. Elsewhere (Linux, the Deck, Android) Start does nothing.
public static class MacGestures
{
	const string Objc = "/usr/lib/libobjc.A.dylib";
	[DllImport(Objc)] static extern IntPtr objc_getClass(string name);
	[DllImport(Objc)] static extern IntPtr sel_registerName(string name);
	[DllImport(Objc, EntryPoint = "objc_msgSend")] static extern IntPtr MsgMonitor(IntPtr recv, IntPtr sel, ulong mask, IntPtr block);
	[DllImport(Objc, EntryPoint = "objc_msgSend")] static extern float MsgFloat(IntPtr recv, IntPtr sel);

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate IntPtr Handler(IntPtr block, IntPtr ev);
	static Handler handler;   // kept alive: AppKit holds its pointer for good
	static IntPtr block, selRotation;
	static float pending;
	public static bool On { get; private set; }

	/// degrees turned since the last call (counter-clockwise positive), and reset
	public static float Take() { float r = pending; pending = 0; return r; }

	public static void Start()
	{
		if (On || OS.GetName() != "macOS") return;
		try
		{
			selRotation = sel_registerName("rotation");
			handler = (b, ev) => { if (ev != IntPtr.Zero) pending += MsgFloat(ev, selRotation); return ev; };
			var sys = NativeLibrary.Load("/usr/lib/libSystem.B.dylib");
			var isa = NativeLibrary.GetExport(sys, "_NSConcreteGlobalBlock");
			// struct Block_descriptor { unsigned long reserved, size; }  struct Block { void *isa; int flags, reserved; void *invoke; Block_descriptor *desc; }
			var desc = Marshal.AllocHGlobal(16); Marshal.WriteInt64(desc, 0, 0); Marshal.WriteInt64(desc, 8, 32);
			block = Marshal.AllocHGlobal(32);
			Marshal.WriteIntPtr(block, 0, isa); Marshal.WriteInt32(block, 8, 1 << 28 /* BLOCK_IS_GLOBAL */); Marshal.WriteInt32(block, 12, 0);
			Marshal.WriteIntPtr(block, 16, Marshal.GetFunctionPointerForDelegate(handler)); Marshal.WriteIntPtr(block, 24, desc);
			const ulong MaskRotate = 1UL << 18;   // NSEventMaskRotate
			var monitor = MsgMonitor(objc_getClass("NSEvent"), sel_registerName("addLocalMonitorForEventsMatchingMask:handler:"), MaskRotate, block);
			On = monitor != IntPtr.Zero;
			Log.Info(On ? "trackpad rotation: listening (macOS)" : "trackpad rotation: no monitor");
		}
		catch (Exception e) { Log.Info("trackpad rotation: not available (" + e.Message + ")"); }
	}
}
