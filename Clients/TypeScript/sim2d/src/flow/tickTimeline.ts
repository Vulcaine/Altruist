/**
 * Flow layer. A fixed run of phases measured in whole ticks: a scripted move, a cutscene, a
 * wind-up / active / recovery attack, a round intro. Answers which phase a tick falls in, how far
 * through it, and which round of a repeated group. Mirror of C# `TickTimeline<TPhase>`.
 *
 * Whole ticks keep a client and a server that step the same simulation on the same phase boundaries
 * (a duration in seconds would round differently in float32 and float64). Convert seconds to ticks
 * once, when building. Immutable once built; phases of 0 ticks are dropped.
 */

/** Where a tick falls on a {@link TickTimeline}. */
export interface TickTimelinePosition<P> {
  /** The phase the tick is in. */
  readonly phase: P;
  /** Which repetition of its group (0-based); 0 for a phase outside any {@link TickTimelineBuilder.repeat}. */
  readonly round: number;
  /** Ticks into the phase, 0-based. */
  readonly elapsed: number;
  /** The phase's length in ticks (≥ 1). */
  readonly length: number;
  /** The part of the phase done once this tick ends: `(elapsed + 1) / length`, 1 on its last tick. */
  readonly share: number;
}

interface Segment<P> {
  readonly phase: P;
  readonly round: number;
  readonly start: number;
  readonly length: number;
}

export class TickTimeline<P> {
  /** Total length in ticks (the sum of every phase, repeats included). */
  readonly total: number;
  private readonly segments: readonly Segment<P>[];

  private constructor(segments: readonly Segment<P>[]) {
    this.segments = segments;
    const last = segments[segments.length - 1]!;
    this.total = last.start + last.length;
  }

  /** A builder adding phases in order. */
  static builder<P>(): TickTimelineBuilder<P> {
    return new TickTimelineBuilder<P>();
  }

  /** @internal Used by {@link TickTimelineBuilder.build}. */
  static of<P>(segments: readonly { readonly phase: P; readonly round: number; readonly length: number }[]): TickTimeline<P> {
    let start = 0;
    const placed: Segment<P>[] = [];
    for (const s of segments) {
      if (s.length === 0) continue;
      placed.push({ phase: s.phase, round: s.round, start, length: s.length });
      start += s.length;
    }
    if (placed.length === 0) throw new RangeError('TickTimeline: no phase has any ticks');
    return new TickTimeline(placed);
  }

  /** Where `tick` falls. A tick outside [0, total) is clamped to the first or last tick, so the
   * tick the run ends on still reads as its last phase with `share` 1. */
  at(tick: number): TickTimelinePosition<P> {
    const t = Math.min(Math.max(tick, 0), this.total - 1);
    let s = this.segments[0]!;
    for (const seg of this.segments) {
      if (seg.start > t) break;
      s = seg;
    }
    const elapsed = t - s.start;
    return { phase: s.phase, round: s.round, elapsed, length: s.length, share: (elapsed + 1) / s.length };
  }
}

/** Adds phases to a {@link TickTimeline} in order. Mirrors C# `TickTimelineBuilder<TPhase>`. */
export class TickTimelineBuilder<P> {
  private readonly segments: { readonly phase: P; readonly round: number; readonly length: number }[] = [];

  /** A phase of `ticks` whole ticks (0 drops it). */
  phase(phase: P, ticks: number): this {
    if (!Number.isInteger(ticks) || ticks < 0) throw new RangeError(`TickTimeline: ticks must be a whole number ≥ 0, got ${ticks}`);
    this.segments.push({ phase, round: 0, length: ticks });
    return this;
  }

  /** The phases `group` adds, `times` times over; each copy's phases read that copy's `round`. */
  repeat(times: number, group: (b: TickTimelineBuilder<P>) => TickTimelineBuilder<P>): this {
    if (!Number.isInteger(times) || times < 0) throw new RangeError(`TickTimeline: times must be a whole number ≥ 0, got ${times}`);
    const inner = group(new TickTimelineBuilder<P>()).segments;
    for (let round = 0; round < times; round++) {
      for (const s of inner) this.segments.push({ phase: s.phase, round, length: s.length });
    }
    return this;
  }

  /** The timeline; throws when no phase has any ticks. */
  build(): TickTimeline<P> {
    return TickTimeline.of(this.segments);
  }
}
