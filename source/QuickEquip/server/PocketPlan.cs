using System;
using System.Collections.Generic;
using System.Linq;

namespace LocalBrokerQuickEquip;

internal static class PocketPlan
{
    internal const string Stim = "5c0e534186f7747fa1419867";
    const string M67 = "58d3db5386f77426186285a0";
    const string F1RD = "67b49e7335dec48e3e05e057";
    const string Bandage = "5751a25924597722c463c472";
    const string Balm = "5755383e24597772cb798966";
    const string Splint = "5af0454c86f7746bf20992e8";
    const string Calok = "5e8488fa988a8701445df1e4";
    const string Afak = "60098ad7c2240c0fe85c570a";

    internal sealed class Cell
    {
        internal readonly string Tpl, Slot;
        internal readonly int X, Y;
        internal Cell(string tpl, string slot, int x, int y)
        {
            Tpl=tpl; Slot=slot; X=x; Y=y;
        }
    }

    // The two rightmost 2x3 pockets, read across each row.
    static readonly Cell[] Full = {
        new(Stim, "pocket2", 1, 0),
        new(M67,  "pocket3", 0, 0), new(Bandage, "pocket3", 1, 0),
        new(M67,  "pocket3", 0, 1), new(Balm,    "pocket3", 1, 1),
        new(F1RD, "pocket3", 0, 2), new(F1RD,    "pocket3", 1, 2),
        new(Splint, "pocket4", 0, 0), new(Afak, "pocket4", 1, 0),
        new(Calok,  "pocket4", 0, 1), new(Afak, "pocket4", 1, 1),
        new(Splint, "pocket4", 0, 2), new(Afak, "pocket4", 1, 2)
    };

    internal static Cell[] Select(Dictionary<string,(int W,int H)> grids,
        IEnumerable<string> supplies, Func<Cell,bool> free)
    {
        if (grids.Count == 4 && Enumerable.Range(1,4).All(i =>
                grids.TryGetValue("pocket" + i, out var size) && size == (2,3))
            && Full.Skip(1).Select(c => c.Tpl).OrderBy(t => t)
                .SequenceEqual(supplies.OrderBy(t => t)) && Full.All(free))
            return Full;

        // Standard SPT pockets use pocket1..pocket4. Ignore special slots.
        var last = grids.Keys.Where(s => s.StartsWith("pocket", StringComparison.Ordinal)
                && int.TryParse(s.Substring(6), out _))
            .OrderBy(s => int.Parse(s.Substring(6))).LastOrDefault();
        if (last == null) return Array.Empty<Cell>();
        var stim = new Cell(Stim, last, 0, 0);
        return free(stim) ? new[] { stim } : Array.Empty<Cell>();
    }
}
