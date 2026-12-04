using Godot;
using System;
using System.Collections.Generic;
using System.IO;

namespace Trein;

// The debug log: every line goes at once to user://logs/trein.log (flushed, so it survives a crash), to the console and to a
// memory buffer for the bug report. Godot's own messages and errors (shaders, the GPU, scripts) come in through EngineLog.
// The previous run's log is kept as trein-prev.log. A "running" marker tells the next start that the game did not close
// normally (crash, or killed while in front).
public static class Log
{
	static readonly Queue<string> lines = new();
	static readonly object gate = new();
	static StreamWriter file;
	static string dir;
	[ThreadStatic] static bool printing;
	public static bool PreviousRunCrashed { get; private set; }

	public static void Info(string s) { Add("  " + s); Print(s, false); }
	public static void Error(string s) { Add("! " + s); Print(s, true); }
	public static void Warn(string s) { Add("? " + s); Print("warning: " + s, false); }

	static void Print(string s, bool err) { printing = true; try { if (err) GD.PrintErr(s); else GD.Print(s); } finally { printing = false; } }

	/// opens the file (call first thing); keeps the previous run's log and notes whether that run ended badly
	public static void Start()
	{
		if (file != null) return;
		try
		{
			dir = ProjectSettings.GlobalizePath("user://logs"); Directory.CreateDirectory(dir);
			string cur = Path.Combine(dir, "trein.log"), prev = Path.Combine(dir, "trein-prev.log");
			PreviousRunCrashed = File.Exists(Path.Combine(dir, "running"));
			if (File.Exists(cur)) File.Copy(cur, prev, true);
			file = new StreamWriter(new FileStream(cur, FileMode.Create, System.IO.FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
			Running(true);
			file.WriteLine($"Trein log, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}" + (PreviousRunCrashed ? " (the previous run did not close normally)" : ""));
			OS.AddLogger(new EngineLog());
			AppDomain.CurrentDomain.UnhandledException += (_, e) => Error("unhandled: " + e.ExceptionObject);
			System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) => Error("task: " + e.Exception);
		}
		catch (Exception e) { GD.PrintErr("log file: " + e.Message); }
	}

	/// the marker: set while the game is in front, cleared when it closes or goes to the background
	public static void Running(bool on)
	{
		try
		{
			if (dir == null) return; var m = Path.Combine(dir, "running");
			if (on) File.WriteAllText(m, DateTime.Now.ToString("s")); else if (File.Exists(m)) File.Delete(m);
		}
		catch { }
	}

	static void Add(string s)
	{
		var line = $"{Time.GetTicksMsec() / 1000.0,7:0.00} {s}";
		lock (gate)
		{
			lines.Enqueue(line); while (lines.Count > 600) lines.Dequeue();
			try { file?.WriteLine(line); } catch { }
		}
	}

	/// a message from Godot itself (ours are already written)
	internal static void Engine(string s, bool err) { if (!printing) Add((err ? "! " : "  ") + "[godot] " + s.TrimEnd()); }

	public static string Text() { lock (gate) return string.Join("\n", lines); }

	public static string Previous()
	{
		try { var p = Path.Combine(dir ?? "", "trein-prev.log"); return File.Exists(p) ? File.ReadAllText(p) : "(no log of an earlier run)"; }
		catch (Exception e) { return "(could not read the earlier log: " + e.Message + ")"; }
	}

	/// writes text into the phone's Downloads (may be refused by the system); returns the name or null
	public static string ToDownloads(string name, string text)
	{
		try
		{
			string dl = OS.GetSystemDir(OS.SystemDir.Downloads); if (string.IsNullOrEmpty(dl)) return null;
			using var f = Godot.FileAccess.Open($"{dl}/{name}", Godot.FileAccess.ModeFlags.Write); if (f == null) return null;
			f.StoreString(text); return name;
		}
		catch { return null; }
	}
}

// Godot's messages and errors into our log
public partial class EngineLog : Logger
{
	public override void _LogMessage(string message, bool error) => Log.Engine(message, error);
	public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
		=> Log.Engine($"{(errorType == 1 ? "warning" : "error")}: {(string.IsNullOrEmpty(rationale) ? code : rationale)} ({file}:{line} {function})", errorType != 1);
}
