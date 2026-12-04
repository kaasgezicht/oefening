using Godot;
using System;
using System.Text;

namespace TreinBench;

// Looks at the fixed GitHub release "bench-latest" (version.txt holds the newest build number). If it is newer, the button
// opens the APK link: the phone downloads it and Android asks to install it over this one (same signing key).
public class Updater
{
	public const string Base = "https://github.com/kaasgezicht/oefening/releases/download/bench-latest/";
	readonly Node owner;
	readonly Action<string> say;
	int latest = -1;

	public Updater(Node owner, Action<string> say) { this.owner = owner; this.say = say; }

	public void Check(bool quiet = false)
	{
		if (latest > Build.Number) { Install(); return; }
		var req = new HttpRequest();
		owner.AddChild(req);
		req.RequestCompleted += (result, code, headers, body) =>
		{
			req.QueueFree();
			if (result != (long)HttpRequest.Result.Success || code != 200) { if (!quiet) say($"Could not check for updates (error {result}, HTTP {code})."); return; }
			int.TryParse(Encoding.UTF8.GetString(body).Trim(), out latest);
			if (latest > Build.Number) say($"Build {latest} is available. Tap the button again to download it, then open the download and install.");
			else say($"This is the newest build ({Build.Number}).");
		};
		if (!quiet) say("Checking…");
		req.Request(Base + "version.txt?t=" + Time.GetTicksMsec());
	}

	void Install()
	{
		say($"Downloading build {latest}: open it from the notification and tap Install.");
		OS.ShellOpen(Base + "trein-bench.apk");
	}
}
