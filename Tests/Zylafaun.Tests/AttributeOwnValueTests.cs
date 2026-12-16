using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D533 second amendment, his words 2026-12-15: "The attribute column needs a "Carries
    /// a value" checkbox, a value type dropdown list, and the value fields that the atom
    /// has. Again, if t-delta domain is set to Both, the attribute values are constrained
    /// as described" (D456 seventh amendment). The attribute carries a value of its own,
    /// with the atom's four value fields; its own time shape governs it.
    /// </summary>
    public class AttributeOwnValueTests
    {
        // ── The model and the composition file ─────────────────────────────────

        private static ZyAttribute Carrying(string? type, string? value) => new()
        {
            Name = "Level",
            PrimarySymbol = ZySymbol.Tempo,
            ValueType = type,
            Value = value,
            TimeShape = BasicCurveShape.Constant,
        };

        [Fact]
        public void TheValue_IsCopied_Hashed_Described_AndSavedInTheCompositionFile()
        {
            var level = Carrying("int64Range", "[60, 120]");
            Assert.True(level.CarriesValue);
            Assert.Equal("[60, 120]", level.ValueText);
            Assert.Contains("Value: [60, 120]", level.Description);

            var copy = level.Clone();
            Assert.Equal(("int64Range", "[60, 120]"), (copy.ValueType, copy.Value));
            var target = new ZyAttribute();
            target.CopyFrom(level);
            Assert.Equal(level.ComputeContentHash(), target.ComputeContentHash());

            // The value is content; its type is what a recognizing process matches on too.
            var other = Carrying("int64Range", "[40, 80]");
            Assert.NotEqual(level.ComputeContentHash(), other.ComputeContentHash());
            Assert.Equal(level.ComputeRecognitionHash(), other.ComputeRecognitionHash());
            Assert.NotEqual(level.ComputeRecognitionHash(), Carrying("doubleRange", "[60, 120]").ComputeRecognitionHash());
            Assert.NotEqual(level.ComputeRecognitionHash(), Carrying(null, null).ComputeRecognitionHash());

            var read = CompositionMapper.FromDto(CompositionMapper.ToDto(level));
            Assert.Equal(level.ComputeContentHash(), read.ComputeContentHash());

            // An Asset value's name stands for it on a surface.
            var asset = new ZyAttribute { Name = "Clave", ValueType = "Asset", Value = "{}", AssetName = "Son clave", AssetKind = "Rhythms" };
            Assert.Equal("Son clave", asset.ValueText);
            var assetRead = CompositionMapper.FromDto(CompositionMapper.ToDto(asset));
            Assert.Equal(("Son clave", "Rhythms", "{}"), (assetRead.AssetName, assetRead.AssetKind, assetRead.Value));

            // None carried: none written, none read back.
            var none = CompositionMapper.FromDto(CompositionMapper.ToDto(Carrying(null, null)));
            Assert.False(none.CarriesValue);
            Assert.DoesNotContain("Value:", Carrying(null, null).Description);
        }

        // ── The editor ─────────────────────────────────────────────────────────

        private static object? Call(AttributeDefinitionControl control, string method, params object?[] args) =>
            typeof(AttributeDefinitionControl).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(control, args);

        private static AttributeDefinitionControl NewEditor()
        {
            var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
            control.AttributeNameBox.Text = "Level";
            Call(control, "Choose", Enum.Parse(SymbolListTargetType, "SymbolBox"), "Tempo", true);
            return control;
        }

        private static readonly Type SymbolListTargetType =
            typeof(AttributeDefinitionControl).GetNestedType("SymbolListTarget", BindingFlags.NonPublic)!;

        private static ZyAttribute? Take(AttributeDefinitionControl control)
        {
            var method = typeof(AttributeDefinitionControl).GetMethod("TryTakeAttribute", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var args = new object?[] { null };
            return (bool)method.Invoke(control, args)! ? (ZyAttribute?)args[0] : null;
        }

        private static void PickType(AttributeDefinitionControl control, string type) =>
            control.AttributeValueTypeCombo.SelectedItem =
                control.AttributeValueTypeCombo.Items.OfType<ComboBoxItem>().Single(i => (string)i.Content == type);

        private static void PickTarget(AttributeDefinitionControl control, TimeShapeTarget target) =>
            control.TimeShapeTargetList.SelectedItem =
                control.TimeShapeTargetList.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as TimeShapeTarget?) == target);

        private static void PickShape(ComboBox list, BasicCurveShape shape) =>
            list.SelectedItem = list.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as BasicCurveShape?) == shape);

        private static string[] Shown(ComboBox list) =>
            list.Items.OfType<ComboBoxItem>().Where(i => i.Visibility == Visibility.Visible).Select(i => (string)i.Content).ToArray();

        [Theory]
        [InlineData("int64", "42", "42")]
        [InlineData("double", "1.5", "1.5")]
        [InlineData("String", "soft", "soft")]
        [InlineData("Symbol", "dorian", "Dorian")]
        public void EachTypedValue_IsTakenWithTheAttribute(string type, string typed, string taken)
        {
            RunOnStaThread(() =>
            {
                var control = NewEditor();
                control.AttributeHasValueCheck.IsChecked = true;
                PickType(control, type);
                control.AttributeValueBox.Text = typed;
                var attribute = Take(control)!;
                Assert.Equal((type, taken), (attribute.ValueType, attribute.Value));
            });
        }

        [Fact]
        public void ARange_ABoolean_AndNoValue_AreTakenAsTheAtomsAre()
        {
            RunOnStaThread(() =>
            {
                var control = NewEditor();
                Assert.False(Take(control)!.CarriesValue);

                control.AttributeHasValueCheck.IsChecked = true;
                PickType(control, "int64Range");
                Assert.Equal(Visibility.Visible, control.AttributeRangePanel.Visibility);
                Assert.Equal(Visibility.Collapsed, control.AttributeValueBox.Visibility);
                control.AttributeRangeLowBox.Text = "5";
                control.AttributeRangeHighBox.Text = "1";
                Assert.Null(Take(control));
                control.AttributeRangeHighBox.Text = "9";
                Assert.Equal("[5, 9]", Take(control)!.Value);

                PickType(control, "boolean");
                Assert.Null(Take(control));
                control.AttributeBoolValueCombo.SelectedIndex = 1;
                Assert.Equal(("boolean", "False"), (Take(control)!.ValueType, Take(control)!.Value));

                // Ticked with no type: refused, as an atom is.
                control.AttributeValueTypeCombo.SelectedItem = null;
                Assert.Null(Take(control));
            });
        }

        [Fact]
        public void AnAttributeOpened_ShowsItsValue_AndIsUnchangedUntilItIsChanged()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl { ErrorSink = _ => { } };
                var level = Carrying("doubleRange", "[0.25, 2]");
                control.LoadAttribute(level);
                Assert.True(control.AttributeHasValueCheck.IsChecked);
                Assert.Equal("doubleRange", (control.AttributeValueTypeCombo.SelectedItem as ComboBoxItem)?.Content);
                Assert.Equal(("0.25", "2"), (control.AttributeRangeLowBox.Text, control.AttributeRangeHighBox.Text));
                Assert.False(control.HoldsEntryWork);

                control.AttributeRangeHighBox.Text = "3";
                Assert.True(control.HoldsEntryWork);

                // An Asset value comes back as it came, without being picked again.
                var asset = new ZyAttribute
                {
                    Name = "Clave", PrimarySymbol = ZySymbol.Rhythm, TimeShape = BasicCurveShape.None,
                    ValueType = "Asset", Value = "{\"data\":1}", AssetName = "Son clave", AssetKind = "Rhythms",
                };
                control.LoadAttribute(asset);
                Assert.Equal("Son clave", control.AttributeChosenAssetText.Text);
                Assert.False(control.HoldsEntryWork);
                var taken = Take(control)!;
                Assert.Equal(("Asset", "{\"data\":1}", "Son clave", "Rhythms"),
                    (taken.ValueType, taken.Value, taken.AssetName, taken.AssetKind));

                // Clear empties the fields.
                control.ClearEntry();
                Assert.NotEqual(true, control.AttributeHasValueCheck.IsChecked);
                Assert.Null(control.AttributeValueTypeCombo.SelectedItem);
                Assert.Equal("None chosen", control.AttributeChosenAssetText.Text);
            });
        }

        [Fact]
        public void TheAttributesShape_GovernsItsOwnValue_AndTheAtomsShape_TheAtoms()
        {
            RunOnStaThread(() =>
            {
                var control = NewEditor();
                PickTarget(control, TimeShapeTarget.Attribute);
                // Attribute picks Constant: the attribute's box is ticked and free.
                Assert.True(control.AttributeHasValueCheck.IsChecked);
                Assert.True(control.AttributeHasValueCheck.IsEnabled);
                Assert.Equal(8, Shown(control.AttributeValueTypeCombo).Length);

                PickType(control, "String");
                PickShape(control.ShapeCombo, BasicCurveShape.Curve);
                Assert.Equal(new[] { "int64Range", "doubleRange" }, Shown(control.AttributeValueTypeCombo));
                Assert.Equal("int64Range", (control.AttributeValueTypeCombo.SelectedItem as ComboBoxItem)?.Content);

                // The Atom section is untouched by it.
                Assert.NotEqual(true, control.HasValueCheck.IsChecked);
                Assert.Equal(8, Shown(control.ValueTypeCombo).Length);

                // A Curve with Carries a value unticked is taken with no value: attributes
                // made with a Curve before the attribute had a value have none.
                control.AttributeHasValueCheck.IsChecked = false;
                var taken = Take(control)!;
                Assert.Equal(BasicCurveShape.Curve, taken.TimeShape);
                Assert.False(taken.CarriesValue);
            });
        }

        [Fact]
        public void UnderBoth_TheValueIsADoubleRangeFrom0To1_Fixed_AndLeavingBothFreesIt()
        {
            RunOnStaThread(() =>
            {
                var control = NewEditor();
                PickType(control, "String");
                control.AttributeValueBox.Text = "soft";
                PickTarget(control, TimeShapeTarget.Both);

                Assert.True(control.AttributeHasValueCheck.IsChecked);
                Assert.False(control.AttributeHasValueCheck.IsEnabled);
                Assert.False(control.AttributeValueTypeCombo.IsEnabled);
                Assert.Equal(new[] { "doubleRange" }, Shown(control.AttributeValueTypeCombo));
                Assert.Equal("doubleRange", (control.AttributeValueTypeCombo.SelectedItem as ComboBoxItem)?.Content);
                Assert.Equal(("0.0", "1.0"), (control.AttributeRangeLowBox.Text, control.AttributeRangeHighBox.Text));
                Assert.True(control.AttributeRangeLowBox.IsReadOnly);
                Assert.True(control.AttributeRangeHighBox.IsReadOnly);

                var atom = new Atom { Symbol = ZySymbol.Register, ValueType = "int64", Value = "80", TimeShape = BasicCurveShape.Constant };
                control.LoadAttribute(new ZyAttribute
                {
                    Name = "Swell", PrimarySymbol = ZySymbol.Tempo, TimeShape = BasicCurveShape.Curve, Atoms = { atom },
                });
                // Made before the attribute had a value: Both gives it its value, and the
                // entry still counts as unchanged.
                Assert.Equal(TimeShapeTarget.Both, (control.TimeShapeTargetList.SelectedItem as ComboBoxItem)?.Tag);
                Assert.False(control.HoldsEntryWork);
                Assert.Equal(("0.0", "1.0"), (control.AttributeRangeLowBox.Text, control.AttributeRangeHighBox.Text));
                // Taken from 0.0 to 1.0, whatever the boxes were made to hold.
                control.AttributeRangeHighBox.Text = "7";
                var taken = Take(control)!;
                Assert.Equal((ZyAttribute.ModulationValueType, ZyAttribute.ModulationValue), (taken.ValueType, taken.Value));
                Assert.True(taken.ModulatesAtoms);
                control.AttributeRangeHighBox.Text = AttributeDefinitionControl.ModulationHighText;

                // Leaving Both for Attribute frees the fields; the value stands.
                control.ConfirmAskOverride = _ => true;
                PickTarget(control, TimeShapeTarget.Attribute);
                Assert.True(control.AttributeHasValueCheck.IsEnabled);
                Assert.True(control.AttributeValueTypeCombo.IsEnabled);
                Assert.False(control.AttributeRangeHighBox.IsReadOnly);
                Assert.Equal(new[] { "int64Range", "doubleRange" }, Shown(control.AttributeValueTypeCombo));
                Assert.Equal("[0, 1]", Take(control)!.Value);
            });
        }

        [Fact]
        public void ASymbolValue_IsChosenThroughTheSymbolList_TiedToTheAttributesValueBox()
        {
            RunOnStaThread(() =>
            {
                var control = NewEditor();
                control.AttributeHasValueCheck.IsChecked = true;
                PickType(control, "Symbol");
                control.AttributeValueBox.Text = "Dori";
                Assert.Equal(Visibility.Visible, control.AttributeValueBoxHighlight.Visibility);
                Assert.Equal(Visibility.Hidden, control.AttributeSearchLine.Visibility);
                // The other boxes the list serves go grey until a choice is made; the
                // attribute's own Carries a value and Value type stay live.
                Assert.False(control.SymbolLane.IsEnabled);
                Assert.True(control.AttributeValueLane.IsEnabled);
                Assert.True(control.AttributeHasValueLane.IsEnabled);
                Assert.True(control.AttributeValueTypeLane.IsEnabled);

                control.SymbolList.SelectedItem = "Dorian";
                Assert.Equal("Dorian", control.AttributeValueBox.Text);
                Assert.True(control.SymbolLane.IsEnabled);
                Assert.Equal("Dorian", Take(control)!.Value);

                // Another type ends the tie.
                PickType(control, "String");
                Assert.Equal(Visibility.Collapsed, control.AttributeValueBoxHighlight.Visibility);
            });
        }

        [Fact]
        public void TheValuesFields_AreStepsOfTheEditorsHistory()
        {
            RunOnStaThread(() =>
            {
                var control = NewEditor();
                control.AttributeHasValueCheck.IsChecked = true;
                Assert.Equal("Carries a value", control.NextEntryUndo);
                PickType(control, "int64");
                Assert.Equal("the attribute's value type", control.NextEntryUndo);

                Assert.True(control.EntryUndoKey(Key.Z, ModifierKeys.Control, null));
                Assert.Null(control.AttributeValueTypeCombo.SelectedItem);
                Assert.True(control.EntryUndoKey(Key.Z, ModifierKeys.Control, null));
                Assert.NotEqual(true, control.AttributeHasValueCheck.IsChecked);
                Assert.True(control.EntryUndoKey(Key.Z, ModifierKeys.Control | ModifierKeys.Shift, null));
                Assert.True(control.AttributeHasValueCheck.IsChecked);
            });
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
