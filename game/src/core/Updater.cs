using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Trein;

// The Update button. Every push that passes its tests is a new build on the fixed GitHub release "game-latest" (version.txt holds its number).
// Mac and Steam Deck: only the changed parts are fetched and put in place when the game closes (FilePack.cs). Android: the link to the whole APK,
// which Android installs over this one (same signing key, so saves are kept). It lives beside the scene, so a download goes on when a game is loaded.
public partial class Updater : Node
{
	public enum At { Idle, Looking, Newest, Available, Loading, Ready, Failed }
	public const string Release = "https://github.com/kaasgezicht/oefening/releases/download/game-latest/";
	public string Base = Release, Root, Platform, Why; public At State { get; private set; } public int Latest { get; private set; } = -1; public long Size { get; private set; } public long Got { get; private set; }
	FilePack.Listing list; FilePack.Local have; FilePack.State ready; double ran; bool trying, leaving;

	/// a build that can change its own files: exported, on the Mac or Linux
	public bool Own => Root != null;
	public bool Android => OS.GetName() == "Android";

	public static Updater One { get; private set; }
	public static Updater Get(Node any)
	{
		if (IsInstanceValid(One)) return One; var u = One = new Updater { Name = "Updater", ProcessMode = ProcessModeEnum.Always };
		foreach (var a in OS.GetCmdlineUserArgs()) if (a.StartsWith("--update-url=")) u.Base = a[13..].TrimEnd('/') + "/";   // (tests: another place than GitHub)
		if (OS.HasFeature("template") && OS.GetName() is "Linux" or "macOS")
		{
			var exe = OS.GetExecutablePath(); u.Root = Path.GetDirectoryName(exe); u.Platform = "linux"; if (OS.GetName() == "macOS") { u.Platform = "mac"; int i = exe.IndexOf(".app/Contents/MacOS/", StringComparison.Ordinal); u.Root = i < 0 ? null : exe[..(i + 4)]; }
		}
		any.GetTree().Root.CallDeferred(Node.MethodName.AddChild, u); return u;
	}

	/// at the start of the game: an update that was cut short or does not get going is undone. True: the game must start again
	public bool Begin()
	{
		if (!Own || FilePack.ReadState(Root) is not { } s) return false;
		try
		{
			if (s.Phase == "ready") { if (s.Build > Build.Number) { ready = s; Latest = s.Build; State = At.Ready; } else FilePack.Clear(Root); return false; }
			if (s.Phase == "trying" && ++s.Tries <= 2) { FilePack.Write(Root, s); trying = true; Log.Info($"first run of build {s.Build}, try {s.Tries}"); return false; }
			Log.Warn($"build {s.Build} did not get going: back to the one before"); FilePack.Restore(Root, s); Settings.D.SkipBuild = s.Build; Settings.Save(); return true;
		}
		catch (Exception e) { Log.Error("update: " + e.Message); return false; }
	}
	/// the new build works: the old files can go
	void Works() { if (!trying) return; trying = false; try { FilePack.Clear(Root); } catch (Exception e) { Log.Warn("update: " + e.Message); } }
	public override void _Process(double delta) { if (trying && (ran += delta) > 20) Works(); }

	/// what the sheet and the menu say
	public string Says => State switch
	{
		At.Looking => "Looking for a newer build…", At.Newest => $"This is the newest build ({Build.Number}).", At.Available => Android ? $"Build {Latest} is available." : $"Build {Latest} is available: {MB(Size)} to fetch.",
		At.Loading => Got >= Size ? "Putting it together…" : $"Fetching {MB(Got)} of {MB(Size)}. You can go on playing.", At.Ready => $"Build {Latest} is ready. It is put in place when the game closes.", At.Failed => Why,
		_ => Own || Android ? $"This is build {Build.Number}." : "This copy runs from its source code: update it with git pull. The Update button works in the installed game."
	};
	public static string MB(long b) => b < 100_000 ? "less than 0.1 MB" : b < 10_000_000 ? $"{b / 1e6:0.0} MB" : $"{b / 1e6:0} MB";
	public bool Waiting => State is At.Available or At.Ready;

	/// for a picture of the sheet
	public void Pretend(int build, long size, long got) { Latest = build; Size = size; Got = got; State = got > 0 ? At.Loading : At.Available; }
	void Fail(string s) { Why = s; State = At.Failed; Log.Warn("update: " + s); }

