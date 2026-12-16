using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Xml.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D482 fourth amendment: a named layout, and a layout saved with the composition (Windows ▸
    /// Save Layout With Composition), keep where the Blackboard stands; the layout of the last
    /// session, read at a launch, opens no Blackboard.
    /// </summary>
    public class BlackboardLayoutTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "zy-blackboard-layout-" + Guid.NewGuid().ToString("N"));

        public BlackboardLayoutTests() => Directory.CreateDirectory(_folder);

        public void Dispose()
        {
            try { Directory.Delete(_folder, recursive: true); } catch { }
        }

        private static XDocument DockingLayout(bool withDockingBlackboard) => XDocument.Parse($"""
            <LayoutRoot>
              <RootPanel Orientation="Horizontal">
                <LayoutDocumentPane>
                  <LayoutDocument Title="Piano Roll" ContentId="PianoRollRoot" />
                </LayoutDocumentPane>
                <LayoutAnchorablePane DockWidth="375">
                  <LayoutAnchorable Title="Assets" ContentId="assetExplorerControl" />
                  {(withDockingBlackboard ? $"<LayoutAnchorable Title=\"Blackboard\" ContentId=\"{MainWindow.BlackboardDockingContentId}\" />" : "")}
                </LayoutAnchorablePane>
              </RootPanel>
              <FloatingWindows />
              <Hidden />
            </LayoutRoot>
            """);

        [Fact]
        public void Our_window_and_its_place_are_kept_and_read_back()
        {
            var layout = DockingLayout(withDockingBlackboard: false);
            BlackboardLayoutRecord.Write(layout, new BlackboardPlace(BlackboardForm.Window, new Rect(590.5, 475, 1194.667, 547.111)));

            var read = BlackboardLayoutRecord.Take(XDocument.Parse(layout.ToString()));

            Assert.NotNull(read);
            Assert.Equal(BlackboardForm.Window, read!.Form);
            var b = Assert.IsType<Rect>(read.Bounds);
            Assert.Equal(590.5, b.Left, 3);
            Assert.Equal(475, b.Top, 3);
            Assert.Equal(1194.667, b.Width, 3);
            Assert.Equal(547.111, b.Height, 3);
        }

        [Theory]
        [InlineData("Docking")]
        [InlineData("Closed")]
        public void The_docking_form_and_closed_are_kept_without_a_place(string formName)
        {
            var form = Enum.Parse<BlackboardForm>(formName);
            var layout = DockingLayout(withDockingBlackboard: form == BlackboardForm.Docking);
            BlackboardLayoutRecord.Write(layout, new BlackboardPlace(form));

            var read = BlackboardLayoutRecord.Take(layout);

            Assert.Equal(new BlackboardPlace(form), read);
            Assert.Null(layout.Root!.Element(BlackboardLayoutRecord.ElementName));
        }

        [Fact]
        public void A_layout_saved_before_says_nothing_and_a_second_record_replaces_the_first()
        {
            Assert.Null(BlackboardLayoutRecord.Take(DockingLayout(withDockingBlackboard: false)));

            var layout = DockingLayout(withDockingBlackboard: false);
            BlackboardLayoutRecord.Write(layout, new BlackboardPlace(BlackboardForm.Window, new Rect(1, 2, 300, 200)));
            BlackboardLayoutRecord.Write(layout, new BlackboardPlace(BlackboardForm.Closed));
            Assert.Single(layout.Root!.Elements(BlackboardLayoutRecord.ElementName));
            Assert.Equal(BlackboardForm.Closed, BlackboardLayoutRecord.Take(layout)!.Form);

            var unreadable = DockingLayout(withDockingBlackboard: false);
            unreadable.Root!.Add(new XElement(BlackboardLayoutRecord.ElementName, new XAttribute("Form", "Sideways")));
            Assert.Null(BlackboardLayoutRecord.Take(unreadable));
        }

        [Fact]
        public void A_named_layout_keeps_the_docking_Blackboard_and_the_last_session_leaves_it_out()
        {
            static (string[] Ids, BlackboardPlace? Place, bool RecordLeft) Read(bool keep)
            {
                var layout = DockingLayout(withDockingBlackboard: true);
                BlackboardLayoutRecord.Write(layout, new BlackboardPlace(BlackboardForm.Docking));
                using var reader = MainWindow.ReadLayout(layout, keep, out var place);
                var read = XDocument.Parse(reader.ReadToEnd());
                var ids = read.Descendants().Where(e => e.Name.LocalName == "LayoutAnchorable")
                    .Select(e => (string)e.Attribute("ContentId")!).ToArray();
                return (ids, place, read.Root!.Element(BlackboardLayoutRecord.ElementName) != null);
            }

            var named = Read(keep: true);
            Assert.Equal(new[] { "assetExplorerControl", MainWindow.BlackboardDockingContentId }, named.Ids);
            Assert.Equal(BlackboardForm.Docking, named.Place!.Form);
            Assert.False(named.RecordLeft);   // the docking library never sees our element

            var lastSession = Read(keep: false);
            Assert.Equal(new[] { "assetExplorerControl" }, lastSession.Ids);
            Assert.False(lastSession.RecordLeft);
        }

        /// <summary>
        /// Not a check: with ZZ_LAYOUT_PROBE set to a file path, writes a composition whose
        /// layout floats the docking Blackboard, for a test copy opened on it with --open.
        /// </summary>
        [Fact]
        public void Probe_composition_with_a_floating_Blackboard_when_asked()
        {
            if (Environment.GetEnvironmentVariable("ZZ_LAYOUT_PROBE") is not { Length: > 0 } path) return;
            string floating = "FloatingLeft=\"700\" FloatingTop=\"350\" FloatingWidth=\"1000\" FloatingHeight=\"450\"";
            var layout = XDocument.Parse($"""
                <LayoutRoot>
                  <RootPanel Orientation="Horizontal">
                    <LayoutDocumentPane>
                      <LayoutDocument Title="Sketch" ContentId="sketchView" />
                      <LayoutDocument Title="Piano Roll" IsSelected="True" ContentId="PianoRollRoot" CanClose="False" CanFloat="False" />
                    </LayoutDocumentPane>
                    <LayoutAnchorablePane DockWidth="375">
                      <LayoutAnchorable Title="Assets" IsSelected="True" ContentId="assetExplorerControl" CanClose="True" />
                      <LayoutAnchorable Title="Inspector" ContentId="inspectorControl" CanClose="True" />
                      <LayoutAnchorable Title="Navigator" ContentId="deepStructureControl" CanClose="True" />
                    </LayoutAnchorablePane>
                  </RootPanel>
                  <TopSide /><RightSide /><LeftSide /><BottomSide />
                  <FloatingWindows>
                    <LayoutAnchorableFloatingWindow>
                      <LayoutAnchorablePaneGroup Orientation="Horizontal" {floating}>
                        <LayoutAnchorablePane {floating}>
                          <LayoutAnchorable Title="Blackboard" IsSelected="True" ContentId="{MainWindow.BlackboardDockingContentId}" CanClose="True" {floating} />
                        </LayoutAnchorablePane>
                      </LayoutAnchorablePaneGroup>
                    </LayoutAnchorableFloatingWindow>
                  </FloatingWindows>
                  <Hidden />
                </LayoutRoot>
                """);
            BlackboardLayoutRecord.Write(layout, new BlackboardPlace(BlackboardForm.Docking));
            CompositionFileService.Save(new Composition { Title = "Layout probe" }, path, windowLayout: layout.ToString());
        }

        [Fact]
        public void A_composition_saved_with_its_layout_reads_it_back_and_one_saved_without_holds_none()
        {
            var layout = DockingLayout(withDockingBlackboard: false);
            BlackboardLayoutRecord.Write(layout, new BlackboardPlace(BlackboardForm.Window, new Rect(10, 20, 900, 400)));
            string xml = layout.ToString();

            string with = Path.Combine(_folder, "with.zycomp");
            CompositionFileService.Save(new Composition { Title = "With" }, with, windowLayout: xml);
            Assert.Equal(xml, CompositionFileService.Load(with).FileDto.WindowLayout);

            string without = Path.Combine(_folder, "without.zycomp");
            CompositionFileService.Save(new Composition { Title = "Without" }, without);
            Assert.Null(CompositionFileService.Load(without).FileDto.WindowLayout);
            Assert.DoesNotContain("windowLayout", File.ReadAllText(without), StringComparison.Ordinal);
        }
    }
}
