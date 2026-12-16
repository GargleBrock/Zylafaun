using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>The place in the chant a node of its tree stands for.</summary>
/// <param name="Phrase">The phrase, counted from 0; null = the whole chant.</param>
/// <param name="Formula">The formula within the phrase, counted from 0;
/// <see cref="Recitation"/> = the syllables recited before the first formula; null = the whole phrase.</param>
public sealed record ByzantineTreePlace(int? Phrase, int? Formula)
{
    /// <summary>The same number a recited note carries (<see cref="ByzantineChantNote.FormulaIndex"/>).</summary>
    public const int Recitation = -1;
}

/// <summary>
/// Builds the Navigator tree of a Byzantine chant (D582): the chant is the root, its phrases
/// grow from it, and the formulas of each phrase grow from the phrase, the leaves nearest the
/// surface. The notes are not nodes. A node's length is its sounding time, so the tree and the
/// chant's notes keep the same time; the rest before a phrase belongs to that phrase's first
/// formula, so that every node is covered by its children without a gap (D571).
/// </summary>
public static class ByzantineChantTree
{
    public const string ChantRole = "Chant";
    public const string PhraseRole = "Phrase";
    public const string FormulaRole = "Formula";
    public const string RecitationRole = "Recitation";

    private const int BeatsOfAnEmptyPhrase = 16;

    /// <param name="form">The form the chant is made in.</param>
    /// <param name="phrases">The phrases in order; null = a phrase that holds no formulas yet,
    /// which is a node with nothing growing from it.</param>
    /// <param name="restBeatsBetweenPhrases">Beats of silence between two phrases.</param>
    /// <param name="title">The chant's name; blank takes the form's.</param>
    /// <param name="idPrefix">What the ids of the nodes begin with; the same prefix gives the
    /// same place the same id.</param>
    public static DeepStructureNode Build(ByzantineModeForm form, IReadOnlyList<ByzantinePhrase?> phrases,
        int restBeatsBetweenPhrases, string? title, string idPrefix)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(phrases);
        const ulong beat = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        var root = new DeepStructureNode
        {
            Id = idPrefix, Name = string.IsNullOrWhiteSpace(title) ? form.DisplayName : title.Trim(),
            Role = ChantRole, SourceNode = new ByzantineTreePlace(null, null),
        };
        string NameOf(int degree) => ByzantineScale.NameOfStep(form.FinalStepFromNi + degree);

        for (int p = 0; p < phrases.Count; p++)
        {
            var built = phrases[p];
            var phrase = new DeepStructureNode
            {
                Id = $"{idPrefix}.{p}",
                Name = built == null ? $"Phrase {p + 1}" : $"Phrase {p + 1} to {NameOf(built.ExitDegree)}",
                Role = PhraseRole, Offset = root.Length, SourceNode = new ByzantineTreePlace(p, null),
            };
            ulong rest = p == 0 ? 0 : beat * (ulong)Math.Max(0, restBeatsBetweenPhrases);

            void Grow(int formula, string name, string role, ulong length)
            {
                if (phrase.Children.Count == 0) length += rest;
                phrase.AddChild(new DeepStructureNode
                {
                    Id = $"{phrase.Id}.{formula}", Name = name, Role = role, IsSurface = true,
                    Offset = phrase.Length, Length = length, SourceNode = new ByzantineTreePlace(p, formula),
                });
                phrase.Length += length;
            }

            if (built == null) phrase.Length = rest + beat * BeatsOfAnEmptyPhrase;
            else
            {
                if (built.RecitedSyllables > 0)
                    Grow(ByzantineTreePlace.Recitation, $"Recitation on {NameOf(built.StartDegree)}", RecitationRole,
                        beat * (ulong)built.RecitedSyllables);
                for (int f = 0; f < built.Formulas.Length; f++)
                {
                    var formula = built.Formulas[f];
                    ulong length = 0;
                    foreach (var d in formula.Durations) length += beat * (ulong)d.Numerator / (ulong)d.Denominator;
                    Grow(f, $"{PartName(ByzantineChantAssembler.DefaultRoleOf(formula))} to {NameOf(formula.ExitDegree)}", FormulaRole, length);
                }
            }
            root.AddChild(phrase);
            root.Length += phrase.Length;
        }

