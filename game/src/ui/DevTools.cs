using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Trein;

// Developer tools for playing on the Mac (only when the game runs from the project, never in the APK):
//   F1  the dev bar (these keys, fps, camera, the point under the mouse)
//   F2  mark a problem: click the place, type what is wrong, Enter → a report folder in reports/ at the repo root:
//       note.md (the note, the clicked point, what is near it, camera, perf, log tail), shot.png (≤ 1280 px wide, with a red ring where
//       you clicked), clean.png (full size), save.json (the game), mark.json (point, ray, pixel, camera). Reopen it exactly with
//       tools/mac-play.sh --report=reports/<folder> (the ring stands on the spot; add --shot=x.png for a picture).
//   F3  the sound chooser (ui/SoundChooser.cs): hear the candidate ambience loops in their situation and pick one
//   F5  quick save (slot dev-quick)   F9 quick load   F6 pause/run   F7/F8 slower/faster time
public partial class DevTools : CanvasLayer
{
	SoundChooser chooser;
	Main main; Label bar; PanelContainer notePanel; TextEdit note; Label noteHead;
	bool marking; Vector2 markPx; Vector3? markAt; Vector3 rayO, rayD; Image shotClean;
	public static string RepoDir => System.IO.Path.GetFullPath(ProjectSettings.GlobalizePath("res://") + "..").TrimEnd('/');
	public static bool Enabled => !OS.HasFeature("template");

