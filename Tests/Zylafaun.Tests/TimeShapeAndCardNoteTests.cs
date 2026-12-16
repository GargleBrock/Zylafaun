using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D456 (2026-11-06): the time shape is None, Constant or Curve; picking Curve checks
    /// "Carries a value" and shortens the value types to the two ranges the curve's height
    /// is scaled into; a retired shape name never refuses a file. D457: a help card's text
    /// may hold hidden notes to Claude, which the card never shows.
    /// </summary>
    public class TimeShapeAndCardNoteTests
    {
        // ── D456: the model and the files ──

        [Fact]
        public void The_time_shape_has_three_values_None_Constant_Curve()
        {
            Assert.Equal(new[] { "None", "Constant", "Curve" }, Enum.GetNames<BasicCurveShape>());
        }

        /// <summary>The options the composition file and the form templates use: the shared
        /// enum converter, which throws on a name it does not know.</summary>
        private static readonly JsonSerializerOptions StoreLike = new()
        {
            Converters = { new JsonStringEnumConverter() },
        };

        [Fact]
        public void A_retired_shape_name_reads_as_no_shape_and_waits_to_be_drawn()
        {
            string json = JsonSerializer.Serialize(new ZyAttribute { Name = "Old", TimeShape = BasicCurveShape.Constant }, StoreLike)
                .Replace("\"Constant\"", "\"ArcUp\"");
            var back = JsonSerializer.Deserialize<ZyAttribute>(json, StoreLike)!;
            Assert.Equal("Old", back.Name);
            Assert.Null(back.TimeShape);
            Assert.True(back.ShapeDefinedWhenApplied);
        }

        [Theory]
        [InlineData(BasicCurveShape.None)]
        [InlineData(BasicCurveShape.Constant)]
        [InlineData(BasicCurveShape.Curve)]
        public void Each_shape_round_trips_by_name(BasicCurveShape shape)
        {
            string json = JsonSerializer.Serialize(new ZyAttribute { Name = "A", TimeShape = shape }, StoreLike);
            Assert.Contains($"\"{shape}\"", json);
            Assert.Equal(shape, JsonSerializer.Deserialize<ZyAttribute>(json, StoreLike)!.TimeShape);
        }

        [Fact]
        public void A_curve_given_or_waiting_is_ShapeDefinedWhenApplied_only_while_undrawn()
        {
            Assert.True(new ZyAttribute { TimeShape = BasicCurveShape.Curve }.ShapeDefinedWhenApplied);
            Assert.False(new ZyAttribute { TimeShape = BasicCurveShape.Curve, TimeCurve = TimeCurve.Level() }.ShapeDefinedWhenApplied);
            Assert.False(new ZyAttribute { TimeShape = BasicCurveShape.None }.ShapeDefinedWhenApplied);
            Assert.False(new ZyAttribute { TimeShape = BasicCurveShape.Constant }.ShapeDefinedWhenApplied);
        }

        [Fact]
        public void A_drawn_curve_read_from_the_saved_form_is_a_Curve_shape()
        {
            var dto = CompositionMapper.ToDto(new ZyAttribute { Name = "Swell", TimeCurve = TimeCurve.Level(0.3) });
            dto.TimeShape = null;
            var back = CompositionMapper.FromDto(dto);
            Assert.Equal(BasicCurveShape.Curve, back.TimeShape);
            Assert.NotNull(back.TimeCurve);
        }

        // ── D456: the asset creation control ──

        private static ComboBox Find(AttributeDefinitionControl control, string name) =>
            (ComboBox)LogicalTreeHelper.FindLogicalNode(control, name)!;

        private static void Pick(ComboBox shapeCombo, BasicCurveShape shape) =>
            shapeCombo.SelectedItem = shapeCombo.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as BasicCurveShape?) == shape);

        private static string[] ShownValueTypes(ComboBox valueTypes) =>
            valueTypes.Items.OfType<ComboBoxItem>().Where(i => i.Visibility == Visibility.Visible)
                .Select(i => (string)i.Content).ToArray();

        /// <summary>Time shape set to Attribute, so the attribute's own Shape list is lit (D456 first amendment).</summary>
        private static void OnAttribute(AttributeDefinitionControl control)
        {
            var targets = Find(control, "TimeShapeTargetList");
            targets.SelectedItem = targets.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as TimeShapeTarget?) == TimeShapeTarget.Attribute);
        }

        [Fact]
        public void Time_shape_reads_None_Attribute_Atoms_and_starts_at_None_with_both_shape_lists_greyed()
        {
            // D456 first amendment (his words 2026-11-29): "Options for applying time
            // shapes are None, Attribute, Atoms".
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var targets = Find(control, "TimeShapeTargetList");
                // D456 sixth amendment (2026-12-15) added Both.
                Assert.Equal(new[] { "None", "Attribute", "Atoms", "Both" },
                    targets.Items.OfType<ComboBoxItem>().Select(i => (string)i.Content));
                Assert.Equal(TimeShapeTarget.None, (targets.SelectedItem as ComboBoxItem)?.Tag as TimeShapeTarget?);

                var shapes = Find(control, "ShapeCombo");
                Assert.Equal(new[] { "Constant", "Curve" }, shapes.Items.OfType<ComboBoxItem>().Select(i => (string)i.Content));
                Assert.Null(shapes.SelectedItem);
                Assert.False(shapes.IsEnabled);

                var atomShapes = Find(control, "AtomShapeCombo");
                Assert.Equal(new[] { "None", "Constant", "Curve" }, atomShapes.Items.OfType<ComboBoxItem>().Select(i => (string)i.Content));
                // An atom's symbol chosen, so the atom entry around the list is lit.
                typeof(AttributeDefinitionControl).GetMethod("ChooseSymbol", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(control, new object[] { "Tempo", true });
                Assert.False(atomShapes.IsEnabled);

                // Attribute lights the attribute's Shape list at Constant; Atoms lights the atom's instead.
                OnAttribute(control);
                Assert.True(shapes.IsEnabled);
                Assert.Equal(BasicCurveShape.Constant, (shapes.SelectedItem as ComboBoxItem)?.Tag as BasicCurveShape?);
                Assert.False(atomShapes.IsEnabled);
                targets.SelectedItem = targets.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as TimeShapeTarget?) == TimeShapeTarget.Atoms);
                Assert.False(shapes.IsEnabled);
                Assert.Null(shapes.SelectedItem);
                Assert.True(atomShapes.IsEnabled);
            });
        }

        [Fact]
        public void Picking_Curve_checks_Carries_a_value_and_shortens_the_types_to_the_two_ranges()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                // The attribute's own Carries a value and value types (D456 seventh
                // amendment, 2026-12-15: the attribute's shape governs the attribute's own
                // value; until then the Atom section's, the editor's only one).
                var carries = (CheckBox)LogicalTreeHelper.FindLogicalNode(control, "AttributeHasValueCheck")!;
                var atomCarries = (CheckBox)LogicalTreeHelper.FindLogicalNode(control, "HasValueCheck")!;
                Assert.NotEqual(true, carries.IsChecked);

                // Attribute picks Constant, which checks Carries a value too (D456 fifth
                // amendment, 2026-12-14); the box stays free to untick.
                OnAttribute(control);
                var shapes = Find(control, "ShapeCombo");
                var types = Find(control, "AttributeValueTypeCombo");
                Assert.True(carries.IsChecked);
                Assert.True(carries.IsEnabled);
                carries.IsChecked = false;
                Assert.Equal(8, ShownValueTypes(types).Length);

                // A type that is not a range stands before Curve is picked.
                types.SelectedItem = types.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == "Symbol");
                Pick(shapes, BasicCurveShape.Curve);
                Assert.True(carries.IsChecked);
                Assert.Equal(new[] { "int64Range", "doubleRange" }, ShownValueTypes(types));
                Assert.Equal("int64Range", (types.SelectedItem as ComboBoxItem)?.Content);

                // A range picked under Curve stays picked.
                types.SelectedItem = types.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == "doubleRange");
                Pick(shapes, BasicCurveShape.Constant);
                Assert.Equal(8, ShownValueTypes(types).Length);
                Assert.True(carries.IsChecked);
                Pick(shapes, BasicCurveShape.Curve);
                Assert.Equal("doubleRange", (types.SelectedItem as ComboBoxItem)?.Content);

                // The Atom section's entry is the atom's shape's alone.
                Assert.NotEqual(true, atomCarries.IsChecked);
                Assert.Equal(8, ShownValueTypes(Find(control, "ValueTypeCombo")).Length);
            });
        }

        [Fact]
        public void An_atoms_Constant_or_Curve_checks_Carries_a_value_and_None_leaves_it()
        {
            // D456 fifth amendment (his order 2026-12-14): "When the time shape is other
            // than none, the appropriate "Carries a value" checkbox is checked, and if the
            // shape type is curve the value type drop list is now limited to double range
            // and int64 range".
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var targets = Find(control, "TimeShapeTargetList");
                targets.SelectedItem = targets.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as TimeShapeTarget?) == TimeShapeTarget.Atoms);
                var atomShapes = Find(control, "AtomShapeCombo");
                var types = Find(control, "ValueTypeCombo");
                var carries = (CheckBox)LogicalTreeHelper.FindLogicalNode(control, "HasValueCheck")!;
                Assert.NotEqual(true, carries.IsChecked);

                Pick(atomShapes, BasicCurveShape.Constant);
                Assert.True(carries.IsChecked);
                Assert.Equal(8, ShownValueTypes(types).Length);

                carries.IsChecked = false;
                Pick(atomShapes, BasicCurveShape.None);
                Assert.NotEqual(true, carries.IsChecked);

                Pick(atomShapes, BasicCurveShape.Curve);
                Assert.True(carries.IsChecked);
                Assert.Equal(new[] { "int64Range", "doubleRange" }, ShownValueTypes(types));
            });
        }

        private static ZyAttribute? Take(AttributeDefinitionControl control)
        {
            var method = typeof(AttributeDefinitionControl).GetMethod("TryTakeAttribute", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var args = new object?[] { null };
            bool ok = (bool)method.Invoke(control, args)!;
            return ok ? (ZyAttribute?)args[0] : null;
        }

        [Fact]
        public void An_attribute_opened_with_a_drawn_curve_shows_Curve_and_hands_the_curve_back()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var drawn = new TimeCurve
                {
                    Points =
                    {
                        new TimeCurvePoint { X = 0, Y = 0.1 },
                        new TimeCurvePoint { X = 0.5, Y = 0.9 },
                        new TimeCurvePoint { X = 1, Y = 0.2 },
                    },
                };
                // Its own value, the range its curve is scaled into (D533 second amendment).
                control.LoadAttribute(new ZyAttribute
                {
                    Name = "Swell",
                    PrimarySymbol = ZySymbol.Tempo,
                    ValueType = "doubleRange",
                    Value = "[60, 120]",
                    TimeShape = BasicCurveShape.Curve,
                    TimeCurve = drawn,
                    Atoms = { new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "60..120" } },
                });
                var shapes = Find(control, "ShapeCombo");
                Assert.Equal(BasicCurveShape.Curve, (shapes.SelectedItem as ComboBoxItem)?.Tag as BasicCurveShape?);

                var taken = Take(control)!;
                Assert.Equal(BasicCurveShape.Curve, taken.TimeShape);
                Assert.Equal("doubleRange", taken.ValueType);
                Assert.Equal("[60, 120]", taken.Value);
                Assert.Equal(drawn.Points.Select(p => (p.X, p.Y)), taken.TimeCurve!.Points.Select(p => (p.X, p.Y)));
                Assert.NotSame(drawn, taken.TimeCurve);

                // Constant drops the curve, and picking Curve again does not bring it back.
                Pick(shapes, BasicCurveShape.Constant);
                Assert.Null(Take(control)!.TimeCurve);
                Pick(shapes, BasicCurveShape.Curve);
                var again = Take(control)!;
                Assert.Null(again.TimeCurve);
                Assert.True(again.ShapeDefinedWhenApplied);
            });
        }

        // ── D457: notes to Claude in a help card ──

        [Fact]
        public void A_card_never_shows_a_note_to_Claude()
        {
            string text = "**Time shape**\n<!-- FOR-CLAUDE: say what Curve scales -->\nHow the value runs.";
            Assert.Equal("**Time shape**\nHow the value runs.", HelpCardWindow.WithoutNotes(text));
        }

        [Fact]
        public void A_note_inside_a_line_leaves_the_words_around_it()
        {
            Assert.Equal("Before after.", HelpCardWindow.WithoutNotes("Before<!-- FOR-CLAUDE: x --> after."));
        }

        [Fact]
        public void A_note_running_over_several_lines_is_taken_out_whole()
        {
            string text = "One.\n<!-- FOR-CLAUDE: first line\nsecond line -->\nTwo.";
            Assert.Equal("One.\nTwo.", HelpCardWindow.WithoutNotes(text));
        }

        [Fact]
        public void A_card_with_no_note_is_unchanged_and_a_blank_line_between_paragraphs_stays()
        {
            Assert.Equal("One.\n\nTwo.", HelpCardWindow.WithoutNotes("One.\r\n\r\nTwo."));
        }

        [Fact]
        public void A_note_saved_into_a_XAML_attribute_survives_the_encoding()
        {
            string text = "Words.\n<!-- FOR-CLAUDE: fix this -->";
            string encoded = HelpCardSource.Encode(text);
            Assert.Contains("&lt;!-- FOR-CLAUDE: fix this --&gt;", encoded);
            Assert.Equal(text, HelpCardSource.Decode(encoded));
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