        Finish(root);
        return root;
    }

    /// <summary>
    /// The tree of a composition that holds one chant. A chant is an asset and not a composition
    /// (D583): the composition is the root, and the chant, named after its staff (D581), grows from it.
    /// </summary>
    public static DeepStructureNode BuildForComposition(ByzantineChant chant, int restBeatsBetweenPhrases, string title, string staff)
    {
        var inside = Build(chant.Form, chant.Phrases, restBeatsBetweenPhrases, staff, Guid.NewGuid().ToString("N"));
        var root = new DeepStructureNode { Name = title, Role = "Foundation", Length = inside.Length };
        root.AddChild(inside);
        foreach (var node in inside.SelfAndDescendants())
            foreach (var child in node.Children) child.DepthFromRoot = node.DepthFromRoot + 1;
        root.BuildNavigationLinks();
        root.CalculateDistanceToSurface();
        return root;
    }

    private static string PartName(ByzantineFormulaRole role)
        => role == ByzantineFormulaRole.SemiFinal ? "Semi-final" : role.ToString();

    // A phrase is filled before it joins the root, so the depths are counted here.
    private static void Finish(DeepStructureNode root)
    {
        foreach (var phrase in root.Children)
            foreach (var formula in phrase.Children)
                formula.DepthFromRoot = phrase.DepthFromRoot + 1;
        root.BuildNavigationLinks();
        root.CalculateDistanceToSurface();
    }
}

/// <summary>
/// The tree of the chant in the Byzantine chant studio, or of a saved one shown in the piano
/// roll, as the Navigator takes it. <see cref="Rebuild"/> keeps the tree to the chant; the
/// Navigator redraws when <see cref="RootNode"/> changes.
/// </summary>
public sealed class ByzantineChantTreeRoot : INavigableTreeRoot, INotifyPropertyChanged
{
    private readonly string _idPrefix = Guid.NewGuid().ToString("N");
    private string _chant;
    private ByzantineChantRecipe? _lastAsked;
    private bool _lastAnswer;

    public ByzantineChantTreeRoot(ByzantineChantDraft draft, string? title)
    {
        ArgumentNullException.ThrowIfNull(draft);
        _chant = WhatSounds(draft.ToRecipe(0));
        RootNode = TreeOf(draft, title);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DisplayName => RootNode.Name;
    public DeepStructureNode RootNode { get; private set; }
    public NavigableRootKind RootKind => NavigableRootKind.Resource;
    public void RecalculateDeepStructureDistances() => RootNode.CalculateDistanceToSurface();

    /// <summary>Builds the tree anew where the chant or its name is no longer what the tree
    /// shows. True when it did.</summary>
    public bool Rebuild(ByzantineChantDraft draft, string? title)
    {
        string chant = WhatSounds(draft.ToRecipe(0));
        var tree = TreeOf(draft, title);
        if (chant == _chant && tree.Name == RootNode.Name) return false;
        _chant = chant;
        _lastAsked = null;
        RootNode = tree;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RootNode)));
        return true;
    }

    /// <summary>True when this is the tree of the chant saved in <paramref name="recipe"/>, so
    /// that a time in the one is the same time in the other.</summary>
    public bool IsTreeOf(ByzantineChantRecipe? recipe)
    {
        if (recipe == null) return false;
        if (!ReferenceEquals(recipe, _lastAsked))
        {
            _lastAnswer = WhatSounds(recipe) == _chant;
            _lastAsked = recipe;
        }
        return _lastAnswer;
    }

    /// <summary>The node of a place in the chant, or null.</summary>
    public DeepStructureNode? NodeAt(int? phrase, int? formula)
    {
        var place = new ByzantineTreePlace(phrase, formula);
        return RootNode.SelfAndDescendants().FirstOrDefault(n => place.Equals(n.SourceNode));
    }

    private DeepStructureNode TreeOf(ByzantineChantDraft draft, string? title)
        => ByzantineChantTree.Build(draft.Form, draft.Phrases.Select(p => p.Built).ToList(), draft.RestBeatsBetweenPhrases, title, _idPrefix);

    // What fixes the notes and their times: the form, the rests, and each phrase's formulas.
    private static string WhatSounds(ByzantineChantRecipe recipe)
        => $"{recipe.ProfileId}/{recipe.RestBeatsBetweenPhrases}/"
           + string.Join("/", recipe.Phrases.Select(p => $"{p.StartDegree},{p.RecitedSyllables},{string.Join(",", p.Formulas)}"));
}
