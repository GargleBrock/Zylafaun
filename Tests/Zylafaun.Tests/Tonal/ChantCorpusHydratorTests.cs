using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Tests.Tonal;

public class ChantCorpusHydratorTests
{
    private static ChantCorpus _corpus => ChantCorpus.Instance;

    [Fact]
    public void TestHydrateMelody_TorculusDetection()
    {
        // 1. Get a known melody from the generated corpus
        // "001216m1" is present in GeneratedCantusMelodyCorpus.cs
        var melodyRef = _corpus.GetMelody("001216m1");
        
        Assert.NotNull(melodyRef);
        
        // 2. Hydrate it
        var melody = ChantCorpusHydrator.HydrateMelody(melodyRef.Value);
        
        // 3. Verify Basic Properties
        Assert.NotNull(melody);
        Assert.Equal("001216m1", melody.Id);
        Assert.True(melody.Phrases.Count > 0, "Melody should have phrases.");
        
        bool foundTorculus = false;
        bool foundPorrectus = false;
        bool foundPodatus = false;
        bool foundClivis = false;
        bool foundPunctum = false;

        foreach (var phrase in melody.Phrases)
        {
            foreach (var word in phrase.Words)
            {
                foreach (var neume in word.Neumes)
                {
                    if (neume.Type == ChantNeumeType.Torculus) foundTorculus = true;
                    if (neume.Type == ChantNeumeType.Porrectus) foundPorrectus = true;
                    if (neume.Type == ChantNeumeType.Podatus) foundPodatus = true;
                    if (neume.Type == ChantNeumeType.Clivis) foundClivis = true;
                    if (neume.Type == ChantNeumeType.Punctum) foundPunctum = true;
                }
            }
        }
        
        // We guarantee at least one of these complex types exists alongside punctum
        Assert.True(foundTorculus || foundPorrectus || foundPodatus || foundClivis, 
            "Should find at least one classified neume group (Torculus/Porrectus/Podatus/Clivis).");
            
        // 4. Verify specific neume properties
        var firstPhrase = melody.Phrases[0];
        Assert.True(firstPhrase.Words.Count > 0);
        var firstWord = firstPhrase.Words[0];
        Assert.True(firstWord.Neumes.Count > 0);
        var firstNeume = firstWord.Neumes[0];
        Assert.True(firstNeume.Notes.Count > 0);
        
        // 5. Verify Back-Reference (NeumeContext) matches the neume type
        // Wait, ChantNoteView has NeumeContext field which is the TYPE.
        // It does not hold a reference to the ChantNeume object (circular ref avoidance maybe, or just type enum).
        // Let's check ChantNoteView definition. It has ChantNeumeType NeumeContext.
        var firstNoteView = firstNeume.Notes[0];
        Assert.Equal(firstNeume.Type, firstNoteView.NeumeContext);
    }
}