	public void Init(Main m)
	{
		main = m; Layer = 120;
		bar = new Label { Visible = false, Position = new Vector2(8, 0), Modulate = new Color(1, 1, 0.75f) };
		bar.AddThemeFontSizeOverride("font_size", 15); bar.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0)); bar.AddThemeConstantOverride("outline_size", 5);
		AddChild(bar);
		notePanel = new PanelContainer { Visible = false };
		var v = new VBoxContainer(); notePanel.AddChild(v);
		noteHead = new Label(); v.AddChild(noteHead);
		note = new TextEdit { CustomMinimumSize = new Vector2(520, 110), PlaceholderText = "What is wrong here? (Enter saves, Shift+Enter new line, Esc cancels)", WrapMode = TextEdit.LineWrappingMode.Boundary };
		v.AddChild(note);
		var row = new HBoxContainer(); v.AddChild(row);
		var ok = new Button { Text = "Save report" }; ok.Pressed += () => SaveReport(); row.AddChild(ok);
		var no = new Button { Text = "Cancel" }; no.Pressed += () => { notePanel.Visible = false; }; row.AddChild(no);
		AddChild(notePanel);
	}

	public override void _Process(double delta)
	{
		if (!bar.Visible && !marking) return;
		var cam = main.Cam; var mp = GetViewport().GetMousePosition(); var h = Pick(mp, out _, out _);
		bar.Visible = true;
		bar.Text = (marking ? "MARK: click the place with the problem (Esc cancels)\n" : "") +
			$"F1 bar · F2 mark problem · F3 sounds · F5 save · F9 load · F6 pause · F7/F8 speed {main.Clock.Speed}× · {Engine.GetFramesPerSecond():0} fps\n" +
			$"camera {cam.Target.X:0.0}, {cam.Target.Y:0.0}, {cam.Target.Z:0.0} dist {cam.Dist:0} yaw {cam.Yaw:0.00} pitch {cam.Pitch:0.00}" +
			(h is Vector3 p ? $" · mouse at {p.X:0.0}, {p.Y:0.0}, {p.Z:0.0}" : "");
	}

	public override void _Input(InputEvent e)
	{
		if (notePanel.Visible)
		{
			if (e is InputEventKey k && k.Pressed && k.Keycode == Key.Escape) { notePanel.Visible = false; GetViewport().SetInputAsHandled(); }
			else if (e is InputEventKey k2 && k2.Pressed && (k2.Keycode == Key.Enter || k2.Keycode == Key.KpEnter) && !k2.ShiftPressed) { SaveReport(); GetViewport().SetInputAsHandled(); }
			return;
		}
		if (marking && e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
		{
			GetViewport().SetInputAsHandled(); marking = false; markPx = mb.Position; markAt = Pick(mb.Position, out rayO, out rayD);
			bar.Visible = false; OpenNote(mb.Position); return;
		}
		if (e is not InputEventKey key || !key.Pressed || key.Echo) return;
		Keys(key);
	}

	async void OpenNote(Vector2 at)
	{
		// the picture without the dev bar and the note box: two frames later
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw); await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		shotClean = GetViewport().GetTexture().GetImage();
		{
			var mb = new { Position = at };
			noteHead.Text = markAt is Vector3 p ? $"Problem at {p.X:0.0}, {p.Y:0.0}, {p.Z:0.0}: {string.Join(", ", Near(p).Take(3))}" : "Problem (the sky: no ground hit)";
			note.Text = ""; notePanel.Visible = true; var vs = GetViewport().GetVisibleRect().Size;
			notePanel.Position = new Vector2(Math.Clamp(mb.Position.X - 260, 10, vs.X - 560), mb.Position.Y > vs.Y * 0.6f ? 20 : vs.Y - 220);
			note.GrabFocus();
		}
	}

	void Keys(InputEventKey key)
	{
		switch (key.Keycode)
		{
			case Key.F1: bar.Visible = !bar.Visible; break;
			case Key.F3: if (main.World?.T != null) { if (chooser == null) { chooser = new SoundChooser(); AddChild(chooser); chooser.Init(main); } chooser.Toggle(); } break;
			case Key.F2: if (main.World?.T != null) { marking = !marking; main.Toast(marking ? "Click the place with the problem" : "Marking cancelled"); } break;
			case Key.Escape when marking: marking = false; break;
			case Key.F5: if (main.InGame) { Saves.Write("dev-quick", main.Capture()); main.Toast("Saved (dev-quick)"); } break;
			case Key.F9: main.LoadGame("dev-quick"); break;
			case Key.F6: main.Clock.Speed = main.Clock.Speed == 0 ? 1 : 0; break;
			case Key.F7: main.Clock.Speed = Math.Max(0, main.Clock.Speed / 2); break;
			case Key.F8: main.Clock.Speed = Math.Min(8, Math.Max(1, main.Clock.Speed * 2)); break;
			default: return;
		}
		GetViewport().SetInputAsHandled();
	}

	/// the ground (terrain or water surface) under a screen point, by marching along the camera ray
	public Vector3? Pick(Vector2 sp, out Vector3 o, out Vector3 d)
	{
		var cam = main.Cam; o = cam.RayFrom(sp); d = cam.ProjectRayNormal(sp);
		var T = main.World?.T; if (T == null) return null;
		float t = 0, prev = 0, step = 0.5f;
		for (int i = 0; i < 6000 && t < 30000; i++)
		{
			var p = o + d * t;
			if (p.X >= 0 && p.Z >= 0 && p.X <= T.W && p.Z <= T.W && p.Y <= T.Surface(p.X, p.Z))
			{
				float a = prev, b = t; var dd = d; var oo = o;
				for (int k = 0; k < 24; k++) { float c = (a + b) / 2; var q = oo + dd * c; if (q.Y <= T.Surface(q.X, q.Z)) b = c; else a = c; }
				return o + d * b;
			}
			prev = t; t += step; step = Math.Min(step * 1.02f, 8);
		}
		return null;
	}

	/// what is near a point: houses, stations, track, villages, trains (for the note and so the report says what was meant)
	List<string> Near(Vector3 p)
	{
		var o = new List<(float d, string s)>(); var W = main.World; var p2 = new Vector2(p.X, p.Z);
		// things the ray passes close to before it reaches the ground (buildings stand above it)
		float RayDist(Vector3 q) { var t = Math.Max(0, (q - rayO).Dot(rayD)); return (rayO + rayD * t).DistanceTo(q); }
		foreach (var h in W.Villages?.Houses ?? new())
		{
			if (h.Gone) continue; var c = new Vector3(h.X, h.Y + 3, h.Z); float d = Math.Min(p2.DistanceTo(new Vector2(h.X, h.Z)), RayDist(c));
			if (d < h.R + 6) o.Add((d, $"house {Villages.Defs[h.V].Kit} of {h.Vil?.Name} at {h.X:0},{h.Z:0}{(h.Done ? "" : $" (building site {h.Prog:P0})")}"));
		}
		foreach (var st in W.Net.Stations)
		{
			var f = W.Net.StationFrame(st); if (f == null) continue; var c = f.Value.Origin; float d = Math.Min(p2.DistanceTo(new Vector2(c.X, c.Z)), RayDist(c));
			if (d < 60) o.Add((d, $"station {st.Name} (id {st.Id}{(st.Town ? ", grand" : "")}{(st.TwinOf != 0 ? ", second track" : "")}, {st.Len:0} m)"));
		}
		foreach (var s in W.Net.Segs)
		{
			float best = 1e9f, bt = 0;
			for (float t = 0; t <= s.L; t += 2) { var q = TrackGeo.Point(s, t); float d = p2.DistanceTo(new Vector2(q.x, q.z)); if (d < best) { best = d; bt = t; } }
			if (best < 25) o.Add((best, $"track piece {s.Id} at {bt:0}/{s.L:0} m ({best:0.0} m away{(s.Spans?.Count > 0 ? ", bridge/tunnel" : "")})"));
		}
		foreach (var v in W.Villages?.List ?? new()) { float d = p2.DistanceTo(new Vector2(v.X, v.Z)); if (d < v.R + 40) o.Add((d + 20, $"village {v.Name} ({Villages.Levels[v.Level].name.ToLower()}, {v.Houses.Count(h => !h.Gone)} houses)")); }
		var w = W.T.SampleWater(p.X, p.Z); if (w.presence > 0 && w.surface > W.T.SampleH(p.X, p.Z)) o.Add((0.5f, $"water ({w.surface - W.T.SampleH(p.X, p.Z):0.0} m deep)"));
		return o.OrderBy(q => q.d).Select(q => q.s).Distinct().Take(8).ToList();
	}

	/// the self-test: a mark at a screen point with a note, saved straight away; returns the report folder
	public string ScriptedMark(Vector2 px, string text)
	{
		markPx = px; markAt = Pick(px, out rayO, out rayD); var img = GetViewport().GetTexture()?.GetImage(); shotClean = img != null && !img.IsEmpty() ? img : null;
		note.Text = text; return SaveReport();
	}

	string SaveReport()
	{
		notePanel.Visible = false;
		var culture = System.Globalization.CultureInfo.CurrentCulture; System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;   // 2518.58, not 2518,58
		try {
		string text = note.Text.Trim(), stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
		string slug = new string(text.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').Take(32).ToArray()).Trim('-');
		while (slug.Contains("--")) slug = slug.Replace("--", "-");
		string dir = $"{RepoDir}/reports/{stamp}{(slug.Length > 0 ? "-" + slug : "")}"; DirAccess.MakeDirRecursiveAbsolute(dir);
		var cam = main.Cam; var near = markAt is Vector3 mp ? Near(mp) : new();
		// the picture: clean, and with a red ring round the click
		shotClean?.SavePng($"{dir}/clean.png");
		if (shotClean != null)
		{
			var im = (Image)shotClean.Duplicate(); int cx = (int)markPx.X, cy = (int)markPx.Y;
			for (int r = 16; r <= 25; r++) for (int a = 0; a < 720; a++) { int x = cx + (int)(MathF.Cos(a * MathF.PI / 360) * r), y = cy + (int)(MathF.Sin(a * MathF.PI / 360) * r); if (x >= 0 && y >= 0 && x < im.GetWidth() && y < im.GetHeight()) im.SetPixel(x, y, new Color(1, 0, 0)); }
			if (im.GetWidth() > 1280) im.Resize(1280, im.GetHeight() * 1280 / im.GetWidth(), Image.Interpolation.Lanczos);   // small enough to look at cheaply (clean.png keeps the detail)
			im.SavePng($"{dir}/shot.png");
		}
		if (main.InGame) using (var f = FileAccess.Open($"{dir}/save.json", FileAccess.ModeFlags.Write)) f?.StoreString(Saves.ToJson(main.Capture()));
		var mark = new Dictionary<string, object>
		{
			["note"] = text, ["point"] = markAt is Vector3 q ? new[] { q.X, q.Y, q.Z } : null, ["pixel"] = new[] { markPx.X, markPx.Y },
			["ray"] = new[] { rayO.X, rayO.Y, rayO.Z, rayD.X, rayD.Y, rayD.Z }, ["camera"] = new[] { cam.Target.X, cam.Target.Y, cam.Target.Z, cam.Dist, cam.Yaw, cam.Pitch },
			["screen"] = new[] { GetViewport().GetVisibleRect().Size.X, GetViewport().GetVisibleRect().Size.Y }, ["near"] = near,
		};
		using (var f = FileAccess.Open($"{dir}/mark.json", FileAccess.ModeFlags.Write)) f?.StoreString(JsonSerializer.Serialize(mark, new JsonSerializerOptions { WriteIndented = true }));
		string md = $"# {(text.Length > 0 ? text.Split('\n')[0] : "Problem")}\n\n{text}\n\n" +
			$"- point: {(markAt is Vector3 pt ? $"{pt.X:0.00}, {pt.Y:0.00}, {pt.Z:0.00}" : "none (sky)")}, pixel {markPx.X:0}, {markPx.Y:0}\n" +
			$"- near: {(near.Count > 0 ? string.Join("; ", near) : "nothing")}\n- camera: target {cam.Target}, dist {cam.Dist:0.0}, yaw {cam.Yaw:0.000}, pitch {cam.Pitch:0.000}\n" +
			$"- clock: {main.Clock.Text}, speed {main.Clock.Speed}×\n- {main.PerfLine()}\n\nReopen: `tools/mac-play.sh --report={dir.Replace(RepoDir + "/", "")}`\n\n## Log (last 60 lines)\n```\n{string.Join("\n", Log.Text().Split('\n').TakeLast(60))}\n```\n";
		using (var f = FileAccess.Open($"{dir}/note.md", FileAccess.ModeFlags.Write)) f?.StoreString(md);
		main.Toast($"Report saved: reports/{dir.Split('/').Last()}"); Log.Info($"dev report: {dir}"); return dir;
		} finally { System.Globalization.CultureInfo.CurrentCulture = culture; }
	}

	/// --report=<dir>: a red ring and pole on the marked spot of a reopened report
	public static Node3D Marker(Vector3 p)
	{
		var n = new Node3D { Position = p };
		var mat = new StandardMaterial3D { AlbedoColor = new Color(1, 0.1f, 0.1f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, NoDepthTest = true };
		n.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 1.2f, OuterRadius = 1.6f, Material = mat } });
		n.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.08f, Height = 6, Material = mat }, Position = new Vector3(0, 3, 0) });
		return n;
	}
}
