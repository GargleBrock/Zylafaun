using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Zylafaun.Views.Help;

/// <summary>
/// The look of an information pop-up, such as the text a cadence box opens (D567 second
/// amendment, his order 2026-12-24: "give those kinds of information pop-ups a look more akin
/// to the HelpCards. Make the font a little heavier than in the HelpCards. Make the links to
/// the glossary in blue rather than underlined"): the help card's light gray plate with rounded
/// corners and a shadow, black words a step heavier than a help card's, and Glossary words blue
/// with no line under them.
/// </summary>
internal static class InformationCard
{
    /// <summary>The room round the plate that its shadow is drawn into, as the help card has it.
    /// A pop-up placed against something on screen moves by this much to stand where its plate
    /// should.</summary>
    public const double ShadowRoom = 12;

    public const double TitleFontSize = 15;
    public const double TextFontSize = 13;

    /// <summary>A help card's words are of normal weight; these are a step heavier.</summary>
    public static readonly FontWeight TextWeight = FontWeights.SemiBold;

    /// <summary>A blue dark enough to read on the plate's light gray.</summary>
    public static readonly Brush LinkBrush = Frozen(Color.FromRgb(0x00, 0x38, 0xD0));

    private static readonly Brush FallbackPlate = Frozen(Color.FromRgb(0xC0, 0xC0, 0xC0));

    /// <summary>The plate round <paramref name="content"/>. <paramref name="outline"/>, when
    /// given, is drawn as a thin line round it (a cadence box's text carries the box's colour).</summary>
    public static Border Frame(UIElement content, Color? outline = null) => new()
    {
        Background = Application.Current?.TryFindResource("ZyNotificationBackground") as Brush ?? FallbackPlate,
        CornerRadius = new CornerRadius(8),
        Padding = new Thickness(14, 9, 14, 10),
        Margin = new Thickness(ShadowRoom),
        BorderBrush = outline is { } colour ? new SolidColorBrush(colour) : null,
        BorderThickness = new Thickness(outline == null ? 0 : 1.5),
        Effect = new DropShadowEffect { BlurRadius = 12, ShadowDepth = 3, Opacity = 0.6 },
        Child = content,
    };

    /// <summary>One line of the card. Words written <c>[words](glossary:file-name)</c> are
    /// links (<see cref="GlossaryLinkedText"/>); <paramref name="linked"/> holds the entries
    /// the card has linked already.</summary>
    public static TextBlock Line(string line, bool title, ISet<string> linked, Action<string> open)
    {
        var text = new TextBlock
        {
            FontSize = title ? TitleFontSize : TextFontSize,
            FontWeight = title ? FontWeights.Bold : TextWeight,
            Foreground = Brushes.Black,
        };
        GlossaryLinkedText.Append(text.Inlines, line, linked, LinkBrush, open);
        return text;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
