using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models.Sketch;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D444 sixth amendment (his words 2026-12-04, after changing an atom in the Palette
/// Creation Studio: "No undo, however, fix that"): the attribute editor keeps its own
/// history of the attribute being entered. Ctrl+Z takes the last change back and
/// Ctrl+Shift+Z brings it forward, anywhere in the editor but a text box.
/// </summary>
public class AttributeEntryUndoTests
{
    private static void RunOnStaThread(ThreadStart body)
    {
        Exception? error = null;
        var t = new Thread(() =>
        {
            try
            {
                if (Application.Current == null)
                {
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute) });
                }
                body();
            }
            catch (Exception ex) { error = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
    }

    private static void Pump()
    {
        for (int i = 0; i < 3; i++)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }
    }

    private static Window Host(FrameworkElement content) => new()
    {
        Content = content,
        Left = -20000, Top = -20000, Width = 1200, Height = 500,
        ShowActivated = false, ShowInTaskbar = false,
        WindowStartupLocation = WindowStartupLocation.Manual,
    };

    private static void Click(Button button) =>
        button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, button));

    private static void WithEditor(Action<AttributeDefinitionControl> body) => RunOnStaThread(() =>
    {
        var c = new AttributeDefinitionControl
        {
            ErrorSink = message => throw new InvalidOperationException(message),
            ConfirmAskOverride = _ => true,
            SystemLibraryHolds = _ => false,
        };
        var window = Host(c);
        window.Show();
        try
        {
            Pump();
            body(c);
        }
        finally { window.Close(); }
    });

    private static bool CtrlZ(AttributeDefinitionControl c, object? source = null)
    {
        bool taken = c.EntryUndoKey(Key.Z, ModifierKeys.Control, source ?? c);
        Pump();
        return taken;
    }

    private static bool CtrlShiftZ(AttributeDefinitionControl c)
    {
        bool taken = c.EntryUndoKey(Key.Z, ModifierKeys.Control | ModifierKeys.Shift, c);
        Pump();
        return taken;
    }

    private static void AddBareAtom(AttributeDefinitionControl c, string symbol)
    {
        c.AtomSymbolBox.Text = symbol;
        Pump();
        Click(c.AddAtomToAttributeButton);
        Pump();
    }

    private static string[] AtomNames(AttributeDefinitionControl c) =>
        c.PendingList.Items.Cast<Atom>().Select(a => a.SymbolName).ToArray();

    [Fact]
    public void AnAtomAdded_IsTakenBackByCtrlZ_AndBroughtForwardByCtrlShiftZ()
    {
        WithEditor(c =>
        {
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            Assert.Equal("the attribute's symbol", c.NextEntryUndo);

            AddBareAtom(c, "Dorian");
            AddBareAtom(c, "Tonic");
            Assert.Equal(new[] { "Dorian", "Tonic" }, AtomNames(c));
            Assert.Equal("the Tonic atom added", c.NextEntryUndo);

            // Pressed with the keyboard on a button of the editor.
            Assert.True(CtrlZ(c, c.AddAtomToAttributeButton));
            Assert.Equal(new[] { "Dorian" }, AtomNames(c));
            Assert.Equal("Mode", c.SymbolFilterBox.Text);

            Assert.True(CtrlShiftZ(c));
            Assert.Equal(new[] { "Dorian", "Tonic" }, AtomNames(c));

            CtrlZ(c);
            CtrlZ(c);
            Assert.Empty(AtomNames(c));
            Assert.Equal("Mode", c.SymbolFilterBox.Text);

            // The attribute's symbol goes back too, and the name the program proposed for it.
            CtrlZ(c);
            Assert.Equal("", c.SymbolFilterBox.Text);
            Assert.Equal("", c.AttributeNameBox.Text);
            Assert.False(c.HoldsUnsavedWork(null));
            Assert.Null(c.NextEntryUndo);

            // With nothing left to take back, the keys are still the editor's.
            Assert.True(CtrlZ(c));
        });
    }

    [Fact]
    public void InATextBox_TheKeysAreTheBoxsOwn_AndOtherKeysDoNothing()
    {
        WithEditor(c =>
        {
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            AddBareAtom(c, "Dorian");

            Assert.False(c.EntryUndoKey(Key.Z, ModifierKeys.Control, c.AttributeNameBox));
            Assert.False(c.EntryUndoKey(Key.Z, ModifierKeys.Control, c.ValueBox));
            Assert.False(c.EntryUndoKey(Key.Z, ModifierKeys.None, c));
            Assert.False(c.EntryUndoKey(Key.Y, ModifierKeys.Control, c));
            Assert.False(c.EntryUndoKey(Key.Z, ModifierKeys.Control | ModifierKeys.Alt, c));
            Pump();
            Assert.Equal(new[] { "Dorian" }, AtomNames(c));
        });
    }

    [Fact]
    public void AnAtomsAppliedEdits_AreTakenBack()
    {
        WithEditor(c =>
        {
            c.SymbolFilterBox.Text = "Tempo";
            Pump();
            c.AtomSymbolBox.Text = "Tempo";
            Pump();
            c.HasValueCheck.IsChecked = true;
            c.ValueTypeCombo.SelectedItem = c.ValueTypeCombo.Items.OfType<ComboBoxItem>().First(i => (string)i.Content == "int64");
            c.ValueBox.Text = "60";
            Pump();
            Click(c.AddAtomToAttributeButton);
            Pump();
            Assert.Equal("60", c.PendingList.Items.Cast<Atom>().Single().Value);

            Assert.True(c.OpenAtomForEditing(c.PendingList.Items.Cast<Atom>().Single()));
            c.ValueBox.Text = "72";
            Pump();
            Click(c.AddAtomToAttributeButton);
            Pump();
            Assert.Equal("72", c.PendingList.Items.Cast<Atom>().Single().Value);
            Assert.Equal("the Tempo atom's edits", c.NextEntryUndo);

            CtrlZ(c);
            Assert.Equal("60", c.PendingList.Items.Cast<Atom>().Single().Value);
            CtrlShiftZ(c);
            Assert.Equal("72", c.PendingList.Items.Cast<Atom>().Single().Value);
        });
    }

    [Fact]
    public void RemovedAndMovedAtoms_AreTakenBack()
    {
        WithEditor(c =>
        {
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            AddBareAtom(c, "Dorian");
            AddBareAtom(c, "Tonic");

            c.PendingList.SelectedIndex = 1;
            Click(c.MoveAtomUpButton);
            Pump();
            Assert.Equal(new[] { "Tonic", "Dorian" }, AtomNames(c));
            Assert.Equal("an atom moved", c.NextEntryUndo);

            c.PendingList.SelectedIndex = 0;
            Click(c.DeleteAtomButton);
            Pump();
            Assert.Equal(new[] { "Dorian" }, AtomNames(c));

            CtrlZ(c);
            Assert.Equal(new[] { "Tonic", "Dorian" }, AtomNames(c));
            CtrlZ(c);
            Assert.Equal(new[] { "Dorian", "Tonic" }, AtomNames(c));
        });
    }

    [Fact]
    public void DomainsAndClear_AreSteps_AndClearComesBackWhole()
    {
        WithEditor(c =>
        {
            c.SymbolFilterBox.Text = "Mode";
            Pump();

            // The Domain(s) list (Time shape until D531 sixth amendment); the Type list
            // that stood before it is gone (D394 fifth amendment).
            c.TimeShapeTargetList.SelectedIndex = (int)TimeShapeTarget.Attribute;
            Pump();
            Assert.Equal("Domain(s)", c.NextEntryUndo);
            Assert.NotNull(c.ShapeCombo.SelectedItem);

            // The attribute's Constant ticks the attribute's own Carries a value (D456
            // fifth and seventh amendments), not the Atom section's.
            Assert.True(c.AttributeHasValueCheck.IsChecked);
            Assert.NotEqual(true, c.HasValueCheck.IsChecked);
            AddBareAtom(c, "Dorian");
            string name = c.AttributeNameBox.Text;

            c.LeaveEntryAskOverride = _ => 1; // Discard it and clear
            Click(c.ClearEntryButton);
            Pump();
            Assert.Empty(AtomNames(c));
            Assert.Equal("", c.SymbolFilterBox.Text);
            Assert.Equal("Clear", c.NextEntryUndo);

            // Ctrl+Z brings the whole entry back.
            CtrlZ(c);
            Assert.Equal(new[] { "Dorian" }, AtomNames(c));
            Assert.Equal("Mode", c.SymbolFilterBox.Text);
            Assert.Equal(name, c.AttributeNameBox.Text);
            Assert.Equal((int)TimeShapeTarget.Attribute, c.TimeShapeTargetList.SelectedIndex);
            Assert.NotNull(c.ShapeCombo.SelectedItem);
            Assert.True(c.AttributeHasValueCheck.IsChecked);

            CtrlZ(c); // the atom
            CtrlZ(c); // Domain(s), with the tick it gave the attribute's Carries a value
            Assert.Equal((int)TimeShapeTarget.None, c.TimeShapeTargetList.SelectedIndex);
            Assert.Null(c.ShapeCombo.SelectedItem);
            Assert.NotEqual(true, c.AttributeHasValueCheck.IsChecked);
            Assert.Equal("the attribute's symbol", c.NextEntryUndo);
        });
    }

    [Fact]
    public void ANameTyped_IsAStepOfItsOwn_AndASubmitEndsTheHistory()
    {
        WithEditor(c =>
        {
            c.SymbolFilterBox.Text = "Mode";
            Pump();
            string proposed = c.AttributeNameBox.Text;
            c.AttributeNameBox.Text = "My mode";
            Pump();
            AddBareAtom(c, "Dorian");

            CtrlZ(c);
            Assert.Empty(AtomNames(c));
            Assert.Equal("My mode", c.AttributeNameBox.Text);
            CtrlZ(c);
            Assert.Equal(proposed, c.AttributeNameBox.Text);

            CtrlShiftZ(c);
            CtrlShiftZ(c);
            Assert.Equal("My mode", c.AttributeNameBox.Text);
            Assert.Equal(new[] { "Dorian" }, AtomNames(c));

            c.AttributeDefined += (_, args) => args.Accepted = true;
            Click(c.AddAttributeToButton);
            Pump();
            Assert.Null(c.NextEntryUndo);
            Assert.Null(c.NextEntryRedo);
        });
    }
}
