using Godot;
using System;
using System.Collections.Generic;

namespace Trein;

// The orbit camera around a point on the ground, like the web version: one finger turns, two fingers pan, pinch zooms and
// twist turns; mouse: left drag turns, right drag pans, wheel zooms. Ground(x, z) keeps the target on the land.
public partial class CameraRig : Camera3D
{
	public Vector3 Target = new(0, 0, 0);
	public float Dist = 30f, Yaw = 0.6f, Pitch = 0.45f;
	public float MinDist = 2f, MaxDist = 9000f;
	public Func<float, float, float> Ground;
	public Func<Vector3?> Follow;   // ride along with something (a train); panning lets go
	public Func<Transform3D?> Cab;  // ride in a cab: the eye's place and frame (x forward); drags look around
	public float LookYaw, LookPitch;
	public Vector3? Goal;   // glide the target there (the build tool following the track end)
	readonly Dictionary<int, Vector2> touches = new();
	Vector2 lastMid; float lastSpan, lastAngle;
	bool rmb, lmb;

	public override void _Ready() { Current = true; Near = 0.25f; Far = 20000f; }

	public override void _UnhandledInput(InputEvent e)
	{
		float S = Math.Max(1f, DisplayServer.ScreenGetScale());
		switch (e)
		{
			case InputEventScreenTouch t:
				if (t.Pressed) touches[t.Index] = t.Position; else touches.Remove(t.Index);
				ResetMulti(); break;
			case InputEventScreenDrag d:
				if (!touches.ContainsKey(d.Index)) touches[d.Index] = d.Position;
				var prev = touches[d.Index]; touches[d.Index] = d.Position;
				if (touches.Count == 1) Turn((d.Position - prev) / S);
				else if (touches.Count >= 2) Multi();
				break;
			case InputEventMouseButton b:
				if (b.ButtonIndex == MouseButton.Left) lmb = b.Pressed;
				if (b.ButtonIndex == MouseButton.Right) rmb = b.Pressed;
				if (b.Pressed && b.ButtonIndex == MouseButton.WheelUp) Dist *= 0.88f;
				if (b.Pressed && b.ButtonIndex == MouseButton.WheelDown) Dist /= 0.88f;
				break;
			// trackpad (macOS sends gestures for it; a mouse wheel still comes as wheel steps):
			// two-finger scroll pans the map; with ⌥ it turns and tilts; with ⇧ it zooms; pinch zooms
			case InputEventPanGesture pg:
				if (pg.AltPressed) Turn(pg.Delta * 9);
				else if (pg.ShiftPressed) Dist *= MathF.Exp(pg.Delta.Y * 0.04f);
				else Pan(-pg.Delta * 9);
				GetViewport().SetInputAsHandled(); break;
			case InputEventMagnifyGesture mg:
				if (mg.Factor > 0.01f) Dist /= mg.Factor; GetViewport().SetInputAsHandled(); break;
			case InputEventMouseMotion m when m.Device != -1 || !DisplayServer.IsTouchscreenAvailable():
				if (lmb) Turn(m.Relative / S);
				else if (rmb) Pan(m.Relative / S);
				break;
		}
	}

	public void TurnBy(Vector2 d) => Turn(d);
	public void PanBy(Vector2 d) => Pan(d);
	void Turn(Vector2 d)
	{
		if (Cab != null) { LookYaw = Mathf.Clamp(LookYaw - d.X * 0.006f, -2.6f, 2.6f); LookPitch = Mathf.Clamp(LookPitch + d.Y * 0.005f, -0.8f, 0.6f); return; }
		Goal = null; Yaw -= d.X * 0.008f; Pitch += d.Y * 0.006f; }

	void Pan(Vector2 d)
	{
		if (Cab != null) return;
		Goal = null; Follow = null; float k = Dist * 0.0026f;
		var right = new Vector3(Mathf.Cos(Yaw), 0, -Mathf.Sin(Yaw)); var fwd = new Vector3(-Mathf.Sin(Yaw), 0, -Mathf.Cos(Yaw));
		Target += (-right * d.X + fwd * d.Y) * k;
	}

