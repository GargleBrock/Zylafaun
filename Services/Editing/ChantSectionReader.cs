using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// One chant section of one channel, as the solo check reads it (D414 seventeenth to
    /// twenty-second and twenty-seventh amendments): the passage from a chant marker to the
    /// next key-signature marker in force on the channel, and whether it sounds as a solo.
    /// </summary>
    /// <param name="Channel">The channel the section is on.</param>
    /// <param name="Marker">The chant marker that opens the section (on the channel or the master channel).</param>
    /// <param name="Mode">The marker's chant mode.</param>
    /// <param name="Start">Where the section begins: the marker's time.</param>
    /// <param name="End">Where the next marker on the channel takes over, or the composition's end.</param>
    /// <param name="IsSolo">
    /// True when no other pitched voice sounds with the chant (doublings, drones and the two
    /// seams aside). Performance mode is to read this answer (twenty-seventh amendment). The
    /// Notation tab no longer does: since D408 seventh amendment (2026-11-22) every staff in a
    /// chant mode is drawn with the mode's letter, whatever sounds with it, and since the
    /// sixth the letter carries no clef.
    /// </param>
    /// <param name="Adopted">
    /// For a section that is not a solo: the signature of the one idiom every voice sounding
    /// with it carries (sixteenth amendment). Null for a solo, and null where the voices name
    /// no single idiom other than chant (twenty-first and twenty-second amendments). The
    /// drawing in that idiom, or in the mode's own sharps and flats, is withdrawn by D408
    /// seventh amendment.
    /// </param>
    public sealed record ChantSection(
        int Channel, ZyKeySignature Marker, ChantModeSignature Mode,
        ulong Start, ulong End, bool IsSolo, IdiomSignature? Adopted);

    /// <summary>
    /// The solo check of D414 (built 2026-10-29 as part 2a): reads, from the composition's
    /// notes, whether each chant section sounds alone. The user places only chant markers;
    /// the texture is found here (seventeenth amendment). One reader serves one reading of an
    /// unchanged composition — it gathers the notes and markers once and keeps each
    /// section's answer — so a caller makes a new one after an edit.
    ///
    /// <para>The rules, by amendment: the unit is the whole section, marker to next marker
    /// (eighteenth); another voice sounding only during the chant's first or last note is
    /// ignored (nineteenth); a voice doubling the chant at the unison or octave throughout,
    /// and a drone, leave it a solo (twentieth); an unpitched voice never counts
    /// (sixteenth). Not a solo: where every voice sounding with it carries one idiom other
    /// than chant, the section takes that idiom's signature; otherwise its own mode's sharps
    /// and flats (twenty-first, twenty-second).</para>
    /// </summary>
    public sealed class ChantSectionReader
    {
        private readonly Composition _composition;
        private readonly Dictionary<ZyKeySignature, Dictionary<int, ChantSection>> _sections = new(ReferenceEqualityComparer.Instance);
        private Dictionary<int, List<SoundingNote>>? _notesByChannel;
        private Dictionary<int, List<ZyKeySignature>>? _markersByChannel;
        private List<ZyKeySignature>? _rootMarkers;
        private ulong _compositionEnd;

        private readonly record struct SoundingNote(ulong Start, ulong End, int Pitch);

        public ChantSectionReader(Composition composition)
            => _composition = composition ?? throw new ArgumentNullException(nameof(composition));

        /// <summary>
        /// The chant section a channel stands in at an instant, or null where the marker in
        /// force there (the channel's own, else the master channel's) is not a chant marker.
        /// </summary>
        public ChantSection? SectionAt(int channel, ulong absChronon)
        {
            Gather();
            var marker = MarkerInForce(channel, absChronon);
            if (marker?.Signature is not ChantModeSignature mode) return null;
            // A master-channel chant marker opens a section on every channel it governs.
            if (!_sections.TryGetValue(marker, out var byChannel))
                _sections[marker] = byChannel = new Dictionary<int, ChantSection>();
            if (!byChannel.TryGetValue(channel, out var section))
                byChannel[channel] = section = Read(channel, marker, mode);
            return section;
        }

        private ChantSection Read(int channel, ZyKeySignature marker, ChantModeSignature mode)
        {
            ulong start = marker.AbsoluteStartTime;
            ulong end = SectionEnd(channel, marker, start);

            var chant = NotesOf(channel).Where(n => n.Start >= start && n.Start < end).ToList();
            if (chant.Count == 0) return new ChantSection(channel, marker, mode, start, end, IsSolo: true, Adopted: null);

            // What sounds "with" the chant is what sounds between its first note's start and
            // its last note's end; the seams are its first and its last note.
            ulong spanStart = chant.Min(n => n.Start);
            ulong spanEnd = chant.Max(n => n.End);
            ulong lastStart = chant.Max(n => n.Start);
            var first = (Start: spanStart, End: chant.Where(n => n.Start == spanStart).Max(n => n.End));
            var last = (Start: lastStart, End: chant.Where(n => n.Start == lastStart).Max(n => n.End));

            var partners = new List<(int Channel, List<SoundingNote> Counted)>();
            foreach (var (other, notes) in _notesByChannel!)
            {
                if (other == channel) continue;
                var inSpan = notes.Where(n => n.Start < spanEnd && n.End > spanStart).ToList();
                var counted = inSpan.Where(n =>
                {
                    ulong from = Math.Max(n.Start, spanStart), to = Math.Min(n.End, spanEnd);
                    bool inFirst = from >= first.Start && to <= first.End;
                    bool inLast = from >= last.Start && to <= last.End;
                    return !inFirst && !inLast;
                }).ToList();
                if (counted.Count == 0) continue;
                if (Doubles(chant, inSpan, counted) || IsDrone(counted)) continue;
                partners.Add((other, counted));
            }

            if (partners.Count == 0) return new ChantSection(channel, marker, mode, start, end, IsSolo: true, Adopted: null);
            return new ChantSection(channel, marker, mode, start, end, IsSolo: false, Adopted: AdoptedIdiom(partners));
        }

        // A doubling (twentieth amendment): every note the voice sounds in the span matches a
        // chant note — the same start, the same length, the unison or an octave — and every
        // chant note is matched.
        private static bool Doubles(List<SoundingNote> chant, List<SoundingNote> inSpan, List<SoundingNote> counted)
        {
            static bool Match(SoundingNote a, SoundingNote b)
                => a.Start == b.Start && a.End == b.End && Mod12(a.Pitch - b.Pitch) == 0;
            return counted.All(o => chant.Any(c => Match(c, o)))
                && chant.All(c => inSpan.Any(o => Match(c, o)));
        }

        // A drone (twentieth amendment): one pitch class, held or repeated, in any octave.
        private static bool IsDrone(List<SoundingNote> counted)
            => counted.Select(n => Mod12(n.Pitch)).Distinct().Count() == 1;

        // The one idiom other than chant that every counted note of every partner stands in;
        // null where a partner has no marker, carries chant, a mode of no idiom, or where the
        // partners differ in idiom. Tonal partners in different keys: the key sounding
        // longest with the chant.
        private IdiomSignature? AdoptedIdiom(List<(int Channel, List<SoundingNote> Counted)> partners)
        {
            var timeBySignature = new Dictionary<IdiomSignature, ulong>();
            var order = new List<IdiomSignature>();
            SignatureIdiom? idiom = null;
            foreach (var (other, counted) in partners)
                foreach (var note in counted)
                {
                    var signature = MarkerInForce(other, note.Start)?.Signature;
                    if (signature == null || signature.Idiom is SignatureIdiom.Chant or SignatureIdiom.None) return null;
                    if (idiom != null && idiom != signature.Idiom) return null;
                    idiom = signature.Idiom;
                    if (!timeBySignature.ContainsKey(signature)) { timeBySignature[signature] = 0; order.Add(signature); }
                    timeBySignature[signature] += note.End - note.Start;
                }
            return order.OrderByDescending(s => timeBySignature[s]).FirstOrDefault();
        }

        // The next instant after the marker where another marker is in force on the channel.
        private ulong SectionEnd(int channel, ZyKeySignature marker, ulong start)
        {
            var later = MarkersOf(channel).Concat(_rootMarkers!)
                .Select(k => k.AbsoluteStartTime).Where(t => t > start).Distinct().OrderBy(t => t);
            foreach (ulong t in later)
                if (!ReferenceEquals(MarkerInForce(channel, t), marker)) return t;
            return Math.Max(_compositionEnd, start);
        }

        // The channel's own marker in force, else the master channel's — as
        // Composition.ChannelKeySignatureAt and RootKeySignatureAt read them.
        private ZyKeySignature? MarkerInForce(int channel, ulong absChronon)
            => Latest(MarkersOf(channel), absChronon) ?? Latest(_rootMarkers!, absChronon);

        private static ZyKeySignature? Latest(List<ZyKeySignature> markers, ulong absChronon)
        {
            ZyKeySignature? latest = null;
            foreach (var k in markers)
            {
                if (k.AbsoluteStartTime > absChronon) continue;
                if (latest == null || k.AbsoluteStartTime >= latest.AbsoluteStartTime) latest = k;
            }
            return latest;
        }

        private List<ZyKeySignature> MarkersOf(int channel)
            => _markersByChannel!.TryGetValue(channel, out var list) ? list : new List<ZyKeySignature>();

        private List<SoundingNote> NotesOf(int channel)
            => _notesByChannel!.TryGetValue(channel, out var list) ? list : new List<SoundingNote>();

        private void Gather()
        {
            if (_notesByChannel != null) return;
            _notesByChannel = new Dictionary<int, List<SoundingNote>>();
            _markersByChannel = new Dictionary<int, List<ZyKeySignature>>();
            _rootMarkers = new List<ZyKeySignature>();
            int? root = _composition.GetFoundationChannel()?.ChannelIndex;

            // Pitched voices only: an unpitched (indefinite-pitch) voice never counts.
            var pitched = new HashSet<int>(_composition.ChannelMetadata.Values
                .Where(c => c.ChannelKind is ChannelKind.MetricPitchSurface or ChannelKind.AmetricPitchSurface)
                .Select(c => c.ChannelIndex));
            var channels = _composition.ChannelMetadata.Keys.ToList();

            foreach (var measure in _composition.Measures)
            {
                _compositionEnd = Math.Max(_compositionEnd, measure.EndTime);
                foreach (int ch in channels)
                {
                    var bar = measure.GetChannelBar(ch);
                    if (bar == null) continue;
                    foreach (var ev in bar.Events)
                        if (ev is ZyKeySignature k && k.Origin == ChronOrigin.Authored)
                            (ch == root ? _rootMarkers : Add(_markersByChannel, ch)).Add(k);
                    if (!pitched.Contains(ch)) continue;
                    foreach (var note in bar.Events.SoundingNotes())
                    {
                        ulong length = note.MetricChronons ?? 0;
                        if (length == 0) continue;
                        ulong s = measure.StartTime + note.StartTime;
                        Add(_notesByChannel, ch).Add(new SoundingNote(s, s + length, note.MidiNoteNum));
                    }
                }
            }
        }

        private static List<T> Add<T>(Dictionary<int, List<T>> byChannel, int channel)
        {
            if (!byChannel.TryGetValue(channel, out var list)) byChannel[channel] = list = new List<T>();
            return list;
        }

        private static int Mod12(int v) => ((v % 12) + 12) % 12;
    }
}
