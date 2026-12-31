using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Styles;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// D583 seventh amendment (2026-12-25, his words, to "the stored style values are kept and
    /// shown, but not used when you apply again": "Stored values should be used"): the agent a
    /// generated piece holds composes with the style values the piece holds, not with the Style
    /// Library's values of the day.
    /// </summary>
    public static class StoredStyleValues
    {
        /// <summary>The style whose values an agent reads: its own style, or Palestrina's where it
        /// was saved with none (the writing technique's values are his); of a style that has values
        /// for the number of voices the agent composes, those (ruling C209 first amendment).</summary>
        public static string StyleReadBy(CounterpointStyleAgentDefinition agent) =>
            StyleLibrary.Current.NameForVoices(AgentStyleRule.StyleOf(agent) ?? StyleLibrary.Palestrina, agent.NumberOfVoices)!;

        /// <summary>The style whose values of the writing technique By length pitch together an
        /// agent reads: that of its preset, or Palestrina's, by the number of voices, where it has
        /// none.</summary>
        internal static string TechniqueStyleOf(CounterpointStyleAgentDefinition agent) =>
            agent.ResolvedStylePreset?.StyleLabel
            ?? StyleLibrary.Current.NameForVoices(StyleLibrary.Palestrina, agent.NumberOfVoices)!;

        /// <summary>
        /// The agent a piece's generator record holds, as it is applied again: the agent itself,
        /// the record's seed as its seed, and the style values the record keeps. Null where the
        /// record holds no agent.
        /// </summary>
        public static CounterpointStyleAgentDefinition? AgentOf(GeneratorRecord? generator)
        {
            if (generator?.Agent is not { } held) return null;
            IReadOnlyDictionary<string, string>? values = generator.StyleValues is { Count: > 0 } all
                ? all
                // A record of the morning of 2026-12-25 names the changed values only.
                : generator.StyleValuesChanged.ToDictionary(v => v.Path, v => v.Value, StringComparer.Ordinal);
            var agent = held.ToDefinition() with { Seed = generator.Seed, StoredStyleValues = values, StoredEnteredFigures = generator.EnteredFigures };
            // A piece generated on 2026-12-25 or 26 can hold its agent under the name of the
            // collection Late Renaissance polyphony, which is no style; the record itself says
            // the style, Palestrina (D599 third amendment).
            return StyleLibrary.Current.Entry(agent.StyleLabel) is { HoldsStyles: true } && generator.Style.Length > 0
                ? agent with { StyleLabel = generator.Style }
                : agent;
        }

        /// <summary>
        /// Opens the scope in which the agent's stored style values stand in force; a scope
        /// that does nothing for an agent that holds none. Opened around each part of an
        /// application (reading the score, composing, writing the voices), on whatever thread
        /// that part runs.
        /// </summary>
        public static IDisposable Scope(CounterpointStyleAgentDefinition? agent)
        {
            if (agent?.StoredStyleValues is not { } stored) return Nothing.Instance;
            // The figures first: the values name them.
            var figures = StyleLibrary.Current.Figures.ComposeWith(agent.StoredEnteredFigures ?? Array.Empty<Generators.Counterpoint.Figures.EnteredFigure>());
            var scope = StyleLibrary.Current.ComposeWithStoredValues(StyleReadBy(agent), stored, out int notRead);
            if (notRead > 0)
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"The piece's stored style values: {notRead} of {stored.Count} could not be put in force by this program "
                    + "(a value it no longer holds, or refuses); they are passed over.");
            return new Both(scope, figures);
        }

        private sealed class Both : IDisposable
        {
            private readonly IDisposable _values, _figures;
            public Both(IDisposable values, IDisposable figures) { _values = values; _figures = figures; }
            public void Dispose() { _values.Dispose(); _figures.Dispose(); }
        }

        private sealed class Nothing : IDisposable
        {
            public static readonly Nothing Instance = new();
            public void Dispose() { }
        }
    }
}
