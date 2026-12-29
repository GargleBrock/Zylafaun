using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;
using Zylafaun.Views.Help;

namespace Zylafaun.Tests;

/// <summary>
/// D603 (his order 2026-12-28: "Set the Z key up to turn HelpCards on and off."). The windows
/// here are the test's own: a dialog or a tab of the program would write the choice into his
/// settings. And D604 (his "yes" the same day): a card being edited stays until it is saved or
/// the edit is cancelled.
/// </summary>
public class HelpCardsKeyTests
{
    private sealed class Tab : UserControl, HelpCard.IHelpCardHost
    {
        public bool HelpCardsHidden { get; private set; }
        public void ToggleHelpCards()
        {
            HelpCardsHidden = !HelpCardsHidden;
            if (HelpCardsHidden) HelpCard.CloseCardsFor(this);
        }
    }

    [Fact]
    public void Z_turns_the_cards_off_and_on_where_the_pointer_is_and_nowhere_else() => WithWindow((tab, inTab, beside) =>
    {
        PointAt(inTab);
        PumpUntil(() => HelpCard.Hovering is not null, "no card in the tab");
        // The pointer on the control: its card goes, and comes back without the pointer moving.
        HelpCard.ToggleAt(inTab);
        Assert.True(tab.HelpCardsHidden);
        Assert.Null(HelpCard.Hovering);
        HelpCard.ToggleAt(inTab);
        PumpUntil(() => HelpCard.Hovering is not null, "the card did not come back");
        // The pointer on the card itself: the card's own tab is meant.
        HelpCard.ToggleAt(HelpCard.Hovering!.Value.Card.BodyPanel);
        Assert.True(tab.HelpCardsHidden);
        Assert.Null(HelpCard.Hovering);
        Leave(inTab);

        // What stands in no tab keeps its cards, and has them turned off apart from the tab's.
        PointAt(beside);
        PumpUntil(() => HelpCard.Hovering is not null, "no card beside the tab");
        HelpCard.ToggleAt(beside);
        Assert.Null(HelpCard.Hovering);
        HelpCard.ToggleAt(inTab);
        Assert.False(tab.HelpCardsHidden);
        Assert.True(HelpCard.SwitchFor(beside)!.HelpCardsHidden);
        Leave(beside);
        PointAt(beside);
        Wait(HelpCard.ShowDelayMilliseconds + 150);
        Assert.Null(HelpCard.Hovering);
    });

    [Fact]
    public void A_card_being_edited_stays() => WithWindow((tab, inTab, _) =>
    {
        PointAt(inTab);
        PumpUntil(() => HelpCard.Hovering is not null, "no card");
        var card = HelpCard.Hovering!.Value.Card;
        card.OpenEditor();
        HelpCard.ToggleAt(inTab);
        Assert.True(tab.HelpCardsHidden);
        Assert.True(card.IsVisible && card.IsEditing);
        card.CloseOnce();
    });

    /// <summary>D604: what was typed into a card goes only by its own Save or Cancel.</summary>
    [Fact]
    public void A_card_being_edited_stays_whatever_the_mouse_does() => WithWindow((_, inTab, beside) =>
    {
        var card = EditedCard(inTab);
        Leave(inTab);

        PointAt(beside);
        Wait(HelpCard.ShowDelayMilliseconds + 150);
        Assert.True(card.IsVisible, "the card of another control took its place");
        Assert.Null(HelpCard.Hovering);
        Leave(beside);

        inTab.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent });
        Assert.True(card.IsVisible, "it went when its control was used");

        ClickBesideTheEditor(card);
        Assert.True(card.IsVisible, "it went at a click beside its text boxes");
        Assert.Equal("Words typed.", card.BodyEditBox.Text);

