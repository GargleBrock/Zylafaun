using System;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Models.Resources.Tunings
{
    /// <summary>
    /// One tuning, held as the text of the Scala files that define it (ruling D135 and
    /// its amendment, 2026-08-10).
    ///
    /// <para><b>Both files live in here together.</b> A scale file states intervals and
    /// produces no frequency at all on its own; a keyboard mapping file says which key
    /// sounds which degree and states the one frequency that anchors everything. His
    /// ruling: "they should be stored together for sure. They should be editable, but
    /// they should be stored together." So one asset carries both, and a composition
    /// can never come to hold a scale and a mapping that were never heard together.</para>
    ///
    /// <para><b>Why the file text and not a table of computed pitches.</b> The parts
    /// stay editable, and a table of 128 numbers cannot be edited back into a scale.
    /// The sounding pitches are therefore derived from this text by
    /// <see cref="BuildTuningTable"/> whenever they are needed. What that gives up is
    /// written down in ISSUES: a future change to how the format is read would change
    /// how an already-saved composition sounds.</para>
    ///
    /// <para><b>This same record is both the library entry and the frozen copy.</b> A
    /// composition holds one of these embedded in it, copied from the library at the
    /// moment it was chosen — not a pointer to a library entry. Renaming or deleting
    /// the library entry afterwards cannot reach the composition.</para>
    /// </summary>
    public sealed record TuningAsset : IEditableAsset
    {
        /// <summary>Identity and display name, and the key in the tuning asset registry.</summary>
        public required string ResourceNameId { get; init; }

        /// <summary>The Scala scale file's contents, verbatim. Never null or empty.</summary>
        public required string ScaleFileText { get; init; }

        /// <summary>
        /// The Scala keyboard mapping file's contents, verbatim, or null when the
        /// tuning uses the linear mapping — degrees onto keys one for one from key 60,
        /// with key 69 at 440 Hz. Most scale files in circulation come without one.
        /// </summary>
        public string? KeyboardMappingFileText { get; init; }

        /// <summary>Name of the file the scale text was read from, kept for display. Null when typed in.</summary>
        public string? ScaleFileName { get; init; }

        /// <summary>Name of the file the mapping text was read from, kept for display. Null when typed in or absent.</summary>
        public string? KeyboardMappingFileName { get; init; }

        public DateTime? CreatedUtc { get; init; }

        /// <inheritdoc />
        public string EditorKey => "Tuning";

        /// <summary>True when this asset carries a keyboard mapping of its own.</summary>
        public bool HasKeyboardMapping => !string.IsNullOrWhiteSpace(KeyboardMappingFileText);

        /// <summary>
        /// The 128 pitches this tuning gives the MIDI keys. Derived from the stored
        /// text every time, since the text is what is stored and what may be edited.
        /// Throws <see cref="ScalaFormatException"/> when either file cannot be read —
        /// use <see cref="TryBuildTuningTable"/> where a bad asset must not throw.
        /// </summary>
        public TuningTable BuildTuningTable()
        {
            var scale = ScalaScale.ParseText(ScaleFileText, ScaleFileName);
            var mapping = HasKeyboardMapping
                ? ScalaKeyboardMapping.ParseText(KeyboardMappingFileText!, KeyboardMappingFileName)
                : ScalaKeyboardMapping.Linear();

            return ScalaTuningBuilder.Build(scale, mapping, ResourceNameId);
        }

        /// <summary>
        /// <see cref="BuildTuningTable"/> without the throw: false with a readable
        /// reason when either file is malformed. An asset can only become malformed by
        /// being edited, so every surface that edits one uses this.
        /// </summary>
        public bool TryBuildTuningTable(out TuningTable? table, out string? error)
        {
            try
            {
                table = BuildTuningTable();
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                table = null;
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// One line naming what this tuning is — degree count, the interval it repeats
        /// at, and the frequency that anchors it — or the reason it cannot be read.
        /// Built on demand rather than stored, so it can never disagree with the text.
        /// </summary>
        public string DescribeBriefly()
        {
            try
            {
                var scale = ScalaScale.ParseText(ScaleFileText, ScaleFileName);
                var mapping = HasKeyboardMapping
                    ? ScalaKeyboardMapping.ParseText(KeyboardMappingFileText!, KeyboardMappingFileName)
                    : ScalaKeyboardMapping.Linear();

                var mappingNote = HasKeyboardMapping ? "mapped" : "linear mapping";
                return $"{scale.DegreeCount} degrees  ·  repeats at {scale.PeriodCents:0.###} cents  ·  " +
                       $"key {mapping.ReferenceNote} = {mapping.ReferenceFrequencyHz:0.###} Hz  ·  {mappingNote}";
            }
            catch (Exception ex)
            {
                return $"cannot be read — {ex.Message}";
            }
        }

        /// <summary>
        /// Reads both files off disk into a new asset. The keyboard mapping path may be
        /// null, which means the linear mapping. Both files are validated here, so an
        /// asset that reaches the registry is one that could be read at least once.
        /// </summary>
        public static TuningAsset FromFiles(string name, string scaleFilePath, string? keyboardMappingFilePath = null)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A tuning needs a name.", nameof(name));

            var scaleText = System.IO.File.ReadAllText(scaleFilePath);
            string? mappingText = null;
            if (!string.IsNullOrWhiteSpace(keyboardMappingFilePath))
                mappingText = System.IO.File.ReadAllText(keyboardMappingFilePath);

            var asset = new TuningAsset
            {
                ResourceNameId = name.Trim(),
                ScaleFileText = scaleText,
                KeyboardMappingFileText = mappingText,
                ScaleFileName = System.IO.Path.GetFileName(scaleFilePath),
                KeyboardMappingFileName = string.IsNullOrWhiteSpace(keyboardMappingFilePath)
                    ? null
                    : System.IO.Path.GetFileName(keyboardMappingFilePath),
                CreatedUtc = DateTime.UtcNow
            };

            // Parse now so a file that cannot be read is refused at the door rather
            // than at the moment someone tries to hear it.
            asset.BuildTuningTable();
            return asset;
        }

        /// <summary>
        /// Standard equal temperament as a tuning asset — twelve equal divisions of the
        /// octave, key 69 at 440 Hz. This is what a composition sounds in when no
        /// tuning was ever chosen for it, and what the tuning library holds as its one
        /// built-in entry.
        /// </summary>
        public static TuningAsset EqualTemperament(string name = "12-tone equal temperament")
        {
            return new TuningAsset
            {
                ResourceNameId = name,
                ScaleFileText = EqualTemperamentScaleFileText,
                KeyboardMappingFileText = null,
                ScaleFileName = null,
                KeyboardMappingFileName = null,
                CreatedUtc = null
            };
        }

        /// <summary>
        /// Equal temperament written as an ordinary Scala scale file, so the built-in
        /// entry is the same kind of thing as every other entry and is read by the same
        /// path. Nothing about it is special-cased.
        /// </summary>
        private const string EqualTemperamentScaleFileText = """
            12-tone equal temperament
             12
             100.00000
             200.00000
             300.00000
             400.00000
             500.00000
             600.00000
             700.00000
             800.00000
             900.00000
             1000.00000
             1100.00000
             2/1
            """;
    }
}
