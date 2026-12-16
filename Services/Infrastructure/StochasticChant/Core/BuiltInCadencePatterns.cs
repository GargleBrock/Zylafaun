using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    public static class BuiltInCadencePatterns
    {
        public static CadencePattern DorianAuthentic => new()
        {
            Id = "dorian-authentic",
            Name = "Dorian Authentic",
            DegreeSequence = new List<int> { 2, 1, 0 },
            PreferredApproachDirection = 1,
            Weight = 2.0f
        };

        public static CadencePattern SimpleDescent => new()
        {
            Id = "simple-descent",
            Name = "Simple Descent",
            DegreeSequence = new List<int> { 2, 1, 0 },
            PreferredApproachDirection = 1,
            Weight = 1.5f
        };

        public static CadencePattern DirectToFinal => new()
        {
            Id = "direct-final",
            Name = "Direct to Final",
            DegreeSequence = new List<int> { 1, 0 },
            PreferredApproachDirection = 1,
            Weight = 1.0f
        };

        public static CadencePattern PhrygianHalf => new()
        {
            Id = "phrygian-half",
            Name = "Phrygian Half",
            DegreeSequence = new List<int> { -1, 0 },
            PreferredApproachDirection = -1,
            Weight = 1.0f
        };

        public static CadencePattern ExtendedAuthentic => new()
        {
            Id = "extended-authentic",
            Name = "Extended Authentic",
            DegreeSequence = new List<int> { 3, 2, 1, 0 },
            PreferredApproachDirection = 1,
            Weight = 1.5f,
            AllowedOrnamentPrefixLength = 1
        };

        /// <summary>Lands on the mode's OWN dominant degree, approached rising
        /// from a third below (the shape of the old fixed {3,5} sequence). The
        /// old parameterless form assumed every mode's dominant was degree 5,
        /// which is true only of Phrygian.</summary>
        public static CadencePattern ToDominant(int dominantDegree) => new()
        {
            Id = "to-dominant",
            Name = "To Dominant",
            DegreeSequence = new List<int> { dominantDegree - 2, dominantDegree },
            PreferredApproachDirection = 1,
            Weight = 1.5f
        };

        public static CadencePattern UpperMediation => new()
        {
            Id = "upper-mediation",
            Name = "Upper Mediation",
            DegreeSequence = new List<int> { 5, 7 },
            PreferredApproachDirection = 1,
            Weight = 1.2f
        };

        public static CadencePattern SubdominantPause => new()
        {
            Id = "subdominant-pause",
            Name = "Subdominant Pause",
            DegreeSequence = new List<int> { 2, 3 },
            PreferredApproachDirection = 1,
            Weight = 1.0f
        };

        public static CadencePattern RecitationHold => new()
        {
            Id = "recitation-hold",
            Name = "Recitation Hold",
            DegreeSequence = new List<int> { 5, 5 },
            PreferredApproachDirection = 0,
            Weight = 1.0f
        };
    }
}
