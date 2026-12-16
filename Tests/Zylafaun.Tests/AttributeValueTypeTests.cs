using System;
using System.Linq;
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
    /// D442 (2026-11-04): the attribute editor's value-type box is the house DropList
    /// reading his eight entries in his order; a value-type name written before D442
    /// loads into the new spelling; the Type list ends with Idiomatic.
    /// </summary>
    public class AttributeValueTypeTests
    {
        [Fact]
        public void The_value_type_box_is_a_DropList_reading_his_eight_entries_in_his_order()
        {
            string[] entries = Array.Empty<string>();
            bool isDropList = false;
            RunOnStaThread(() =>
            {
                var control = new AttributeDefinitionControl();
                var box = LogicalTreeHelper.FindLogicalNode(control, "ValueTypeCombo") as ComboBox;
                Assert.NotNull(box);
                isDropList = box is DropList;
                entries = box!.Items.OfType<ComboBoxItem>().Select(i => (string)i.Content).ToArray();
            });
            Assert.True(isDropList, "the value-type box is not a DropList");
            Assert.Equal(
                new[] { "Asset", "int64", "int64Range", "double", "doubleRange", "boolean", "Symbol", "String" },
                entries);
        }

        [Theory]
        [InlineData("Integer", "int64")]
        [InlineData("FloatingPoint", "double")]
        [InlineData("Boolean", "boolean")]
        [InlineData("dblRange", "doubleRange")]
        [InlineData("int64Range", "int64Range")]
        [InlineData("Asset", "Asset")]
        [InlineData("String", "String")]
        [InlineData("Symbol", "Symbol")]
        [InlineData(null, null)]
        public void An_atom_reads_a_value_type_name_from_before_D442_into_the_new_spelling(string? stored, string? expected)
        {
            var atom = new Atom { ValueType = stored };
            Assert.Equal(expected, atom.ValueType);
        }

        /// <summary>D444: the text a box settles on names a symbol exactly, or is contained
        /// by exactly one name; anything else chooses nothing.</summary>
        [Theory]
        [InlineData("Undefined", "Undefined")]
        [InlineData("undefined", "Undefined")]
        [InlineData("  Undefined ", "Undefined")]
        [InlineData("", null)]
        [InlineData("zzzz-no-such-symbol", null)]
        public void A_typed_text_resolves_to_a_symbol_exactly_or_as_the_one_name_containing_it(string typed, string? expected)
        {
            Assert.Equal(expected, AttributeDefinitionControl.ResolveTypedSymbol(typed));
        }

        [Fact]
        public void A_text_contained_by_several_names_resolves_to_none_and_by_one_to_that_one()
        {
            var names = Enum.GetNames(typeof(ZySymbol));
            // A text inside several names: the first letter of the vocabulary's names
            // is shared by many of them.
            string shared = names.GroupBy(n => n[0].ToString()).OrderByDescending(g => g.Count()).First().Key;
            Assert.Null(AttributeDefinitionControl.ResolveTypedSymbol(shared));
            // A whole name is always exactly one name, whatever else contains it. The
            // choosable names leave out TimeShape and the range sentinels, as the
            // editor's own list does.
            string longest = names
                .Where(n => n != nameof(ZySymbol.TimeShape) && !ZySymbolGroups.IsSentinel(n))
                .OrderByDescending(n => n.Length).First();
            Assert.Equal(longest, AttributeDefinitionControl.ResolveTypedSymbol(longest.ToLowerInvariant()));
        }

        /// <summary>Idiomatic (D442), then MIDI (D459), appended in that order.</summary>
        [Fact]
        public void The_type_list_ends_with_Idiomatic_then_MIDI()
        {
            var types = Enum.GetValues<AttributeType>();
            Assert.Equal(AttributeType.Idiomatic, types[^2]);
            Assert.Equal(AttributeType.Midi, types[^1]);
            Assert.Equal("Idiomatic", AttributeTypeNames.DisplayName(AttributeType.Idiomatic));
            Assert.Equal("MIDI", AttributeTypeNames.DisplayName(AttributeType.Midi));
        }

        // The test run's Application (TestApplication) already carries the house styles
        // the control's markup asks for; the control itself only needs an STA thread.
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
