using System;
using System.Collections.Generic;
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
    /// D456 sixth amendment, his words 2026-12-15: "Both the attribute and atoms can have a
    /// time shape, but if atoms have a time shape, then the attribute Time shape, if it has
    /// one, must have a floating point domain extent of 0.0 to 1.0 and it necessarily
    /// modulates the values of all atoms T deltas simultaneously."
    /// </summary>
    public class AttributeModulatesAtomsTests
    {
        private static TimeCurve Rising => new()
        {
            Points =
            {
                new TimeCurvePoint { X = 0, Y = 0 },
                new TimeCurvePoint { X = 1, Y = 1 },
            },
        };

        private static ZyAttribute Swell(BasicCurveShape? own, TimeCurve? drawn = null) => new()
        {
            Name = "Swell",
            PrimarySymbol = ZySymbol.Tempo,
            TimeShape = own,
            TimeCurve = drawn,
            Atoms =
            {
                new Atom { Symbol = ZySymbol.Tempo, ValueType = "int64Range", Value = "60..120", TimeShape = BasicCurveShape.Curve },
                new Atom { Symbol = ZySymbol.Register, ValueType = "int64", Value = "80", TimeShape = BasicCurveShape.Constant },
            },
        };

        [Fact]
        public void ShapedAtoms_WithACurveOfTheAttributesOwn_AreOnBoth_AndWithoutOne_OnAtoms()
        {
            Assert.Equal(TimeShapeTarget.Both, Swell(BasicCurveShape.Curve).TimeShapeTarget);
            Assert.Equal(TimeShapeTarget.Both, Swell(BasicCurveShape.None, Rising).TimeShapeTarget);
            Assert.Equal(TimeShapeTarget.Atoms, Swell(BasicCurveShape.None).TimeShapeTarget);
            // No shape given is not read as a modulation: only a Curve set or drawn is.
            Assert.Equal(TimeShapeTarget.Atoms, Swell(null).TimeShapeTarget);

            var both = Swell(BasicCurveShape.Curve);
            Assert.True(both.ModulatesAtoms);
            Assert.True(both.HasCurveLanes);
            Assert.Equal(new[] { ZySymbol.Tempo }, both.CurveAtoms.Select(a => a.Symbol));
            Assert.Contains("modulated by its own curve", both.Description);
            Assert.False(Swell(BasicCurveShape.None).ModulatesAtoms);
        }

        [Fact]
        public void TheModulation_RunsFrom0To1_AndMultipliesTheAtomsValues()
        {
            // Not drawn yet: 1.0, which changes nothing.
            var waiting = Swell(BasicCurveShape.Curve);
            Assert.Equal(1.0, waiting.ModulationAt(0.5));
            Assert.Equal(80.0, waiting.ModulatedValueAt(80, 0.5));

            var rising = Swell(BasicCurveShape.Curve, Rising);
            Assert.Equal(0.0, rising.ModulationAt(0), 6);
            Assert.Equal(0.5, rising.ModulationAt(0.5), 6);
            Assert.Equal(1.0, rising.ModulationAt(1), 6);
            Assert.Equal(40.0, rising.ModulatedValueAt(80, 0.5), 6);

            // An attribute whose atoms have no shapes modulates nothing.
            var own = new ZyAttribute { Name = "Own", PrimarySymbol = ZySymbol.Tempo, TimeShape = BasicCurveShape.Curve, TimeCurve = Rising };
            Assert.Equal(TimeShapeTarget.Attribute, own.TimeShapeTarget);
            Assert.Equal(1.0, own.ModulationAt(0.25));
        }

        private static ComboBox Find(AttributeDefinitionControl control, string name) =>
            (ComboBox)LogicalTreeHelper.FindLogicalNode(control, name)!;

        private static void PickTarget(AttributeDefinitionControl control, TimeShapeTarget target)
        {
            var targets = Find(control, "TimeShapeTargetList");
            targets.SelectedItem = targets.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as TimeShapeTarget?) == target);
        }

        private static TimeShapeTarget ShownTarget(AttributeDefinitionControl control) =>
            (Find(control, "TimeShapeTargetList").SelectedItem as ComboBoxItem)?.Tag as TimeShapeTarget? ?? TimeShapeTarget.None;

        private static void Pick(ComboBox shapeCombo, BasicCurveShape shape) =>
            shapeCombo.SelectedItem = shapeCombo.Items.OfType<ComboBoxItem>().Single(i => (i.Tag as BasicCurveShape?) == shape);

        private static string[] Shown(ComboBox list) =>
            list.Items.OfType<ComboBoxItem>().Where(i => i.Visibility == Visibility.Visible).Select(i => (string)i.Content).ToArray();

        private static ZyAttribute? Take(AttributeDefinitionControl control)
        {
            var method = typeof(AttributeDefinitionControl).GetMethod("TryTakeAttribute", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var args = new object?[] { null };
            return (bool)method.Invoke(control, args)! ? (ZyAttribute?)args[0] : null;
        }

        [Fact]
        public void UnderBoth_BothShapeListsAreLit_TheAttributesOffersCurveAlone_AndItsCurveDoesNotShortenTheValueTypes()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                // An atom's symbol chosen, so the atom entry around its list is lit.
                typeof(AttributeDefinitionControl).GetMethod("ChooseSymbol", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .Invoke(control, new object[] { "Tempo", true });
                PickTarget(control, TimeShapeTarget.Both);
                var shapes = Find(control, "ShapeCombo");
                var atomShapes = Find(control, "AtomShapeCombo");
                var types = Find(control, "ValueTypeCombo");

                Assert.True(shapes.IsEnabled);
                Assert.True(atomShapes.IsEnabled);
                Assert.Equal(new[] { "Curve" }, Shown(shapes));
                Assert.Equal(BasicCurveShape.Curve, (shapes.SelectedItem as ComboBoxItem)?.Tag as BasicCurveShape?);

                // The attribute's curve is the modulation: the atom's value types are the
                // atom's own shape's to shorten.
                Pick(atomShapes, BasicCurveShape.Constant);
                Assert.Equal(8, Shown(types).Length);
                Pick(atomShapes, BasicCurveShape.Curve);
                Assert.Equal(new[] { "int64Range", "doubleRange" }, Shown(types));

                // Back on Attribute, Constant is offered again.
                PickTarget(control, TimeShapeTarget.Attribute);
                Assert.Equal(new[] { "Constant", "Curve" }, Shown(shapes));
            });
        }

        [Fact]
        public void AnAttributeOnBoth_OpensOnBoth_AndIsHandedBackWithItsCurveAndItsAtomsShapes()
        {
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                control.LoadAttribute(Swell(BasicCurveShape.Curve, Rising));
                Assert.Equal(TimeShapeTarget.Both, ShownTarget(control));
                Assert.Equal(BasicCurveShape.Curve, (Find(control, "ShapeCombo").SelectedItem as ComboBoxItem)?.Tag as BasicCurveShape?);

                var taken = Take(control)!;
                Assert.Equal(TimeShapeTarget.Both, taken.TimeShapeTarget);
                Assert.Equal(BasicCurveShape.Curve, taken.TimeShape);
                Assert.Equal(Rising.Points.Select(p => (p.X, p.Y)), taken.TimeCurve!.Points.Select(p => (p.X, p.Y)));
                Assert.Equal(new[] { BasicCurveShape.Curve, BasicCurveShape.Constant }, taken.Atoms.Select(a => a.TimeShape));
            });
        }

        [Fact]
        public void LeavingBoth_AsksBeforeTheCurveOrTheAtomsShapesGo_AndTakesOnlyWhatTheNewPickHasNoRoomFor()
        {
            RunOnStaThread(() =>
            {
                // To Atoms: the attribute's drawn curve goes, the atoms keep theirs.
                var control = new AttributeDefinitionControl();
                control.LoadAttribute(Swell(BasicCurveShape.Curve, Rising));
                var asked = new List<string>();
                control.ConfirmAskOverride = text => { asked.Add(text); return true; };
                PickTarget(control, TimeShapeTarget.Atoms);
                Assert.Single(asked);
                Assert.Contains("drawn", asked[0]);
                var onAtoms = Take(control)!;
                Assert.Equal(TimeShapeTarget.Atoms, onAtoms.TimeShapeTarget);
                Assert.Null(onAtoms.TimeCurve);

                // To Attribute: the atoms' shapes go, the drawn curve stays.
                var second = new AttributeDefinitionControl();
                second.LoadAttribute(Swell(BasicCurveShape.Curve, Rising));
                asked.Clear();
                second.ConfirmAskOverride = text => { asked.Add(text); return true; };
                PickTarget(second, TimeShapeTarget.Attribute);
                Assert.Single(asked);
                var onAttribute = Take(second)!;
                Assert.Equal(TimeShapeTarget.Attribute, onAttribute.TimeShapeTarget);
                Assert.NotNull(onAttribute.TimeCurve);
                Assert.All(onAttribute.Atoms, a => Assert.Equal(BasicCurveShape.None, a.TimeShape));

                // Kept: the list goes back to Both and nothing goes.
                var third = new AttributeDefinitionControl();
                third.LoadAttribute(Swell(BasicCurveShape.Curve, Rising));
                third.ConfirmAskOverride = _ => false;
                PickTarget(third, TimeShapeTarget.None);
                Assert.Equal(TimeShapeTarget.Both, ShownTarget(third));
                Assert.Equal(TimeShapeTarget.Both, Take(third)!.TimeShapeTarget);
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
