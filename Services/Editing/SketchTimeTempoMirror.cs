using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// A time signature or a tempo as a block of the Sketch shows it (D487 fifth amendment): its
    /// name, and whether it <see cref="Begins"/> at the block's first bar (drawn gold) or stood
    /// already in the bar before (drawn white). The piece's first bar always begins both.
    /// </summary>
    public readonly record struct SketchSettingShown(string Name, bool Begins);

    /// <summary>The time signature and the tempo one block shows.</summary>
    public readonly record struct SketchTimeTempoShown(SketchSettingShown Time, SketchSettingShown Tempo);

    /// <summary>What every block of a sketch shows for its time signature and tempo,
    /// <see cref="SketchTimeTempoMirror.Shown"/>: the composition's own block and each member's.</summary>
    public sealed record SketchTimesAndTemposShown(SketchTimeTempoShown Composition,
        IReadOnlyDictionary<FormTimelineMember, SketchTimeTempoShown> Members)
    {
        /// <summary>True when every block would be drawn with the same two in the same colors.</summary>
        public bool SameAs(SketchTimesAndTemposShown? other) =>
            other != null && Composition == other.Composition && Members.Count == other.Members.Count
            && Members.All(m => other.Members.TryGetValue(m.Key, out var shown) && shown == m.Value);
    }

    /// <summary>A level whose own time signature, tempo or style was read from the score anew; the
    /// composition when <see cref="Member"/> is null.</summary>
    public sealed record SketchSettingRead(FormTimelineMember? Member, bool Time, bool Tempo, bool Style = false);

    /// <summary>What <see cref="SketchTimeTempoMirror.Write"/> did; <see cref="Step"/> is its undo
    /// step in the score's history, null when nothing changed.</summary>
    public sealed record SketchTimeTempoWritten(bool Changed, bool Cancelled, string Summary, IUndoableAction? Step);

    /// <summary>
    /// The Sketch's time signatures and tempos and the score's are one truth, as its keys are
    /// (<see cref="SketchKeyMirror"/>; D487 fifth amendment and D589 third amendment, his words
    /// 2026-12-19: "yes, build that and run it"). The score is that truth: the time signature of
    /// a bar, and the tempo line at the bar's start. A level's time signature and initial tempo in
    /// the Sketch are a view of the two at its first bar, and an editor of them.
    /// <para>
    /// <see cref="FromScore"/>: score to Sketch. A level whose value at its first bar is the one it
    /// would follow anyway sets none of its own, unless it set that very value already. While the
    /// first section inside a level sets its own, the bar says nothing of the enclosing level,
    /// which keeps what it has: so a time signature set for the first section never becomes the
    /// composition's.
    /// <see cref="Write"/>: Sketch to score, where the two differ at a leaf's first bar. The time
    /// signature goes over the leaf's bars as far as the next time signature in them; bars holding
    /// music ask Erase, Push or Re-bar (D494). The tempo is held over the leaf's bars; where a
    /// change of tempo is drawn in them, only its start is set (<see cref="TempoLine.Write"/>).
    /// </para>
    /// Runs with no window (D78): the question is asked through <see cref="SketchMeterAsk"/>.
    /// </summary>
    public static class SketchTimeTempoMirror
    {
        // ------------------------------------------------------------------ reading the score

        /// <summary>The time signature of a bar as the Sketch holds one.</summary>
        private static SketchTimeSignature TimeOf(Composition composition, int bar)
        {
            var measure = composition.Measures[bar - 1];
            var signature = MeterLookup.SharedTime(measure);
            return new SketchTimeSignature
            {
                BeatsPerMeasure = signature.BeatsPerMeasure,
                BeatUnit = signature.BeatUnit,
                MeterLabel = MeterLookup.SharedMeter(measure)?.Label,
            };
        }

        /// <summary>The tempo a bar starts at, in whole crotchets per minute.</summary>
        private static int TempoOf(Composition composition, int bar) => (int)Math.Round(TempoLine.AtStartOf(composition, bar));

        private static bool SameNumbers(SketchTimeSignature a, SketchTimeSignature b) => a.Numbers == b.Numbers;

        /// <summary>The same numbers, and no two different groupings of them (5/4 as 2+3 or as 3+2).</summary>
        public static bool Same(SketchTimeSignature? a, SketchTimeSignature? b)
        {
            if (a is null || b is null) return a is null && b is null;
            return SameNumbers(a, b)
                && (string.IsNullOrWhiteSpace(a.MeterLabel) || string.IsNullOrWhiteSpace(b.MeterLabel) || a.MeterLabel == b.MeterLabel);
        }

        /// <summary>The same tempo, or none in both.</summary>
        public static bool Same(SketchTempo? a, SketchTempo? b) => a?.CrotchetsPerMinute == b?.CrotchetsPerMinute;

        /// <summary>
        /// Reads every level's time signature and tempo from the score and returns the levels whose
        /// own changed. With <paramref name="apply"/> false nothing is changed: the levels that
        /// would change are returned.
        /// </summary>
        public static IReadOnlyList<SketchSettingRead> FromScore(Composition? composition, bool apply = true)
        {
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0) return Array.Empty<SketchSettingRead>();
            var firstBars = SketchKeyMirror.FirstBars(composition, form);

            var times = Read(form, firstBars, bar => TimeOf(composition, bar), SketchSignatures.DefaultTime, Same,
                form.TimeSignature, v => form.TimeSignature = v, m => m.TimeSignature, (m, v) => m.TimeSignature = v, apply);
            var tempos = Read(form, firstBars, bar => SketchTempo.Of(TempoOf(composition, bar)), SketchTempo.Of(composition.Tempo), Same,
                form.InitialTempo, v => form.InitialTempo = v, m => m.InitialTempo, (m, v) => m.InitialTempo = v, apply);

            var read = times.Union(tempos, ReferenceEqualityComparer.Instance)
                .Select(level => new SketchSettingRead(level as FormTimelineMember, times.Contains(level), tempos.Contains(level)));
            return read.ToList();
        }

        /// <summary>One of the two settings read at every level; the levels (the form itself for the composition) whose own changed.</summary>
        private static HashSet<object> Read<T>(FormDefinition form, IReadOnlyDictionary<FormTimelineMember, int> firstBars,
            Func<int, T> at, T start, Func<T?, T?, bool> same,
            T? formOwn, Action<T?> setForm, Func<FormTimelineMember, T?> own, Action<FormTimelineMember, T?> set, bool apply) where T : class
        {
            var changed = new HashSet<object>(ReferenceEqualityComparer.Instance);

            var whole = formOwn;
            if (!SetAtTheStart(form.Members))
            {
                whole = Wanted(formOwn, at(1), start);
                if (!ReferenceEquals(whole, formOwn)) { changed.Add(form); if (apply) setForm(whole); }
            }
            foreach (var member in form.Members) ReadMember(member, whole ?? start);
            return changed;

            void ReadMember(FormTimelineMember member, T followed)
            {
                var children = SketchFormOperations.ChildrenOf(member);
                var mine = own(member);
                if (firstBars.TryGetValue(member, out int first) && !SetAtTheStart(children))
                {
                    var wanted = Wanted(mine, at(first), followed);
                    if (!ReferenceEquals(wanted, mine)) { changed.Add(member); if (apply) set(member, wanted); mine = wanted; }
                }
                if (children != null)
                    foreach (var child in children) ReadMember(child, mine ?? followed);
            }

            T? Wanted(T? mine, T here, T followed) =>
                mine is not null && same(mine, here) ? mine
                : same(here, followed) ? null
                : here;

            // True when, of the levels starting where these members start, one sets its own.
            bool SetAtTheStart(IReadOnlyList<FormTimelineMember>? members)
            {
                while (members?.FirstOrDefault(firstBars.ContainsKey) is { } first)
                {
                    if (own(first) is not null) return true;
                    members = SketchFormOperations.ChildrenOf(first);
                }
                return false;
            }
        }

        // ------------------------------------------------------------------ what the blocks show

        /// <summary>
        /// The time signature and the tempo every block shows, each gold where it begins at the
        /// block's first bar and white where it stood already in the bar before (D487 fifth
        /// amendment). Both are the score's own at that bar. A tempo begins where the tempo line
        /// jumps at the bar line; one that runs on across it, rising or falling, carries over. A
        /// member holding no bar yet shows what is in force there in the Sketch, compared with the
        /// leaf before it.
        /// </summary>
        public static SketchTimesAndTemposShown Shown(Composition? composition, FormDefinition form)
        {
            var shown = new Dictionary<FormTimelineMember, SketchTimeTempoShown>(ReferenceEqualityComparer.Instance);
            bool hasBars = composition is { Measures.Count: > 0 };
            var firstBars = hasBars ? SketchKeyMirror.FirstBars(composition!, form) : new Dictionary<FormTimelineMember, int>();
            int startingTempo = composition?.Tempo ?? 120;

            FormTimelineMember? leafBefore = null;
            foreach (var member in form.Members) Show(member);
            var whole = hasBars ? AtBar(1)
                : new SketchTimeTempoShown(
                    new(SketchSignatures.TimeAt(form, null).Value.Numbers, Begins: true),
                    new(SketchSignatures.TempoAt(form, null, startingTempo).Value.Name, Begins: true));
            return new SketchTimesAndTemposShown(whole, shown);

            void Show(FormTimelineMember member)
            {
                shown[member] = firstBars.TryGetValue(member, out int first) ? AtBar(first) : InTheSketch(member);
                if (SketchFormOperations.ChildrenOf(member) is { Count: > 0 } inside)
                    foreach (var child in inside) Show(child);
                else
                    leafBefore = member;
            }

            SketchTimeTempoShown AtBar(int bar)
            {
                string time = TimeOf(composition!, bar).Numbers;
                int tempo = TempoOf(composition!, bar);
                return new(
                    new(time, bar == 1 || TimeOf(composition!, bar - 1).Numbers != time),
                    new(SketchTempo.Of(tempo).Name, bar == 1 || (int)Math.Round(TempoLine.JustBefore(composition!, bar)) != tempo));
            }

            SketchTimeTempoShown InTheSketch(FormTimelineMember member)
            {
                var time = SketchSignatures.TimeAt(form, member).Value;
                var tempo = SketchSignatures.TempoAt(form, member, startingTempo).Value;
                return new(
                    new(time.Numbers, leafBefore is null || !SameNumbers(SketchSignatures.TimeAt(form, leafBefore).Value, time)),
                    new(tempo.Name, leafBefore is null || !Same(SketchSignatures.TempoAt(form, leafBefore, startingTempo).Value, tempo)));
            }
        }

        // ------------------------------------------------------------------ writing the score

        /// <summary>True when, at some leaf's first bar, the score does not stand as the Sketch says.</summary>
        public static bool Differs(Composition? composition, IEnumerable<ZyMeter>? meterLibrary = null)
        {
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0) return false;
            var library = meterLibrary?.ToList() ?? new List<ZyMeter>();
            return SketchLeafBars.Spans(composition, form).Any(s =>
                TimeWanting(composition, s.First, SketchSignatures.TimeAt(form, s.Leaf).Value, library) != null
                || TempoWanting(composition, form, s.Leaf, s.First) != null);
        }

        /// <summary>
        /// Writes the Sketch's time signatures and tempos into the score wherever the two differ at
        /// a leaf's first bar, as one undo step in the score's history.
        /// <paramref name="ask"/> is put the question for bars holding music; cancelling it takes
        /// the whole write back. <paramref name="afterUndoRedo"/> runs after the step is undone or
        /// redone (the caller's redraw).
        /// </summary>
        public static SketchTimeTempoWritten Write(Composition composition, SketchMeterAsk ask,
            IEnumerable<ZyMeter>? meterLibrary = null, Action? afterUndoRedo = null,
            Func<FormTimelineMember, string>? nameOf = null)
        {
            if (composition == null) throw new ArgumentNullException(nameof(composition));
            if (!Differs(composition, meterLibrary)) return new(false, false, "", null);

            var before = SketchScoreWriter.ScoreState.Capture(composition);
            var said = new List<string>();
            bool wrote;
            try
            {
                wrote = WriteLeaves(composition, composition.SketchForm, _ => true, ask, meterLibrary, nameOf, said, out bool cancelled);
                if (cancelled)
                {
                    before.Restore(composition);
                    return new(false, true, "", null);
                }
            }
            catch
            {
                before.Restore(composition);
                throw;
            }
            if (!wrote) return new(false, false, "", null);

            composition.NoteMarkersChanged();
            var after = SketchScoreWriter.ScoreState.Capture(composition);
            try { EditHistory.EnterDocument(composition); } catch { }
            void Put(SketchScoreWriter.ScoreState state, SketchScoreWriter.ScoreState leftAs)
            {
                try { if (!EditHistory.IsCurrentDocument(composition)) return; } catch { }
                state.Restore(composition, leftAs);
                afterUndoRedo?.Invoke();
            }
            var step = UndoRedoManager.Instance.Push("Time signature or tempo set in the Sketch",
                undo: () => Put(before, leftAs: after), redo: () => Put(after, leftAs: before));
            return new(true, false, string.Join(" ", said), step);
        }

        /// <summary>
        /// The bars just made for new leaves (D544) given the time signature and tempo in force
        /// there in the Sketch. New bars hold nothing, so nothing is asked; no undo step of its own,
        /// the bars having none. True when the score changed.
        /// </summary>
        public static bool WriteNewLeaves(Composition composition, IEnumerable<FormTimelineMember?> leaves,
            IEnumerable<ZyMeter>? meterLibrary = null)
        {
            var wanted = new HashSet<FormTimelineMember>(leaves.OfType<FormTimelineMember>(), ReferenceEqualityComparer.Instance);
            return wanted.Count > 0
                && WriteLeaves(composition, composition.SketchForm, leaf => leaf != null && wanted.Contains(leaf), null, meterLibrary, null, new List<string>(), out _);
        }

        /// <summary>
        /// At a composition's install: a time signature the Sketch holds goes over bars that hold
        /// no music and were never given one (they stand in 4/4), a tempo onto a tempo line never
        /// written; everywhere else the score stands. Then the Sketch is read from the score.
        /// <c>Said</c> names each setting of the Sketch that gave way to the score's.
        /// </summary>
        public static (bool Written, IReadOnlyList<string> Said) Reconcile(Composition? composition,
            IEnumerable<ZyMeter>? meterLibrary = null)
        {
            var said = new List<string>();
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0) return (false, said);

            bool lineUnwritten = TempoLine.IsUnwritten(composition);
            var times = new HashSet<object>(ReferenceEqualityComparer.Instance);
            var tempos = new HashSet<object>(ReferenceEqualityComparer.Instance);
            foreach (var (leaf, first, last) in SketchLeafBars.Spans(composition, form))
            {
                object key = leaf ?? (object)form;
                if (SketchSignatures.TimeAt(form, leaf).Owner != null
                    && Enumerable.Range(first, last - first + 1).All(b => SameNumbers(TimeOf(composition, b), SketchSignatures.DefaultTime))
                    && !MeterRewrite.HoldsMusic(composition, first, last))
                    times.Add(key);
                if (lineUnwritten && SketchSignatures.TempoAt(form, leaf, composition.Tempo).Owner != null) tempos.Add(key);
            }
            bool written = WriteLeaves(composition, form, leaf => times.Contains(leaf ?? (object)form), null, meterLibrary, null, said, out _,
                includesTempo: leaf => tempos.Contains(leaf ?? (object)form));

            foreach (var read in FromScore(composition, apply: false))
            {
                string who = read.Member is null ? "the composition" : SketchLeaves.NameOf(read.Member);
                if (read.Time && (read.Member is null ? form.TimeSignature : read.Member.TimeSignature) is { } time)
                    said.Add($"The time signature {time.Numbers} held in the Sketch for {who} gave way to the score's.");
                if (read.Tempo && (read.Member is null ? form.InitialTempo : read.Member.InitialTempo) is { } tempo)
                    said.Add($"The tempo {tempo.Name} held in the Sketch for {who} gave way to the score's.");
            }
            FromScore(composition);
            return (written, said);
        }

        /// <summary>
        /// The meter to write where the Sketch's time signature does not stand at a bar: other
        /// numbers, or the same numbers in another grouping. Null when it stands there.
        /// </summary>
        private static ZyMeter? TimeWanting(Composition composition, int bar, SketchTimeSignature wanted, IReadOnlyList<ZyMeter> library)
        {
            var here = TimeOf(composition, bar);
            if (SameNumbers(here, wanted) && (string.IsNullOrWhiteSpace(wanted.MeterLabel) || here.MeterLabel == wanted.MeterLabel)) return null;
            var meter = SketchScoreWriter.ResolveMeter(composition, wanted, library);
            return SameNumbers(here, wanted) && meter.Label != wanted.MeterLabel ? null : meter;
        }

        /// <summary>The tempo to write where the Sketch's does not stand at a leaf's first bar; null when it does.</summary>
        private static int? TempoWanting(Composition composition, FormDefinition form, FormTimelineMember? leaf, int bar)
        {
            int wanted = TempoLine.Held(composition, SketchSignatures.TempoAt(form, leaf, composition.Tempo).Value.CrotchetsPerMinute);
            return wanted == TempoOf(composition, bar) ? null : wanted;
        }

        /// <summary>
        /// Writes the leaves asked for. A null <paramref name="ask"/> leaves bars holding music as
        /// they are. <paramref name="includesTempo"/> names other leaves for the tempo than for the
        /// time signature.
        /// </summary>
        internal static bool WriteLeaves(Composition composition, FormDefinition form, Func<FormTimelineMember?, bool> includes, SketchMeterAsk? ask,
            IEnumerable<ZyMeter>? meterLibrary, Func<FormTimelineMember, string>? nameOf, List<string> said, out bool cancelled,
            Func<FormTimelineMember?, bool>? includesTempo = null)
        {
            cancelled = false;
            var library = meterLibrary?.ToList() ?? new List<ZyMeter>();
            nameOf ??= SketchLeaves.NameOf;
            bool wrote = false;

            // 1. Time signatures, in score order. A re-bar or a push moves the bars after it, so the
            // leaves' bars are read again after each write.
            var done = new HashSet<object>(ReferenceEqualityComparer.Instance);
            while (NextTime() is { } run)
            {
                var (first, last, time, meter, owner) = run;
                string name = owner is FormTimelineMember setter ? nameOf(setter) : "The composition";
                bool otherLength = Enumerable.Range(first, last - first + 1).Any(b => !SameNumbers(TimeOf(composition, b), time));
                if (otherLength && MeterRewrite.HoldsMusic(composition, first, last))
                {
                    if (ask == null) continue;
                    var request = ask(new SketchScoreStretch(owner as FormTimelineMember, name, first, last, time, null, null), first, last, meter);
                    if (request == null) { cancelled = true; return false; }
                    var made = MeterRewrite.Make(composition, request);
                    if (made.Changed) { wrote = true; said.Add($"{name}: {made.Summary}"); }
                }
                else if (ChangeBarsWithoutMusic(composition, first, last, meter))
                {
                    wrote = true;
                    said.Add($"{name}: {(first == last ? $"bar {first}" : $"bars {first} to {last}")} set in {time.Numbers}.");
                }
            }

            // 2. Tempos.
            includesTempo ??= includes;
            foreach (var (leaf, first, last) in SketchLeafBars.Spans(composition, form))
            {
                if (!includesTempo(leaf) || TempoWanting(composition, form, leaf, first) is not int tempo) continue;
                if (!TempoLine.Write(composition, first, last, tempo)) continue;
                wrote = true;
                said.Add($"Tempo {SketchTempo.Of(tempo).Name} from bar {first}.");
            }
            return wrote;

            // The next leaf whose time signature does not stand at its first bar, with the bars to
            // write: as far as the next time signature inside the leaf, and on through the leaves
            // after it that want the same one.
            (int First, int Last, SketchTimeSignature Time, ZyMeter Meter, object? Owner)? NextTime()
            {
                var spans = SketchLeafBars.Spans(composition, form);
                for (int i = 0; i < spans.Count; i++)
                {
                    var (leaf, first, _) = spans[i];
                    if (done.Contains(leaf ?? (object)form) || !includes(leaf)) continue;
                    var time = SketchSignatures.TimeAt(form, leaf);
                    if (TimeWanting(composition, first, time.Value, library) is not { } meter) continue;

                    int last = first - 1;
                    for (int k = i; k < spans.Count && spans[k].First == last + 1; k++)
                    {
                        var (next, nextFirst, nextLast) = spans[k];
                        if (k > i && (done.Contains(next ?? (object)form) || !includes(next)
                            || !Same(SketchSignatures.TimeAt(form, next).Value, time.Value)
                            || TimeWanting(composition, nextFirst, time.Value, library) == null)) break;
                        done.Add(next ?? (object)form);
                        var here = TimeOf(composition, nextFirst);
                        last = nextFirst;
                        while (last < nextLast && Same(TimeOf(composition, last + 1), here)) last++;
                        if (last < nextLast) break;
                    }
                    return (first, last, time.Value, meter, time.Owner);
                }
                return null;
            }
        }

        /// <summary>
        /// The meter of bars with no music in them changed; a voice's bar that held only unwritten
        /// time holds only that afterwards, the length of the bar.
        /// </summary>
        private static bool ChangeBarsWithoutMusic(Composition composition, int first, int last, ZyMeter meter)
        {
            var unwritten = new List<(Measure Measure, ChannelBar Bar)>();
            for (int b = first; b <= last; b++)
                foreach (var bar in composition.Measures[b - 1].ChannelBars)
                    if (bar is ChannelBar_Voice && bar.EventCount > 0 && bar.Events.All(e => e is ZyArtifact))
                        unwritten.Add((composition.Measures[b - 1], bar));
            if (composition.ChangeMeter(first, last, meter) == null) return false;
            foreach (var (measure, bar) in unwritten)
            {
                foreach (var e in bar.Events.ToList()) bar.RemoveEvent(e);
                ChannelBarFactory.FillEmptyBarWithArtifact(bar, measure.StartTime, measure.Duration, composition);
            }
            return true;
        }
    }
}