	public async void Check(bool quiet = false)
	{
		if (State is At.Looking or At.Loading or At.Ready || !Own && !Android) return; State = At.Looking; while (!IsInsideTree()) await Task.Delay(20);
		try
		{
			var (ok, v) = await Fetch("version.txt?t=" + Time.GetTicksMsec()); if (!ok || !int.TryParse(Encoding.UTF8.GetString(v).Trim(), out int n)) { if (quiet) State = At.Idle; else Fail("No connection to the update page. Try again later."); return; }
			Latest = n; if (n <= Build.Number || quiet && n == Settings.D.SkipBuild) { State = At.Newest; return; } if (Android) { State = At.Available; return; }
			(ok, v) = await Fetch($"update-{Platform}.json?t={Time.GetTicksMsec()}"); if (!ok) { if (quiet) State = At.Idle; else Fail("The list of the update could not be read. Try again later."); return; }
			list = FilePack.Parse(v); Latest = list.Build; if (Latest <= Build.Number) { State = At.Newest; return; } string root = Root; var L = list; have = await Task.Run(() => FilePack.Look(root, L)); Size = FilePack.Missing(L, have).Sum(p => p.to - p.from); Got = 0; State = At.Available;
			Log.Info($"build {Latest} is available: {FilePack.Changed(L, have).Count} of {L.Files.Count} files, {MB(Size)}");
		}
		catch (Exception e) { Log.Error("update: " + e); Fail("The update could not be read: " + e.Message); }
	}

	/// fetches what is missing and puts the new files ready; a part that is in is not fetched again after a break
	public async void Load()
	{
		if (Android) { Settings.Save(); OS.ShellOpen(Base + "trein.apk"); return; } if (State != At.Available) return; State = At.Loading; string root = Root, dir = Path.Combine(Root, FilePack.Dir), store = Path.Combine(dir, "parts"); var L = list; var H = have;
		try
		{
			if (root.Contains("/AppTranslocation/")) { Fail("macOS runs the game from a locked place. Put Trein in the Applications folder, open it there and try again."); return; }
			try { Directory.CreateDirectory(dir); if (!H.Has.Values.Any(q => q.file == store)) File.WriteAllBytes(store, Array.Empty<byte>()); } catch (Exception e) when (e is UnauthorizedAccessException or IOException) { Fail($"The game may not change its own files ({root}): {e.Message}"); return; }
			var ask = FilePack.Missing(L, H); Size = ask.Sum(p => p.to - p.from); Got = 0;
			async Task<byte[]> Piece(long from, long to) { for (int k = 0; k < 3; k++) { if (k > 0) await Task.Delay(1500 * k); var (ok, b) = await Fetch(L.Pack, from, to); if (ok && b.Length == to - from) return b; } return null; }
			foreach (var four in ask.Chunk(4))   // (four at a time: on the Mac many small pieces)
			{
				var got = await Task.WhenAll(four.Select(q => Piece(q.from, q.to))); bool good = await Task.Run(() => { using var f = new FileStream(store, FileMode.Append); for (int i = 0; i < four.Length; i++) if (got[i] is { } b) foreach (var p in four[i].parts) { var u = FilePack.Unpack(b.AsSpan((int)(p.O - four[i].from), p.Z), p); if (u == null) return false; H.Has[p.H] = (store, f.Position, u.Length); f.Write(u); } return true; });
				if (!good) { Fail("A part came in damaged. Nothing was changed; try again."); return; } if (got.Contains(null)) { Stop("The connection was lost. Press Update to go on where it stopped."); return; } Got += four.Sum(q => q.to - q.from);
			}
			ready = await Task.Run(() => { var s = FilePack.Build(root, L, H); File.Delete(store); return s; }); State = At.Ready; Log.Info($"build {Latest} is ready: {ready.Files.Count} files");
		}
		catch (Exception e) { Log.Error("update: " + e); Fail("The update could not be put together: " + e.Message + " Nothing was changed."); }
	}
	// a break in the connection: the size of what is left, and the button stays
	void Stop(string why) { Size = FilePack.Missing(list, have).Sum(p => p.to - p.from); Why = why; State = At.Available; Broke = why; } public string Broke;

	/// when the game closes (after the last job): the new files in place. True: done
	public bool AtQuit()
	{
		if (leaving) return false; leaving = true; Works(); if (State != At.Ready || ready == null) return false; try { FilePack.Swap(Root, ready); Log.Info($"build {ready.Build} put in place"); return true; } catch (Exception e) { Log.Error("update: " + e); return false; }
	}

	/// one file of the release, or a piece of it
	async Task<(bool ok, byte[] body)> Fetch(string name, long from = -1, long to = -1)
	{
		var http = new HttpRequest { UseThreads = true, Timeout = from < 0 ? 20 : 180, DownloadChunkSize = 1 << 18 }; AddChild(http); var done = new TaskCompletionSource<(bool, byte[])>(); http.RequestCompleted += (r, code, _, body) => done.TrySetResult((r == (long)HttpRequest.Result.Success && code == (from < 0 ? 200 : 206), body));
		var err = http.Request(Base + name, from < 0 ? null : new[] { $"Range: bytes={from}-{to - 1}" }); if (err != Error.Ok) done.TrySetResult((false, null)); var o = await done.Task; if (IsInstanceValid(http)) http.QueueFree(); return o;
	}
}
