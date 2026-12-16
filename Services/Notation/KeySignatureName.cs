using System;
using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Editing;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The name of the key or mode a staff's key signature stands for (D408 eleventh amendment,
    /// 2026-12-12): "G Major", "C Minor", "D Hypodorian (plagal)", as the marker lane names it
    /// (<see cref="IdiomSignature.LaneName"/>). Read in the order the signature itself is drawn
    /// from (<see cref="StaffLetterMap.Resolve"/>): the key marker in force on the channel, else
    /// on the master channel; else the channel's melody, by its final and mode number; else the
    /// key the composition declares, where that key has the sharps or flats the staff draws.
    /// Null where nothing names a key: the sharps or flats then come from a set of seven pitches
    /// that has no tonic.
    /// </summary>
    public static class KeySignatureName
    {
        private static readonly string[] ModeOfNumber = { "Dorian", "Phrygian", "Lydian", "Mixolydian" };

        /// <summary>The name in force on a composition's channel at the instant, or null.</summary>
        public static string? At(Composition? composition, int channel, ulong absChronon)
        {
            if (composition == null) return null;
            var marker = composition.ChannelKeySignatureAt(channel, absChronon)
                         ?? composition.RootKeySignatureAt(absChronon);
            if (marker != null) return marker.Signature.LaneName;

            if (composition.FindMelodyResourceForChannel(channel) is { Mode: not null } melody)
                return OfMelody(melody);

            if (composition.Definition is not { } declared
                || string.IsNullOrWhiteSpace(declared.KeyNote) || string.IsNullOrWhiteSpace(declared.KeyMode)) return null;
            if (PitchClassOf(declared.KeyNote) is not int tonic) return null;
            var signature = IdiomSignature.FromKey(new KeySignature(tonic, declared.KeyMode));
            int drawn = StaffLetterMap.Resolve(composition, channel, absChronon).Signature;
            return StaffLetterMap.ForSignature(signature).Signature == drawn ? signature.LaneName : null;
        }

        /// <summary>
        /// The same in Asset mode (D475): the key marker in force on the asset's channel, else
        /// the loaded melody asset's own final and mode number, else null.
        /// </summary>
        public static string? ForAsset(IEnumerable<Measure> measures, int channel, ulong absChronon, MelodyAsset? asset)
            => StaffLetterMap.MarkerOnAsset(measures, channel, absChronon) is { } marker
                ? marker.Signature.LaneName
                : asset != null ? OfMelody(asset) : null;

        /// <summary>A melody's mode by its number, 1 to 8 on its final, an even number being the
        /// plagal form, 9 being Aeolian; null when it names no final or no such number.</summary>
        public static string? OfMelody(MelodyAsset melody)
        {
            if (melody.Mode is not int number || melody.FinalisMidi is not int final || number is < 1 or > 9) return null;
            string mode = number == 9 ? "Aeolian" : ModeOfNumber[(number - 1) / 2];
            var ambitus = number % 2 == 0 ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;
            return IdiomSignature.FromKey(new KeySignature(((final % 12) + 12) % 12, mode), ambitus).LaneName;
        }

        // "C", "F#", "Bb", "E♭": the names a composition's definition gives its tonic.
        private static int? PitchClassOf(string name)
        {
            string text = name.Trim();
            int letter = "CDEFGAB".IndexOf(char.ToUpperInvariant(text[0]));
            if (letter < 0) return null;
            int pitch = new[] { 0, 2, 4, 5, 7, 9, 11 }[letter];
            foreach (char c in text.AsSpan(1))
            {
                if (c is '#' or '♯') pitch++;
                else if (c is 'b' or '♭') pitch--;
                else return null;
            }
            return ((pitch % 12) + 12) % 12;
        }
    }
}
