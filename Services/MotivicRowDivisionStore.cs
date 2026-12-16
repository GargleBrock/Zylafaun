using System;
using System.IO;
using System.Text.Json;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services
{
    /// <summary>
    /// Persists the Motivic Row Studio's WORKING <see cref="MotivicRowDivision"/>
    /// (his order 2026-08-18, D197: "For now, it just captures and persists all
    /// the data in the Motivic tone row"). ONE working division, written to
    /// LocalApplicationData/Zylafaun/MotivicRowStudio/MotivicRowDivision.json —
    /// the same root the tone-row asset store uses — so the studio's lanes
    /// survive the program closing. MY constructions, flagged in D197: the file
    /// location, and that there is exactly one working division rather than a
    /// named library of them (where divisions are eventually stored is part of
    /// the sketch integration he will show).
    ///
    /// A caller with no window can build, save and load a division through this
    /// class alone (D78); the tab is just the current caller.
    /// </summary>
    public static class MotivicRowDivisionStore
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "MotivicRowStudio");

        private static readonly string DivisionFilePath =
            Path.Combine(StoragePath, "MotivicRowDivision.json");

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
        };

        /// <summary>
        /// Writes the working division. Best-effort: a failed write logs one
        /// Inspector line and the studio carries on — persistence must never
        /// block the work it is preserving.
        /// </summary>
        public static void Save(MotivicRowDivision division)
        {
            try
            {
                Directory.CreateDirectory(StoragePath);
                File.WriteAllText(DivisionFilePath,
                    JsonSerializer.Serialize(division, SerializerOptions));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Motivic Row Division: save FAILED ({ex.Message}) - the studio's state "
                    + "will not survive closing the program.");
            }
        }

        /// <summary>
        /// Reads the working division back, or null when none has been saved
        /// or the file cannot be read (an unreadable file logs one Inspector
        /// line and is treated as absent rather than crashing the tab).
        /// </summary>
        public static MotivicRowDivision? Load()
        {
            try
            {
                if (!File.Exists(DivisionFilePath)) return null;
                return JsonSerializer.Deserialize<MotivicRowDivision>(
                    File.ReadAllText(DivisionFilePath), SerializerOptions);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("TwelveToneRow",
                    $"Motivic Row Division: load FAILED ({ex.Message}) - starting clear.");
                return null;
            }
        }
    }
}
