using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Trein;

// A saved game: the world's settings (the world itself is generated again from them: it is deterministic), the clock, the camera
// and everything the player built. Kept as JSON in user://saves/<slot>.json; "autosave" is written every few minutes and when
// the app goes to the background.
public class SaveData
{
	public int Version { get; set; } = 1;
	public string Name { get; set; } = "";
	public string Saved { get; set; } = "";        // ISO time
	public int Build { get; set; }
	public WorldParams World { get; set; }
	public string Preset { get; set; } = "";
	public double SimTime { get; set; }
	public int Day { get; set; }
	public float TimeOfDay { get; set; }
	public float TimeSpeed { get; set; } = 30;
	public string Season { get; set; } = "summer";
	public int Speed { get; set; } = 1;
	public float[] Camera { get; set; }            // target x, y, z, distance, yaw, pitch
	public List<TNode> Nodes { get; set; } = new();
	public List<Seg> Segs { get; set; } = new();
	public List<Station> Stations { get; set; } = new();
	public List<Station> Depots { get; set; } = new();
	public List<Signal> Signals { get; set; } = new();
	public int NextId { get; set; } = 1;
	public float? MinRadius { get; set; }          // the limits for new track (RailSettings); null: a game from before the limits
	public float? MaxGrade { get; set; }
	public List<Trains.Saved> Trains { get; set; } = new();
	public List<Trains.SavedStop> Stops { get; set; }
	public Money.Saved Money { get; set; }
	public List<Villages.Saved> Villages { get; set; }
	public Weather.Saved Weather { get; set; }
	public List<Air.Saved> Airstrips { get; set; }
	public Ledger.Saved Ledger { get; set; }
	public List<Farms.Saved> Farms { get; set; }
	public List<string> Owned { get; set; }
	public List<string> Muted { get; set; }        // cases of "what needs me" put away for good
	public Goals.Saved Goals { get; set; }         // null: a game without them (all older saves)
	public bool Guide { get; set; }                // the first steps are still on the screen (absent in older saves: never)
	public Sub.Saved Sub { get; set; }             // the submarine (null: not bought, and in older saves)
	public Dive.Saved Dive { get; set; }           // what was found and what still lies there (null: never dived, and in older saves)
	public Charts.Saved Charts { get; set; }       // the sea charts: which are solved, how long the crew has looked (null: none, and in older saves)
	public Contracts.Saved Contracts { get; set; } // the contract you have, and how many you did (null: none, and in older saves)
	public Monsters.Saved Monsters { get; set; }   // which squids left something (null: none, and in older saves)
	public Museum.Saved Museum { get; set; }       // what is on show and who is inside (null: nothing, and in older saves)
	public Fishing.Saved Fishing { get; set; }     // catch log, markets, fish in holds (null in older saves)
}

public static class Saves
{
	const string Dir = "user://saves";
	public const string Auto = "autosave";
	public static readonly JsonSerializerOptions Opt = new() { IncludeFields = true };

	public static string ToJson(SaveData d) => JsonSerializer.Serialize(d, Opt);
	public static SaveData FromJson(string s) => JsonSerializer.Deserialize<SaveData>(s, Opt);

	static string PathOf(string slot) => $"{Dir}/{slot}.json";

	public static bool Write(string slot, SaveData d)
	{
		try
		{
			DirAccess.MakeDirRecursiveAbsolute(Dir);
			d.Saved = DateTime.Now.ToString("s"); d.Build = Trein.Build.Number;
			string tmp = PathOf(slot) + ".tmp";
			using (var f = FileAccess.Open(tmp, FileAccess.ModeFlags.Write))
			{
				if (f == null) { Log.Error($"save {slot}: {FileAccess.GetOpenError()}"); return false; }
				f.StoreString(ToJson(d));
			}
			DirAccess.RenameAbsolute(tmp, PathOf(slot));   // the old save stays until the new one is complete
			Log.Info($"saved {slot}: {d.Segs.Count} track pieces");
			return true;
		}
		catch (Exception e) { Log.Error($"save {slot}: {e.Message}"); return false; }
	}

	public static SaveData Read(string slot)
	{
		try
		{
			if (!FileAccess.FileExists(PathOf(slot))) return null;
			using var f = FileAccess.Open(PathOf(slot), FileAccess.ModeFlags.Read);
			var d = FromJson(f.GetAsText());
			if (d?.World == null) { Log.Warn($"save {slot}: no world in it"); return null; }
			return d;
		}
		catch (Exception e) { Log.Error($"load {slot}: {e.Message}"); return null; }
	}

	public static void Delete(string slot) => DirAccess.RemoveAbsolute(PathOf(slot));

	/// all saves, newest first
	public static List<(string slot, SaveData d)> List()
	{
		var r = new List<(string, SaveData)>();
		using var dir = DirAccess.Open(Dir);
		if (dir == null) return r;
		foreach (var f in dir.GetFiles())
			if (f.EndsWith(".json")) { var slot = f[..^5]; var d = Read(slot); if (d != null) r.Add((slot, d)); }
		return r.OrderByDescending(x => x.Item2.Saved).ToList();
	}

	/// a new slot name for a manual save
	public static string NewSlot() => "save-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
}
