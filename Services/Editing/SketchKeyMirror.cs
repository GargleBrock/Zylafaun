using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The key a block of the Sketch shows (D487 fourth amendment): its name, and whether it
    /// <see cref="Begins"/> at the block's first bar (drawn gold) or was in force already in the
    /// bar before (drawn white). The piece's first bar always begins its key.
    /// </summary>
    public readonly record struct SketchKeyShown(string Name, bool Begins);

    /// <summary>
    /// What every block of a sketch shows for its key, <see cref="SketchKeyMirror.KeysShown"/>:
    /// the composition's own block and each member at every level. A member left out shows no
    /// key: its voices do not agree on one at its first bar, or stand there in none (atonal).
    /// </summary>
    public sealed record SketchKeysShown(SketchKeyShown? Composition, IReadOnlyDictionary<FormTimelineMember, SketchKeyShown> Members)
    {
        /// <summary>True when every block would be drawn with the same key in the same color.</summary>
        public bool SameAs(SketchKeysShown? other) =>
            other != null && Composition == other.Composition && Members.Count == other.Members.Count
            && Members.All(m => other.Members.TryGetValue(m.Key, out var shown) && shown == m.Value);
    }

    /// <summary>
    /// The Sketch's key signatures and the score's key-signature events are one truth (D589
    /// second amendment, his words 2026-12-17: "The sketch is not a blueprint ... the sketch
    /// must adjust itself to fit" the score). The score's events are that truth; a member's
    /// key signature in the Sketch is a view of the key its voices stand in at the member's
    /// first bar, and an editor of it.
    /// <para>
    /// <see cref="FromScore"/>: score to Sketch, after any key-signature edit in the score. A
    /// member whose key at its first bar is the one it would follow anyway sets none of its own,
    /// unless it already set that very key. Voices that disagree at a member's first bar, or no
    /// key there, leave the member following; a key change inside a member, not at a member's
    /// first bar, stays in the score alone and is said. The composition's key is the key at bar 1,
    /// the first section's with it; any other level keeps what it has while the first section
    /// inside it sets its own (D589 fourth amendment), so the sections after that one follow the
    /// level and not the section.
    /// <see cref="ToScore"/>: Sketch to score, after a key is set or dropped in the Sketch: the
    /// key in force at each stretch's first bar is written on every pitched staff, as Create
    /// Score writes it, and a key taken away leaves the score. <see cref="Reconcile"/>, at a composition's install: a key the Sketch
    /// holds and the score lacks is written first, then the Sketch is read from the score.
    /// </para>
    /// </summary>
    public static class SketchKeyMirror
    {
        /// <summary>
        /// Reads every member's key from the score. True when a member's (or the composition's)
        /// key signature changed; <paramref name="said"/> names what the Sketch cannot show.
        /// </summary>
        public static bool FromScore(Composition composition, out IReadOnlyList<string> said)
        {
            var lines = new List<string>();
            said = lines;
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0) return false;

            var firstBars = FirstBars(composition, form);
            bool changed = false;

            // The composition: the key at bar 1.
            var atStart = AgreedKey(composition, composition.Measures[0].StartTime, 1, lines);
            var wantedForm = atStart is null ? null
                : form.KeySignature is { } own && Same(own, atStart) ? own
                : Same(atStart, SketchSignatures.DefaultKey) ? null
                : atStart;
            if (!Same(form.KeySignature, wantedForm)) { form.KeySignature = wantedForm; changed = true; }

            foreach (var member in form.Members)
                changed |= ReadMember(composition, form, member, firstBars, lines);

            // Key changes the Sketch has no member for.
            var memberStarts = firstBars.Values.Select(b => composition.Measures[b - 1].StartTime).ToHashSet();
            memberStarts.Add(composition.Measures[0].StartTime);
            foreach (ulong t in MarkerTimes(composition).Where(t => !memberStarts.Contains(t)))
            {
                var bar = composition.Measures.LastOrDefault(m => m.StartTime <= t);
                if (bar is null) continue;
                var leaf = SketchLeafBars.LeafOf(composition, bar);
                lines.Add($"The score changes key at measure {bar.MeasureNumber}"
                    + (leaf is null ? "" : $", inside {NameOf(leaf)}, which the Sketch shows by its first key") + ".");
            }
            return changed;
        }

        private static bool ReadMember(Composition composition, FormDefinition form, FormTimelineMember member,
            IReadOnlyDictionary<FormTimelineMember, int> firstBars, List<string> lines)
        {
            bool changed = false;
            var inside = SketchFormOperations.ChildrenOf(member);
            if (firstBars.TryGetValue(member, out int first) && (first == 1 || !SetAtTheStart(inside)))
            {
                var agreed = AgreedKey(composition, composition.Measures[first - 1].StartTime, first, lines);
                var inherited = SketchSignatures.InheritedKey(form, member).Value;
                var wanted = agreed is null ? null
                    : member.KeySignature is { } own && Same(own, agreed) ? own
                    : Same(agreed, inherited) ? null
                    : agreed;
                if (!Same(member.KeySignature, wanted)) { member.KeySignature = wanted; changed = true; }
            }
            if (inside is not null)
                foreach (var child in inside)
                    changed |= ReadMember(composition, form, child, firstBars, lines);
            return changed;

            // True when, of the levels starting where these members start, one sets its own key.
            bool SetAtTheStart(IReadOnlyList<FormTimelineMember>? members)
            {
                while (members?.FirstOrDefault(firstBars.ContainsKey) is { } start)
                {
                    if (start.KeySignature is not null) return true;
                    members = SketchFormOperations.ChildrenOf(start);
                }
                return false;
            }
        }

        /// <summary>
        /// Writes the Sketch's keys into the score after a key was set, taken away, undone or
        /// redone in the Sketch: on every pitched staff, the key in force at each stretch's first
        /// bar where it is not already in force, and at every other leaf whose voices stand in
        /// another key at its first bar than the Sketch says. The Sketch was read from the score
        /// before the edit, so such a leaf is the edit's: it follows a level it did not follow
        /// before (his report 2026-12-20: keys taken away from two sections, one after the other,
        /// left the second one's in the score). A key signature that thereby no longer changes the
        /// key is taken out of the score. Returns the number of changes made; the composition is
        /// told its markers changed when there was any.
        /// </summary>
        public static int ToScore(Composition composition) => Write(composition, afterEdit: true);

        /// <summary>
        /// After sections were added, moved or taken away in the Sketch and the bars with them, and
        /// before the Sketch is read from the score again: a section that now comes after one in
        /// another key goes on in the key the Sketch says it stands in (D589 fourth amendment, his
        /// words 2026-12-26: a different key "holds for that entire section, but not for the
        /// following sections. They continue to hold the key of the first section unless overridden
        /// by the system or the user"). Only the sections whose voices would now stand in one other
        /// key are written; where the voices do not agree on a key, theirs stand.
        /// </summary>
        public static int KeepKeysAfterBarsMoved(Composition composition) => Write(composition, afterEdit: true, onlyWhereTheyDiffer: true);

        /// <param name="afterEdit">False at a composition's install, when a key the score holds and
        /// the Sketch lacks is the score's own, not yet read, and stands.</param>
        /// <param name="onlyWhereTheyDiffer">True when no key was set, only bars moved.</param>
        private static int Write(Composition composition, bool afterEdit, bool onlyWhereTheyDiffer = false)
        {
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0) return 0;
            var keys = new SortedDictionary<int, SketchKeySignature>();
            if (!onlyWhereTheyDiffer)
                foreach (var stretch in SketchScoreWriter.Plan(composition, form, composition.Tempo).Stretches)
                    if (stretch.Key is { } key && stretch.First >= 1 && stretch.First <= composition.Measures.Count)
                        keys[stretch.First] = key;

            var leaves = afterEdit ? LeafStarts(composition, form) : new SortedDictionary<int, FormTimelineMember?>();
            var changes = KeyChangesAt(composition, form, leaves);

            int written = 0;
            foreach (int bar in keys.Keys.Union(leaves.Keys).OrderBy(b => b))
            {
                var measure = composition.Measures[bar - 1];
                if (!keys.TryGetValue(bar, out var key))
                {
                    key = SketchSignatures.KeyAt(form, leaves[bar]).Value;
                    var here = SignaturesInForce(composition, measure.StartTime);
                    if (here.Count != 1 || SketchKeyOf(here[0]) is not { } standing || Same(standing, key)) continue;
                }
                written += SketchScoreWriter.WriteKey(composition, measure, key, out _);
            }

            foreach (var (bar, marker, channel) in changes)
            {
                ulong at = marker.AbsoluteStartTime;
                if (!Equals(marker.Signature, KeySpans.KeyAt(composition, channel, at - 1))) continue;
                bar.RemoveEvent(marker);
                // The master channel's key at this very point would stand in its place: it stays.
                if (Equals(marker.Signature, KeySpans.KeyAt(composition, channel, at))) written++;
                else bar.AddEvent(marker);
            }

            if (written > 0) composition.NoteMarkersChanged();
            return written;
        }

        /// <summary>
        /// The bar each leaf of the sketch begins at, its first; the undivided composition (null)
        /// at bar 1. These are the bars the Sketch's keys are read at.
        /// </summary>
        private static SortedDictionary<int, FormTimelineMember?> LeafStarts(Composition composition, FormDefinition form)
        {
            var starts = new SortedDictionary<int, FormTimelineMember?>();
            var seen = new HashSet<FormTimelineMember>(ReferenceEqualityComparer.Instance);
            foreach (var (leaf, first, _) in SketchLeafBars.Spans(composition, form))
                if (leaf is null ? first == 1 : seen.Add(leaf)) starts[first] = leaf;
            return starts;
        }

        /// <summary>
        /// The voices' own key signatures at the leaves' first bars that change the key there, bar 1
        /// left out, and those where a member setting its own key begins: the ones to take out of
        /// the score should they, after the write, only repeat the key before them.
        /// </summary>
        private static List<(ChannelBar Bar, ZyKeySignature Marker, int Channel)> KeyChangesAt(Composition composition,
            FormDefinition form, IReadOnlyDictionary<int, FormTimelineMember?> leaves)
        {
            var changes = new List<(ChannelBar Bar, ZyKeySignature Marker, int Channel)>();
            if (leaves.Count == 0) return changes;
            var firstBars = FirstBars(composition, form);
            foreach (var (first, leaf) in leaves)
            {
                if (first == 1) continue;
                if (SketchSignatures.KeyAt(form, leaf).Owner is FormTimelineMember setter
                    && firstBars.TryGetValue(setter, out int begins) && begins == first) continue;
                ulong at = composition.Measures[first - 1].StartTime;
                foreach (int channel in Notation.BarSignatureEditor.PitchedStaves(composition))
                {
                    if (composition.Measures[first - 1].GetChannelBar(channel) is not { } bar) continue;
                    var marker = bar.Events.OfType<ZyKeySignature>()
                        .FirstOrDefault(k => k.StartTime == 0 && k.Origin == ChronOrigin.Authored);
                    if (marker != null && !Equals(marker.Signature, KeySpans.KeyAt(composition, channel, at - 1)))
                        changes.Add((bar, marker, channel));
                }
            }
            return changes;
        }

        /// <summary>At a composition's install: what the Sketch holds and the score lacks goes
        /// into the score, then the Sketch is read from the score.</summary>
        public static (int Written, bool SketchChanged, IReadOnlyList<string> Said) Reconcile(Composition composition)
        {
            int written = Write(composition, afterEdit: false);
            bool changed = FromScore(composition, out var said);
            return (written, changed, said);
        }

        // ------------------------------------------------------------------ what the blocks show

        /// <summary>
        /// The key every block of the sketch shows, and whether it begins there (D487 fourth
        /// amendment, his words 2026-12-19: "In the first bar, show the key in gold; when the keys
        /// carry over from the previous section, just show those in white ... and show ones where
        /// there's a change in gold"). The name is the key in force at the member in the Sketch.
        /// Whether it begins there is read from the score: the key in force just before the
        /// member's first bar, so a key changed in the middle of the section before counts. A
        /// member holding no bar yet, or a score with no key signature there, is compared with the
        /// leaf before it in the Sketch.
        /// </summary>
        public static SketchKeysShown KeysShown(Composition? composition, FormDefinition form)
        {
            var shown = new Dictionary<FormTimelineMember, SketchKeyShown>(ReferenceEqualityComparer.Instance);
            bool hasBars = composition is { Measures.Count: > 0 };
            var firstBars = hasBars ? FirstBars(composition!, form) : new Dictionary<FormTimelineMember, int>();

            FormTimelineMember? leafBefore = null;
            foreach (var member in form.Members) Show(member);
            SketchKeyShown? whole = hasBars && NoOneKey(SignaturesInForce(composition!, composition!.Measures[0].StartTime))
                ? null
                : new SketchKeyShown(SketchSignatures.KeyAt(form, null).Value.Name, Begins: true);
            return new SketchKeysShown(whole, shown);

            void Show(FormTimelineMember member)
            {
                var key = SketchSignatures.KeyAt(form, member).Value;
                if (firstBars.TryGetValue(member, out int first))
                {
                    ulong start = composition!.Measures[first - 1].StartTime;
                    var here = SignaturesInForce(composition, start);
                    // Where the first section inside sets its own, the block shows the key its first bar stands in.
                    if (here.Count == 1 && SketchKeyOf(here[0]) is { } standing) key = standing;
                    if (!NoOneKey(here))
                        shown[member] = new(key.Name, first == 1 || BeginsAt(key, here, SignaturesInForce(composition, start - 1)));
                }
                else
                    shown[member] = new(key.Name, DiffersFromLeafBefore(key));

                if (SketchFormOperations.ChildrenOf(member) is { Count: > 0 } inside)
                    foreach (var child in inside) Show(child);
                else
                    leafBefore = member;
            }

            bool BeginsAt(SketchKeySignature key, IReadOnlyList<IdiomSignature> here, IReadOnlyList<IdiomSignature> before)
            {
                if (NoOneKey(before)) return true;
                if (before.Count == 0) return here.Count > 0 || DiffersFromLeafBefore(key);
                return !Same(SketchKeyOf(before[0]), key);
            }

            bool DiffersFromLeafBefore(SketchKeySignature key) =>
                leafBefore is null || !Same(SketchSignatures.KeyAt(form, leafBefore).Value, key);
        }

        /// <summary>True when the voices stand in more than one key, or in an atonal signature.</summary>
        private static bool NoOneKey(IReadOnlyList<IdiomSignature> inForce) =>
            inForce.Count > 1 || (inForce.Count == 1 && SketchKeyOf(inForce[0]) is null);

        // ------------------------------------------------------------------ reading the score

        /// <summary>
        /// The different key signatures the voices stand in at <paramref name="at"/>: each pitched
        /// staff under its own marker in force, else the root's; with no pitched staff, the root's.
        /// Empty when none governs.
        /// </summary>
        private static List<IdiomSignature> SignaturesInForce(Composition composition, ulong at)
        {
            var voices = Notation.BarSignatureEditor.PitchedStaves(composition);
            var inForce = new List<IdiomSignature>();
            foreach (int ch in voices)
                if ((composition.ChannelKeySignatureAt(ch, at) ?? composition.RootKeySignatureAt(at)) is { } k)
                    inForce.Add(k.Signature);
            if (voices.Count == 0 && composition.RootKeySignatureAt(at) is { } rootKey) inForce.Add(rootKey.Signature);
            return inForce.Distinct().ToList();
        }

        /// <summary>
        /// The one key the voices stand in at <paramref name="at"/>
        /// (<see cref="SignaturesInForce"/>). Null when none governs, when the marker is atonal, or
        /// when the voices disagree (said).
        /// </summary>
        private static SketchKeySignature? AgreedKey(Composition composition, ulong at, int measureNumber, List<string> lines)
        {
            var distinct = SignaturesInForce(composition, at);
            if (distinct.Count == 0) return null;
            if (distinct.Count > 1)
            {
                lines.Add($"At measure {measureNumber} the voices do not agree on the key "
                    + $"({string.Join("; ", distinct.Select(s => s.LaneName))}); the Sketch shows none there.");
                return null;
            }
            return SketchKeyOf(distinct[0]);
        }

        /// <summary>A marker's signature as the Sketch holds a key; null for the atonal marker.</summary>
        public static SketchKeySignature? SketchKeyOf(IdiomSignature signature)
        {
            if (signature.ImpliedKey is not { } key) return null;
            return SketchKeySignature.From(key, signature is LetteredModeSignature { Ambitus: ModeAmbitus.Plagal });
        }

        /// <summary>
        /// The key a Mode attribute names (D592: the sememe Mode, the mode's name as its value or
        /// in its Mode atom, the tonic in a Tonic atom as a note name or a MIDI number, else the
        /// mode's untransposed final). Null when the attribute names no mode the key list knows.
        /// </summary>
        public static SketchKeySignature? KeyOf(ZyAttribute attribute)
        {
            if (attribute.PrimarySymbol != ZySymbol.Mode) return null;
            string? name = attribute.CarriesValue && !string.IsNullOrWhiteSpace(attribute.Value) ? attribute.Value.Trim()
                : attribute.Atoms.FirstOrDefault(a => a.Symbol == ZySymbol.Mode && !string.IsNullOrWhiteSpace(a.Value))?.Value?.Trim();
            if (name is null) return null;
            var mode = SketchSignatures.KeyModes.FirstOrDefault(m => string.Equals(m.Display, name, StringComparison.OrdinalIgnoreCase));
            if (mode.Display is null) return null;

            string? tonic = attribute.Atoms.FirstOrDefault(a => a.Symbol == ZySymbol.Tonic && !string.IsNullOrWhiteSpace(a.Value))?.Value?.Trim();
            if (tonic is not null && "CDEFGAB".IndexOf(char.ToUpperInvariant(tonic[0])) is var letter && letter >= 0)
            {
                int? alteration = tonic[1..] switch { "" => 0, "♭" or "b" => -1, "♯" or "#" => 1, _ => null };
                if (alteration is int alt)
                    return SketchKeySignature.From(new KeySignature(letter, alt, mode.Mode), mode.Plagal);
            }
            if (tonic is not null && int.TryParse(tonic, out int midi))
                return SketchKeySignature.From(new KeySignature(((midi % 12) + 12) % 12, mode.Mode), mode.Plagal);
            int final = mode.Mode switch
            {
                "Dorian" => 1, "Phrygian" => 2, "Lydian" => 3, "Mixolydian" => 4, "Aeolian" => 5, "Locrian" => 6,
                "Minor" => 5, _ => 0,
            };
            return SketchKeySignature.From(new KeySignature(final, 0, mode.Mode), mode.Plagal);
        }

        /// <summary>True when both are null, or both name the same tonic, mode and ambitus.</summary>
        public static bool Same(SketchKeySignature? a, SketchKeySignature? b)
        {
            if (a is null || b is null) return a is null && b is null;
            return a.TonicLetter == b.TonicLetter && a.TonicAlteration == b.TonicAlteration
                && string.Equals(a.ModeName, b.ModeName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Each member holding bars, with the number of its first bar.</summary>
        internal static Dictionary<FormTimelineMember, int> FirstBars(Composition composition, FormDefinition form)
        {
            var leafFirst = new Dictionary<FormTimelineMember, int>(ReferenceEqualityComparer.Instance);
            foreach (var (leaf, first, _) in SketchLeafBars.Spans(composition, form))
                if (leaf is not null && !leafFirst.ContainsKey(leaf)) leafFirst[leaf] = first;

            var result = new Dictionary<FormTimelineMember, int>(ReferenceEqualityComparer.Instance);
            foreach (var member in form.Members) Collect(member, leafFirst, result);
            return result;
        }

        private static int? Collect(FormTimelineMember member, IReadOnlyDictionary<FormTimelineMember, int> leafFirst,
            Dictionary<FormTimelineMember, int> result)
        {
            int? first;
            if (SketchFormOperations.ChildrenOf(member) is { Count: > 0 } inside)
            {
                var firsts = inside.Select(c => Collect(c, leafFirst, result)).Where(f => f.HasValue).Select(f => f!.Value).ToList();
                first = firsts.Count > 0 ? firsts.Min() : null;
            }
            else
                first = leafFirst.TryGetValue(member, out int own) ? own : null;
            if (first is int f) result[member] = f;
            return first;
        }

        private static IEnumerable<ulong> MarkerTimes(Composition composition)
        {
            var channels = Notation.BarSignatureEditor.PitchedStaves(composition).ToList();
            if (composition.GetFoundationChannel() is { } root) channels.Add(root.ChannelIndex);
            var times = new SortedSet<ulong>();
            foreach (var measure in composition.Measures)
                foreach (int ch in channels)
                    if (measure.GetChannelBar(ch) is { } bar)
                        foreach (var e in bar.Events)
                            if (e is ZyKeySignature { Origin: ChronOrigin.Authored } k) times.Add(k.AbsoluteStartTime);
            return times;
        }

        internal static string NameOf(FormTimelineMember member) => member switch
        {
            FormDivision { Label.Length: > 0 } d => $"division '{d.Label}'",
            FormSection { Label.Length: > 0 } s => $"section '{s.Label}'",
            FormDivision => "an unnamed division",
            _ => "an unnamed section",
        };
    }
}
