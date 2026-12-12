using System;
using System.Collections.Generic;
using System.Linq;

namespace Trein;

// The books (the web's Ledger in fleet.js): per train, aircraft and boat, and for the company: totals this game year, last game year
// and in all, and a series sampled every minute of play (the older half merged pairwise when it grows long, so the whole history
// stays at a coarser step). Flows (income, passengers, goods, km, flights…) add up; levels (cash, load) are sampled. Saved.
public class Ledger
{
	public class Book
	{
		public string Key { get; set; } public string Name { get; set; } public string Kind { get; set; }   // train, plane, boat, company
		public Dictionary<string, double> Tot { get; set; } = new(); public Dictionary<string, double> Yr { get; set; } = new(); public Dictionary<string, double> Ly { get; set; } = new();
		public int Yi { get; set; } public List<Dictionary<string, double>> Ser { get; set; } = new();
		[System.Text.Json.Serialization.JsonIgnore] public Dictionary<string, double> Acc = new();
	}
	public static Ledger Current;
	public readonly Dictionary<string, Book> Books = new();
	public double Days, SimT; double acc; public const double Sample = 60; public const int MaxS = 360;
	public int DaysPerYear = 4;
	public static readonly HashSet<string> Levels = new() { "cash", "load", "loan" };
	public Func<Dictionary<string, Dictionary<string, double>>> LevelsNow = () => new();   // per book key: the levels to sample now

	public int Year => (int)Math.Floor(Days / Math.Max(1, DaysPerYear));
	public Book Of(string key, string name, string kind)
	{
		if (!Books.TryGetValue(key, out var b)) Books[key] = b = new Book { Key = key, Name = name, Kind = kind, Yi = Year };
		if (name != null) b.Name = name; return b;
	}
	public void Add(string key, string name, string kind, string k, double v)
	{
		if (v == 0) return; var b = Of(key, name, kind);
		b.Tot[k] = b.Tot.GetValueOrDefault(k) + v; b.Yr[k] = b.Yr.GetValueOrDefault(k) + v; b.Acc[k] = b.Acc.GetValueOrDefault(k) + v;
	}
	/// every game step: the game year turns over (this year → last year), a sample every minute of play
	public void Tick(double dt, double daysNow)
	{
		SimT += dt; Days = daysNow; int y = Year;
		foreach (var b in Books.Values) if (b.Yi != y) { b.Ly = b.Yi == y - 1 ? b.Yr : new(); b.Yr = new(); b.Yi = y; }
		acc += dt; if (acc < Sample) return; acc = 0; var lv = LevelsNow();
		foreach (var b in Books.Values)
		{
			var s = new Dictionary<string, double>(b.Acc) { ["t"] = Math.Round(SimT), ["d"] = Math.Round(Days, 3) }; b.Acc.Clear();
			if (lv.TryGetValue(b.Key, out var L)) foreach (var (k, v) in L) s[k] = v;
			b.Ser.Add(s); if (b.Ser.Count > MaxS) Thin(b.Ser);
		}
	}
	static void Thin(List<Dictionary<string, double>> S)
	{
		int h = S.Count >> 1; var o = new List<Dictionary<string, double>>();
		for (int i = 0; i + 1 < h; i += 2)
		{
			var a = S[i]; var b = S[i + 1]; var m = new Dictionary<string, double> { ["t"] = b["t"], ["d"] = b["d"] };
			foreach (var k in a.Keys.Union(b.Keys)) { if (k == "t" || k == "d") continue; m[k] = Levels.Contains(k) ? (a.GetValueOrDefault(k) + b.GetValueOrDefault(k)) / 2 : a.GetValueOrDefault(k) + b.GetValueOrDefault(k); }
			o.Add(m);
		}
		S.RemoveRange(0, h - (h % 2)); S.InsertRange(0, o);
	}
	public class Saved { public double Days { get; set; } public double SimT { get; set; } public List<Book> Books { get; set; } }
	public Saved Save() => new() { Days = Days, SimT = SimT, Books = Books.Values.ToList() };
	public void Load(Saved s) { Books.Clear(); if (s == null) return; Days = s.Days; SimT = s.SimT; foreach (var b in s.Books ?? new()) Books[b.Key] = b; }
}
