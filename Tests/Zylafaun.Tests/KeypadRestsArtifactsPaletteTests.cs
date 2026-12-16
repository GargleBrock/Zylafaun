using System;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D380 first amendment (his order 2026-11-03): "In an earlier iteration, we had the
    /// artifacts on the same page as rests. We need to restore that and remove the artifacts
    /// page." The piano roll's rests palette carries the rests on the note keys and the
    /// artifacts on the keys the rests leave free, and there is no Artifacts page.
    /// </summary>
    public class KeypadRestsArtifactsPaletteTests
    {
        [Fact]
        public void The_rests_palette_carries_the_artifacts_and_there_is_no_artifacts_page()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                // Six pages: Notes, Rests/Artifacts, Articulations (D431), Chords, MIDI, Pitches (D555).
                Assert.Equal(new[] { KeypadKey.FuncN, KeypadKey.FuncR, KeypadKey.FuncA, KeypadKey.FuncH, KeypadKey.FuncM, KeypadKey.FuncP },
                    vm.KeypadMode!.KeyDefinitions.Keys.Where(k => k.ToString().StartsWith("Func")).OrderBy(k => k));

                var rests = vm.KeypadMode.KeyDefinitions[KeypadKey.FuncR];
                Assert.Equal("Rests/Artifacts", rests.Content);
                rests.Command.Execute(null);
                var mode = vm.KeypadMode;
                Assert.Equal("RESTS/ARTIFACTS", mode.Name);

                foreach (var entry in KeypadDurationLayout.Rests)
                    Assert.EndsWith("rest. A selected note: one goes before it, or takes its front, as the list below says. A selected chord, rest or artifact becomes one.",
                        mode.KeyDefinitions[entry.Key].ToolTip);
                foreach (var entry in KeypadDurationLayout.Artifacts)
                    Assert.Contains("(artifact)", mode.KeyDefinitions[entry.Key].ToolTip);

                // No key is claimed by both.
                Assert.Empty(KeypadDurationLayout.Rests.Select(r => r.Key)
                    .Intersect(KeypadDurationLayout.Artifacts.Select(a => a.Key)));
            });
        }

        /// <summary>
        /// D431 (his order 2026-11-03): "create a page to hold the articulations ... Except
        /// for the fermata, leave that one on the notes page" — "I intended the articulations
        /// alone."
        /// </summary>
        [Fact]
        public void The_articulations_page_carries_every_mark_but_the_fermata_and_nothing_else()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var notes = vm.KeypadMode!;
                Assert.Equal("NOTES", notes.Name);

                // The Notes page keeps the fermata, on Enter, and no other mark: the keys
                // the others had are empty, or hold a tie (D431 first amendment).
                Assert.StartsWith("Articulation mark", notes.KeyDefinitions[KeypadDurationLayout.Fermata.Key].ToolTip);
                foreach (var mark in KeypadDurationLayout.Articulations.Where(a => a != KeypadDurationLayout.Fermata))
                    Assert.False(notes.KeyDefinitions.TryGetValue(mark.Key, out var def)
                                 && def.ToolTip!.StartsWith("Articulation mark"),
                        $"{mark.Name} is still on the Notes page");

                var page = notes.KeyDefinitions[KeypadKey.FuncA];
                Assert.Equal("Articulations", page.Content);
                page.Command.Execute(null);
                var mode = vm.KeypadMode;
                Assert.Equal("ARTICULATIONS", mode.Name);

                // Every mark but the fermata, on its key — and no other key: no rests, no
                // dots, no fermata. The palette keys are the only other entries.
                var marks = KeypadDurationLayout.Articulations
                    .Where(a => a != KeypadDurationLayout.Fermata).Select(a => a.Key).ToArray();
                foreach (var key in marks)
                    Assert.StartsWith("Articulation mark", mode.KeyDefinitions[key].ToolTip);
                Assert.Equal(marks.OrderBy(k => k),
                    mode.KeyDefinitions.Keys.Where(k => !k.ToString().StartsWith("Func")).OrderBy(k => k));
            });
        }

        /// <summary>
        /// D431 first amendment (his order 2026-11-03): "On the keypad 7 key place the glyph
        /// TieRight.svg on it. On the keypad Num Lock key place the glyph TieLeft.svg on it."
        /// The Notes page carries both, drawn from the files; what they do is NoteTiesTests.
        /// </summary>
        [Fact]
        public void The_notes_page_carries_the_tie_glyphs_from_his_files()
        {
            RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var notes = vm.KeypadMode!;
                Assert.Equal("Resources/Btn pngs/TieRight.svg",
                    KeypadDurationLayout.Ties.Single(t => t.Key == KeypadKey.Num7).GlyphFile);
                Assert.Equal("Resources/Btn pngs/TieLeft.svg",
                    KeypadDurationLayout.Ties.Single(t => t.Key == KeypadKey.NumLock).GlyphFile);

                foreach (var tie in KeypadDurationLayout.Ties)
                {
                    var def = notes.KeyDefinitions[tie.Key];
                    Assert.StartsWith("Ties or unties the selected note and the same-pitch note", def.ToolTip);
                    Assert.False(def.Command.CanExecute(null));   // nothing selected (D431 second amendment)

                    // The file is read from the program's resources and drawn at the
                    // measured height, its proportions kept.
                    var drawing = Zylafaun.Views.Controls.SvgKeyGlyph.Load(tie.GlyphFile);
                    Assert.NotNull(drawing);
                    var face = Assert.IsType<System.Windows.Shapes.Rectangle>(def.Content);
                    Assert.Equal(24, face.Height);
                    Assert.Equal(24 * drawing!.Bounds.Width / drawing.Bounds.Height, face.Width, 6);
                }
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
