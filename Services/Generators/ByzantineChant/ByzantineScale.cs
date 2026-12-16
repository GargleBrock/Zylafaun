using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Zylafaun.Models.Resources.Tunings;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>
/// One of the four theoretical scales the library tunes its formulas in: seven steps in
/// moria (72 moria to the octave; one morion is 16 2/3 cents), counted upward from the
/// scale's own base degree and repeating at the octave. The figures are the 1881
/// Patriarchate committee's, as the research package took them from Panteli and Purwins
/// (2013), Table 1, in its file <c>TheoreticalScaleProfiles.json</c>:
/// <list type="bullet">
///   <item>diatonic from Ni: 12 10 8 12 12 10 8;</item>
///   <item>soft chromatic from Di: 8 14 8 12 8 14 8;</item>
///   <item>hard chromatic from Pa: 6 20 4 12 6 20 4;</item>
///   <item>enharmonic from Ga: 12 12 6 12 12 12 6.</item>
/// </list>
/// These are fixed theoretical scales. They hold no attraction of single notes (elxis) and
/// no change of scale inside a chant, and the package itself calls the repetition at the
/// octave an assumption. The scales the program ships in <c>Resources/Tunings</c> lay all
/// four from Ni; these lay each from its own base, as the library's formulas are tuned.
/// </summary>
public sealed class ByzantineScale
{
    public const int MoriaPerOctave = 72;
    public const double CentsPerMorion = 1200.0 / MoriaPerOctave;

    /// <summary>The degree names upward from Ni.</summary>
    public static readonly IReadOnlyList<string> DegreeNames = new[] { "Ni", "Pa", "Vou", "Ga", "Di", "Ke", "Zo" };

    public static readonly ByzantineScale Diatonic = new("diatonicNi", "Diatonic", 0, new[] { 12, 10, 8, 12, 12, 10, 8 });
    public static readonly ByzantineScale SoftChromatic = new("softChromaticDi", "Soft chromatic", 4, new[] { 8, 14, 8, 12, 8, 14, 8 });
    public static readonly ByzantineScale HardChromatic = new("hardChromaticPa", "Hard chromatic", 1, new[] { 6, 20, 4, 12, 6, 20, 4 });
    public static readonly ByzantineScale Enharmonic = new("enharmonicGa", "Enharmonic", 3, new[] { 12, 12, 6, 12, 12, 12, 6 });

    public static readonly IReadOnlyList<ByzantineScale> All = new[] { Diatonic, SoftChromatic, HardChromatic, Enharmonic };

    /// <summary>The library's name of the scale, for example <c>softChromaticDi</c>.</summary>
    public string Id { get; }
    /// <summary>The name shown to the user.</summary>
    public string Name { get; }
    /// <summary>The degree the steps are counted from, as a scale step from Ni (Di is 4).</summary>
    public int BaseStepFromNi { get; }
    /// <summary>The seven steps in moria, upward from the base degree.</summary>
    public IReadOnlyList<int> StepsMoria { get; }

    private ByzantineScale(string id, string name, int baseStepFromNi, int[] stepsMoria)
    {
        if (stepsMoria.Length != 7 || stepsMoria.Sum() != MoriaPerOctave)
            throw new ArgumentException("A scale is seven steps that sum to 72 moria.", nameof(stepsMoria));
        Id = id;
        Name = name;
        BaseStepFromNi = baseStepFromNi;
        StepsMoria = stepsMoria;
    }