	void ResetMulti()
	{
		if (touches.Count < 2) return;
		var e = touches.Values.GetEnumerator(); e.MoveNext(); var a = e.Current; e.MoveNext(); var b = e.Current;
		lastMid = (a + b) / 2; lastSpan = a.DistanceTo(b); lastAngle = (b - a).Angle();
	}

	void Multi()
	{
		float S = Math.Max(1f, DisplayServer.ScreenGetScale());
		var e = touches.Values.GetEnumerator(); e.MoveNext(); var a = e.Current; e.MoveNext(); var b = e.Current;
		var mid = (a + b) / 2; float span = a.DistanceTo(b), ang = (b - a).Angle();
		Pan((mid - lastMid) / S);
		if (lastSpan > 10 && span > 10) Dist *= lastSpan / span;
		float da = Mathf.Wrap(ang - lastAngle, -Mathf.Pi, Mathf.Pi); Yaw += da;
		lastMid = mid; lastSpan = span; lastAngle = ang;
	}

	/// the camera in world coordinates (its node sits at world − Origin.Shift, so it stays near 0 in big worlds)
	public Vector3 World => GlobalPosition + Origin.Shift;
	public Vector2 Unproject(Vector3 world) => UnprojectPosition(world - Origin.Shift);
	public bool Behind(Vector3 world) => IsPositionBehind(world - Origin.Shift);
	public Vector3 RayFrom(Vector2 sp) => ProjectRayOrigin(sp) + Origin.Shift;
	public override void _Process(double delta)
	{
		Position += Origin.Shift; Step(delta);
		var w = Position; if (MathF.Abs(w.X - Origin.Shift.X) > Origin.Step || MathF.Abs(w.Z - Origin.Shift.Z) > Origin.Step) Origin.Move(new Vector3(MathF.Round(w.X / Origin.Step) * Origin.Step, 0, MathF.Round(w.Z / Origin.Step) * Origin.Step));
		Position -= Origin.Shift;
	}
	void Step(double delta)
	{
		using var __prof = Prof.S("Camera");
		Pitch = Mathf.Clamp(Pitch, -0.1f, 1.5f); Dist = Mathf.Clamp(Dist, MinDist, MaxDist);
		if (Goal != null)
		{
			var g = Goal.Value; float k = Mathf.Min(1, (float)delta * 4);
			Target = new Vector3(Mathf.Lerp(Target.X, g.X, k), Target.Y, Mathf.Lerp(Target.Z, g.Z, k));
			if (new Vector2(Target.X - g.X, Target.Z - g.Z).Length() < 0.3f) Goal = null;
		}
		var cab = Cab?.Invoke();
		if (cab != null)
		{
			var c = cab.Value; var f = c.Basis.X.Normalized();
			var fwd = f.Rotated(Vector3.Up, LookYaw); var side = fwd.Cross(Vector3.Up).Normalized(); fwd = fwd.Rotated(side, -LookPitch);
			LookAtFromPosition(c.Origin, c.Origin + fwd, Vector3.Up); Fov = 72; KeepAspect = KeepAspectEnum.Height;
			Target = c.Origin; return;
		}
		var fp = Follow?.Invoke();
		if (fp != null) Target = Target.Lerp(fp.Value, Mathf.Min(1, (float)delta * 8));
		else if (Ground != null)
		{
			float r = Mathf.Clamp(Dist * 0.16f, 3, 200), g = Ground(Target.X, Target.Z) * 2;
			for (int k = 0; k < 8; k++) { float a = k * 0.785f; g += Ground(Target.X + Mathf.Cos(a) * r, Target.Z + Mathf.Sin(a) * r); }
			Target.Y += (g / 10 - Target.Y) * Mathf.Min(1, (float)delta * 12);
		}
		var dir = new Vector3(Mathf.Sin(Yaw) * Mathf.Cos(Pitch), Mathf.Sin(Pitch), Mathf.Cos(Yaw) * Mathf.Cos(Pitch));
		var p = Target + dir * Dist;
		if (Ground != null) p.Y = Mathf.Max(p.Y, Ground(p.X, p.Z) + 1.2f);
		LookAtFromPosition(p, Target, Vector3.Up);
		float aspect = GetViewport().GetVisibleRect().Size.Aspect();
		Fov = aspect < 1 ? 64 : 50;
		KeepAspect = aspect < 1 ? KeepAspectEnum.Width : KeepAspectEnum.Height;
	}
}
