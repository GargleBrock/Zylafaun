// Moved out of Tests/Zylafaun.Tests/JointVoiceSearchEngineTests.cs when Search
// Replay was detached (ruling D140, 2026-08-11). This test needs
// SearchReplayModel, which is parked in this folder and not compiled. The
// engine-side facts (recorder parity, determinism, phase ordering) stayed in
// the live test file; only this consumer-side trace-balance test moved.
// Reattach it into JointVoiceSearchEngineTests when the feature returns.

    [Fact]
    public void FallbackLadder_TraceStaysBalanced_ForwardAndBackward()
    {
        // Through failed attempts and rebuilds, every placement the search
        // abandons is retracted in the trace: replaying all steps forward
        // yields exactly the standing notes of the LAST attempt, and seeking
        // back to zero empties the picture.
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(63, 89)),
        };
        var recorder = new SearchTraceRecorder();
        var result = new JointVoiceSearchEngine(Poisoned67Policy(), recorder: recorder)
            .Solve(Request(slots));
        Assert.IsType<JointVoiceSearchDeadEnd>(result);

        long placements = recorder.Events.OfType<NotePlacedTraceEvent>().Count();
        long retractions = recorder.Events.OfType<NoteRetractedTraceEvent>().Count();
        var model = new SearchReplayModel(recorder.Events);
        model.SeekTo(model.StepCount);
        Assert.Equal(placements - retractions, (long)model.PlacedNotes.Count);
        model.SeekTo(0);
        Assert.Empty(model.PlacedNotes);
    }
