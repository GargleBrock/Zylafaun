using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>One phrase of a <see cref="ByzantineChantDraft"/>: what is asked of it, and the
/// formulas it holds once built.</summary>
public sealed class ByzantineDraftPhrase
{
    /// <summary>The cadence pitch asked for, in steps from the final; null = free. The chant's
    /// last phrase does not read it: it closes as the form's closing formulas close.</summary>
    public int? CadenceDegree { get; internal set; }
    /// <summary>The accent pattern asked for, one 0 or 1 a syllable; null = none.</summary>
    public string? AccentPattern { get; internal set; }
    /// <summary>A locked phrase keeps its formulas when the chant is generated again.</summary>
    public bool IsLocked { get; internal set; }
    /// <summary>The phrase as built, or null.</summary>
    public ByzantinePhrase? Built { get; internal set; }
}

/// <summary>
/// The chant being worked on in the Byzantine chant studio: a form of the library, the settings
/// of the formula search, and the phrases. Every operation of the studio is here and none needs
/// a window. An operation that cannot be carried out changes nothing and returns the reason in
/// words; one that was carried out returns null.
/// </summary>
public sealed class ByzantineChantDraft
{
    public const int DefaultBeatsPerMinute = 100;
    public const int MinBeatsPerMinute = 40;
    public const int MaxBeatsPerMinute = 208;
    public const int DefaultPhraseCount = 8;
    public const int MaxPhraseCount = 40;
    private const int NoteVelocity = 90;

    private readonly List<ByzantineDraftPhrase> _phrases = new();
    private readonly HashSet<string> _excluded = new(StringComparer.Ordinal);

    public ByzantineChantDraft(ByzantineModeForm form)
    {
        Form = form ?? throw new ArgumentNullException(nameof(form));
        LoadDefaultPhrases();
    }

    public ByzantineModeForm Form { get; private set; }
    public IReadOnlyList<ByzantineDraftPhrase> Phrases => _phrases;
    public int BeatsPerMinute { get; set; } = DefaultBeatsPerMinute;
    public int RestBeatsBetweenPhrases { get; set; } = 1;
    public int MaxFormulasPerPhrase { get; set; } = 3;
    public bool StrictAccents { get; set; } = true;
    public bool ReciteLeadingSyllables { get; set; } = true;
    public int RepeatDistance { get; set; } = 8;

    /// <summary>A chant built outside the studio, as the studio would hold it.</summary>
    public static ByzantineChantDraft FromChant(ByzantineChant chant)
    {
        ArgumentNullException.ThrowIfNull(chant);
        var draft = new ByzantineChantDraft(chant.Form);
        draft._phrases.Clear();
        foreach (var phrase in chant.Phrases)
            draft._phrases.Add(new ByzantineDraftPhrase
            {
                CadenceDegree = phrase.Plan.TargetDegree, AccentPattern = phrase.Plan.AccentPattern, Built = phrase,
            });
        return draft;
    }

    public bool IsBuilt => _phrases.Count > 0 && _phrases.All(p => p.Built != null);

    public ByzantineScale Scale => ByzantineChantSurface.ScaleOf(Form);

    /// <summary>The name of a pitch given in steps from the final.</summary>
    public string NameOf(int degree) => ByzantineScale.NameOfStep(Form.FinalStepFromNi + degree);

    /// <summary>Takes another form: the phrases are the form's default ones, none built, and no
    /// formula is ruled out.</summary>
    public void SelectForm(ByzantineModeForm form)
    {
        Form = form ?? throw new ArgumentNullException(nameof(form));
        _excluded.Clear();
        LoadDefaultPhrases();
    }

    public void ResetSettings()
    {
        MaxFormulasPerPhrase = 3;
        StrictAccents = true;
        ReciteLeadingSyllables = true;
        RepeatDistance = 8;
        RestBeatsBetweenPhrases = 1;
    }

