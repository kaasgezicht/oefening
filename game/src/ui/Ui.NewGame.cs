using Godot;
using System;
using System.Linq;

namespace Trein;

// The new-game screen (plan step I5): the kinds of world at the left, its picture at the right with seed and size under it, Start always in
// sight; the ~50 details of the land behind a button, a tab each, with the picture beside them.
public partial class Ui
{
	WorldParams np; string npPreset; TextureRect preview; ImageTexture lastPreview; public bool PreviewReady => !previewBusy && !previewDirty && previewWait < 0 && preview?.Texture != null; public WorldParams NewWorld => np; Label previewNote; bool previewBusy, previewDirty; double previewWait = -1;

	public void ShowNewGame()
	{
		npPreset ??= WorldParams.Presets[0].name;
		if (np == null) { np = new WorldParams(); WorldParams.Presets[0].set(np); np.seed = (int)(GD.Randi() % 99999) + 1; }
		var b = Sheet("New game", onClose: ShowMainMenu, wide: 980); var (l, r) = Cols(b);
		var group = new ButtonGroup();
		foreach (var (name, about, set) in WorldParams.Presets)
		{
			var pb = new Button { Text = $"{name}\n{about}", ToggleMode = true, ButtonGroup = group, ButtonPressed = name == npPreset, Alignment = HorizontalAlignment.Left,
				AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(0, 56 * S), FocusMode = Control.FocusModeEnum.All };
			pb.AddThemeFontSizeOverride("font_size", (int)(13 * S));
			var n2 = name; var s2 = set;
			pb.Pressed += () => { int seed = np.seed; np = new WorldParams(); s2(np); np.seed = seed; npPreset = n2; ShowNewGame(); };
			l.AddChild(pb);
		}
		PreviewIn(r, 268);
		var seedRow = new HBoxContainer(); r.AddChild(seedRow);
		var sl0 = Text("Seed", 13); sl0.AutowrapMode = TextServer.AutowrapMode.Off; sl0.VerticalAlignment = VerticalAlignment.Center; seedRow.AddChild(sl0);
		var seed = new LineEdit { Text = np.seed.ToString(), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 44 * S), VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number };
		seed.TextChanged += t => { if (int.TryParse(t, out var v) && v > 0) { np.seed = v; AskPreview(); } };
		seedRow.AddChild(seed);
		seedRow.AddChild(Btn("Another", () => { np.seed = (int)(GD.Randi() % 99999) + 1; seed.Text = np.seed.ToString(); AskPreview(); }, small: true));
		int[] sizes = { 4096, 8192, 12288, 16384, 32768, 65536, 131072 };
		r.AddChild(Choice("World size", sizes.Select(q => $"{q / 1024} × {q / 1024} km").ToArray(), Math.Max(0, Array.IndexOf(sizes, (int)np.worldSize)), i => { np.worldSize = sizes[i]; AskPreview(); }));
		Foot(("Details of the land", () => ShowNewDetails(WorldMeta.Cats[0])), ("Start", Begin)); AskPreview(0);
	}
	void Begin() => main.NewGame(np.Clone(), npPreset);

	/// everything about the land that can be turned, a tab each, with the picture beside it
	void ShowNewDetails(string cat)
	{
		var b = Sheet("Details", onClose: ShowNewGame, wide: 980, tabs: WorldMeta.Cats.Select(c => (c, c)).ToArray(), tab: cat, go: ShowNewDetails); var (l, r) = Cols(b, 2); PreviewIn(r, 268);
		r.AddChild(Text("The picture shows heights only. What you change here is undone when you choose another kind of world.", 12));
		var g = new GridContainer { Columns = Wide ? 2 : 1 }; g.AddThemeConstantOverride("h_separation", (int)(16 * S)); l.AddChild(g);
		Paged(l, "new" + cat, WorldMeta.All.Where(m => m.cat == cat && typeof(WorldParams).GetField(m.field) != null).ToList(), 12, m =>
		{
			var f = typeof(WorldParams).GetField(m.field); Control c;
			if (f.FieldType == typeof(bool)) c = Check(m.label, (bool)f.GetValue(np), x => { f.SetValue(np, x); AskPreview(); });
			else c = Slider(m.label, m.min, m.max, m.step, Convert.ToSingle(f.GetValue(np)), x => m.unit == "%" ? $"{x * 100:0} %" : (m.step >= 1 ? $"{x:0}" : m.step >= 0.1f ? $"{x:0.0}" : m.step >= 0.01f ? $"{x:0.00}" : $"{x:0.000}") + m.unit,
				x => { f.SetValue(np, f.FieldType == typeof(int) ? (object)(int)MathF.Round(x) : x); AskPreview(); });
			c.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; g.AddChild(c);
		}, () => ShowNewDetails(cat));
		Foot(("Kinds of world", ShowNewGame), ("Start", Begin)); AskPreview(0);
	}

	/// the picture of the world with a line under it; the last one stays until the new one is ready
	void PreviewIn(Container to, float high)
	{
		preview = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(0, high * S), Texture = lastPreview };
		to.AddChild(preview); previewNote = Text("Drawing the land…", 12); previewNote.HorizontalAlignment = HorizontalAlignment.Center; to.AddChild(previewNote);
	}

	void AskPreview(double wait = 0.35) { previewWait = wait; }

	void MakePreview()
	{
		if (previewBusy) { previewDirty = true; return; }
		previewBusy = true; previewDirty = false; var p = np.Clone(); p.landGen = Main.NewLand ? 1 : null; var t0 = Time.GetTicksMsec();
		if (previewNote != null && IsInstanceValid(previewNote)) previewNote.Text = "Drawing the land…";
		Jobs.Run(() => WorldGen.Preview(p, 200), img =>
		{
			previewBusy = false;
			if (preview != null && IsInstanceValid(preview)) { preview.Texture = lastPreview = ImageTexture.CreateFromImage(img); previewNote.Text = $"{p.worldSize / 1024:0} km across{(p.worldSize >= 65536 ? ", about a minute to make" : "")}. Rivers and lakes come later."; }
			if (previewDirty) MakePreview();
		});
	}
}

