/*
Copyright 2025 Aron Gere
Licensed under the Apache License, Version 2.0
*/

namespace Altruist.Gaming.Flow;

/// <summary>Where a tick falls on a <see cref="TickTimeline{TPhase}"/>.</summary>
/// <param name="Phase">The phase the tick is in.</param>
/// <param name="Round">Which repetition of its group (0-based); 0 for a phase outside any repeat.</param>
/// <param name="Elapsed">Ticks into the phase, 0-based.</param>
/// <param name="Length">The phase's length in ticks (≥ 1).</param>
public readonly record struct TickTimelinePosition<TPhase>(TPhase Phase, int Round, int Elapsed, int Length)
{
    /// <summary>The part of the phase done once this tick ends: <c>(float)(Elapsed + 1) / Length</c>, 1 on its last tick.</summary>
    public float Share => (float)(Elapsed + 1) / Length;
}

/// <summary>
/// A fixed run of phases measured in whole ticks: a scripted move, a cutscene, a wind-up / active /
/// recovery attack, a round intro. Answers which phase a tick falls in, how far through it, and which
/// round of a repeated group. Mirror of the TypeScript <c>TickTimeline</c>.
///
/// <para>Whole ticks keep a client and a server that step the same simulation on the same phase
/// boundaries (a duration in seconds would round differently in float32 and float64). Convert seconds
/// to ticks once, when building. Immutable once built; phases of 0 ticks are dropped.</para>
/// </summary>
public sealed class TickTimeline<TPhase>
{
    private readonly record struct Segment(TPhase Phase, int Round, int Start, int Length);

    private readonly Segment[] _segments;

    /// <summary>Total length in ticks (the sum of every phase, repeats included).</summary>
    public int Total { get; }

    private TickTimeline(Segment[] segments)
    {
        _segments = segments;
        var last = segments[^1];
        Total = last.Start + last.Length;
    }

    /// <summary>A builder adding phases in order.</summary>
    public static TickTimelineBuilder<TPhase> Builder() => new();

    internal static TickTimeline<TPhase> Of(IReadOnlyList<(TPhase Phase, int Round, int Length)> segments)
    {
        var placed = new List<Segment>(segments.Count);
        var start = 0;
        foreach (var (phase, round, length) in segments)
        {
            if (length == 0) continue;
            placed.Add(new Segment(phase, round, start, length));
            start += length;
        }
        if (placed.Count == 0) throw new InvalidOperationException("TickTimeline: no phase has any ticks");
        return new TickTimeline<TPhase>(placed.ToArray());
    }

    /// <summary>Where <paramref name="tick"/> falls. A tick outside [0, Total) is clamped to the first or
    /// last tick, so the tick the run ends on still reads as its last phase with Share 1.</summary>
    public TickTimelinePosition<TPhase> At(int tick)
    {
        var t = Math.Min(Math.Max(tick, 0), Total - 1);
        var s = _segments[0];
        foreach (var seg in _segments)
        {
            if (seg.Start > t) break;
            s = seg;
        }
        return new TickTimelinePosition<TPhase>(s.Phase, s.Round, t - s.Start, s.Length);
    }
}

/// <summary>Adds phases to a <see cref="TickTimeline{TPhase}"/> in order. Mirrors the TypeScript <c>TickTimelineBuilder</c>.</summary>
public sealed class TickTimelineBuilder<TPhase>
{
    private readonly List<(TPhase Phase, int Round, int Length)> _segments = new();

    /// <summary>A phase of <paramref name="ticks"/> whole ticks (0 drops it).</summary>
    public TickTimelineBuilder<TPhase> Phase(TPhase phase, int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        _segments.Add((phase, 0, ticks));
        return this;
    }

    /// <summary>The phases <paramref name="group"/> adds, <paramref name="times"/> times over; each copy's phases read that copy's Round.</summary>
    public TickTimelineBuilder<TPhase> Repeat(int times, Func<TickTimelineBuilder<TPhase>, TickTimelineBuilder<TPhase>> group)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(times);
        var inner = group(new TickTimelineBuilder<TPhase>())._segments;
        for (var round = 0; round < times; round++)
            foreach (var (phase, _, length) in inner) _segments.Add((phase, round, length));
        return this;
    }

    /// <summary>The timeline; throws when no phase has any ticks.</summary>
    public TickTimeline<TPhase> Build() => TickTimeline<TPhase>.Of(_segments);
}
