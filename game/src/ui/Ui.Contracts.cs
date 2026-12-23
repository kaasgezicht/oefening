using Godot;
using System;
using System.Linq;

namespace Trein;

// Contracts for the submarine (world/Contracts.cs): the tab Contracts of its sheet, also opened from the sheet of a harbour village and at the quay.
public partial class Ui
{
	/// the harbour whose contracts are shown: where the submarine lies, or the one whose village you looked at
	Coast.Harbour jobsAt; Coast.Harbour JobsAt { get { var s = TheSub; var at = s.On ? new Vector2(s.X, s.Z) : s.H is { } o ? new Vector2(o.X, o.Z) : new Vector2(main.Cam.Target.X, main.Cam.Target.Z); return !s.On && jobsAt != null && main.World.Coast.H.Contains(jobsAt) ? jobsAt : s.Near(at.X, at.Y); } }
	public void ShowJobs(Coast.Harbour h = null) { jobsAt = h; ShowRack("jobs"); }
	void JobPage(VBoxContainer b)
	{
		var J = main.World.Contracts; var s = TheSub; b.AddThemeConstantOverride("separation", (int)(10 * S)); string done = J.Done == 0 ? "" : $" {Many(J.Done, "contract")} done{(J.Whales > 0 ? $", {Many(J.Whales, "whale")} freed" : "")}.";
		HBoxContainer Row(string name, string text) { var h = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; h.AddThemeConstantOverride("separation", (int)(10 * S)); var v = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; v.AddThemeConstantOverride("separation", 0); h.AddChild(v); v.AddChild(Text(name, 15, true)); v.AddChild(Text(text, 13)); b.AddChild(h); return h; }
		void Add(HBoxContainer r, string t, Action a, bool first = false) { var x = Btn(t, a, primary: first, small: true, wrap: false); x.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; r.AddChild(x); }
		if (J.M is { } m)
		{
			b.AddChild(Text($"The contract you have. One at a time.{done}", 13)); var r = Row($"{Contracts.Title(m)} · € {Money.F(m.Pay)}", $"{Contracts.What(m)}."); b.AddChild(Text(J.Progress, 14)); var f = Flow(b); if (!s.On) f.AddChild(Btn("Take the submarine out", () => TakeSub(JobsAt), primary: true, small: true, wrap: false));
			f.AddChild(Btn($"Cancel it (−€ {Money.F(J.Fee)})", () => { J.Cancel(); ShowRack("jobs"); }, small: true, wrap: false)); return;
		}
		var h = JobsAt; bool here = !s.On || s.AtQuay; var L = J.Offers(h); if (L.Count == 0) { b.AddChild(Text("No contracts here just now.", 14)); return; }
		b.AddChild(Text($"On offer at {h.V?.Name ?? "the harbour"}: one at a time, paid when it is done.{done}{(here ? "" : " Contracts are taken at a harbour quay.")}", 13));
		foreach (var o in L) { var r = Row($"{Contracts.Title(o)} · € {Money.F(o.Pay)}", $"{o.D / 1000:0.0} km from the quay, {o.Deep:0} m deep. {Contracts.What(o)}."); if (here) Add(r, "Accept", () => { if (J.Accept(o)) { if (s.On) CloseSheet(); else ShowRack("jobs"); } }, true); }
	}
}