    /// <summary>The scale with the library's name <paramref name="id"/>, or null.</summary>
    public static ByzantineScale? ById(string? id)
        => id == null ? null : All.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));

    /// <summary>A degree name as a scale step from Ni: Ni 0, Pa 1, Vou 2, Ga 3, Di 4, Ke 5,
    /// Zo 6; "Low Zo" is -1 and a name beginning "High" is an octave (7 steps) higher.</summary>
    public static int StepFromNi(string degreeName)
    {
        string name = degreeName.Trim();
        int shift = 0;
        if (name.StartsWith("Low ", StringComparison.OrdinalIgnoreCase)) { shift = -7; name = name[4..]; }
        else if (name.StartsWith("High ", StringComparison.OrdinalIgnoreCase)) { shift = 7; name = name[5..]; }
        if (string.Equals(name, "Nee", StringComparison.OrdinalIgnoreCase)) name = "Ni";
        for (int i = 0; i < DegreeNames.Count; i++)
            if (string.Equals(DegreeNames[i], name, StringComparison.OrdinalIgnoreCase))
                return i + shift;
        throw new ArgumentException($"'{degreeName}' is not a Byzantine degree name.", nameof(degreeName));
    }

    /// <summary>The name of a scale step from Ni, with "Low" or "High" outside the octave
    /// from Ni to Zo: -1 is "Low Zo", 7 is "High Ni".</summary>
    public static string NameOfStep(int stepFromNi)
    {
        int octave = FloorDiv(stepFromNi, 7);
        string name = DegreeNames[stepFromNi - 7 * octave];
        return octave switch
        {
            0 => name,
            < 0 => (octave == -1 ? "Low " : $"Low({-octave}) ") + name,
            _ => (octave == 1 ? "High " : $"High({octave}) ") + name,
        };
    }

    /// <summary>The height of a scale step above Ni in moria (negative below Ni).</summary>
    public int MoriaFromNi(int stepFromNi) => FromBase(stepFromNi - BaseStepFromNi) - FromBase(-BaseStepFromNi);

    /// <summary>The height in moria of the step <paramref name="degree"/> scale steps from a
    /// final standing <paramref name="finalStepFromNi"/> steps from Ni, counted from that
    /// final. This is the library's <c>theoreticalFinalRelativeMoria</c>.</summary>
    public int MoriaFromFinal(int finalStepFromNi, int degree)
        => MoriaFromNi(finalStepFromNi + degree) - MoriaFromNi(finalStepFromNi);

    // Moria from the base degree to the step k scale steps from it, k of either sign.
    private int FromBase(int k)
    {
        int octave = FloorDiv(k, 7);
        int within = k - 7 * octave;
        int sum = octave * MoriaPerOctave;
        for (int i = 0; i < within; i++) sum += StepsMoria[i];
        return sum;
    }

    private static int FloorDiv(int a, int b) => (a >= 0 ? a : a - b + 1) / b;

    // ── The scale on the keyboard ────────────────────────────────────────────

    /// <summary>The MIDI key Ni is written on: middle C, as in the shipped Byzantine tunings.</summary>
    public const int NiKey = 60;

    private static readonly int[] WhiteKeySemitones = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>The white key that holds a scale step from Ni: Ni on middle C (key 60), Pa on
    /// D, and so on, octave by octave. The key's SOUNDING pitch is the scale's, set by
    /// <see cref="BuildTuning"/>; its name on the keyboard is only where the note is written.</summary>
    public static int KeyOfStep(int stepFromNi)
    {
        int octave = FloorDiv(stepFromNi, 7);
        return NiKey + 12 * octave + WhiteKeySemitones[stepFromNi - 7 * octave];
    }

    /// <summary>The scale file (.scl) text: the seven degrees from Ni, in cents.</summary>
    public string ScaleFileText()
    {
        var sb = new StringBuilder();
        sb.Append("! ").Append(TuningName).Append(".scl\r\n!\r\n");
        sb.Append("Byzantine chant, ").Append(Name.ToLowerInvariant())
          .Append(" scale as the St Anthony formula library tunes it: steps ")
          .Append(string.Join("-", StepsMoria)).Append(" moria upward from ").Append(DegreeNames[BaseStepFromNi])
          .Append(", on the 72-morion octave; written here from Ni.\r\n");
        sb.Append(" 7\r\n!\r\n");
        for (int step = 1; step <= 6; step++)
            sb.Append(' ').Append((MoriaFromNi(step) * CentsPerMorion).ToString("0.000000", CultureInfo.InvariantCulture)).Append("\r\n");
        sb.Append(" 2/1\r\n");
        return sb.ToString();
    }

    /// <summary>The frequency of Ni (middle C) in the diatonic scale: middle C as it stands
    /// when A is 440 Hz.</summary>
    public const double DiatonicNiHz = 261.625565;

    /// <summary>
    /// The height of a scale step in moria above the DIATONIC Ni (middle C), as the tuning
    /// sounds it. The pitch level of a scale is a choice this program makes, not the
    /// library's: each scale's base degree stands where the diatonic scale has that degree
    /// (the soft chromatic Di on the diatonic Di, the hard chromatic Pa on the diatonic Pa,
    /// the enharmonic Ga on the diatonic Ga), so that a final keeps its pitch from one scale
    /// to another. Only the hard chromatic scale's Ni then differs from middle C: it stands 4
    /// moria under its Pa, 8 moria above middle C.
    /// </summary>
    public int SoundingMoriaFromDiatonicNi(int stepFromNi)
        => MoriaFromNi(stepFromNi) - MoriaFromNi(BaseStepFromNi) + Diatonic.MoriaFromNi(BaseStepFromNi);

    /// <summary>The keyboard mapping file (.kbm) text: the seven degrees on the white keys
    /// (the mapping the shipped Byzantine tunings carry), the black keys silent, and the
    /// scale's base degree at its diatonic pitch (<see cref="SoundingMoriaFromDiatonicNi"/>).</summary>
    public string KeyboardMappingFileText()
    {
        int referenceKey = KeyOfStep(BaseStepFromNi);
        double referenceHz = DiatonicNiHz * Math.Pow(2.0, (double)Diatonic.MoriaFromNi(BaseStepFromNi) / MoriaPerOctave);
        return string.Join("\r\n", new[]
        {
            "! The seven Byzantine degrees Ni Pa Vou Ga Di Ke Zo on the seven white keys from middle C upward. The black keys sound nothing.",
            "!",
            "! Size of the repeating pattern, in keys:", " 12",
            "! First MIDI key to retune:", " 0",
            "! Last MIDI key to retune:", " 127",
            "! Middle key, where the first entry of the pattern lands:", " 60",
            $"! Reference key, whose frequency the next line states: the key of {DegreeNames[BaseStepFromNi]}, the degree this scale is counted from.",
            " " + referenceKey.ToString(CultureInfo.InvariantCulture),
            $"! Frequency for that key, in Hz: {DegreeNames[BaseStepFromNi]} as the diatonic scale has it above a middle C of {DiatonicNiHz.ToString(CultureInfo.InvariantCulture)} Hz.",
            " " + referenceHz.ToString("0.000000", CultureInfo.InvariantCulture),
            "! Scale degree counted as the formal octave:", " 7",
            "! The pattern. A number is the scale degree that key sounds; x is a key that sounds nothing.",
            " 0", " x", " 1", " x", " 2", " 3", " x", " 4", " x", " 5", " x", " 6", "",
        });
    }

    /// <summary>The tuning's name: "Byzantine soft chromatic from Di (formula library)".</summary>
    public string TuningName => $"Byzantine {Name.ToLowerInvariant()} from {DegreeNames[BaseStepFromNi]} (formula library)";

    /// <summary>This scale as a tuning asset a composition can hold: the scale file and the
    /// white-key mapping together.</summary>
    public TuningAsset BuildTuning() => new()
    {
        ResourceNameId = TuningName,
        ScaleFileText = ScaleFileText(),
        KeyboardMappingFileText = KeyboardMappingFileText(),
        ScaleFileName = TuningName + ".scl",
        KeyboardMappingFileName = "Byzantine white keys.kbm",
    };
}
