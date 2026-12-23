using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;
using Xunit;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// D505: one menu look across the program — black plate, white text, the highlighted item's
/// TEXT in the highlight colour, the plate behind it unchanged. The look is
/// <c>Styles/MenuStyles.xaml</c>, merged at application level; the code-built
/// <see cref="DarkContextMenu"/> draws the same from its own template.
/// </summary>
public class HouseMenuLookTests
{
    private static readonly Color Highlight = Color.FromRgb(0x02, 0xD1, 0xD4);

    private static IEnumerable<XElement> HighlightTriggers(XDocument xaml)
        => xaml.Descendants().Where(e => e.Name.LocalName == "Trigger"
            && (string?)e.Attribute("Property") is "IsHighlighted" or "IsSubmenuOpen");

    [Fact]
    public void The_house_menu_styles_light_the_text_of_a_highlighted_item_and_never_its_plate()
    {
        var xaml = XDocument.Load(Path.Combine(RepoRoot(), "Styles", "MenuStyles.xaml"));
        var triggers = HighlightTriggers(xaml).ToList();

        // Four item templates: a leaf, a list-bearing item, a bar heading with a list and one without.
        Assert.Equal(6, triggers.Count);
        foreach (var trigger in triggers)
        {
            var setters = trigger.Elements().Where(e => e.Name.LocalName == "Setter").ToList();
            Assert.DoesNotContain(setters, s => ((string?)s.Attribute("Property") ?? "").Contains("Background"));
            Assert.Contains(setters, s => (string?)s.Attribute("TargetName") == "Label"
                && (string?)s.Attribute("Property") == "TextElement.Foreground"
                && ((string?)s.Attribute("Value") ?? "").Contains("ZySplitBorderHighlight"));
        }
    }

