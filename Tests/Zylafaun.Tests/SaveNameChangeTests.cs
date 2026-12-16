using System;
using System.IO;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D496 (his order 2026-11-13): when the piano roll's Name box holds a name other
    /// than the one the composition or asset was saved under, Save asks — a new file or asset
    /// under the typed name, a rename, or Cancel — instead of writing over the old one. His
    /// report: a new name typed over "Span Test", then Save, wrote over "Span Test".
    /// </summary>
    public class SaveNameChangeTests
    {
        [Theory]
        [InlineData("Span Test 2", "Span Test", true)]
        [InlineData("span test", "Span Test", true)]      // a change of capitals counts
        [InlineData("Span Test", "Span Test", false)]
        [InlineData("  Span Test ", "Span Test", false)]  // spaces at the ends do not
        [InlineData("", "Span Test", false)]              // a blank box saves under the old name
        [InlineData("New", null, false)]                  // nothing saved yet: nothing to ask
        public void Save_asks_only_when_the_typed_name_differs_from_the_saved_one(
            string typed, string? saved, bool asks)
        {
            Assert.Equal(asks, SaveNameChange.MustAsk(typed, saved));
        }

        [Fact]
        public void The_question_offers_a_new_file_first_and_rename_second()
        {
            var choices = SaveNameChange.Choices("Span Test", "Span Test 2", "file");
            Assert.Equal(2, choices.Length);
            Assert.Contains("new file", choices[SaveNameChange.SaveAsNew]);
            Assert.StartsWith("Rename", choices[SaveNameChange.Rename]);
            Assert.Contains("Span Test 2", choices[SaveNameChange.SaveAsNew]);
        }

        [Fact]
        public void The_new_file_stands_in_the_old_files_folder_with_its_extension()
        {
            string current = Path.Combine("E:\\Pieces", "Span Test.zycomp");
            Assert.Equal(Path.Combine("E:\\Pieces", "Span Test 2.zycomp"),
                SaveNameChange.TargetPath(current, "  Span Test 2 "));
            // Windows drops full stops and spaces at a file name's end.
            Assert.Equal(Path.Combine("E:\\Pieces", "Credo Edited.zycomp"),
                SaveNameChange.TargetPath(current, "Credo Edited."));
        }

        [Theory]
        [InlineData("Span Test 2", false)]
        [InlineData("Span: Test", true)]
        [InlineData("What?", true)]
        [InlineData("...", true)]
        public void A_name_Windows_refuses_as_a_file_name_is_reported(string name, bool refused)
        {
            Assert.Equal(refused, SaveNameChange.FileNameProblem(name) != null);
        }

        [Fact]
        public void Paths_differing_only_in_capitals_are_the_same_file()
        {
            Assert.True(SaveNameChange.SamePath("E:\\Pieces\\Span Test.zycomp", "e:\\pieces\\SPAN TEST.zycomp"));
            Assert.False(SaveNameChange.SamePath("E:\\Pieces\\Span Test.zycomp", "E:\\Pieces\\Span Test 2.zycomp"));
        }

        [Fact]
        public void A_composition_remembers_the_title_it_was_saved_under()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1) { Title = "Span Test" };
            Assert.Null(comp.SavedTitle);

            comp.MarkSaved();
            Assert.Equal("Span Test", comp.SavedTitle);

            // Typing in the Name box changes the title, not the saved title: Save must ask.
            comp.Title = "Span Test 2";
            Assert.Equal("Span Test", comp.SavedTitle);
            Assert.True(SaveNameChange.MustAsk(comp.Title, comp.SavedTitle));
        }

        [Fact]
        public void A_loaded_composition_holds_its_title_as_the_saved_title()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ZylafaunSaveNameChange_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "Span Test.zycomp");
                var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1) { Title = "Span Test" };
                CompositionFileService.Save(comp, path, storeDerivedAnnotations: false);

                var (loaded, _) = CompositionFileService.Load(path);
                Assert.Equal("Span Test", loaded.SavedTitle);
                Assert.False(SaveNameChange.MustAsk(loaded.Title, loaded.SavedTitle));
            }
            finally
            {
                try { Directory.Delete(folder, recursive: true); } catch { }
            }
        }
    }
}
