using System;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D408 ninth amendment (2026-12-12, his "yes, put it on every staff"): the mode the
    /// Counterpoint agent generates in stands as a key-signature marker on every pitched staff
    /// of what it generates, so the Notation draws the mode's letter with its small A or P at
    /// the start of every staff. Until then the agent named its mode in the piece's definition
    /// only (<see cref="Composition.DeclareKey"/>, which keeps no authentic or plagal) and
    /// its pieces showed no letter in any mode.
    /// <para>
    /// All staves take the same signature, the same mode on the same final, authentic or
    /// plagal alike (D408 seventh amendment: "in a modal piece, all staves share the same
    /// mode"; "Dorian and Hypodorian are distinct modes").
    /// </para>
    /// </summary>
    public static class GeneratedPieceMode
    {
        // The names CounterpointAssetAdapter.ReadModeName gives a final.
        private static readonly string[] PitchClassNames =
            { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };

        /// <summary>
        /// The marker of the mode a piece generated on <paramref name="melody"/> stands in.
        /// Read as the agent reads its mode: the melody's own final and mode number where it
        /// names both (an even number is the plagal mode); else the mode asked of the agent;
        /// else the mode declared for the piece, authentic. Null where that is no mode drawn as
        /// a letter.
        /// </summary>
        public static LetteredModeSignature? SignatureFor(
            PolyphonyModeSignature? asked, MelodyAsset melody, (string KeyNote, string ModeName) declared)
        {
            if (melody is null) throw new ArgumentNullException(nameof(melody));
            bool melodyNamesItsMode = melody.FinalisMidi is not null && melody.Mode is not null;
            if (!melodyNamesItsMode && asked is not null) return asked.AsMarker();

            int finalPitchClass = Array.IndexOf(PitchClassNames, declared.KeyNote);
            if (finalPitchClass < 0 || !IdiomSignature.IsLetteredMode(declared.ModeName)) return null;
            var ambitus = melodyNamesItsMode && melody.Mode % 2 == 0 ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;
            return IdiomSignature.FromKey(new KeySignature(finalPitchClass, declared.ModeName), ambitus)
                as LetteredModeSignature;
        }

        /// <summary>
        /// Puts the mode on every pitched staff of <paramref name="piece"/> at
        /// <paramref name="at"/> (the piece's start when none is given): a key marker standing
        /// exactly there takes it, nothing is written where it already governs, else a marker
        /// is placed (<see cref="ModalStaves.ShareAt"/>). Returns the staves written.
        /// </summary>
        public static int PutOnEveryStaff(Composition piece, LetteredModeSignature? mode, ulong? at = null)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            if (mode is null || piece.Measures.Count == 0) return 0;
            return ModalStaves.ShareAt(piece, at ?? piece.Measures[0].StartTime, mode);
        }

        /// <summary>True where no pitched staff of <paramref name="piece"/> stands in any key at
        /// <paramref name="at"/>: no key-signature marker, its own or the piece's, governs one.</summary>
        public static bool StandsInNoKeyAt(Composition piece, ulong at)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            return ModalStaves.PitchedStaves(piece).All(ch =>
                (piece.ChannelKeySignatureAt(ch, at) ?? piece.RootKeySignatureAt(at)) is null);
        }

        /// <summary>
        /// Puts on every pitched staff of <paramref name="piece"/> the mode one of them already
        /// stands in at the piece's start: staves added to a generated piece after it was
        /// assembled (the standing material shown beside it) take the letter of their fellows.
        /// </summary>
        public static int ShareTheModeStandingAtTheStart(Composition piece)
        {
            if (piece is null) throw new ArgumentNullException(nameof(piece));
            if (piece.Measures.Count == 0) return 0;
            ulong start = piece.Measures[0].StartTime;
            return ModalStaves.ModeOfOtherStaves(piece, start) is { } mode
                ? ModalStaves.ShareAt(piece, start, mode)
                : 0;
        }
    }
}
