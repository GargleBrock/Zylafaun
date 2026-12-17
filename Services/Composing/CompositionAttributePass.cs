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
    /// Published: the attributes of each assigned idiom, the composition's own, and those
    /// placed in the Sketch, each with the span of the division or section it was put on (an
    /// attribute applies to the whole of it, D461; its bars are those of its leaves, D544). A
    /// key signature set in the Sketch is published as a Mode attribute over the same span,
    /// since the mode is given there (D476 first amendment); no process reads the Sketch for it.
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
            if (store.All.Count == 0) return null;

            TraceLogger.LogInspectorEvent("Attributes",
                $"{store.All.Count} attribute(s) on the blackboard: "
                + string.Join("; ", store.All.Select(e => e.InWords)) + ".");
            return store;
        }

        /// <summary>
        /// The same store, with nothing written to the Inspector.
        /// <paramref name="withoutBars"/> names the members of the sketch that carry attributes
        /// and hold no bar: theirs are not published, having no span.
        /// </summary>
        public static SharedAttributeStore Fill(Composition? composition, out IReadOnlyList<string> withoutBars)
        {
            var store = new SharedAttributeStore();
            var missing = new List<string>();
            withoutBars = missing;
            if (composition is null) return store;

            // The idioms, the dominant one first: the greatest weight, the earliest installed on a tie.
            foreach (var idiom in composition.Idioms.Assigned.OrderByDescending(r => r.Weight).ThenBy(r => r.CreatedAt))
            {
                var place = new AttributePlace($"idiom:{idiom.Id}", $"the idiom '{idiom.Name}' ({idiom.IdLetter})",
                    AttributePlace.IdiomLevel);
                foreach (var attribute in idiom.Attributes) store.Publish(attribute, SymbolSource.User, place);
            }

            var form = composition.SketchForm;
            if (form?.KeySignature is { } wholeKey)
                store.Publish(ModeAttributeOf(wholeKey), SymbolSource.User, isKeySignature: true);
            foreach (var attribute in composition.Attributes) store.Publish(attribute, SymbolSource.User);
            if (form is null) return store;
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
            return store;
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
