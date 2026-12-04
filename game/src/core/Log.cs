using Godot;
using System.Collections.Generic;

namespace Trein;

// Messages for the console and the bug report (the last 400 lines).
public static class Log
{
	static readonly Queue<string> lines = new();
	static readonly object gate = new();
	public static void Info(string s) { Add("  " + s); GD.Print(s); }
	public static void Error(string s) { Add("! " + s); GD.PrintErr(s); }
	public static void Warn(string s) { Add("? " + s); GD.Print("warning: " + s); }
	static void Add(string s)
	{
		lock (gate) { lines.Enqueue($"{Time.GetTicksMsec() / 1000.0:0.0} {s}"); while (lines.Count > 400) lines.Dequeue(); }
	}
	public static string Text() { lock (gate) return string.Join("\n", lines); }
}
