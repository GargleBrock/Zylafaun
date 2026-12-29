using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// A key signature about to be set where a Mode attribute that names another mode already
    /// stands (D592 second amendment, his "Yes, add that question", 2026-12-28): what stands
    /// there, what the composer is asked, and what is done when they set the key all the same.
    /// <para>
    /// Two things can stand there. A STYLE's Mode attribute without the atom OrganizingElement
    /// covers every measure its style stands in (D592 (4)); approved, it is given the atom, so
    /// that its mode stands only where no key signature does. A Mode attribute PLACED on the
    /// composition or on a level of the Sketch stands there while no key signature nearer the
    /// surface does; approved, it goes where the new key takes its whole place, and is left for
    /// the rest of its stretch where the new key takes only a part.
    /// </para>
    /// Nothing is changed before <see cref="Approve"/>.
    /// </summary>
    public sealed class KeyMeetsMode
    {
        /// <summary>A Mode attribute and the list it stands in; <paramref name="Member"/> null = on the composition.</summary>
        private readonly record struct Place(FormTimelineMember? Member, IList<ZyAttribute> Holder, ZyAttribute Attribute);

        private readonly List<(SketchKeySignature Mode, string Says)> _standing = new();
        private readonly List<(IList<ZyAttribute> Holder, ZyAttribute Attribute)> _handedToTheForm = new();
        private readonly List<Place> _replaced = new();
        private readonly bool _wholePiece;
        private bool _someLeft;

        private KeyMeetsMode(SketchKeySignature key, bool wholePiece)
        {
            Key = key;
            _wholePiece = wholePiece;
        }

        /// <summary>The key signature about to be set.</summary>
        public SketchKeySignature Key { get; }

        /// <summary>The modes standing there that are not the key's, each once.</summary>
        public IReadOnlyList<string> Modes => _standing.Select(s => s.Mode.Name).Distinct().ToList();

        // ------------------------------------------------------------------ what the composer reads

        /// <summary>"The style Palestrina sets C Ionian over the whole piece."</summary>
        public string Says => string.Join(" ", _standing.Select(s => s.Says + "."));

        /// <summary>What becomes of what stands there once the key is set.</summary>
        public string Outcome
        {
            get
            {
                var parts = new List<string>();
                if (_handedToTheForm.Count > 0 || _someLeft)
                    parts.Add(_wholePiece
                        ? $"{Key.Name} takes the place of {Joined(Modes)} in the whole piece"
                        : $"{Joined(Modes)} still {(Modes.Count == 1 ? "stands" : "stand")} wherever no key signature is set");
                parts.AddRange(_replaced.Select(p => $"the attribute '{p.Attribute.DisplayName}' is taken off {NameOf(p.Member)}"));
                return string.Join(", and ", parts) + ".";
            }
        }

        /// <summary>The box's text; <paramref name="setting"/> names what is being set ("the key
        /// signature at measure 7").</summary>
        public string Question(string setting) =>
            $"{Says} You are setting {setting} to {Key.Name}. Two modes cannot stand at one place.\n\nIf you set it, {Outcome}";

        /// <summary>The button that sets the key.</summary>
        public string SetText => $"Set the key signature to {Key.Name}";

        /// <summary>The button that leaves everything as it was.</summary>
        public string KeepText => Modes.Count == 1 ? $"Keep {Modes[0]}" : "Do not set it";

        private static string Joined(IReadOnlyList<string> names) =>
            names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1];

        // ------------------------------------------------------------------ finding it

        /// <summary>
        /// The question for a key about to be set on a level of the Sketch
        /// (<paramref name="member"/> null = the composition); null when no other mode stands
        /// there, or when that very key already does.
        /// </summary>
        public static KeyMeetsMode? InSketch(Composition? composition, FormTimelineMember? member, SketchKeySignature key)
        {
            if (composition?.SketchForm is not { } form) return null;
            var standing = SketchSignatures.KeyAt(form, member);
            if (standing.Owner is not null && SketchKeyMirror.Same(standing.Value, key)) return null;

            // The first section's key is the whole composition's (D589 fourth amendment).
            var level = SketchSignatures.BeginsThePiece(form, member) ? null : member;
            var met = new KeyMeetsMode(key, wholePiece: level is null);
            met.MeetStyles(composition, SpanOf(composition, form, level), channels: null);
            if (NearestMode(composition, form, member, out _) is { } near)
                met.MeetPlaced(near, replaced: near.Member is null ? level is null : ReferenceEquals(near.Member, member) || level is null);
            met.MeetInside(composition, level is null ? form.Members : SketchFormOperations.ChildrenOf(level));
            return met._standing.Count == 0 ? null : met;
        }

        /// <summary>
        /// The question for a key about to be written into the score on <paramref name="staves"/>
        /// from <paramref name="at"/> to <paramref name="until"/> (null: to each staff's next change
        /// of key); null when no other mode stands there, when the staves stand in that very key
        /// already, or for the atonal marker, which names no mode.
        /// </summary>
        public static KeyMeetsMode? InScore(Composition? composition, IReadOnlyCollection<int> staves, ulong at, ulong? until,
            IdiomSignature signature)
        {
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0 || staves.Count == 0) return null;
            if (SketchKeyMirror.SketchKeyOf(signature) is not { } key) return null;
            if (staves.All(ch => KeySpans.StandsThroughout(composition, ch, at,
                    until ?? KeySpans.NextChange(composition, ch, at), signature))) return null;

            var ends = staves.Select(ch => until ?? KeySpans.NextChange(composition, ch, at)).ToList();
            ulong pieceEnds = composition.Measures[^1].EndTime;
            ulong end = Math.Min(pieceEnds, ends.Max(e => e ?? pieceEnds));
            bool all = staves.Count == Notation.BarSignatureEditor.PitchedStaves(composition).Count;

            var met = new KeyMeetsMode(key, wholePiece: all && at <= composition.Measures[0].StartTime && ends.All(e => (e ?? pieceEnds) >= pieceEnds));
            met.MeetStyles(composition, new ChrononSpan(at, end > at ? end - at : 1), staves);
            // A key signature in the score is nearer the surface than anything placed in the Sketch.
            if (staves.All(ch => KeyChangePoints.InForce(composition, ch, at) is null))
            {
                var bar = composition.Measures[ScoreStyles.BarIndexAt(composition.Measures, at)];
                if (NearestMode(composition, form, SketchLeafBars.LeafOf(composition, bar), out _) is { } near)
                {
                    var whole = SpanOf(composition, form, near.Member)
                        ?? new ChrononSpan(composition.Measures[0].StartTime, pieceEnds - composition.Measures[0].StartTime);
                    met.MeetPlaced(near, replaced: all && at <= whole.Start && end >= whole.Start + whole.Duration);
                }
            }
            return met._standing.Count == 0 ? null : met;
        }

        /// <summary>
        /// The one mode standing at a level of the Sketch by an attribute, no key signature being set
        /// there or around it: a placed one, else the styles'. Null when a key signature stands, or
        /// none or several modes do. A key first set there starts from it.
        /// </summary>
        public static SketchKeySignature? StandingAt(Composition? composition, FormTimelineMember? member)
        {
            if (composition?.SketchForm is not { } form) return null;
            if (NearestMode(composition, form, member, out bool keyStands) is { } near) return SketchKeyMirror.KeyOf(near.Attribute);
            if (keyStands) return null;
            var span = SpanOf(composition, form, member);
            return OnlyOne(ScoreStyles.Stretches(composition).Where(s => Overlaps(s, span, null)).Select(s => s.Style));
        }

        /// <summary>The same for one staff of the score at an instant, no key signature governing it there.</summary>
        public static SketchKeySignature? StandingAt(Composition? composition, int channel, ulong at)
        {
            if (composition?.SketchForm is not { } form || composition.Measures.Count == 0) return null;
            if (KeyChangePoints.InForce(composition, channel, at) is not null) return null;
            var bar = composition.Measures[ScoreStyles.BarIndexAt(composition.Measures, at)];
            if (NearestMode(composition, form, SketchLeafBars.LeafOf(composition, bar), out bool keyStands) is { } near)
                return SketchKeyMirror.KeyOf(near.Attribute);
            return keyStands || ScoreStyles.InForce(composition, channel, at) is not { } style ? null : OnlyOne(new[] { style });
        }

        private static SketchKeySignature? OnlyOne(IEnumerable<IdiomIdRecord> styles)
        {
            var modes = styles.Distinct().SelectMany(s => s.Attributes).Select(SketchKeyMirror.KeyOf)
                .OfType<SketchKeySignature>().DistinctBy(m => m.Name).ToList();
            return modes.Count == 1 ? modes[0].Copy() : null;
        }

        private void MeetStyles(Composition composition, ChrononSpan? span, IReadOnlyCollection<int>? channels)
        {
            foreach (var stretch in ScoreStyles.Stretches(composition).Where(s => Overlaps(s, span, channels)))
                foreach (var attribute in stretch.Style.Attributes)
                {
                    if (SketchKeyMirror.KeyOf(attribute) is not { } mode || SketchKeyMirror.Same(mode, Key)) continue;
                    if (attribute.Atoms.Any(a => a.Symbol == ZySymbol.OrganizingElement)) continue;
                    if (_handedToTheForm.Any(h => ReferenceEquals(h.Attribute, attribute))) continue;
                    _handedToTheForm.Add((stretch.Style.Attributes, attribute));
                    _standing.Add((mode, $"The style {ScoreStyles.NameOf(stretch.Style, composition.Idioms)} sets {mode.Name} "
                        + (stretch.Span is null && stretch.Channels is null ? "over the whole piece" : "wherever that style stands")));
                }
        }

        private static bool Overlaps(StyleStretch stretch, ChrononSpan? span, IReadOnlyCollection<int>? channels) =>
            (span is not { } s || stretch.Span is not { } own || (own.Start < s.Start + s.Duration && s.Start < own.Start + own.Duration))
            && (channels is null || stretch.Channels is null || stretch.Channels.Any(channels.Contains));

        private void MeetPlaced(Place place, bool replaced)
        {
            if (SketchKeyMirror.KeyOf(place.Attribute) is not { } mode || SketchKeyMirror.Same(mode, Key)) return;
            if (_replaced.Any(p => ReferenceEquals(p.Attribute, place.Attribute))) return;
            _standing.Add((mode, $"The attribute '{place.Attribute.DisplayName}' sets {mode.Name} for {NameOf(place.Member)}"));
            if (replaced) _replaced.Add(place);
            else _someLeft = true;
        }

        /// <summary>The Mode attributes on the levels inside, down to any that sets a key of its own.</summary>
        private void MeetInside(Composition composition, IReadOnlyList<FormTimelineMember>? members)
        {
            foreach (var member in members ?? Array.Empty<FormTimelineMember>())
            {
                if (member.KeySignature is not null) continue;
                if (ModeOn(composition, member) is { } place) MeetPlaced(place, replaced: true);
                MeetInside(composition, SketchFormOperations.ChildrenOf(member));
            }
        }

        /// <summary>
        /// The Mode attribute standing at a level: from it toward the root, the first level holding
        /// a key signature (<paramref name="keyStands"/>, and then none) or a Mode attribute.
        /// </summary>
        private static Place? NearestMode(Composition composition, FormDefinition form, FormTimelineMember? member, out bool keyStands)
        {
            keyStands = false;
            var path = member is null ? null : SketchSignatures.PathTo(form, member);
            for (int i = (path?.Count ?? 0) - 1; i >= 0; i--)
            {
                if (path![i].KeySignature is not null) { keyStands = true; return null; }
                if (ModeOn(composition, path[i]) is { } place) return place;
            }
            if (form.KeySignature is not null) { keyStands = true; return null; }
            return ModeOn(composition, null);
        }

        /// <summary>The first Mode attribute naming a mode the key list knows, on that very level.</summary>
        private static Place? ModeOn(Composition composition, FormTimelineMember? member)
        {
            var holders = member is null
                ? new IList<ZyAttribute>[] { composition.Attributes, composition.SketchForm.TimelineAttributes }
                : new IList<ZyAttribute>[] { member.TimelineAttributes };
            foreach (var holder in holders)
                foreach (var attribute in holder)
                    if (SketchKeyMirror.KeyOf(attribute) is not null) return new Place(member, holder, attribute);
            return null;
        }

        /// <summary>From the first bar of the level's first leaf to the last bar of its last; null for
        /// the composition, and for a level holding no bar.</summary>
        private static ChrononSpan? SpanOf(Composition composition, FormDefinition form, FormTimelineMember? member)
        {
            if (member is null) return null;
            var bars = SketchLeafBars.Spans(composition, form)
                .Where(s => s.Leaf is { } leaf && SketchSignatures.PathTo(form, leaf)!.Contains(member)).ToList();
            if (bars.Count == 0) return null;
            ulong start = composition.Measures[bars.Min(b => b.First) - 1].StartTime;
            return new ChrononSpan(start, composition.Measures[bars.Max(b => b.Last) - 1].EndTime - start);
        }

        private static string NameOf(FormTimelineMember? member) => member is null ? "the composition" : SketchKeyMirror.NameOf(member);

        // ------------------------------------------------------------------ the answer

        /// <summary>
        /// The composer sets the key all the same: each style's Mode attribute is given the atom
        /// OrganizingElement, and each placed one whose whole place the key takes goes. The steps
        /// go into <paramref name="undo"/> and <paramref name="redo"/> when they are given.
        /// An attribute is never changed itself, since a stored style may hold the same one: a
        /// copy takes its place.
        /// </summary>
        /// <param name="stylesOnly">True when the key goes on a new section, and what is placed on
        /// the sections there stays theirs.</param>
        public void Approve(List<Action>? undo = null, List<Action>? redo = null, bool stylesOnly = false)
        {
            foreach (var (holder, attribute) in _handedToTheForm)
            {
                var handed = attribute.Clone();
                handed.Atoms.Add(new Atom { Symbol = ZySymbol.OrganizingElement });
                void Put(ZyAttribute now, ZyAttribute old)
                {
                    int at = holder.IndexOf(old);
                    if (at >= 0) holder[at] = now;
                }
                Put(handed, attribute);
                undo?.Add(() => Put(attribute, handed));
                redo?.Add(() => Put(handed, attribute));
            }
            if (stylesOnly) return;
            foreach (var place in _replaced)
            {
                int at = place.Holder.IndexOf(place.Attribute);
                if (at < 0) continue;
                place.Holder.RemoveAt(at);
                undo?.Add(() => place.Holder.Insert(Math.Min(at, place.Holder.Count), place.Attribute));
                redo?.Add(() => place.Holder.Remove(place.Attribute));
            }
        }
    }
}