    public void LoadDefaultPhrases()
    {
        _phrases.Clear();
        foreach (var plan in ByzantineChantPlan.Default(Form, DefaultPhraseCount).Phrases)
            _phrases.Add(new ByzantineDraftPhrase { CadenceDegree = plan.TargetDegree });
    }

    // ── The formulas that may be used ────────────────────────────────────────

    /// <summary>The form's formulas that take <paramref name="role"/> in a chant, ruled-out ones included.</summary>
    public IReadOnlyList<ByzantineFormula> FormulasOf(ByzantineFormulaRole role)
        => Form.Formulas.Where(f => ByzantineChantAssembler.DefaultRoleOf(f) == role)
            .OrderBy(f => f.ExitDegree).ThenBy(f => f.VariantId, StringComparer.Ordinal).ToList();

    public bool IsAllowed(ByzantineFormula formula) => !_excluded.Contains(formula.VariantId);

    /// <summary>Allows a formula or rules it out. The phrases already built keep it.</summary>
    public void SetAllowed(ByzantineFormula formula, bool allowed)
    {
        if (allowed) _excluded.Remove(formula.VariantId);
        else _excluded.Add(formula.VariantId);
    }

    /// <summary>The pitches a phrase inside the chant can cadence on, in steps from the final,
    /// lowest first: the pitches the form's allowed medial formulas end on.</summary>
    public IReadOnlyList<int> CadenceDegrees()
        => Form.Formulas.Where(f => IsAllowed(f) && ByzantineChantAssembler.DefaultRoleOf(f) == ByzantineFormulaRole.Medial)
            .Select(f => f.ExitDegree).Distinct().OrderBy(d => d).ToList();

    // ── The phrases ──────────────────────────────────────────────────────────

    /// <summary>Adds a phrase directly before the closing one.</summary>
    public string? AddPhrase()
    {
        if (_phrases.Count >= MaxPhraseCount) return $"A chant holds at most {MaxPhraseCount} phrases.";
        _phrases.Insert(Math.Max(0, _phrases.Count - 1), new ByzantineDraftPhrase());
        return null;
    }

    /// <summary>Removes a phrase. The last phrase closes the chant, so when it is the one
    /// removed, the phrase before it becomes the closing one and must be built again.</summary>
    public string? RemovePhrase(int index)
    {
        if (_phrases.Count <= 1) return "A chant holds at least one phrase.";
        bool wasClosing = index == _phrases.Count - 1;
        _phrases.RemoveAt(index);
        if (wasClosing)
        {
            _phrases[^1].Built = null;
            _phrases[^1].IsLocked = false;
        }
        UnbuildWhereTheJoinIsLost();
        return null;
    }

    // A phrase is written to follow the pitch the phrase before it ends on. An unlocked phrase
    // whose join was lost is no longer built; of two locked ones neither is given up here, and
    // generating says that they do not join.
    private void UnbuildWhereTheJoinIsLost()
    {
        for (int i = 1; i < _phrases.Count; i++)
            if (_phrases[i].Built is { } here && _phrases[i - 1].Built is { } before
                && before.ExitDegree != here.StartDegree && !_phrases[i].IsLocked)
                _phrases[i].Built = null;
    }

    public void SetCadence(int index, int? degree)
    {
        var phrase = _phrases[index];
        if (phrase.CadenceDegree == degree) return;
        phrase.CadenceDegree = degree;
        if (degree is int asked && phrase.Built is { } built && built.ExitDegree != asked) phrase.Built = null;
    }

    /// <summary>Asks an accent pattern of a phrase; null or blank asks none.</summary>
    public string? SetAccentPattern(int index, string? pattern)
    {
        string text = string.Concat((pattern ?? string.Empty).Where(c => !char.IsWhiteSpace(c)));
        if (text.Any(c => c is not ('0' or '1')))
            return "An accent pattern holds only 1 (an accented syllable) and 0 (an unaccented one).";
        var phrase = _phrases[index];
        string? asked = text.Length == 0 ? null : text;
        if (phrase.AccentPattern == asked) return null;
        phrase.AccentPattern = asked;
        if (asked != null && phrase.Built is { } built && built.AccentPattern != asked) phrase.Built = null;
        return null;
    }