// the world settings offered in the new-game screen (the web version's tabs), by section
public static class WorldMeta
{
	public static readonly string[] Cats = { "Land", "Erosion", "Water", "Trees" };
	public static readonly (string field, string label, float min, float max, float step, string unit, string cat)[] All =
	{
		("landShare", "Island size (share of land)", 0.15f, 0.97f, 0.01f, "%", "Land"),
		("maxHeight", "Mountain height", 80, 1200, 10, " m", "Land"),
		("bigMtnHeight", "Big mountain height", 200, 3000, 50, " m", "Land"),
		("bigMtnBase", "Big mountain base width", 400, 6000, 50, " m", "Land"),
		("bigMtnLong", "Big mountain shape (round peak → long ridge)", 0, 1, 0.01f, "", "Land"),
		("featureScale", "Feature size", 250, 3000, 10, " m", "Land"),
		("octaves", "Detail layers", 3, 9, 1, "", "Land"),
		("roughness", "Roughness", 0.3f, 0.65f, 0.01f, "", "Land"),
		("lacunarity", "Detail spacing", 1.7f, 2.4f, 0.01f, "", "Land"),
		("warp", "Domain warp", 0, 1.5f, 0.01f, "", "Land"),
		("reliefMix", "Low hills vs mountains", 0, 1, 0.01f, "", "Land"),
		("plainsMix", "Flat plains (share of the land)", 0, 0.8f, 0.01f, "", "Land"),
		("reliefScale", "Size of the regions", 0.1f, 1, 0.01f, "", "Land"),
		("hillHeight", "Low hills: height", 0.05f, 1, 0.01f, "", "Land"),
		("shoreFlat", "Flat shores", 0, 2, 0.05f, "", "Land"),
		("bays", "Bays", 0, 2, 0.1f, "", "Land"),
		("mountains", "Mountain amount", 0, 1, 0.01f, "", "Land"),
		("ridgeSharp", "Ridge sharpness", 0.6f, 3, 0.05f, "", "Land"),
		("valleyFlat", "Valley flatness", 1, 3, 0.05f, "", "Land"),
		("strata", "Rock ledges", 0, 1, 0.01f, "", "Land"),
		("strataStep", "Ledge height", 4, 60, 1, " m", "Land"),
		("edgeMountains", "Edge mountains", 0, 1, 0.01f, "", "Land"),
		("tilt", "Regional tilt", 0, 1.5f, 0.01f, "", "Land"),
		("erosionOn", "Erosion", 0, 1, 1, "", "Erosion"),
		("dropletsPerCell", "Raindrops per cell", 0, 3, 0.05f, "", "Erosion"),
		("erodeRate", "Erosion speed", 0, 1, 0.01f, "", "Erosion"),
		("depositRate", "Deposition speed", 0, 1, 0.01f, "", "Erosion"),
		("capacity", "Sediment capacity", 1, 12, 0.1f, "", "Erosion"),
		("evaporation", "Evaporation", 0.002f, 0.06f, 0.001f, "", "Erosion"),
		("inertia", "Droplet inertia", 0, 0.4f, 0.01f, "", "Erosion"),
		("gravity", "Gravity", 1, 12, 0.1f, "", "Erosion"),
		("erosionRadius", "Erosion brush", 1, 5, 1, " cells", "Erosion"),
		("maxLife", "Droplet lifetime", 10, 90, 1, " steps", "Erosion"),
		("thermalIter", "Rockfall passes", 0, 60, 1, "", "Erosion"),
		("talus", "Rockfall angle", 20, 55, 1, "°", "Erosion"),
		("lakeFill", "Lake fill", 0.1f, 1, 0.01f, "", "Water"),
		("maxLakeDepth", "Max lake depth", 2, 60, 1, " m", "Water"),
		("minLakeArea", "Min lake area", 200, 30000, 100, " m²", "Water"),
		("minLakeDepth", "Min lake depth", 0.2f, 6, 0.1f, " m", "Water"),
		("riverThreshold", "River catchment", 0.02f, 1.5f, 0.01f, " km²", "Water"),
		("riverWidth", "River width", 0.4f, 3, 0.05f, "×", "Water"),
		("riverDepth", "River depth", 0.3f, 4, 0.1f, " m", "Water"),
		("streams", "Mountain streams", 0, 3, 0.05f, "", "Water"),
		("fallSlope", "Waterfall steepness", 0.2f, 2, 0.05f, "", "Water"),
		("oceanSwell", "Ocean swell height", 0, 20, 0.5f, " m", "Water"),
		("forestCover", "Forest cover", 0, 1, 0.01f, "", "Trees"),
		("forestScale", "Forest patch size", 100, 1500, 10, " m", "Trees"),
		("treeDensity", "Tree density", 0.1f, 1.4f, 0.01f, "", "Trees"),
		("coniferShare", "Conifers vs broadleaf", 0, 1, 0.01f, "", "Trees"),
		("treeLine", "Tree line", 0.3f, 1.1f, 0.01f, "× height", "Trees"),
		("treeMaxSlope", "Max slope for trees", 15, 55, 1, "°", "Trees"),
		("treeSize", "Tree size", 0.4f, 2, 0.01f, "", "Trees"),
		("bushes", "Bushes", 0, 2, 0.05f, "", "Trees"),
		("rocks", "Boulders", 0, 2, 0.05f, "", "Trees"),
		("snowLine", "Snow line", 0.3f, 1.2f, 0.01f, "× height", "Trees"),
	};
}