        // The edit ended, the card answers as before.
        card.CancelEditButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert.True(card.IsVisible);
        PointAt(beside);
        PumpUntil(() => HelpCard.Hovering is not null, "no other card after the edit");
        Assert.False(card.IsVisible);
    });

    /// <summary>D604 and D212: a window that closes with the card asks first, and only when something was typed.</summary>
    [Fact]
    public void A_window_does_not_close_over_an_unsaved_edit_without_asking() => WithWindow((_, _, beside) =>
    {
        string kept = "What it is for.";
        bool canSave = true;
        HelpCard.SetParts(beside, () => new[] { HelpCardPart.Written(kept, words =>
        {
            if (!canSave) throw new InvalidOperationException("The file cannot be written.");
            kept = words;
            return "a file of the test";
        }) });
        var window = Window.GetWindow(beside)!;
        int asked = 0;
        var answer = SaveClearChoice.Cancel;
        HelpCardWindow.AnswerInTests = () => { asked++; return answer; };
        try
        {
            PointAt(beside);
            PumpUntil(() => HelpCard.Hovering is not null, "no card");
            var card = HelpCard.Hovering!.Value.Card;
            card.OpenEditor();
            var box = Assert.Single(card.PartsEditPanel.Children.OfType<TextBox>());
            box.Text = "Words typed.";

            window.Close();
            Assert.Equal(1, asked);
            Assert.True(window.IsVisible && card.IsVisible && card.IsEditing);
            Assert.Equal("Words typed.", box.Text);

            // Words that cannot be saved keep the window open too.
            (answer, canSave) = (SaveClearChoice.SaveAndClear, false);
            window.Close();
            Assert.Equal(2, asked);
            Assert.True(window.IsVisible && card.IsEditing && card.EditStatusText.IsVisible);

            canSave = true;
            window.Close();
            Assert.Equal(3, asked);
            Assert.False(window.IsVisible);
            Assert.False(card.IsVisible);
            Assert.Equal("Words typed.", kept);
        }
        finally { HelpCardWindow.AnswerInTests = null; }
    });

    [Fact]
    public void A_window_closes_unasked_over_an_editor_in_which_nothing_was_typed() => WithWindow((_, inTab, _) =>
    {
        HelpCardWindow.AnswerInTests = () => throw new InvalidOperationException("It asked.");
        try
        {
            PointAt(inTab);
            PumpUntil(() => HelpCard.Hovering is not null, "no card");
            HelpCard.Hovering!.Value.Card.OpenEditor();
            var window = Window.GetWindow(inTab)!;
            window.Close();
            Assert.False(window.IsVisible);
        }
        finally { HelpCardWindow.AnswerInTests = null; }
    });

    private static HelpCardWindow EditedCard(FrameworkElement control)
    {
        PointAt(control);
        PumpUntil(() => HelpCard.Hovering is not null, "no card");
        var card = HelpCard.Hovering!.Value.Card;
        card.OpenEditor();
        card.BodyEditBox.Text = "Words typed.";
        return card;
    }

    private static void ClickBesideTheEditor(HelpCardWindow card)
    {
        foreach (var part in new[] { UIElement.PreviewMouseLeftButtonDownEvent, UIElement.PreviewMouseLeftButtonUpEvent })
            card.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = part });
    }

    [Fact]
    public void The_key_is_heard_from_a_window_and_a_Z_that_is_typed_is_left_alone() => WithWindow((_, _, beside) =>
    {
        HelpCardsKey.Register();
        var window = Window.GetWindow(beside)!;
        KeyEventArgs Press(Key key)
        {
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent };
            window.RaiseEvent(e);
            return e;
        }
        bool hidden = HelpCard.SwitchFor(window)!.HelpCardsHidden;
        Assert.True(Press(Key.Z).Handled);
        Assert.Equal(!hidden, HelpCard.SwitchFor(window)!.HelpCardsHidden);
        Assert.False(Press(Key.X).Handled);
        Assert.True(Press(Key.Z).Handled);
        Assert.Equal(hidden, HelpCard.SwitchFor(window)!.HelpCardsHidden);

        foreach (IInputElement typing in new IInputElement[] { new TextBox(), new PasswordBox(), new RichTextBox(), new ComboBox { IsEditable = true }, new ComboBoxItem(), new DataGridCell(), new MenuItem() })
            Assert.True(HelpCardsKey.KeepsTheKey(typing), typing.GetType().Name);
        foreach (IInputElement? other in new IInputElement?[] { null, new Button(), new ComboBox(), new ListBoxItem(), new Border() })
            Assert.False(HelpCardsKey.KeepsTheKey(other), other?.GetType().Name);
    });

    private static void PointAt(FrameworkElement control) => HelpCard.SetPointerIsOnDrawn(control, true);
    private static void Leave(FrameworkElement control) => HelpCard.SetPointerIsOnDrawn(control, false);

    private static void WithWindow(Action<Tab, FrameworkElement, FrameworkElement> check) => NotationSpanLaneTests.RunOnStaThread(() =>
    {
        Button WithCard(string title)
        {
            var button = new Button { Content = title };
            HelpCard.SetTitle(button, title);
            HelpCard.SetSuppressionKey(button, "HelpCardsKeyTests." + title);
            HelpCard.SetText(button, "What it is for.");
            return button;
        }
        var inTab = WithCard("In the tab");
        var beside = WithCard("Beside the tab");
        var tab = new Tab { Content = inTab };
        var window = new Window
        {
            Content = new StackPanel { Children = { tab, beside } },
            Width = 300, Height = 200, Left = -4000, Top = -4000,
            WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false,
        };
        HelpCard.CardPlaceInTests = new Point(-4000, -4000);
        try
        {
            window.Show();
            check(tab, inTab, beside);
        }
        finally
        {
            window.Close();
            HelpCard.CardPlaceInTests = null;
        }
    });

    private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private static void PumpUntil(Func<bool> done, string otherwise)
    {
        var end = DateTime.UtcNow.AddSeconds(10);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < end, otherwise);
            Pump();
            Thread.Sleep(5);
        }
    }

    private static void Wait(int milliseconds)
    {
        var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
        while (DateTime.UtcNow < end) { Pump(); Thread.Sleep(5); }
    }
}