    public string? SetLocked(int index, bool locked)
    {
        if (locked && _phrases[index].Built == null) return "Only a phrase that holds formulas can be locked.";
        _phrases[index].IsLocked = locked;
        return null;
    }

    // ── Generating ───────────────────────────────────────────────────────────

    /// <summary>Builds every phrase anew but the locked ones.</summary>
    public string? Generate(int seed) => Build(seed, i => _phrases[i].IsLocked);

    /// <summary>Builds one phrase anew, the others staying as they are; a phrase not yet built
    /// is built with it. Tries further seeds until the phrase differs from what it was.</summary>
    public string? RegeneratePhrase(int index, int seed)
    {
        if (_phrases[index].IsLocked) return $"Phrase {index + 1} is locked.";
        var before = _phrases[index].Built;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            string? failure = Build(unchecked(seed + attempt * 7919), i => i != index && _phrases[i].Built != null);
            if (failure != null) return failure;
            if (before == null || !_phrases[index].Built!.Formulas.SequenceEqual(before.Formulas)) return null;
        }
        return $"No other formulas fit phrase {index + 1} between its neighbors.";
    }

    /// <summary>The formulas that could stand in the place of one: the same part in the phrase,
    /// following the same pitch, ending on the same pitch, and, where the phrase was asked an
    /// accent pattern, fitting the same syllables.</summary>
    public IReadOnlyList<ByzantineFormula> AlternativesTo(int phraseIndex, int formulaIndex)
    {
        if (_phrases[phraseIndex].Built is not { } built) return Array.Empty<ByzantineFormula>();
        var current = built.Formulas[formulaIndex];
        var role = ByzantineChantAssembler.DefaultRoleOf(current);
        string? syllables = null;
        if (_phrases[phraseIndex].AccentPattern != null)
        {
            int at = built.RecitedSyllables + built.Formulas.Take(formulaIndex).Sum(f => f.SyllableCount);
            syllables = built.AccentPattern.Substring(at, current.SyllableCount);
        }
        return Form.Formulas.Where(f => f.VariantId != current.VariantId && IsAllowed(f)
                && ByzantineChantAssembler.DefaultRoleOf(f) == role
                && f.PrecedingDegree == current.PrecedingDegree && f.ExitDegree == current.ExitDegree
                && (syllables == null || (f.SyllableCount == syllables.Length
                    && ByzantineChantAssembler.AccentsFit(f.AccentPattern, syllables, 0, StrictAccents))))
            .OrderBy(f => f.VariantId, StringComparer.Ordinal).ToList();
    }

    /// <summary>Puts another fitting formula, drawn evenly, in the place of one.</summary>
    public string? RegenerateFormula(int phraseIndex, int formulaIndex, int seed)
    {
        var phrase = _phrases[phraseIndex];
        if (phrase.Built is not { } built) return $"Phrase {phraseIndex + 1} holds no formulas.";
        if (phrase.IsLocked) return $"Phrase {phraseIndex + 1} is locked.";
        var others = AlternativesTo(phraseIndex, formulaIndex);
        if (others.Count == 0) return "No other formula follows the same pitch and ends on the same pitch.";
        var formulas = built.Formulas.SetItem(formulaIndex, others[new Random(seed).Next(others.Count)]);
        phrase.Built = built with
        {
            Formulas = formulas,
            AccentPattern = phrase.AccentPattern ?? string.Concat(formulas.Select(f => f.AccentPattern.Replace('X', '0'))),
        };
        return null;
    }

    private string? Build(int seed, Func<int, bool> keeps)
    {
        var plans = ImmutableArray.CreateBuilder<ByzantinePhrasePlan>(_phrases.Count);
        for (int i = 0; i < _phrases.Count; i++)
            plans.Add(new ByzantinePhrasePlan
            {
                Closure = i == _phrases.Count - 1 ? ByzantineClosure.Final : ByzantineClosure.Medial,
                TargetDegree = _phrases[i].CadenceDegree,
                AccentPattern = _phrases[i].AccentPattern,
                Kept = keeps(i) ? _phrases[i].Built : null,
            });
        var chant = ByzantineChantAssembler.Assemble(Form,
            new ByzantineChantPlan { Phrases = plans.ToImmutable(), StartDegree = plans[0].Kept?.StartDegree },
            seed, Settings());
        if (!chant.IsBuilt) return chant.Failure;
        for (int i = 0; i < _phrases.Count; i++) _phrases[i].Built = chant.Phrases[i];
        return null;
    }

    private ByzantineAssemblerSettings Settings() => new()
    {
        MaxFormulasPerPhrase = MaxFormulasPerPhrase,
        StrictAccents = StrictAccents,
        ReciteLeadingSyllables = ReciteLeadingSyllables,
        RepeatDistance = RepeatDistance,
        RoleOf = f => IsAllowed(f) ? ByzantineChantAssembler.DefaultRoleOf(f) : ByzantineFormulaRole.NotUsed,
    };

    // ── The chant's notes, its asset and its recipe ──────────────────────────

    /// <summary>The chant's notes on the keyboard, or an empty list while a phrase is not built.</summary>
    public IReadOnlyList<ByzantineSurfaceNote> Notes()
        => IsBuilt
            ? ByzantineChantSurface.ToNotes(new ByzantineChant
            {
                Form = Form, Seed = 0, Phrases = _phrases.Select(p => p.Built!).ToImmutableArray(),
            }, restBeatsBetweenPhrases: RestBeatsBetweenPhrases)
            : Array.Empty<ByzantineSurfaceNote>();

    /// <summary>The chant as a melody asset: unbarred notes on the white keys, the form's tuning
    /// and the recipe with it.</summary>
    public MelodyAsset BuildAsset(string name, int seed)
    {
        if (!IsBuilt) throw new InvalidOperationException("Every phrase must hold formulas before the chant is saved.");
        var notes = Notes();
        const int beatsPerGuide = 4;
        ulong guide = ChrononTime.CHRONONS_PER_QUARTER_NOTE * beatsPerGuide;
        ulong total = notes[^1].StartChronons + notes[^1].LengthChronons;
        int barCount = (int)((total + guide - 1) / guide);
        var bars = new ChannelBar[barCount];
        for (int b = 0; b < barCount; b++) bars[b] = new ChannelBar_AMetricVoice(channelIndex: 0, measureNumber: b + 1);

        void Place(ChannelEvent e, ulong start)
        {
            int bar = (int)(start / guide);
            e.StartTime = start - (ulong)bar * guide;
            e.Channel = 0;
            e.AbsoluteStartTime = start;
            bars[bar].AddEventDirect(e);
        }

        ulong cursor = 0;
        foreach (var n in notes)
        {
            if (n.StartChronons > cursor)
                Place(new ZyAMRest(0UL, n.StartChronons - cursor, 0) { SourceKind = EventSourceKind.Generated }, cursor);
            Place(new ZyAMNote(0UL, n.LengthChronons, n.Key, NoteVelocity) { SourceKind = EventSourceKind.Generated }, n.StartChronons);
            cursor = n.StartChronons + n.LengthChronons;
        }

        return new MelodyAsset
        {
            Bars = bars.ToImmutableArray(),
            BarKind = SurfaceBarKind.Ametric,
            ResourceNameId = name,
            FinalisMidi = ByzantineScale.KeyOfStep(Form.FinalStepFromNi),
            DefaultTempoBpm = BeatsPerMinute,
            TimeSignature = new TimeSignature(beatsPerGuide, 4),
            TotalChronons = total,
            GeneratedUtc = DateTime.UtcNow,
            GeneratorProvenance = MelodyAsset.GeneratorByzantine,
            Tuning = Scale.BuildTuning(),
            ByzantineRecipe = ToRecipe(seed),
        };
    }

    public ByzantineChantRecipe ToRecipe(int seed) => new()
    {
        ProfileId = Form.ProfileId,
        Seed = seed,
        BeatsPerMinute = BeatsPerMinute,
        RestBeatsBetweenPhrases = RestBeatsBetweenPhrases,
        MaxFormulasPerPhrase = MaxFormulasPerPhrase,
        StrictAccents = StrictAccents,
        ReciteLeadingSyllables = ReciteLeadingSyllables,
        RepeatDistance = RepeatDistance,
        ExcludedFormulas = _excluded.OrderBy(v => v, StringComparer.Ordinal).ToList(),
        Phrases = _phrases.Select(p => new ByzantineRecipePhrase
        {
            CadenceDegree = p.CadenceDegree,
            AccentPattern = p.AccentPattern,
            IsLocked = p.IsLocked,
            StartDegree = p.Built?.StartDegree ?? 0,
            RecitedSyllables = p.Built?.RecitedSyllables ?? 0,
            BuiltAccentPattern = p.Built?.AccentPattern ?? string.Empty,
            Formulas = p.Built?.Formulas.Select(f => f.VariantId).ToList() ?? new List<string>(),
        }).ToList(),
    };

    /// <summary>The chant of a recipe, or null with the reason when the library does not hold
    /// what the recipe names.</summary>
    public static ByzantineChantDraft? FromRecipe(ByzantineFormulaLibrary library, ByzantineChantRecipe recipe, out string? failure)
    {
        var form = library.Form(recipe.ProfileId);
        if (form == null)
        {
            failure = $"The formula library does not hold the form '{recipe.ProfileId}'.";
            return null;
        }
        var byId = form.Formulas.GroupBy(f => f.VariantId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var draft = new ByzantineChantDraft(form)
        {
            BeatsPerMinute = Math.Clamp(recipe.BeatsPerMinute, MinBeatsPerMinute, MaxBeatsPerMinute),
            RestBeatsBetweenPhrases = Math.Max(0, recipe.RestBeatsBetweenPhrases),
            MaxFormulasPerPhrase = Math.Max(1, recipe.MaxFormulasPerPhrase),
            StrictAccents = recipe.StrictAccents,
            ReciteLeadingSyllables = recipe.ReciteLeadingSyllables,
            RepeatDistance = Math.Max(0, recipe.RepeatDistance),
        };
        draft._excluded.UnionWith(recipe.ExcludedFormulas);
        draft._phrases.Clear();
        for (int i = 0; i < recipe.Phrases.Count; i++)
        {
            var saved = recipe.Phrases[i];
            var phrase = new ByzantineDraftPhrase { CadenceDegree = saved.CadenceDegree, AccentPattern = saved.AccentPattern, IsLocked = saved.IsLocked };
            if (saved.Formulas.Count > 0)
            {
                string? missing = saved.Formulas.FirstOrDefault(v => !byId.ContainsKey(v));
                if (missing != null)
                {
                    failure = $"The formula library does not hold the formula '{missing}' of phrase {i + 1}.";
                    return null;
                }
                phrase.Built = new ByzantinePhrase
                {
                    Plan = new ByzantinePhrasePlan
                    {
                        Closure = i == recipe.Phrases.Count - 1 ? ByzantineClosure.Final : ByzantineClosure.Medial,
                        TargetDegree = saved.CadenceDegree, AccentPattern = saved.AccentPattern,
                    },
                    StartDegree = saved.StartDegree,
                    RecitedSyllables = saved.RecitedSyllables,
                    Formulas = saved.Formulas.Select(v => byId[v]).ToImmutableArray(),
                    AccentPattern = saved.BuiltAccentPattern,
                };
            }
            draft._phrases.Add(phrase);
        }
        if (draft._phrases.Count == 0) draft.LoadDefaultPhrases();
        failure = null;
        return draft;
    }
}
