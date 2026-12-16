using System.Diagnostics;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators
{
    /// <summary>
    /// **LEGACY PLACEHOLDER GENERATOR** - Creates dummy deep structure for visualization testing.
    /// 
    /// ⚠️ THIS IS NOT THE BLACKBOARD-DRIVEN DEEP STRUCTURE SYSTEM ⚠️
    /// 
    /// This generator creates a **fake sheaf hierarchy** directly without using the blackboard
    /// system described in `md files\BLACKBOARD_SYSTEM.md`.
    /// 
    /// **What this generator does:**
    /// - Creates a dummy tree of sheaves (Structural → Phrase → Measure hierarchy)
    /// - Places sheaves directly via `composition.PlaceSheaf()` without abstractions
    /// - Generates simple melody notes for surface channels
    /// - Useful for testing the Deep Structure 3D visualization
    /// 
    /// **What the REAL blackboard system should do:**
    /// - Abstractions (like `CompositionRoot`, `TempoFunctionAbstraction`, etc.) construct sheaves
    /// - Goals are pushed to the blackboard with `SheafId` linking to sheaves
    /// - Execution is direct/synchronous via `abstraction.Construct(board, span)`
    /// - Sheaves are placed automatically when goals are enqueued (via `EnqueueGoal`)
    /// - The Deep Structure window visualizes the sheaf tree built by abstractions
    /// 
    /// **Future work:**
    /// Replace this generator with true blackboard-driven construction where abstractions
    /// create and place sheaves based on constraints and dependencies, building the tree
    /// bottom-up through goal-driven reasoning.
    /// 
    /// See: `md files\BLACKBOARD_SYSTEM.md` for the architecture this should follow.
    /// See: `Models\CompositionRoot.cs`, `Models\TempoFunctionAbstraction.cs` for example abstractions.
    /// </summary>
    public class DeepStructureGenerator : ICompositionGenerator
    {
        public string GeneratorName => "Deep Structure Generator";

        public async Task<GenerationResult> GenerateAsync(
            Composition composition,
            GenerationContext context,
            IProgress<GenerationProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            int eventsGenerated = 0;
            var channelsAffected = new HashSet<int>();

            try
            {
                // Phase 1: Generate deep structure as Sheaf hierarchy
                progress?.Report(new GenerationProgress
                {
                    StatusMessage = "Phase 1: Building sheaf hierarchy...",
                    CurrentMeasure = 0,
                    TotalMeasures = context.EndMeasure - context.StartMeasure + 1
                });

                var structuralSheaves = await BuildSheafHierarchyAsync(
                    composition,
                    context,
                    cancellationToken);

                if (cancellationToken.IsCancellationRequested)
                {
                    return CreateCancelledResult(eventsGenerated, channelsAffected.Count);
                }

                // Lateral motif branch from root level spanning the entire measure range
                var rootStart = context.StartMeasure;
                var rootEnd = context.EndMeasure;
                var (rootOffset, rootLength) = (composition.GetMeasure(rootStart)?.StartTime ?? 0,
                    (composition.GetMeasure(rootEnd)?.EndTime ?? 0) - (composition.GetMeasure(rootStart)?.StartTime ?? 0));
                var motifLayer = new Sheaf
                {
                    Name = "Motif Layer",
                    Offset = rootOffset,
                    Length = rootLength,
                    Role = "Motif Layer",
                    BranchIndex = 1 // lateral branch
                };
                composition.PlaceSheaf(motifLayer);

                // Subdivide motif layer into motif spans (e.g., every 2 measures)
                int motifSpan = 2;
                for (int m = rootStart; m <= rootEnd; m += motifSpan)
                {
                    int spanStart = m;
                    int spanEnd = Math.Min(m + motifSpan - 1, rootEnd);
                    var first = composition.GetMeasure(spanStart);
                    var last = composition.GetMeasure(spanEnd);
                    if (first == null || last == null) continue;

                    var motifSheaf = new Sheaf
                    {
                        Name = $"Motif {spanStart}-{spanEnd}",
                        Offset = first.StartTime - (composition.GetMeasure(rootStart)?.StartTime ?? first.StartTime),
                        Length = last.EndTime - first.StartTime,
                        Role = "Motif",
                        BranchIndex = 1
                    };

                    // Simple abstraction for motif identity
                    motifSheaf.Add(new SimpleAbstraction($"motif-{spanStart}-{spanEnd}", "motif", "deep",
                        new Dictionary<string, object> { ["Measures"] = (spanStart, spanEnd) }));

                    motifLayer.AddChild(motifSheaf);
                }

                // Phase 2: Generate surface events from sheaf hierarchy
                progress?.Report(new GenerationProgress
                {
                    StatusMessage = "Phase 2: Generating surface events...",
                    CurrentMeasure = 0,
                    TotalMeasures = context.EndMeasure - context.StartMeasure + 1
                });

                eventsGenerated = await GenerateSurfaceFromSheafAsync(
                    composition,
                    context,
                    structuralSheaves,
                    channelsAffected,
                    progress,
                    cancellationToken);

                // Recalculate distances after tree is built
                composition.RecalculateDeepStructureDistances();

                stopwatch.Stop();

                return new GenerationResult
                {
                    Success = true,
                    EventsGenerated = eventsGenerated,
                    MeasuresAffected = context.EndMeasure - context.StartMeasure + 1,
                    ChannelsAffected = channelsAffected.Count,
                    Duration = stopwatch.Elapsed,
                    AdditionalData = new Dictionary<string, object>
                    {
                        ["EventsPerSecond"] = eventsGenerated / Math.Max(0.001, stopwatch.Elapsed.TotalSeconds),
                        ["SheafCount"] = composition.EnumerateAllSheaves().Count()
                    }
                };
            }
            catch (Exception ex)
            {
                return new GenerationResult
                {
                    Success = false,
                    ErrorMessage = $"Deep structure generation failed: {ex.Message}",
                    EventsGenerated = eventsGenerated,
                    ChannelsAffected = channelsAffected.Count
                };
            }
        }

        /// <summary>
        /// Builds the sheaf hierarchy for the composition.
        /// Creates structural sections, phrases, and prepares for surface generation.
        /// </summary>
        private async Task<List<Sheaf>> BuildSheafHierarchyAsync(
            Composition composition,
            GenerationContext context,
            CancellationToken cancellationToken)
        {
            var structuralSheaves = new List<Sheaf>();

            // Get root sheaf
            var rootSheaf = composition.RootSheaf;

            // Create structural sections (A-B-A form for example)
            var sections = DetermineSections(context.StartMeasure, context.EndMeasure);

            foreach (var section in sections)
            {
                // Create structural sheaf for this section
                var structuralSheaf = SheafFactory.CreateStructuralSheaf(
                    $"Section {section.Type}",
                    section.StartMeasure,
                    section.EndMeasure,
                    composition);

                // Store section metadata as simple abstraction
                var sectionAbstraction = new SimpleAbstraction(
                    $"section-{section.Type}",
                    "structure",
                    "deep",
                    new Dictionary<string, object>
                    {
                        ["Type"] = section.Type,
                        ["TonicPitch"] = 60, // C4
                        ["Mode"] = "Major"
                    });
                structuralSheaf.Add(sectionAbstraction);

                // Place in tree
                composition.PlaceSheaf(structuralSheaf);
                structuralSheaves.Add(structuralSheaf);

                // Create phrase-level children within each section
                var phraseMeasures = SubdivideSectionIntoPhrases(section.StartMeasure, section.EndMeasure);
                int phraseIndex = 1;

                foreach (var (phraseStart, phraseEnd) in phraseMeasures)
                {
                    var phraseSheaf = SheafFactory.CreatePhraseSheaf(
                        $"Phrase {section.Type}.{phraseIndex++}",
                        phraseStart,
                        phraseEnd,
                        composition);

                    // Phrase offset is relative to its parent (the structural sheaf)
                    var firstMeasure = composition.GetMeasure(phraseStart);
                    var sectionFirstMeasure = composition.GetMeasure(section.StartMeasure);
                    if (firstMeasure != null && sectionFirstMeasure != null)
                    {
                        phraseSheaf.Offset = firstMeasure.StartTime - sectionFirstMeasure.StartTime;
                    }

                    // Add melodic contour abstraction
                    var contour = GenerateMelodicContour(phraseEnd - phraseStart + 1);
                    var contourAbstraction = new SimpleAbstraction(
                        $"contour-{section.Type}.{phraseIndex}",
                        "melody",
                        "deep",
                        new Dictionary<string, object>
                        {
                            ["Contour"] = contour
                        });
                    phraseSheaf.Add(contourAbstraction);

                    structuralSheaf.AddChild(phraseSheaf);

                    // Decompose phrase into individual measure nodes
                    for (int m = phraseStart; m <= phraseEnd; m++)
                    {
                        var measure = composition.GetMeasure(m);
                        if (measure == null) continue;
                        var measureSheaf = new Sheaf
                        {
                            Name = $"Measure {m}",
                            // Offset relative to the phrase start
                            Offset = measure.StartTime - (firstMeasure?.StartTime ?? measure.StartTime),
                            Length = measure.EndTime - measure.StartTime,
                            Role = "Measure"
                        };
                        phraseSheaf.AddChild(measureSheaf);
                    }
                }
            }

            await Task.Yield(); // Allow cancellation
            return structuralSheaves;
        }

        /// <summary>
        /// Determines section boundaries for the composition.
        /// </summary>
        private List<FormSectionSpan> DetermineSections(int startMeasure, int endMeasure)
        {
            int totalMeasures = endMeasure - startMeasure + 1;
            var sections = new List<FormSectionSpan>();

            if (totalMeasures <= 4)
            {
                // Single section
                sections.Add(new FormSectionSpan { StartMeasure = startMeasure, EndMeasure = endMeasure, Type = "A" });
            }
            else if (totalMeasures <= 8)
            {
                // Two sections
                int mid = startMeasure + totalMeasures / 2 - 1;
                sections.Add(new FormSectionSpan { StartMeasure = startMeasure, EndMeasure = mid, Type = "A" });
                sections.Add(new FormSectionSpan { StartMeasure = mid + 1, EndMeasure = endMeasure, Type = "B" });
            }
            else
            {
                // A-B-A form
                int third = totalMeasures / 3;
                sections.Add(new FormSectionSpan { StartMeasure = startMeasure, EndMeasure = startMeasure + third - 1, Type = "A" });
                sections.Add(new FormSectionSpan { StartMeasure = startMeasure + third, EndMeasure = startMeasure + 2 * third - 1, Type = "B" });
                sections.Add(new FormSectionSpan { StartMeasure = startMeasure + 2 * third, EndMeasure = endMeasure, Type = "A'" });
            }

            return sections;
        }

        /// <summary>
        /// Subdivides a section into 2 or 4 measure phrases.
        /// </summary>
        private List<(int start, int end)> SubdivideSectionIntoPhrases(int startMeasure, int endMeasure)
        {
            var phrases = new List<(int, int)>();
            int sectionLength = endMeasure - startMeasure + 1;
            int phraseLength = sectionLength <= 4 ? 2 : 4;

            int current = startMeasure;
            while (current <= endMeasure)
            {
                int phraseEnd = Math.Min(current + phraseLength - 1, endMeasure);
                phrases.Add((current, phraseEnd));
                current = phraseEnd + 1;
            }

            return phrases;
        }

        /// <summary>
        /// Generates surface events from the sheaf hierarchy.
        /// </summary>
        private async Task<int> GenerateSurfaceFromSheafAsync(
            Composition composition,
            GenerationContext context,
            List<Sheaf> structuralSheaves,
            HashSet<int> channelsAffected,
            IProgress<GenerationProgress>? progress,
            CancellationToken cancellationToken)
        {
            int eventsGenerated = 0;
            var random = new Random(42);

            // Default tonic
            int tonicPitch = 60; // C4

            // Try to get tonic from first structural sheaf
            if (structuralSheaves.Count > 0)
            {
                var firstSection = structuralSheaves[0];
                foreach (var abstraction in firstSection)
                {
                    if (abstraction is SimpleAbstraction simple &&
                        simple.Data.TryGetValue("TonicPitch", out var pitch) &&
                        pitch is int p)
                    {
                        tonicPitch = p;
                        break;
                    }
                }
            }

            // Major scale intervals
            int[] scaleIntervals = { 0, 2, 4, 5, 7, 9, 11, 12 };

            for (int measureNum = context.StartMeasure; measureNum <= context.EndMeasure; measureNum++)
            {
                if (cancellationToken.IsCancellationRequested)
                    break;

                var measure = composition.GetMeasure(measureNum);
                if (measure == null) continue;

                var sig = MeterLookup.SharedTime(measure);
                ulong measureDuration = measure.Duration;

                // Find which sheaf this measure belongs to
                var containingSheaf = composition.GetSheafAtTime(measure.StartTime);

                // Get density from sheaf or use default
                int noteDensity = containingSheaf?.Role == "Phrase" ? 3 : 2;

                foreach (int channelIndex in context.TargetChannels)
                {
                    channelsAffected.Add(channelIndex);
                    var channelBar = measure.GetChannelBar(channelIndex);

                    if (channelBar is not ChannelBar_Voice voiceBar)
                        continue;

                    if (context.Parameters.GetValueOrDefault("ClearExisting", true) as bool? ?? true)
                    {
                        voiceBar.ClearEvents();
                    }

                    // Generate notes
                    ulong currentTime = 0;
                    int currentPitch = tonicPitch;
                    ulong noteDuration = noteDensity > 0 ? (measureDuration / (ulong)noteDensity) : measureDuration;

                    for (int i = 0; i < noteDensity && currentTime < measureDuration; i++)
                    {
                        // Melodic movement based on position in phrase
                        int direction = (measureNum % 4 < 2) ? 1 : -1; // Up first half, down second
                        currentPitch += direction * scaleIntervals[random.Next(1, 4)];
                        currentPitch = Math.Clamp(currentPitch, tonicPitch - 12, tonicPitch + 12);

                        var note = new ZyNote
                        {
                            StartTime = currentTime,
                            MetricChronons = noteDuration,
                            MidiNoteNum = currentPitch,
                            Velocity = 80,
                            Channel = channelIndex,
                            MeasureNumber = measureNum,
                            AbsoluteStartTime = measure.StartTime + currentTime,
                            SourceKind = EventSourceKind.Generated,
                            MetricLength = ChrononTime.ToMetricLength(noteDuration)
                        };

                        voiceBar.AddEvent(note, composition);
                        eventsGenerated++;
                        currentTime += noteDuration;
                    }
                }

                progress?.Report(new GenerationProgress
                {
                    CurrentMeasure = measureNum - context.StartMeasure + 1,
                    TotalMeasures = context.EndMeasure - context.StartMeasure + 1,
                    EventsGenerated = eventsGenerated,
                    StatusMessage = $"Phase 2: Generating measure {measureNum}/{context.EndMeasure}"
                });

                await Task.Yield();
            }

            return eventsGenerated;
        }

        /// <summary>
        /// Generates a melodic contour pattern.
        /// </summary>
        private List<ContourPoint> GenerateMelodicContour(int measureCount)
        {
            var contour = new List<ContourPoint>();
            var random = new Random(42);

            for (int i = 0; i < measureCount; i++)
            {
                contour.Add(new ContourPoint
                {
                    Direction = random.Next(-1, 2),
                    Density = random.Next(2, 5)
                });
            }

            return contour;
        }

        private GenerationResult CreateCancelledResult(int eventsGenerated, int channelsCount)
        {
            return new GenerationResult
            {
                Success = false,
                ErrorMessage = "Generation cancelled by user",
                EventsGenerated = eventsGenerated,
                ChannelsAffected = channelsCount
            };
        }
    }

    #region Deep Structure Data Classes

    /// <summary>
    /// Simple abstraction for storing arbitrary data in sheaves.
    /// Used during generation for structural metadata.
    /// </summary>
    public class SimpleAbstraction : Abstraction
    {
        public IReadOnlyDictionary<string, object> Data { get; }

        public SimpleAbstraction(string id, string dimension, string treeId, Dictionary<string, object> data)
            : base(id, dimension, treeId)
        {
            Data = data;
        }

        public override bool CanActivate(IBlackboard board, Span span) => true;
        public override bool ValidateDependencies(IBlackboard board, Span span, out string? reason)
        {
            reason = null;
            return true;
        }

        protected override BuildResult BuildInternal(IBlackboard board, Span span, CancellationToken ct)
        {
            return BuildResult.Ok();
        }
    }

    public class FormSectionSpan
    {
        public int StartMeasure { get; set; }
        public int EndMeasure { get; set; }
        public string Type { get; set; } = string.Empty;
    }

    public class ContourPoint
    {
        public int Direction { get; set; }
        public int Density { get; set; }
    }

    #endregion
}
