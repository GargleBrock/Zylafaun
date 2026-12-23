using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Sketch;
using Zylafaun.Models.Symbols;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The attribute stage of a pass of the blackboard (D534): fills a fresh
    /// <see cref="SharedAttributeStore"/> from a composition before the pass, and writes to the
    /// Inspector afterward what became of each attribute.
    /// <para>
    /// Published: the attributes of each idiom, over the stretches and for the voices the Sketch
    /// assigns it (D599), the composition's own, and those
    /// placed in the Sketch, each with the span of the division or section it was put on (an
    /// attribute applies to the whole of it, D461; its bars are those of its leaves, D544). A
    /// key signature set in the Sketch is published as a Mode attribute over the same span,
    /// since the mode is given there (D476 first amendment); no process reads the Sketch for it.
    /// </para>
    /// <para>
    /// The score's own key-signature events too (D589 first amendment), nearest the surface of
    /// all: wherever the voices (the pitched staves, each under its own marker, else the
    /// root's) agree, one Mode attribute "of the score at measure N" over the stretch to the
    /// next change; where they disagree, one for each voice over that stretch, so that the
    /// reader sees the disagreement. A piece with no voice gives the root's marker alone. A
    /// tonal key and the atonal marker name no mode to the agent and are passed over.
    /// </para>
    /// </summary>
    public static class CompositionAttributePass
    {
        /// <summary>
        /// The store for a pass over <paramref name="composition"/>, with one Inspector line
        /// naming what was published. Null, and no line, when there is no composition or it
        /// holds no attribute.
        /// </summary>
        public static SharedAttributeStore? PublishFrom(Composition? composition)
        {
            var store = Fill(composition, out var withoutBars);
            if (withoutBars.Count > 0)
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Not published, since it holds no bar of the score: {string.Join(", ", withoutBars)}.");
            foreach (var refusal in store.Refusals) TraceLogger.LogInspectorEvent("Attributes", refusal);
            if (store.All.Count == 0) return null;

            TraceLogger.LogInspectorEvent("Attributes",
                $"{store.All.Count} attribute(s) on the blackboard: "
                + string.Join("; ", store.All.Select(e => e.InWords)) + ".");
            return store;
        }

        /// <summary>
        /// The same store, with nothing written to the Inspector.
        /// <paramref name="withoutBars"/> names the members of the sketch that carry attributes
        /// and hold no bar, and the idioms that stand in no bar: theirs are not published,
        /// having no span.
        /// </summary>
        public static SharedAttributeStore Fill(Composition? composition, out IReadOnlyList<string> withoutBars)
        {
            var store = new SharedAttributeStore();
            var missing = new List<string>();
            withoutBars = missing;
            if (composition is null) return store;

            // The attributes of each style's idiom, over the stretches and for the voices standing in
            // it (D599), the dominant one first: the greatest weight, the earliest installed on a tie.
            foreach (var stretch in ScoreStyles.Stretches(composition)
                .OrderByDescending(s => s.Style.Weight).ThenBy(s => s.Style.CreatedAt))
            {
                var place = PlaceOf(composition, stretch);
                foreach (var attribute in stretch.Style.Attributes)
                    store.Publish(attribute, SymbolSource.User, place, stretch.Span, channels: stretch.Channels);
            }
            foreach (var idiom in composition.Idioms.Assigned)
                if (idiom.Attributes.Any() && !store.All.Any(e => e.Place.Id == $"idiom:{idiom.Id}" || e.Place.Id.StartsWith($"idiom:{idiom.Id}:", System.StringComparison.Ordinal)))
                    missing.Add("the style " + ScoreStyles.NameOf(idiom, composition.Idioms));

            var form = composition.SketchForm;
            if (form?.KeySignature is { } wholeKey)
                store.Publish(ModeAttributeOf(wholeKey), SymbolSource.User, isKeySignature: true);
            foreach (var attribute in composition.Attributes) store.Publish(attribute, SymbolSource.User);
            if (form is not null)
            {
                foreach (var attribute in form.TimelineAttributes) store.Publish(attribute, SymbolSource.User);

                var leafSpans = new Dictionary<FormTimelineMember, ChrononSpan>(ReferenceEqualityComparer.Instance);
                foreach (var (leaf, first, last) in SketchLeafBars.Spans(composition, form))
                {
                    if (leaf is null) continue;
                    ulong start = composition.Measures[first - 1].StartTime;
                    leafSpans[leaf] = new ChrononSpan(start, composition.Measures[last - 1].EndTime - start);
                }
                foreach (var member in form.Members)
                    FillMember(store, member, AttributePlace.CompositionLevel + 1, leafSpans, missing);
            }
            FillFromScore(store, composition);
            return store;
        }

        /// <summary>A style as the place its idiom's attributes were put on, in words: where it does not
        /// stand over the whole piece for every voice, its measures and its voices are named.</summary>
        private static AttributePlace PlaceOf(Composition composition, StyleStretch stretch)
        {
            string id = $"idiom:{stretch.Style.Id}";
            string name = "the style " + ScoreStyles.NameOf(stretch.Style, composition.Idioms);
            if (stretch.Span is { } span)
            {
                id += $":{span.Start}";
                name += stretch.FirstMeasure == stretch.LastMeasure
                    ? $" at measure {stretch.FirstMeasure}"
                    : $" at measures {stretch.FirstMeasure} to {stretch.LastMeasure}";
            }
            if (stretch.Channels is { } channels)
            {
                id += ":" + string.Join(",", channels);
                name += " in " + string.Join(", ", channels.Select(ch =>
                    composition.ChannelMetadata.TryGetValue(ch, out var voice) ? voice.Name : $"channel {ch}"));
            }
            return new AttributePlace(id, name, AttributePlace.IdiomLevel);
        }

        /// <summary>
        /// The score's own authored key-signature events as Mode attributes (D589 first
        /// amendment). The score is cut wherever a marker stands on the root or on a voice; over
        /// each piece, each voice's key is its own marker in force, else the root's (D142).
        /// Voices agreeing give one entry, "the score at measure N", joined with the piece before
        /// it when the key is the same; voices disagreeing give one entry each, "voice 'Cantus'
        /// at measure N". Before the first marker, nothing: the Sketch governs there. The atonal
        /// marker names no mode and is passed over.
        /// </summary>
        private static void FillFromScore(SharedAttributeStore store, Composition composition)
        {
            var measures = composition.Measures;
            if (measures.Count == 0) return;
            var voices = Notation.BarSignatureEditor.PitchedStaves(composition);
            var root = composition.GetFoundationChannel();

            var cuts = new SortedSet<ulong>();
            foreach (int ch in voices) AddMarkerTimes(measures, ch, cuts);
            if (root is not null) AddMarkerTimes(measures, root.ChannelIndex, cuts);
            if (cuts.Count == 0) return;

            ulong end = measures[^1].EndTime;
            var times = cuts.Where(t => t < end).ToList();
            (ZyKeySignature Marker, ulong Start, ulong End)? agreed = null;
            for (int i = 0; i < times.Count; i++)
            {
                ulong start = times[i];
                ulong stop = i + 1 < times.Count ? times[i + 1] : end;

                var inForce = new List<(int Channel, ZyKeySignature Marker)>();
                foreach (int ch in voices)
                    if ((composition.ChannelKeySignatureAt(ch, start) ?? composition.RootKeySignatureAt(start)) is { } k)
                        inForce.Add((ch, k));
                if (voices.Count == 0 && composition.RootKeySignatureAt(start) is { } rootKey)
                    inForce.Add((root!.ChannelIndex, rootKey));

                var distinct = inForce.Select(f => f.Marker.Signature).Distinct().ToList();
                if (distinct.Count == 1)
                {
                    if (agreed is { } a && Equals(a.Marker.Signature, distinct[0]) && a.End == start)
                        agreed = (a.Marker, a.Start, stop);
                    else
                    {
                        PublishAgreed(store, composition, agreed);
                        agreed = (inForce[0].Marker, start, stop);
                    }
                    continue;
                }

                PublishAgreed(store, composition, agreed);
                agreed = null;
                foreach (var (ch, marker) in inForce)
                {
                    if (ModeAttributeOf(marker.Signature) is not { } attribute) continue;
                    string voice = composition.ChannelMetadata.TryGetValue(ch, out var meta) ? meta.Name : $"channel {ch}";
                    var place = new AttributePlace($"score:{start}:{ch}",
                        $"voice '{voice}' at measure {MeasureNumberAt(measures, start)}", AttributePlace.ScoreLevel);
                    store.Publish(attribute, SymbolSource.User, place, new ChrononSpan(start, stop - start), isKeySignature: true);
                }
            }
            PublishAgreed(store, composition, agreed);
        }

        private static void PublishAgreed(SharedAttributeStore store, Composition composition,
            (ZyKeySignature Marker, ulong Start, ulong End)? agreed)
        {
            if (agreed is not { } a || ModeAttributeOf(a.Marker.Signature) is not { } attribute) return;
            var place = new AttributePlace($"score:{a.Start}",
                $"the score at measure {MeasureNumberAt(composition.Measures, a.Start)}", AttributePlace.ScoreLevel);
            store.Publish(attribute, SymbolSource.User, place, new ChrononSpan(a.Start, a.End - a.Start), isKeySignature: true);
        }

        private static void AddMarkerTimes(IReadOnlyList<Measure> measures, int channel, SortedSet<ulong> times)
        {
            foreach (var measure in measures)
            {
                if (measure.GetChannelBar(channel) is not { } bar) continue;
                foreach (var e in bar.Events)
                    if (e is ZyKeySignature { Origin: ChronOrigin.Authored } k) times.Add(k.AbsoluteStartTime);
            }
        }

        private static int MeasureNumberAt(IReadOnlyList<Measure> measures, ulong chronon)
        {
            for (int i = measures.Count - 1; i >= 0; i--)
                if (measures[i].StartTime <= chronon) return measures[i].MeasureNumber;
            return 1;
        }

        private static void FillMember(SharedAttributeStore store, FormTimelineMember member, int level,
            IReadOnlyDictionary<FormTimelineMember, ChrononSpan> leafSpans, List<string> missing)
        {
            if (member.KeySignature is not null || member.TimelineAttributes.Count > 0)
            {
                var place = new AttributePlace(member.Id, NameOf(member), level);
                if (SpanOf(member, leafSpans) is { } span)
                {
                    if (member.KeySignature is { } key)
                        store.Publish(ModeAttributeOf(key), SymbolSource.User, place, span, isKeySignature: true);
                    foreach (var attribute in member.TimelineAttributes)
                        store.Publish(attribute, SymbolSource.User, place, span);
                }
                else missing.Add(place.Name);
            }
            if (SketchFormOperations.ChildrenOf(member) is { } inside)
                foreach (var child in inside)
                    FillMember(store, child, level + 1, leafSpans, missing);
        }

        /// <summary>From the first bar of the member's first leaf to the last bar of its last; null when it holds none.</summary>
        private static ChrononSpan? SpanOf(FormTimelineMember member,
            IReadOnlyDictionary<FormTimelineMember, ChrononSpan> leafSpans)
        {
            if (SketchFormOperations.ChildrenOf(member) is not { Count: > 0 } inside)
                return leafSpans.TryGetValue(member, out var own) ? own : null;
            var spans = inside.Select(child => SpanOf(child, leafSpans)).OfType<ChrononSpan>().ToList();
            if (spans.Count == 0) return null;
            ulong start = spans.Min(s => s.Start);
            return new ChrononSpan(start, spans.Max(s => s.Start + s.Duration) - start);
        }

        private static string NameOf(FormTimelineMember member) => member switch
        {
            FormDivision { Label.Length: > 0 } d => $"division '{d.Label}'",
            FormSection { Label.Length: > 0 } s => $"section '{s.Label}'",
            FormDivision => "an unnamed division",
            _ => "an unnamed section",
        };

        /// <summary>
        /// A key signature of the Sketch as a Mode attribute: the symbol Mode carrying the mode's
        /// full name (Hypodorian), and its tonic by note name in a Tonic atom, so that F sharp
        /// and G flat stay apart.
        /// </summary>
        private static ZyAttribute ModeAttributeOf(SketchKeySignature key)
        {
            var attribute = new ZyAttribute
            {
                Name = key.Name,
                PrimarySymbol = ZySymbol.Mode,
                AttributeType = AttributeType.Idiomatic,
                ValueType = "Symbol",
                Value = key.ModeName,
            };
            attribute.Atoms.Add(new Atom { Symbol = ZySymbol.Tonic, ValueType = "String", Value = key.Key.TonicName });
            return attribute;
        }

        /// <summary>
        /// A key-signature marker of the score as the same Mode attribute; null for the atonal
        /// marker, which names no mode, and for a tonal key (C major, A minor), which to the
        /// agent is the notation of the accidentals in force, not an order to write in a mode:
        /// the Sketch or the idiom governs there, and the agent sets its mode letter at the
        /// span's start as before (D484 seventh amendment).
        /// </summary>
        private static ZyAttribute? ModeAttributeOf(IdiomSignature signature)
        {
            if (signature is TonalKeySignature || signature.ImpliedKey is not { } key) return null;
            bool plagal = signature is LetteredModeSignature { Ambitus: ModeAmbitus.Plagal };
            return ModeAttributeOf(SketchKeySignature.From(key, plagal));
        }

        /// <summary>
        /// Writes the pass's account to the Inspector: one line for each attribute used or
        /// declined, with its users and the reason of each decline, and one line naming those
        /// no process recognized. Returns the report; null for no store.
        /// </summary>
        public static StorePassReport? Report(SharedAttributeStore? store)
        {
            if (store is null) return null;

            var report = store.EndOfPassReport();
            foreach (var account in report.Accounts.Where(a => a.IsUsed || a.Declines.Count > 0))
            {
                var parts = new List<string>();
                if (account.IsUsed) parts.Add("used by " + string.Join(", ", account.Users));
                parts.AddRange(account.Declines.Select(d => $"declined by {d.Process}: {d.Reason}"));
                TraceLogger.LogInspectorEvent("Attributes", $"{account.Entry.InWords}: {string.Join("; ", parts)}.");
            }
            var unrecognized = report.Unused.Where(a => a.Declines.Count == 0).ToList();
            if (unrecognized.Count > 0)
                TraceLogger.LogInspectorEvent("Attributes",
                    $"Unused, no process recognizes {(unrecognized.Count == 1 ? "it" : "them")}: "
                    + string.Join("; ", unrecognized.Select(a => a.Entry.InWords)) + ".");
            return report;
        }
    }
}
