using Godot;
using System;

namespace Trein;

// What a fisherman sees of world/FishMonsters.cs: the giant squid of the deep (render/MonsterView.cs, the same mesh and shader) as a pale shape under the boat, then with its
// arms over the stern and two big eyes looking on; a knock on the hull, a soft plop when it lets go. Made at the first meeting, so without the setting there is nothing.
public partial class FishMonsterView : Node3D
{
	Main main; FishMonsters B; MeshInstance3D body; ShaderMaterial mat; AudioStreamPlayer one; AudioStreamWav knock, plop, song; int knocks, plops, meets; float grip, clock, mood; public int Tris, Sounds; public bool AtOnce; public bool Shown => body?.Visible == true;
	public void Init(Main m, FishMonsters b) { main = m; B = b; }
	void Build()
	{
		mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/squid.gdshader") }; body = new MeshInstance3D { Mesh = MonsterView.Squid(out Tris), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-13, -9, -9), new Vector3(32, 18, 18)) }; AddChild(body); one = new AudioStreamPlayer { Bus = Sfx.Bus }; AddChild(one);
		static float Sin(float f, float t) => MathF.Sin(2 * MathF.PI * f * t); knock = Sfx.Make(1.0f, (t, r) => { float H(float u) => u < 0 ? 0 : MathF.Min(1, u * 80) * MathF.Exp(-u * 9) * (Sin(84 - 16 * Math.Min(u, 0.3f), u) + 0.3f * Sin(166, u)); return 0.45f * (H(t) + 0.7f * H(t - 0.3f)) * MathF.Min(1, (1 - t) * 5); }, 0.6f); plop = Sfx.Make(0.6f, (t, r) => 0.5f * MathF.Min(1, t * 80) * MathF.Exp(-t * 9) * Sin(150 + 260 * t, t), 0.7f);
		float ph = 0; song = Sfx.Make(4.2f, (t, r) => { float f = 118 + 34 * MathF.Sin(t * 1.3f) + 3 * MathF.Sin(t * 27); ph += f / 22050f; return 0.30f * MathF.Min(1, t * 1.2f) * MathF.Min(1, (4.2f - t) * 0.8f) * (Sin(ph, 1) + 0.3f * Sin(ph * 2, 1)); }, 0.7f);
	}
	void Say(AudioStream s, float db) { Sounds++; if (!Settings.D.SoundFx) return; one.Stream = s; one.VolumeDb = db; one.Play(); }
	public override void _Process(double delta)
	{
		bool on = B?.F.Drv != null && B.St != "" && main.InGame; if (!on) { if (body != null) body.Visible = false; if (B != null) { knocks = B.Knocks; plops = B.Plops; meets = B.Meetings; } grip = mood = 0; return; }
		using var __prof = Prof.S("Monsters"); if (body == null) Build(); float dt = main.Clock.Speed > 0 ? (float)Math.Min(delta, 0.05) : 0; bool hold = B.St == "hold", soft = Settings.D.Fright == 0; var b = B.F.Drv; var s = B.F.Of(b);
		if (B.Meetings != meets) { if (B.Meetings > meets) Say(song, soft ? -22 : -16); meets = B.Meetings; } if (B.Knocks != knocks) { if (B.Knocks > knocks) Say(knock, soft ? -18 : -12); knocks = B.Knocks; } if (B.Plops != plops) { if (B.Plops > plops) Say(plop, -10); plops = B.Plops; }
		clock += dt * (hold ? 1.2f : 1); grip = Mathf.MoveToward(grip, hold ? 1 : 0, AtOnce ? 9 : dt * 0.7f); mood = Mathf.MoveToward(mood, hold ? s.Lights ? 1 : 0.55f : 0.1f, AtOnce ? 9 : dt * 0.6f);
		// on the stern it rides with the boat; else flat under the water
		var x = B.Dir; x = grip > 0 ? x.Lerp(new Vector3(MathF.Cos(b.Hd) * MathF.Cos(s.Pt), MathF.Sin(s.Pt), MathF.Sin(b.Hd) * MathF.Cos(s.Pt)), grip).Normalized() : x; var z = x.Cross(Vector3.Up).Normalized(); if (z.LengthSquared() < 0.5f) z = Vector3.Back; var at = B.P; if (hold && !float.IsNaN(s.Py)) at.Y += (s.Py - B.C.Level) * grip;
		body.Transform = new Transform3D(new Basis(x, z.Cross(x), z), at); body.Visible = at.DistanceTo(main.Cam.World) < 400; float day = main.Sky.DayF;
		mat.SetShaderParameter("grip", Mathf.SmoothStep(0, 1, grip)); mat.SetShaderParameter("mood", mood); mat.SetShaderParameter("swim", hold ? 0f : 0.7f); mat.SetShaderParameter("clock", clock); mat.SetShaderParameter("dark", Math.Clamp(1.1f - day * 1.3f, 0, 1));
	}
}