    /// <summary>D505 first amendment: no border round any menu.</summary>
    [Fact]
    public void No_menu_carries_a_border()
    {
        var xaml = XDocument.Load(Path.Combine(RepoRoot(), "Styles", "MenuStyles.xaml"));
        Assert.DoesNotContain(xaml.Descendants(), e => e.Attribute("BorderBrush") != null);
        Assert.DoesNotContain(xaml.Descendants(), e => e.Attribute("BorderThickness") != null);
        var thickness = xaml.Descendants().Where(e => e.Name.LocalName == "Setter"
            && (string?)e.Attribute("Property") == "BorderThickness").ToList();
        Assert.All(thickness, s => Assert.Equal("0", (string?)s.Attribute("Value")));

        RunOnStaThread(() =>
        {
            var resources = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/Zylafaun;component/Styles/MenuStyles.xaml", UriKind.Absolute)
            };
            var styled = new ContextMenu { Style = (Style)resources["HouseContextMenuStyle"] };
            Assert.Equal(new Thickness(0), styled.BorderThickness);
            Assert.Equal(new Thickness(0), DarkContextMenu.Create().BorderThickness);
        });
    }

    /// <summary>
    /// D80 amendment 8: an open drop list highlights as a menu does — the entry under the
    /// pointer shows its text in the highlight colour and its background does not change.
    /// The dim teal plate (#FF0E5254) is gone from the drop list's style.
    /// </summary>
    [Fact]
    public void A_drop_list_entry_under_the_pointer_lights_its_text_and_not_its_background()
    {
        string path = Path.Combine(RepoRoot(), "Themes", "Generic.xaml");
        Assert.DoesNotContain("0E5254", File.ReadAllText(path), StringComparison.OrdinalIgnoreCase);

        var xaml = XDocument.Load(path);
        var entryStyle = xaml.Descendants().Single(e => e.Name.LocalName == "Style"
            && ((string?)e.Attribute("TargetType") ?? "").Contains("ComboBoxItem")
            && e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value.Contains("EntryStyleKey")));
        var triggers = entryStyle.Descendants().Where(e => e.Name.LocalName == "Trigger"
            && ((string?)e.Attribute("Property") ?? "") is "IsMouseOver" or "controls:DropList.IsSubmenuShown").ToList();
        Assert.Equal(2, triggers.Count);
        foreach (var trigger in triggers)
        {
            var setter = Assert.Single(trigger.Elements());
            Assert.Equal("TextElement.Foreground", (string?)setter.Attribute("Property"));
            Assert.Contains("ZySplitBorderHighlight", (string?)setter.Attribute("Value"));
        }

        // The fly-out list of a submenu entry (D422) the same.
        var flyOut = xaml.Descendants().Single(e => e.Name.LocalName == "Trigger"
            && (string?)e.Attribute("SourceName") == "SubmenuEntryBackground");
        var flyOutSetter = Assert.Single(flyOut.Elements());
        Assert.Equal("TextElement.Foreground", (string?)flyOutSetter.Attribute("Property"));
        Assert.Contains("ZySplitBorderHighlight", (string?)flyOutSetter.Attribute("Value"));
    }

    [Fact]
    public void The_application_merges_the_house_menu_styles()
    {
        string app = File.ReadAllText(Path.Combine(RepoRoot(), "App.xaml"));
        Assert.Contains("Styles/MenuStyles.xaml", app);
    }

    /// <summary>
    /// D554: a list longer than its room scrolls with the house's dark scroll bar, in a menu
    /// and in a list that flies out of one (the Navigator's Contents of a Cantus is such a list).
    /// </summary>
    [Fact]
    public void A_list_longer_than_its_room_scrolls_with_the_dark_scroll_bar()
    {
        RunOnStaThread(() =>
        {
            var resources = new ResourceDictionary
            {
                Source = new Uri("pack://application:,,,/Zylafaun;component/Styles/MenuStyles.xaml", UriKind.Absolute)
            };
            var itemStyle = (Style)resources["HouseMenuItemStyle"];
            var heading = new MenuItem { Header = "Contents", Style = itemStyle, Resources = resources };
            var menu = new ContextMenu { Style = (Style)resources["HouseContextMenuStyle"], Resources = resources };
            for (int i = 0; i < 40; i++) heading.Items.Add(new MenuItem { Header = $"Line {i}", Style = itemStyle });
            menu.Items.Add(heading);
            for (int i = 0; i < 40; i++) menu.Items.Add(new MenuItem { Header = $"Entry {i}", Style = itemStyle });

            void Check(FrameworkElement list)
            {
                list.Measure(new Size(400, 200));
                list.Arrange(new Rect(0, 0, 400, 200));
                list.UpdateLayout();
                var bar = Below(list).OfType<System.Windows.Controls.Primitives.ScrollBar>()
                    .Single(b => b.Orientation == Orientation.Vertical && b.Visibility == Visibility.Visible);
                Assert.Equal(8.0, bar.ActualWidth);
            }
            Check(menu);
            heading.ApplyTemplate();
            var popup = (System.Windows.Controls.Primitives.Popup)heading.Template.FindName("PART_Popup", heading);
            Check((FrameworkElement)popup.Child);
        });
    }

    private static IEnumerable<DependencyObject> Below(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var deeper in Below(child)) yield return deeper;
        }
    }

    /// <summary>
    /// No window or control keeps a menu look of its own: outside the house styles, no XAML
    /// file styles a MenuItem or a ContextMenu, or answers IsHighlighted. A menu that must
    /// differ is a ruling first, and then an entry here.
    /// </summary>
    [Fact]
    public void No_other_XAML_file_carries_a_menu_look_of_its_own()
    {
        string root = RepoRoot();
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(root, "*.xaml", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, file);
            if (relative.StartsWith("bin", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("obj", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("Tests", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("RetiredFeatures", StringComparison.OrdinalIgnoreCase)
                || relative.Equals(Path.Combine("Styles", "MenuStyles.xaml"), StringComparison.OrdinalIgnoreCase))
                continue;

            XDocument xaml;
            try { xaml = XDocument.Load(file); }
            catch { continue; }

            foreach (var element in xaml.Descendants())
            {
                string name = element.Name.LocalName;
                string target = (string?)element.Attribute("TargetType") ?? string.Empty;
                bool plainMenuType = target is "MenuItem" or "ContextMenu" or "Menu"
                    or "{x:Type MenuItem}" or "{x:Type ContextMenu}" or "{x:Type Menu}";
                if ((name == "Style" || name == "ControlTemplate") && plainMenuType)
                    offenders.Add($"{relative}: {name} for {target}");
                if (name == "Trigger" && (string?)element.Attribute("Property") == "IsHighlighted")
                    offenders.Add($"{relative}: an IsHighlighted trigger");
                if ((name == "ContextMenu" || name == "Menu" || name == "MenuItem")
                    && (element.Attribute("Background") != null || element.Attribute("Foreground") != null))
                    offenders.Add($"{relative}: <{name}> with its own Background or Foreground");
            }
        }
        Assert.True(offenders.Count == 0, "menu looks outside Styles/MenuStyles.xaml:\n" + string.Join("\n", offenders));
    }

    [Fact]
    public void The_code_built_menu_is_black_and_lights_the_label_of_a_highlighted_item()
    {
        RunOnStaThread(() =>
        {
            var menu = DarkContextMenu.Create();

            Assert.Equal(Colors.Black, ((SolidColorBrush)menu.Background).Color);
            Assert.Equal(Colors.White, ((SolidColorBrush)menu.Foreground).Color);

            var template = (ControlTemplate)menu.ItemContainerStyle.Setters.OfType<Setter>()
                .Single(s => s.Property == Control.TemplateProperty).Value;
            foreach (var property in new[] { MenuItem.IsHighlightedProperty, MenuItem.IsSubmenuOpenProperty })
            {
                var trigger = template.Triggers.OfType<Trigger>().Single(t => t.Property == property);
                var setters = trigger.Setters.OfType<Setter>().ToList();
                Assert.DoesNotContain(setters, s => s.Property == Border.BackgroundProperty || s.Property == Control.BackgroundProperty);
                var label = setters.Single(s => s.TargetName == "Label");
                Assert.Equal(TextBlock.ForegroundProperty, label.Property);
                Assert.Equal(Highlight, ((SolidColorBrush)label.Value).Color);
            }
        });
    }

    /// <summary>
    /// The four kinds of menu item, made with the house style and highlighted as the pointer
    /// highlights them: the label's text goes from white to the highlight colour, and the
    /// plate is black before and after.
    /// </summary>
    [Fact]
    public void A_highlighted_item_of_each_kind_shows_highlight_coloured_text_on_an_unchanged_black_plate()
    {
        RunOnStaThread(() =>
        {
            var resources = new ResourceDictionary();
            foreach (var name in new[] { "Colors", "MenuStyles" })
                resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            var style = (Style)resources["HouseMenuItemStyle"];
            MenuItem Item(string header) => new() { Header = header, Style = style, Resources = resources };

            // A bar heading with a list, a bar heading without, a list item with a list, a leaf.
            var barHeading = Item("File");
            var leaf = Item("Save");
            var listHeading = Item("Asset Creation");
            listHeading.Items.Add(Item("Melodies"));
            barHeading.Items.Add(leaf);
            barHeading.Items.Add(listHeading);
            var barItem = Item("Help");
            var bar = new Menu { Resources = resources, Style = (Style)resources[typeof(Menu)] };
            bar.Items.Add(barHeading);
            bar.Items.Add(barItem);
            // Laid out, with no window: the bar takes its two headings as its items.
            bar.Measure(new Size(600, 60));
            bar.Arrange(new Rect(0, 0, 600, 60));

            Assert.Equal(MenuItemRole.TopLevelHeader, barHeading.Role);
            Assert.Equal(MenuItemRole.TopLevelItem, barItem.Role);
            Assert.Equal(MenuItemRole.SubmenuHeader, listHeading.Role);
            Assert.Equal(MenuItemRole.SubmenuItem, leaf.Role);
            Assert.Equal(Colors.Black, ((SolidColorBrush)bar.Background).Color);

            var key = (DependencyPropertyKey)typeof(MenuItem)
                .GetField("IsHighlightedPropertyKey", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .GetValue(null)!;

            foreach (var item in new[] { barHeading, barItem, listHeading, leaf })
            {
                Assert.True(item.ApplyTemplate() || item.Template != null);
                var label = (ContentPresenter)item.Template.FindName("Label", item);
                var plate = (Border)(item.Template.FindName("ItemBorder", item) ?? item.Template.FindName("HeaderBorder", item));

                Assert.Equal(Colors.White, ((SolidColorBrush)item.Foreground).Color);
                Assert.Equal(Colors.Black, ((SolidColorBrush)plate.Background).Color);

                item.SetValue(key, true);
                Assert.True(item.IsHighlighted);
                Assert.Equal(Highlight, ((SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(label)).Color);
                Assert.Equal(Colors.Black, ((SolidColorBrush)plate.Background).Color);
                // The item's own Foreground stays white, so the items of its list are not lit with it.
                Assert.Equal(Colors.White, ((SolidColorBrush)item.Foreground).Color);

                item.SetValue(key, false);
                Assert.Equal(Colors.White, ((SolidColorBrush)System.Windows.Documents.TextElement.GetForeground(label)).Color);
            }
        });
    }

    /// <summary>The highlight colour the code-built menu holds as a number is the resource's.</summary>
    [Fact]
    public void The_highlight_colour_is_ZySplitBorderHighlight()
    {
        var colors = XDocument.Load(Path.Combine(RepoRoot(), "Styles", "Colors.xaml"));
        string? value = colors.Descendants().Where(e => e.Name.LocalName == "Color")
            .Single(e => e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "ZySplitBorderHighlightColor")).Value;
        Assert.Equal(Highlight, (Color)ColorConverter.ConvertFromString(value));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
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
