using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Attributes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// The first process that recognizes attributes on the blackboard (D534): it finds the mode
    /// the counterpoint agent writes in over a span. The symbols it acts on are declared here,
    /// and what they mean to it stays here.
    /// <para>
    /// WHICH MODE GOVERNS (D589). At each point of the span, the one placed nearest the surface:
    /// a key signature in the score itself first (D589 first amendment), then a section's over
    /// its division's, that over the composition's, an idiom's last. On one place the key
    /// signature governs over a placed attribute; between two attributes on one place, the one
    /// placed first. Two key signatures equally near the surface that name different modes (the
    /// voices of the score disagreeing) give no mode. The governing mode must be one the agent
    /// writes, and the same over the whole span; otherwise there is no mode and the reason says
    /// why. It does not pass on to a mode nearer the root.
    /// </para>
    /// </summary>
    public static class CounterpointModeReader
    {
        /// <summary>The name this process signs its uses and declines with.</summary>
        public const string ProcessName = "the counterpoint agent";

        /// <summary>
        /// The one symbol this process acts on (D592: every attribute that says a mode has the
        /// sememe Mode, the mode's name as its value; a mode's own symbol as the sememe is no
        /// longer read).
        /// </summary>
        public static IReadOnlySet<ZySymbol> ActsOn { get; } = new HashSet<ZySymbol> { ZySymbol.Mode };

        /// <summary>
        /// The mode over <paramref name="span"/> of <paramref name="score"/>, for a caller that
        /// runs no pass of the blackboard: nothing is written to the Inspector.
        /// </summary>
        public static PolyphonyModeSignature? ModeOver(Composition score, ChrononSpan span, out string why,
            IReadOnlyCollection<int>? channels = null)
        {
            ArgumentNullException.ThrowIfNull(score);
            return Read(CompositionAttributePass.Fill(score, out _), span, out why, channels);
        }

        /// <summary>
        /// The mode over <paramref name="span"/> from the pass's attributes, every attribute
        /// recognized being recorded as used or declined. Null, with the reason, when there is none.
        /// <paramref name="channels"/> are the staves written on: an idiom the Sketch gives to other
        /// voices only says nothing to them (D599). Null = every voice's idiom counts.
        /// </summary>
        public static PolyphonyModeSignature? Read(SharedAttributeStore store, ChrononSpan span, out string why,
            IReadOnlyCollection<int>? channels = null) => Read(store, span, out why, out _, channels);

        /// <summary>
        /// The same, with the styles' Mode attributes that stand in the way when that is why there
        /// is no mode (<paramref name="styleModeCollision"/>; else null): the composer can then let
        /// the sections give it (D592 third amendment).
        /// </summary>
        public static PolyphonyModeSignature? Read(SharedAttributeStore store, ChrononSpan span, out string why,
            out StyleModeCollision? styleModeCollision, IReadOnlyCollection<int>? channels = null)
        {
            ArgumentNullException.ThrowIfNull(store);
            styleModeCollision = null;

            // The governing one first. The order is stable, so the one placed first stays first.
            var naming = new List<(StoredAttribute Entry, string ModeName)>();
            foreach (var entry in store.Carrying(ActsOn, span)
                .OrderByDescending(e => e.Place.Level).ThenByDescending(e => e.IsKeySignature))
            {
                if (!entry.HoldsForAnyOf(channels)) store.RecordDecline(entry, ProcessName, "it stands in other voices");
                else if (ModeNameOf(entry.Attribute) is { } name) naming.Add((entry, name));
                else store.RecordDecline(entry, ProcessName, "it names no mode");
            }
            if (naming.Count == 0)
            {
                why = "No mode is given over the span. In the Sketch, set the key signature of the composition, "
                    + "or of the section the span is in, to a mode such as D Dorian; or place a key signature "
                    + "in the score.";
                return null;
            }

            // The span is cut wherever one of them begins or ends; each piece has one governor.
            ulong end = span.Start + span.Duration;
            var cuts = naming.Where(n => n.Entry.Span.HasValue)
                .SelectMany(n => new[] { n.Entry.Span!.Value.Start, n.Entry.Span.Value.Start + n.Entry.Span.Value.Duration })
                .Where(t => t > span.Start && t < end)
                .Append(span.Start).Distinct().OrderBy(t => t).ToList();
            var governing = new List<(StoredAttribute Entry, string ModeName)>();
            var disagreeing = new List<(StoredAttribute Entry, string ModeName)>();
            bool partWithout = false;
            foreach (ulong at in cuts)
            {
                var here = naming.Where(n => n.Entry.HoldsOverPartOf(new ChrononSpan(at, 1))).ToList();
                if (here.Count == 0) { partWithout = true; continue; }
                // Key signatures equally near the surface, naming different modes: the voices disagree.
                var top = here.Where(h => h.Entry.Place.Level == here[0].Entry.Place.Level && h.Entry.IsKeySignature).ToList();
                if (top.Select(h => SignatureOf(h.ModeName, h.Entry.Attribute)?.LaneName ?? h.ModeName).Distinct().Count() > 1)
                {
                    foreach (var h in top.Where(h => !disagreeing.Any(d => ReferenceEquals(d.Entry, h.Entry)))) disagreeing.Add(h);
                    continue;
                }
                if (!governing.Any(g => ReferenceEquals(g.Entry, here[0].Entry))) governing.Add(here[0]);
            }
            if (disagreeing.Count > 0)
            {
                foreach (var (entry, _) in naming)
                    store.RecordDecline(entry, ProcessName, "the voices do not agree on the mode");
                why = "The voices do not agree on the mode over the span: "
                    + string.Join("; ", disagreeing.Select(d => d.Entry.InWords))
                    + ". Give every voice the same key signature there.";
                return null;
            }
            var inTheWay = new List<(ZyAttribute StyleMode, string Mode, string Says)>();
            foreach (var (entry, name) in naming.Where(n => !governing.Any(g => ReferenceEquals(g.Entry, n.Entry))))
            {
                var (over, overName) = governing.First(g => g.Entry.Span is not { } s || entry.HoldsOverPartOf(s));
                if (entry.Place.Level == AttributePlace.IdiomLevel && over.Place.Level > AttributePlace.IdiomLevel)
                {
                    // D592: an idiom's Mode reaches by its atoms. With OrganizingElement, the form
                    // places the modes and the idiom's value stands only where the form gives none.
                    // Without it the idiom's mode covers the whole piece, and a different mode
                    // placed anywhere in it is a collision the composer resolves.
                    if (entry.Attribute.Atoms.Any(a => a.Symbol == ZySymbol.OrganizingElement))
                    {
                        store.RecordDecline(entry, ProcessName, "an organizing element: the form gives the mode");
                        continue;
                    }
                    var idiomMode = SignatureOf(name, entry.Attribute);
                    var overMode = SignatureOf(overName, over.Attribute);
                    if (idiomMode is not null && overMode is not null && !Equals(idiomMode, overMode))
                    {
                        store.RecordDecline(entry, ProcessName, $"{over.InWords} says another mode: a collision");
                        // "the style Modal", "the style Modal at measures 1 to 4": the sentence's first word.
                        string style = char.ToUpperInvariant(entry.Place.Name[0]) + entry.Place.Name[1..];
                        inTheWay.Add((entry.Attribute, idiomMode.LaneName,
                            $"{style} sets {idiomMode.LaneName} over the whole {(entry.Span is null ? "piece" : "of that stretch")}, and "
                            + $"{(over.IsKeySignature ? $"the key signature of {over.Place.Name}" : over.InWords)} gives {overMode.LaneName}."));
                        continue;
                    }
                }
                store.RecordDecline(entry, ProcessName, over.Place.Id != entry.Place.Id
                    ? over.Place.Level > entry.Place.Level
                        ? $"{over.InWords} is nearer the surface"
                        : $"{over.InWords} governs there"
                    : over.IsKeySignature
                        ? $"the key signature of {over.Place.Name} governs"
                        : $"{over.InWords} was placed first");
            }
            if (inTheWay.Count > 0)
            {
                foreach (var (entry, _) in governing)
                    store.RecordDecline(entry, ProcessName, "the style's mode over the whole piece collides with it");
                string says = string.Join(" ", inTheWay.Select(c => c.Says));
                styleModeCollision = new StyleModeCollision(
                    inTheWay.Select(c => c.StyleMode).Distinct<ZyAttribute>(ReferenceEqualityComparer.Instance).ToList(),
                    inTheWay.Select(c => c.Mode).Distinct().ToList(), says);
                why = says + " Give the style's Mode attribute the atom OrganizingElement, so that the form places "
                    + "the modes, or change one of the two.";
                return null;
            }

            var modes = new List<(StoredAttribute Entry, PolyphonyModeSignature Mode)>();
            string? refused = null;
            foreach (var (entry, name) in governing)
            {
                if (SignatureOf(name, entry.Attribute) is { } mode) { modes.Add((entry, mode)); continue; }
                const string written = "Dorian, Phrygian, Lydian, Mixolydian, Aeolian or Ionian, or their plagal Hypo- modes";
                store.RecordDecline(entry, ProcessName, $"{name} is not a mode it writes");
                refused ??= $"The mode over the span is '{name}' ({entry.InWords}), which is not one the "
                    + $"counterpoint agent writes ({written}).";
            }
            if (refused is null && modes.Select(m => m.Mode).Distinct().Count() > 1)
                refused = "The span holds more than one mode: "
                    + string.Join("; ", modes.Select(m => $"{m.Mode.LaneName} ({m.Entry.InWords})"))
                    + ". Apply the agent over each part by itself.";
            if (refused is null && partWithout)
                refused = $"Part of the span has no mode; the rest is in {modes[0].Mode.LaneName} ({modes[0].Entry.InWords}).";
            if (refused is not null)
            {
                foreach (var (entry, _) in modes)
                    store.RecordDecline(entry, ProcessName, "the span has no one mode the agent can write in");
                why = refused;
                return null;
            }

            foreach (var (entry, _) in modes) store.RecordUse(entry, ProcessName);
            why = "";
            return modes[0].Mode;
        }

        /// <summary>
        /// The mode an attribute names: its own symbol when that is a mode; else its own value;
        /// else the value of its Mode atom; else an atom that is itself a mode. Null when it
        /// names none.
        /// </summary>
        private static string? ModeNameOf(ZyAttribute attribute)
        {
            if (attribute.CarriesValue && !string.IsNullOrWhiteSpace(attribute.Value)) return attribute.Value.Trim();
            var valued = attribute.Atoms.FirstOrDefault(a => a.Symbol == ZySymbol.Mode && !string.IsNullOrWhiteSpace(a.Value));
            if (valued is not null) return valued.Value!.Trim();
            return null;
        }

        /// <summary>
        /// The mode of this name (the authentic mode bare, its plagal under the Hypo- prefix;
        /// D477 first amendment) on the attribute's Tonic, written as a note name or a MIDI
        /// number; with no Tonic, on the mode's untransposed final (D, E, F, G, A, C) [DESIGNER].
        /// Null for a mode the agent does not write (C170).
        /// </summary>
        private static PolyphonyModeSignature? SignatureOf(string name, ZyAttribute attribute)
        {
            bool plagal = name.StartsWith("Hypo", StringComparison.OrdinalIgnoreCase);
            string bare = plagal ? name[4..] : name;
            // A name that is a number is not a mode's name: Enum.TryParse would take "4".
            if (bare.Length == 0 || char.IsDigit(bare[0])
                || !Enum.TryParse<PolyphonyMode>(bare, ignoreCase: true, out var mode) || !Enum.IsDefined(mode))
                return null;
            var ambitus = plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;

            string? tonic = attribute.Atoms
                .FirstOrDefault(a => a.Symbol == ZySymbol.Tonic && !string.IsNullOrWhiteSpace(a.Value))?.Value!.Trim();
            if (tonic is not null && NoteNamed(tonic) is { } note)
                return new PolyphonyModeSignature(note.Letter, note.Alteration, mode, ambitus);
            int final = int.TryParse(tonic, NumberStyles.Integer, CultureInfo.InvariantCulture, out int midi)
                ? ((midi % 12) + 12) % 12
                : PolyphonyModeSignature.UntransposedFinalOf(mode);
            return CounterpointAgentApplication.ModeSignatureOf(mode, ambitus, final);
        }

        /// <summary>"D", "B♭", "F♯" (or "Bb", "F#") as a letter, C = 0 to B = 6, and its alteration; null for other text.</summary>
        private static (int Letter, int Alteration)? NoteNamed(string text)
        {
            int letter = "CDEFGAB".IndexOf(char.ToUpperInvariant(text[0]));
            if (letter < 0) return null;
            int? alteration = text[1..] switch
            {
                "" => 0,
                "♭" or "b" => -1,
                "♯" or "#" => 1,
                "𝄫" or "bb" => -2,
                "𝄪" or "##" => 2,
                _ => null,
            };
            return alteration is int a ? (letter, a) : null;
        }
    }
}
