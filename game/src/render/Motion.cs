using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Trein;

// The motion of the engines (docs/trains.md; the sums stand in tools/valve_gear.py): the graphics card moves the parts (web_veh.gdshaderinc, motion()). This is the
// same function in C#, with the shader's own numbers, for the self-test; and what the driver does with the reverser, which the shader is told
public static class Motion
{
	static Dictionary<string, float> num;
	/// the numbers of the shader
	public static float N(string name)
	{
		num ??= Regex.Matches(FileAccess.GetFileAsString("res://shaders/web_veh.gdshaderinc").Split("vec3 motion(")[0], @"([A-Z][A-Z0-9]+)=(-?[0-9]*\.[0-9]+)").ToDictionary(m => m.Groups[1].Value, m => float.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture));
		return num[name];
	}
	public struct Joints { public Vector2 P, Q, E, F, L, D, T, S, U, A; public float Link, Tilt; }
	/// every joint of one side: crank pin, crosshead, eccentric pin, foot of the link, its trunnion, die block, the lever's top, spindle and foot, the crosshead's arm
	public static Joints At(float a, float die, int e, float W)
	{
		float C = N("CRANK"), rod = N("ROD" + e), LV = N("LEVER"), K = N("KEEP"), SY = N("SPINDLE"), EC = N("ECCROD"), FT = N("FOOT"), RD = N("RADIUS"), UN = N("UNION"); var j = new Joints { P = new(C * MathF.Cos(a), W + C * MathF.Sin(a)) };
		j.Q = new(j.P.X + MathF.Sqrt(rod * rod - C * C * MathF.Sin(a) * MathF.Sin(a)), W); float g = a + MathF.PI / 2 + N("TILT"); j.E = new(N("ECCENTRIC") * MathF.Cos(g), W + N("ECCENTRIC") * MathF.Sin(g)); j.L = new(N("LINKX"), N("LINKY"));
		var d = j.L - j.E; float n = d.Length(), m = (n * n + EC * EC - FT * FT) / (2 * n), h = MathF.Sqrt(EC * EC - m * m); d /= n; j.F = j.E + d * m + new Vector2(d.Y, -d.X) * h; j.Link = MathF.Atan2(j.F.X - j.L.X, j.L.Y - j.F.Y);
		j.D = j.L + die * N("DIE") * new Vector2(MathF.Sin(j.Link), -MathF.Cos(j.Link)); j.A = new(j.Q.X + N("ARMX"), N("ARMY")); float f = 0;
		for (int i = 0; i < 4; i++) { j.T.Y = SY + K * LV * MathF.Cos(f); j.U.Y = j.T.Y - LV * MathF.Cos(f); j.T.X = j.D.X + MathF.Sqrt(RD * RD - (j.D.Y - j.T.Y) * (j.D.Y - j.T.Y)); j.U.X = j.A.X + MathF.Sqrt(UN * UN - (j.A.Y - j.U.Y) * (j.A.Y - j.U.Y)); f = MathF.Asin((j.T.X - j.U.X) / LV); }
		j.S = new(j.T.X - K * LV * MathF.Sin(f), SY); j.Tilt = f; return j;
	}
	/// where the reverser should stand: right over for a start, notched up as it runs faster, over to the other side to go back
	public static float Reverser(Train tr) => tr.Rev * (1 - 0.7f * Math.Clamp((MathF.Abs(tr.V) - 2) / 12, 0, 1));
	/// an exhaust beat now (four a turn): share of the beat gone by, and how many a second
	public static (float at, float perSecond) Beat(Train tr, float dist) { float one = 2 * MathF.PI * LocoKind.Of(tr).R / 4, k = MathF.Abs(dist) / one; return (k - MathF.Floor(k), (MathF.Abs(tr.V) + tr.SlipV) / one); }
}
