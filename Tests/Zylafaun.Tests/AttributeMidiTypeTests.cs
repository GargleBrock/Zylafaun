using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D459 (2026-11-06): a type with fixed value types locks "Carries a value" checked
    /// and lists only its value types (MIDI: int64 and int64Range); MIDI's numbers are
    /// held to 0..127 as they are typed and at Add Atom; every other type leaves the
    /// check box free. And the state he reported: before a symbol is chosen the whole
    /// value entry is greyed, then wakes with the choice.
    /// D394 fifth amendment (2026-12-06): the editor has no Type list any more. The
    /// Type an attribute opened in the editor carries is kept, unseen, and its rules
    /// still apply; a new attribute, and the entry after Clear, carry Undefined.
    /// </summary>
    public class AttributeMidiTypeTests
    {
        private static T Find<T>(AttributeDefinitionControl control, string name) where T : class =>
            (T)(object)LogicalTreeHelper.FindLogicalNode(control, name)!;

        private static object? Call(AttributeDefinitionControl control, string method, params object?[] args) =>
            typeof(AttributeDefinitionControl).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(control, args);

        /// <summary>The entry carries <paramref name="type"/>: an attribute of that Type is
        /// opened in the editor (the one way a Type reaches it since D394 fifth amendment).</summary>
        private static void PickType(AttributeDefinitionControl control, AttributeType type)
        {
            control.LoadAttribute(new ZyAttribute
            {
                Name = "Carried " + type,
                PrimarySymbol = ZySymbol.Tempo,
                // None given: an attribute with no shape opens as a Curve to be drawn.
                TimeShape = BasicCurveShape.None,
                AttributeType = type,
            });
        }

        /// <summary>The atom's own shape, picked with Domain(s) set to Atoms (D456 first
        /// amendment). Until D456 seventh amendment (2026-12-15) these tests picked the
        /// attribute's own shape, which then governed the Atom section's value entry; it
        /// now governs the attribute's own value, and the atom's shape the atom's.</summary>
        private static void PickShape(AttributeDefinitionControl control, BasicCurveShape shape)
        {
            var targets = Find<ComboBox>(control, "TimeShapeTargetList");
            targets.SelectedItem = targets.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as TimeShapeTarget?) == TimeShapeTarget.Atoms);
            var combo = Find<ComboBox>(control, "AtomShapeCombo");
            combo.SelectedItem = combo.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as BasicCurveShape?) == shape);
        }

        private static string[] ShownValueTypes(AttributeDefinitionControl control) =>
            Find<ComboBox>(control, "ValueTypeCombo").Items.OfType<ComboBoxItem>()
                .Where(i => i.Visibility == Visibility.Visible).Select(i => (string)i.Content).ToArray();

        private static string? ShownValueType(AttributeDefinitionControl control) =>
            (Find<ComboBox>(control, "ValueTypeCombo").SelectedItem as ComboBoxItem)?.Content as string;

        [Fact]
        public void The_editor_has_no_Type_list_and_an_opened_attribute_keeps_its_Type()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
                Assert.Null(control.FindName("TypeList"));
                Assert.Null(control.FindName("TypeLane"));
                Assert.Equal(AttributeType.Undefined, control.CarriedType);

                PickType(control, AttributeType.Cadences);
                Assert.Equal(AttributeType.Cadences, control.CarriedType);
                var built = (ZyAttribute)Call(control, "PeekAttribute")!;
                Assert.Equal(AttributeType.Cadences, built.AttributeType);

                control.ClearEntry();
                Assert.Equal(AttributeType.Undefined, control.CarriedType);
            });
        }

        [Fact]
        public void Before_a_symbol_the_value_entry_is_greyed_and_a_symbol_wakes_it()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var check = Find<CheckBox>(control, "HasValueCheck");
                var low = Find<TextBox>(control, "RangeLowBox");
                PickShape(control, BasicCurveShape.Curve);
                Assert.True(check.IsChecked);
                Assert.False(check.IsEnabled);   // greyed with the rest: no symbol yet
                Assert.False(low.IsEnabled);

                Call(control, "ChooseSymbol", "Tempo", true);
                Assert.True(check.IsEnabled);    // Curve checks it, but leaves it free
                Assert.True(low.IsEnabled);
            });
        }

        [Fact]
        public void MIDI_locks_Carries_a_value_checked_and_lists_only_int64_and_int64Range()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var check = Find<CheckBox>(control, "HasValueCheck");
                check.IsChecked = false;

                PickType(control, AttributeType.Midi);
                Call(control, "ChooseSymbol", "Tempo", true);
                Assert.True(check.IsChecked);
                Assert.False(check.IsEnabled);
                Assert.Equal(new[] { "int64", "int64Range" }, ShownValueTypes(control));
                Assert.Equal("int64", ShownValueType(control));
                Assert.True(Find<TextBox>(control, "ValueBox").IsEnabled);

                // With Curve as well: the one type both allow.
                PickShape(control, BasicCurveShape.Curve);
                Assert.Equal(new[] { "int64Range" }, ShownValueTypes(control));
                Assert.Equal("int64Range", ShownValueType(control));

                // An attribute of another type frees the box again.
                PickType(control, AttributeType.Undefined);
                PickShape(control, BasicCurveShape.Curve);
                Call(control, "ChooseSymbol", "Tempo", true);
                Assert.True(check.IsEnabled);
                Assert.Equal(new[] { "int64Range", "doubleRange" }, ShownValueTypes(control));

                // So does Clear after a MIDI attribute.
                PickType(control, AttributeType.Midi);
                control.ClearEntry();
                Call(control, "ChooseSymbol", "Tempo", true);
                Assert.True(check.IsEnabled);
            });
        }

        [Theory]
        [InlineData("", true)]
        [InlineData("0", true)]
        [InlineData("64", true)]
        [InlineData("127", true)]
        [InlineData("128", false)]
        [InlineData("1000", false)]
        [InlineData("-", false)]
        [InlineData("-1", false)]
        [InlineData("1 2", false)]
        [InlineData("12a", false)]
        [InlineData("1.5", false)]
        public void Under_MIDI_a_box_lets_in_only_whole_numbers_from_0_to_127(string text, bool accepted)
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                PickType(control, AttributeType.Midi);
                Assert.Equal(accepted, (bool)Call(control, "BoundsAccept", text)!);
            });
        }

        [Fact]
        public void Other_types_hold_no_bounds()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var types = Find<ComboBox>(control, "ValueTypeCombo");
                types.SelectedItem = types.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == "int64");
                Assert.True((bool)Call(control, "BoundsAccept", "1000")!);
                Assert.True((bool)Call(control, "BoundsAccept", "-5")!);
            });
        }

        [Fact]
        public void Opening_a_MIDI_attribute_empties_the_value_entry_and_Add_Atom_refuses_a_number_out_of_bounds()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var types = Find<ComboBox>(control, "ValueTypeCombo");
                types.SelectedItem = types.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == "int64");
                var box = Find<TextBox>(control, "ValueBox");
                box.Text = "300";
                // Since D394 fifth amendment the Type arrives only with an attribute opened
                // here, and opening one empties the atom entry first.
                PickType(control, AttributeType.Midi);
                Assert.Equal("", box.Text);
                types.SelectedItem = types.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == "int64");

                // Text set from code passes the typing guard; reading it for an atom does not.
                box.Text = "200";
                var args = new object?[] { "int64", null, null };
                bool ok = (bool)typeof(AttributeDefinitionControl)
                    .GetMethod("TryReadValue", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, args)!;
                Assert.False(ok);
                Assert.Equal("A MIDI value runs from 0 to 127.", args[2]);

                box.Text = "100";
                args = new object?[] { "int64", null, null };
                ok = (bool)typeof(AttributeDefinitionControl)
                    .GetMethod("TryReadValue", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, args)!;
                Assert.True(ok);
                Assert.Equal("100", args[1]);
            });
        }

        [Fact]
        public void The_rule_table_names_MIDI_alone()
        {
            var fixedTypes = Enum.GetValues<AttributeType>().Where(t => AttributeValueRules.For(t) != null).ToArray();
            Assert.Equal(new[] { AttributeType.Midi }, fixedTypes);
            Assert.True(AttributeValueRules.InBounds(AttributeValueRules.Midi, 127));
            Assert.False(AttributeValueRules.InBounds(AttributeValueRules.Midi, 128));
            Assert.False(AttributeValueRules.InBounds(AttributeValueRules.Midi, -1));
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
