using Godot;
using System;
using System.Text;

namespace Trein;

// Looks at the fixed GitHub release "game-latest" (version.txt holds the newest build number). If it is newer, the second tap
// opens the APK link: the phone downloads it and Android installs it over this one (same signing key, so saves are kept).
public class Updater
{
	public const string Base = "https://github.com/kaasgezicht/oefening/releases/download/game-latest/";
	readonly Node owner;
	readonly Action<string> say;
	public int Latest { get; private set; } = -1;
	public bool Available => Latest > Build.Number;

	public Updater(Node owner, Action<string> say) { this.owner = owner; this.say = say; }

	public void Check(bool quiet = false)
	{
		if (Available) { Install(); return; }
		var req = new HttpRequest();
		owner.AddChild(req);
		req.RequestCompleted += (result, code, headers, body) =>
		{
			req.QueueFree();
			if (result != (long)HttpRequest.Result.Success || code != 200) { if (!quiet) say($"Could not check for updates (error {result}, HTTP {code})."); return; }
			int.TryParse(Encoding.UTF8.GetString(body).Trim(), out var n); Latest = n;
			if (Available) say($"Build {Latest} is available. Tap update again to download it, then open the download and install.");
			else if (!quiet) say($"This is the newest build ({Build.Number}).");
		};
		if (!quiet) say("Checking for updates…");
		req.Request(Base + "version.txt?t=" + Time.GetTicksMsec());
	}

	void Install()
	{
		Settings.Save();
		say($"Downloading build {Latest}: open it from the notification and tap Install. Your games are kept.");
		OS.ShellOpen(Base + "trein.apk");
	}
}
