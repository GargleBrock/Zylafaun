using System;
using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D583 third amendment: a Counterpoint agent is saved with the seed of the last finished
    /// audit, and loading the agent puts that seed in the Studio's Seed box. No test here
    /// saves: the Studio writes to the user's own library of agents.
    /// </summary>
    public class SavedAgentSeedTests
    {
        private static CounterpointStyleAgentDefinition Agent(long? seed) =>
            CounterpointStyleAgentDefinition.CreateNew(
                "Seeded", new List<TextureUnitEntry> { new("organum-a", 1.0) }) with { Seed = seed };

        private static void WithStudio(Action<ContrapuntalStylesWindow> body) =>
            TestApplication.RunOnApplicationThread(() =>
            {
                var studio = new ContrapuntalStylesWindow
                    { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                try { body(studio); }
                finally { studio.Close(); }
            });

        [Fact]
        public void Loading_an_agent_puts_its_seed_in_the_seed_box_and_one_without_leaves_the_box() =>
            WithStudio(studio =>
            {
                studio.LoadAgent(Agent(4711));
                Assert.Equal("4711", studio.SeedBox.Text);
                Assert.Equal(4711L, studio.SeedToSave(null));

                studio.SeedBox.Text = "99";
                studio.LoadAgent(Agent(null));
                Assert.Equal("99", studio.SeedBox.Text);
                Assert.Null(studio.SeedToSave(null));
            });

        [Fact]
        public void A_save_takes_the_last_finished_audits_seed_and_not_the_seed_box() =>
            WithStudio(studio =>
            {
                studio.SeedBox.Text = "99";
                Assert.Null(studio.SeedToSave(null));                  // no audit finished
                Assert.Equal(5L, studio.SeedToSave(Agent(5)));         // the saved agent keeps its own

                studio.RememberFinishedAudit(12, studio.LoadsMade);
                studio.SeedBox.Text = "13";
                Assert.Equal(12L, studio.SeedToSave(Agent(5)));
            });

        [Fact]
        public void An_audit_finishing_after_another_agent_was_loaded_leaves_that_agents_seed() =>
            WithStudio(studio =>
            {
                int atStart = studio.LoadsMade;
                studio.LoadAgent(Agent(4711));
                studio.RememberFinishedAudit(12, atStart);
                Assert.Equal(4711L, studio.SeedToSave(null));
            });

        [Fact]
        public void A_reopened_audit_record_gives_its_own_seed_to_a_save() =>
            WithStudio(studio =>
            {
                studio.LoadAgentForExamination(Agent(4711), 31, null, true);
                Assert.Equal("31", studio.SeedBox.Text);
                Assert.Equal(31L, studio.SeedToSave(Agent(4711)));

                studio.RestoreStudioState(studio.CaptureStudioState(), 32);
                Assert.Equal(32L, studio.SeedToSave(Agent(4711)));
            });
    }
}
