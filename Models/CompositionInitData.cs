using Zylafaun.Models.Theory;
using Zylafaun.Models.Pitch;

namespace Zylafaun.Models
{
    // KEY CHANGE / CONTEXT RETROFIT NOTE:
    // This record captures initial defaults only (Title & Creator are identity; others are starting values).
    // Do NOT mutate for mid-piece changes (tempo/key/meter/etc.). Future retrofit will introduce timeline events:
    //   KeyChangeEvent(tick, keyNote, mode), MeterChangeEvent, TempoChangeEvent, ClefChangeEvent.
    // Transposition utility will operate on existing ChannelEvents when early key correction requires pitch shift.
    // See documentation file: md files/KEY_CHANGE_RETROFIT_PLAN.md for detailed steps.
    /// <summary>
    /// Immutable snapshot of initial composition definition values gathered from the dialog.
    /// Only Title and Creator are persistent identity fields; all other values are treated as initial defaults
    /// that may change via later timeline events (tempo, meter, key, etc.).
    /// </summary>
    public sealed record CompositionInitData(
        string Title,
        string Creator,
        int InitialTempo,
        int BeatsPerBar,
        int BeatUnit,
        int MeasureCount,
        int Ppq,
        string KeyNote,
        string KeyMode,
        bool AutoFill,
        int SurfaceChannelCount = 0,  // 0 = let CompositionRoot decide; >0 = user-specified fixed count
        bool StrictMeasureCount = false,  // if true, MeasureCount is absolute; if false, it's a suggestion
        MeterMapDefinition? MeterMap = null, // Embedded meter map for composition portability
        bool MeterSpecified = false, // Whether the user explicitly selected a meter
        Idiom? Idiom = null) // Placeholder: single Idiom for the composition (multi-Idiom not yet supported)
    {
        // Legacy display (kept for now).
        public string KeyDisplay => $"{KeyNote} {KeyMode}";

        // Placeholder display.
        public string? IdiomDisplay => Idiom?.ToString();

        // Only meaningful when MeterSpecified==true.
        public TimeSignature TimeSignature => new(BeatsPerBar, BeatUnit);
    }
}
