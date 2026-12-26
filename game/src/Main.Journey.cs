using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// One journey to listen to (plan step 13E3): --headless -- --shot=x --build=journey --record=<file.wav>. A train leaves a station, one rides along through a tunnel and over a bridge, stands beside the line as it
// passes and hears it come in at the next station. It is what the game itself mixes, music and birds off. Beside the file: what was played when (<file>.txt)
public partial class Main
{
	async System.Threading.Tasks.Task Journey(string file)
	{
		const float L = 1500; var at = SidingSpots().flat; float X = at.X - 700, Z = at.Y + 40, y = 0; for (int i = 0; i < 60; i++) y = Math.Max(y, TrackGeo.Ground0(X + i * 25, Z)); y += TrackGeo.FormationDrop + 1; var N = World.Net; World.Money.Cash = 3e5;
		N.AddPieces(null, new List<Piece> { new() { X0 = X, Z0 = Z, L = L, Y0 = y, Y1 = y } }); var ln = N.Segs[^1]; foreach (float t in new[] { 90f, L - 90 }) N.Stations.Add(new Station { Id = N.NextId++, Seg = ln.Id, T = t, Name = t < 100 ? "Here" : "There" }); await Frames(5);
		ln.Spans = new() { new Span { T0 = 480, T1 = 640, Type = 't' }, new Span { T0 = 720, T1 = 800, Type = 'b', Style = 2 } };   // (for the ear only: nothing is dug or built)
		var tr = World.Trains.Add(new Vector3(X + 100, y, Z), 3, true, null, "01"); if (tr == null) { GD.Print("journey: no train"); if (file != null) Quit(1); return; } GD.Print("journey: on its way"); tr.AutoKmh = 80; var D = Settings.D; bool m0 = D.MusicOn; float a0 = D.AmbVolume; (D.MusicOn, D.AmbVolume, D.SoundFx) = (false, 0, true); Clock.Speed = 1;
		int bus = AudioServer.GetBusIndex("Master"); var rec = new AudioEffectRecord { Format = AudioStreamWav.FormatEnum.Format16Bits }; AudioServer.AddBusEffect(bus, rec); var said = new List<string>(); ulong t0 = Time.GetTicksMsec(); float Now() => (Time.GetTicksMsec() - t0) / 1000f; var SN = World.TrainsView.Sound; SN.Buried = true;
		SN.Said = (q, w) => said.Add($"{Now():0.0} {w}"); World.Trains.Toot += _ => said.Add($"{Now():0.0} the whistle to leave"); rec.SetRecordingActive(true); string where = ""; bool stopped = false; float end = 1e9f, before = -1;
		while (Now() < Math.Min(end, 170))
		{
			float head = tr.Pose[0].Origin.X - X; string w = head < 260 ? "at the station" : head < 860 ? "riding along" : head < 1180 ? "beside the line" : "at the next station"; if (w != where) { where = w; said.Add($"{Now():0.0} -- {w}"); Cam.Goal = null; Cam.Pitch = 0.12f; Cam.Yaw = 0.3f; }
			if (w == "riding along") { Cam.Follow = () => tr.Pose[1].Origin + Vector3.Up * 2; Cam.Dist = 14; } else { Cam.Follow = null; Cam.Target = new Vector3(X + (w == "at the station" ? 120 : w == "beside the line" ? 1010 : L - 70), y + 2, Z); Cam.Dist = 16; }
			if (Now() - before > 5) { before = Now(); said.Add($"{Now():0.0}    {tr.Kmh:0} km/h, work {tr.Work:0.00}, brake {tr.Brake:0.00}, {tr.Status}"); } if (head > 1000 && tr.Kmh < 0.1f && !stopped) { stopped = true; end = Now() + 47; } await Frames(1);
		}
		rec.SetRecordingActive(false); if (file != null && rec.GetRecording() is { } wav) { wav.SaveToWav(file); System.IO.File.WriteAllLines(file + ".txt", said); GD.Print($"journey: {wav.GetLength():0} s in {file}"); } SN.Said = null; SN.Buried = false; AudioServer.RemoveBusEffect(bus, AudioServer.GetBusEffectCount(bus) - 1); (D.MusicOn, D.AmbVolume) = (m0, a0); if (file != null) Quit(0);
	}
}
