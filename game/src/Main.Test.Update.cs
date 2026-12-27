using Godot;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Trein;

// The Update button (core/FilePack.cs, core/Updater.cs): self-test "update". The same with two exported games: tools/update-test.sh
public partial class Main
{
	async System.Threading.Tasks.Task TestUpdate(Action<bool, string> Check)
	{
		string top = ProjectSettings.GlobalizePath("user://updatetest"), a = top + "/a", b = top + "/b", rel = top + "/rel", tmp = top + "/tmp"; if (Directory.Exists(top)) Directory.Delete(top, true); foreach (var d in new[] { a, b, rel, tmp }) Directory.CreateDirectory(d + "/data");
		// two builds: a pack with 40 files of which one grows (all behind it move along), a program that changes, a big file that does not, a new file
		var rnd = new Random(3); byte[] Noise(int n) { var o = new byte[n]; rnd.NextBytes(o); return o; } var asset = Enumerable.Range(0, 40).Select(i => Noise(30000 + i * 700)).ToArray();
		void Pck(string to) { using var p = new PckPacker(); p.PckStart(to); for (int i = 0; i < 40; i++) { File.WriteAllBytes($"{tmp}/{i}", asset[i]); p.AddFile($"res://f{i}.bin", $"{tmp}/{i}"); } p.Flush(); }
		Pck(a + "/trein.pck"); asset[3] = Noise(50001); Pck(b + "/trein.pck"); var big = Noise(3_300_000); File.WriteAllBytes(a + "/engine", big); File.WriteAllBytes(b + "/engine", big); File.WriteAllBytes(a + "/data/Trein.dll", Noise(90000)); File.WriteAllText(b + "/data/Trein.dll", new string('x', 90000)); File.WriteAllText(b + "/data/new.txt", "new"); File.WriteAllText(b + "/data/empty", ""); File.WriteAllText(a + "/notes.txt", "mine");
		if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(b + "/data/Trein.dll", (UnixFileMode)0b111_101_101);
		int newer = Build.Number + 5; string Dig(string root) => string.Join(" ", FilePack.FilesIn(root).Where(p => p != "notes.txt").Select(p => p + FilePack.Hash(File.ReadAllBytes(root + "/" + p)))); string A = Dig(a), B = Dig(b);
		var L = FilePack.Pack(b, rel, "update-linux", newer); File.WriteAllText(rel + "/version.txt", newer + "\n"); var have = FilePack.Look(a, L); var miss = FilePack.Missing(L, have); long bytes = miss.Sum(p => p.to - p.from), all = L.Parts.Sum(p => (long)p.Z);
		Check(bytes < 90000 && bytes > 50000 && all > 4_000_000 && FilePack.Changed(L, have).Count == 4 && FilePack.Missing(L, FilePack.Look(b, L)).Count == 0 && FilePack.Changed(L, FilePack.Look(b, L)).Count == 0, $"update: one file in the pack and the program changed: {bytes / 1000} of {all / 1000} kB to fetch, in {miss.Count} pieces; of the same build nothing");
		// names that lead out of the game's folder, and a list that does not add up, are refused
		bool Refused(Action<FilePack.Listing> spoil) { var q = FilePack.Parse(File.ReadAllBytes(rel + "/update-linux.json")); spoil(q); try { FilePack.Parse(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(q)); return false; } catch (InvalidDataException) { return true; } }
		Check(!Refused(q => { }) && Refused(q => q.Files[0].P = "../x") && Refused(q => q.Files[0].P = "/etc/x") && Refused(q => q.Files[0].P = "a/../../x") && Refused(q => q.Files[0].P = ".update/state.json") && Refused(q => q.Files[1].N++) && Refused(q => q.Parts[0].N = 1 << 30), "update: a list with names outside the game's folder or sizes that do not add up is refused");
		// ---- the whole way with a server: broken off, gone on, damaged, whole
		int pieces = 0, stopAt = 1; bool spoilt = false; var srv = new TcpListener(IPAddress.Loopback, 0); srv.Start(); int port = ((IPEndPoint)srv.LocalEndpoint).Port; bool end = false;
		var th = new System.Threading.Thread(() =>
		{
			while (!end) try
			{
				using var c = srv.AcceptTcpClient(); using var st = c.GetStream(); var r = new StreamReader(st, Encoding.ASCII); var first = r.ReadLine(); if (first == null) continue; string rg = null; for (string l; !string.IsNullOrEmpty(l = r.ReadLine());) if (l.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) rg = l.Split('=')[1];
				var f = File.ReadAllBytes(Path.Combine(rel, Path.GetFileName(first.Split(' ')[1].Split('?')[0]))); bool no = false; if (rg != null) { var q = rg.Split('-').Select(int.Parse).ToArray(); f = f[q[0]..(q[1] + 1)]; no = ++pieces > stopAt; if (spoilt) f[f.Length / 2] ^= 1; }
				st.Write(Encoding.ASCII.GetBytes($"HTTP/1.1 {(no ? "503 No" : rg != null ? "206 Part" : "200 OK")}\r\nContent-Length: {(no ? 0 : f.Length)}\r\nConnection: close\r\n\r\n")); if (!no) st.Write(f); st.Flush();
			}
			catch (Exception) { } }) { IsBackground = true }; th.Start();
		async System.Threading.Tasks.Task<Updater> New() { var u = new Updater { Root = a, Platform = "linux", Base = $"http://127.0.0.1:{port}/" }; AddChild(u); u.Check(); await Until(() => u.State != Updater.At.Looking); return u; }
		async System.Threading.Tasks.Task Until(Func<bool> f) { for (ulong t = Time.GetTicksMsec(); !f() && Time.GetTicksMsec() - t < 15000;) await Frames(1); }
		{
			// its own start: a list with the pieces far apart, so that there are more than one
			var u = await New(); string s0 = u.Says; bool av = u.State == Updater.At.Available; u.Load(); await Until(() => u.State != Updater.At.Loading); long left = u.Size; bool broke = u.State == Updater.At.Available && u.Broke != null && left > 0 && left < bytes && Dig(a) == A; int p1 = pieces; stopAt = 1000; u.Load(); await Until(() => u.State != Updater.At.Loading); bool on = u.State == Updater.At.Ready && u.Got == left && Dig(a) == A;
			Check(av && broke && on, $"update: \"{s0}\"; when the connection breaks after the first piece {left / 1000} kB are left ({broke}), and it goes on from there ({on}: {u.Says})");
			bool put = u.AtQuit(); var s = FilePack.ReadState(a); bool mode = OperatingSystem.IsWindows() || (File.GetUnixFileMode(a + "/data/Trein.dll") & UnixFileMode.UserExecute) != 0; Check(put && Dig(a) == B && s?.Phase == "trying" && File.ReadAllText(a + "/notes.txt") == "mine" && mode, $"update: when the game closes the new build stands there, to the byte ({Dig(a) == B}), and a file of your own is still there"); u.QueueFree();
			// the new build does not get going: two tries, then the old one is back and is not offered this one by itself
			int skip = Settings.D.SkipBuild; var t = new bool[3]; for (int i = 0; i < 3; i++) { var w = new Updater { Root = a, Platform = "linux" }; t[i] = w.Begin(); w.Free(); } bool skipped = Settings.D.SkipBuild == newer; Settings.D.SkipBuild = skip; Settings.Save(); Check(!t[0] && !t[1] && t[2] && skipped && Dig(a) == A && !Directory.Exists(a + "/.update"), $"update: a build that does not get going twice is taken back ({t[2]}), the old one stands there again ({Dig(a) == A})");
		}
		{
			spoilt = true; var u = await New(); u.Load(); await Until(() => u.State != Updater.At.Loading); Check(u.State == Updater.At.Failed && Dig(a) == A, $"update: a damaged part is seen: \"{u.Why}\""); spoilt = false; u.QueueFree();
			// power gone in the middle of the swap: the next start puts everything back
			u = await New(); u.Load(); await Until(() => u.State != Updater.At.Loading); var s = FilePack.ReadState(a); s.Phase = "swapping"; FilePack.Write(a, s); Directory.CreateDirectory(a + "/.update/old/data"); File.Move(a + "/data/Trein.dll", a + "/.update/old/data/Trein.dll"); File.Move(a + "/.update/new/data/Trein.dll", a + "/data/Trein.dll"); File.Move(a + "/.update/new/data/new.txt", a + "/data/new.txt"); File.Move(a + "/trein.pck", a + "/.update/old/trein.pck");
			int skip = Settings.D.SkipBuild; var w = new Updater { Root = a, Platform = "linux" }; bool again = w.Begin(); w.Free(); Settings.D.SkipBuild = skip; Settings.Save(); Check(again && Dig(a) == A, $"update: a swap cut short is undone at the next start ({Dig(a) == A})"); u.QueueFree();
			// one that works: after 20 seconds the old files go; one that waits is still ready at the next start
			FilePack.Clear(a); u = await New(); u.Load(); await Until(() => u.State != Updater.At.Loading); w = new Updater { Root = a, Platform = "linux" }; bool wait = !w.Begin() && w.State == Updater.At.Ready; bool put = w.AtQuit(); w.Free(); w = new Updater { Root = a, Platform = "linux" }; w.Begin(); w._Process(19); bool kept = Directory.Exists(a + "/.update/old"); w._Process(2); bool gone = !Directory.Exists(a + "/.update"); w.Free(); Check(wait && put && kept && gone && Dig(a) == B, $"update: ready but the game was stopped: still ready at the next start ({wait}); the old files stay 20 s ({kept}) and then go ({gone})"); u.QueueFree();
		}
		// ---- the sheet: from the main menu's line to the restart, and what it says in a copy that runs from its source
		{
			for (int i = 0; i < 1; i++) { FilePack.Clear(a); File.WriteAllText(a + "/data/Trein.dll", "old"); } var was = ui.Updates; var wr = ui.UpdateRestart; bool vis = ui.Visible; ui.Visible = true; ui.Updates = await New(); int asked = 0; ui.UpdateRestart = () => asked++;
			Button Bt(string s) => ui.FindChildren("*", "Button", true, false).OfType<Button>().FirstOrDefault(q => q.IsVisibleInTree() && q.Text.StartsWith(s)); ui.ShowMainMenu(); await Frames(3); var line = Bt("Update available"); string says = line?.Text; line?.EmitSignal(BaseButton.SignalName.Pressed); await Frames(3); Bt("Update")?.EmitSignal(BaseButton.SignalName.Pressed); await Until(() => Bt("Restart now") != null); Bt("Restart now")?.EmitSignal(BaseButton.SignalName.Pressed); ui.ShowMainMenu(); await Frames(3); bool rdy = Bt("Update ready") != null; ui.Updates.QueueFree();
			ui.Updates = new Updater(); AddChild(ui.Updates); ui.ShowMainMenu(); await Frames(3); bool none = Bt("Update") == null; ui.ShowUpdate(); await Frames(3); bool src = ui.FindChildren("*", "Label", true, false).OfType<Label>().Any(q => q.Text.Contains("git pull")); ui.Updates.QueueFree(); ui.Updates = was; ui.UpdateRestart = wr; ui.CloseSheet(); ui.Visible = vis;
			Check(says != null && asked == 1 && rdy && none && src, $"update: the main menu says \"{says}\", then Update, then Restart now ({asked}), and \"Update ready\" ({rdy}); nothing in the menu when there is none ({none})");
		}
		end = true; srv.Stop(); Directory.Delete(top, true); await Frames(2);
	}
}
