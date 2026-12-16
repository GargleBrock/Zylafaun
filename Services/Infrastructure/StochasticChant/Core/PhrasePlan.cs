using System.Collections.Generic;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Defines the macro-structure of the chant.
    /// Phrase shape must be defined before note generation begins.
    /// </summary>
    public class PhrasePlan
    {
        /// <summary>
        /// Total number of phrases in the chant.
        /// </summary>
        public int NumPhrases { get; set; } = 1;

        /// <summary>
        /// Definitions for each phrase.
        /// </summary>
        public List<PhraseDefinition> Phrases { get; set; } = new();

        /// <summary>
        /// Validates the phrase plan.
        /// </summary>
        public bool Validate(out string error)
        {
            if (NumPhrases != Phrases.Count)
            {
                error = $"NumPhrases ({NumPhrases}) does not match Phrases.Count ({Phrases.Count})";
                return false;
            }

            for (int i = 0; i < Phrases.Count; i++)
            {
                if (!Phrases[i].Validate(out string phraseError))
                {
                    error = $"Phrase {i}: {phraseError}";
                    return false;
                }
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Creates a simple single-phrase plan.
        /// </summary>
        public static PhrasePlan CreateSimple(int noteCount, string endingCadenceId)
        {
            return new PhrasePlan
            {
                NumPhrases = 1,
                Phrases = new List<PhraseDefinition>
                {
                    new PhraseDefinition
                    {
                        TargetNoteCount = noteCount,
                        EndingCadenceId = endingCadenceId
                    }
                }
            };
        }
    }

    /// <summary>
    /// Defines a single phrase within the chant.
    /// </summary>
    public class PhraseDefinition
    {
        /// <summary>
        /// Target number of notes in this phrase (excluding cadence).
        /// </summary>
        public int TargetNoteCount { get; set; } = 20;

        /// <summary>
        /// Zone ratios define the proportion of the phrase devoted to each zone.
        /// Must sum to 1.0.
        /// </summary>
        public ZoneRatios ZoneRatios { get; set; } = new();

        /// <summary>
        /// Position of apex (climax) within phrase, 0.0 = start, 1.0 = end.
        /// </summary>
        public float ApexPosition { get; set; } = 0.6f;

        /// <summary>
        /// Target pitch degree for the apex (relative to final).
        /// </summary>
        public int ApexTargetDegree { get; set; } = 5;

        /// <summary>
        /// ID of the cadence formula to use at phrase end.
        /// Must match a CadenceFormula.Id in the ModeProfile.CadenceLibrary.
        /// </summary>
        public string EndingCadenceId { get; set; } = string.Empty;

        /// <summary>
        /// Validates this phrase definition.
        /// </summary>
        public bool Validate(out string error)
        {
            if (TargetNoteCount < 5)
            {
                error = "TargetNoteCount must be at least 5";
                return false;
            }

            if (ApexPosition < 0.0f || ApexPosition > 1.0f)
            {
                error = "ApexPosition must be between 0.0 and 1.0";
                return false;
            }

            if (!ZoneRatios.Validate(out string zoneError))
            {
                error = $"ZoneRatios: {zoneError}";
                return false;
            }

            if (string.IsNullOrWhiteSpace(EndingCadenceId))
            {
                error = "EndingCadenceId cannot be empty";
                return false;
            }

            error = string.Empty;
            return true;
        }

        /// <summary>
        /// Gets the zone for a given note index within the phrase.
        /// </summary>
        public PhraseZone GetZoneForNoteIndex(int noteIndex)
        {
            if (noteIndex < 0 || noteIndex >= TargetNoteCount)
                return PhraseZone.Termination;

            float position = (float)noteIndex / TargetNoteCount;

            float intonationEnd = ZoneRatios.Intonation;
            float recitationEnd = intonationEnd + ZoneRatios.Recitation;
            float mediationEnd = recitationEnd + ZoneRatios.Mediation;

            if (position < intonationEnd)
                return PhraseZone.Intonation;
            else if (position < recitationEnd)
                return PhraseZone.Recitation;
            else if (position < mediationEnd)
                return PhraseZone.Mediation;
            else
                return PhraseZone.Termination;
        }
    }

    /// <summary>
    /// Zone ratios for phrase structure.
    /// </summary>
    public class ZoneRatios
    {
        /// <summary>
        /// Proportion for Intonation zone (phrase opening).
        /// </summary>
        public float Intonation { get; set; } = 0.15f;

        /// <summary>
        /// Proportion for Recitation zone (stable middle zone).
        /// </summary>
        public float Recitation { get; set; } = 0.50f;

        /// <summary>
        /// Proportion for Mediation zone (transition to ending).
        /// </summary>
        public float Mediation { get; set; } = 0.20f;

        /// <summary>
        /// Proportion for Termination zone (cadential approach).
        /// </summary>
        public float Termination { get; set; } = 0.15f;

        /// <summary>
        /// Validates that zone ratios sum to 1.0 (within tolerance).
        /// </summary>
        public bool Validate(out string error)
        {
            float sum = Intonation + Recitation + Mediation + Termination;
            if (System.Math.Abs(sum - 1.0f) > 0.001f)
            {
                error = $"Zone ratios must sum to 1.0 (current sum: {sum})";
                return false;
            }

            if (Intonation < 0 || Recitation < 0 || Mediation < 0 || Termination < 0)
            {
                error = "Zone ratios cannot be negative";
                return false;
            }

            error = string.Empty;
            return true;
        }
    }

    /// <summary>
    /// Phrase zones within a chant phrase.
    /// </summary>
    public enum PhraseZone
    {
        Intonation,   // Opening gesture
        Recitation,   // Stable middle zone on dominant
        Mediation,    // Transitional zone
        Termination   // Cadential approach
    }
}
