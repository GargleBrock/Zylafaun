using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The house dark context menu. The stock WPF <see cref="MenuItem"/> template
    /// reserves a left column for icons and checkmarks and draws it in the
    /// system's light chrome — on this app's dark menus that column renders as a
    /// white strip laid over the left of every label. <see cref="Create"/> builds
    /// a menu whose item template has no such column. Its look is the house menu
    /// look of <c>Styles/MenuStyles.xaml</c> (ruling D505, 2026-11-14): black plate
    /// inside a 1px white outline, white label, the highlighted item's label in the
    /// highlight colour on an unchanged plate, gray when disabled. First written inside
    /// <c>DialogLiteWindow</c>; extracted 2026-08-11 so every code-built menu
    /// shares it.
    /// </summary>
    public static class DarkContextMenu
    {
        private static readonly Color PlateColor = Colors.Black;
        // No border round a menu (D505 first amendment); the colour is kept for the brush the
        // borderless plates still carry.
        private static readonly Color OutlineColor = Colors.Black;
        private static readonly Color SeparatorColor = Color.FromRgb(0x5A, 0x5A, 0x5A);
        // ZySplitBorderHighlight, the house highlight colour (Styles/Colors.xaml).
        private static readonly Color HighlightColor = Color.FromRgb(0x02, 0xD1, 0xD4);
        private static readonly Color DisabledTextColor = Color.FromRgb(0x80, 0x80, 0x80);

        /// <summary>
        /// A closed, empty menu wearing the house look. Add items (string
        /// <c>Header</c> plus <c>Click</c> or <c>Command</c>), then set
        /// <c>PlacementTarget</c> and <c>IsOpen</c>. Separators come from
        /// <see cref="CreateSeparator"/> — a stock <see cref="Separator"/> would
        /// take the light chrome and, under this menu's item style, throw.
        /// </summary>
        public static ContextMenu Create()
        {
            var menu = new ContextMenu
            {
                Background = new SolidColorBrush(PlateColor),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                BorderBrush = new SolidColorBrush(OutlineColor),
                Padding = new Thickness(0),
                HasDropShadow = false
            };

            // The menu's own template: one border, no default light chrome or
            // reserved-column padding.
            var menuTemplate = new ControlTemplate(typeof(ContextMenu));
            var menuBorder = new FrameworkElementFactory(typeof(Border));
            menuBorder.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            menuBorder.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
            menuBorder.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
            menuBorder.SetValue(Border.PaddingProperty, new Thickness(0));
            var host = new FrameworkElementFactory(typeof(StackPanel));
            host.SetValue(Panel.IsItemsHostProperty, true);
            host.SetValue(FrameworkElement.MarginProperty, new Thickness(0));
            menuBorder.AppendChild(host);
            menuTemplate.VisualTree = menuBorder;
            menu.Template = menuTemplate;

            // The item template: a padded plate and the label — plus, since
            // 2026-08-18, the parts an item WITH SUB-ITEMS needs: a small "▸"
            // at the right end (shown only when the item has children) and the
            // popup the children open in, wearing the same plate-and-outline
            // look as the menu itself. An item with no children renders
            // exactly as before — the arrow is collapsed and the popup never
            // opens — so every existing flat menu is untouched.
            var itemStyle = new Style(typeof(MenuItem));
            itemStyle.Setters.Add(new Setter(Control.OverridesDefaultStyleProperty, true));
            itemStyle.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
            itemStyle.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            itemStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(0)));

            var template = new ControlTemplate(typeof(MenuItem));
            var root = new FrameworkElementFactory(typeof(Grid));

            var plate = new FrameworkElementFactory(typeof(Border)) { Name = "Bd" };
            plate.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            plate.SetValue(Border.PaddingProperty, new Thickness(12, 6, 12, 6));
            plate.SetValue(UIElement.SnapsToDevicePixelsProperty, true);

            var row = new FrameworkElementFactory(typeof(DockPanel));
            var arrow = new FrameworkElementFactory(typeof(TextBlock)) { Name = "SubmenuArrow" };
            arrow.SetValue(DockPanel.DockProperty, Dock.Right);
            arrow.SetValue(TextBlock.TextProperty, "▸");
            arrow.SetValue(TextBlock.ForegroundProperty, Brushes.White);
            arrow.SetValue(FrameworkElement.MarginProperty, new Thickness(10, 0, 0, 0));
            arrow.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            arrow.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            row.AppendChild(arrow);
            var label = new FrameworkElementFactory(typeof(TextBlock)) { Name = "Label" };
            label.SetValue(TextBlock.TextProperty, new TemplateBindingExtension(HeaderedItemsControl.HeaderProperty));
            label.SetValue(TextBlock.ForegroundProperty, Brushes.White);
            label.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.AppendChild(label);
            plate.AppendChild(row);
            root.AppendChild(plate);

            // The submenu popup. "PART_Popup" is the name MenuItem's own logic
            // looks for; IsOpen follows the item's IsSubmenuOpen, which the
            // MenuItem raises itself when a sub-item-bearing entry is
            // highlighted or clicked.
            var popup = new FrameworkElementFactory(typeof(Popup)) { Name = "PART_Popup" };
            popup.SetValue(Popup.PlacementProperty, PlacementMode.Right);
            popup.SetValue(Popup.AllowsTransparencyProperty, true);
            popup.SetValue(Popup.FocusableProperty, false);
            popup.SetBinding(Popup.IsOpenProperty, new Binding(nameof(MenuItem.IsSubmenuOpen))
            {
                RelativeSource = RelativeSource.TemplatedParent
            });
            var submenuPlate = new FrameworkElementFactory(typeof(Border));
            submenuPlate.SetValue(Border.BackgroundProperty, new SolidColorBrush(PlateColor));
            submenuPlate.SetValue(Border.BorderBrushProperty, new SolidColorBrush(OutlineColor));
            submenuPlate.SetValue(Border.BorderThicknessProperty, new Thickness(0));
            submenuPlate.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
            var submenuItems = new FrameworkElementFactory(typeof(ItemsPresenter));
            submenuPlate.AppendChild(submenuItems);
            popup.AppendChild(submenuPlate);
            root.AppendChild(popup);

            template.VisualTree = root;

            var hasChildren = new Trigger { Property = MenuItem.RoleProperty, Value = MenuItemRole.SubmenuHeader };
            hasChildren.Setters.Add(new Setter(UIElement.VisibilityProperty,
                Visibility.Visible) { TargetName = "SubmenuArrow" });
            template.Triggers.Add(hasChildren);

            var highlight = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            // D505: the highlighted item's TEXT takes the highlight colour, and its arrow
            // with it; the plate behind it does not change.
            highlight.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(HighlightColor)) { TargetName = "Label" });
            highlight.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(HighlightColor)) { TargetName = "SubmenuArrow" });
            template.Triggers.Add(highlight);

            // A heading whose list is open stays lit while the pointer is in that list.
            var submenuOpen = new Trigger { Property = MenuItem.IsSubmenuOpenProperty, Value = true };
            submenuOpen.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(HighlightColor)) { TargetName = "Label" });
            submenuOpen.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(HighlightColor)) { TargetName = "SubmenuArrow" });
            template.Triggers.Add(submenuOpen);

            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(TextBlock.ForegroundProperty,
                new SolidColorBrush(DisabledTextColor)) { TargetName = "Label" });
            template.Triggers.Add(disabled);

            itemStyle.Setters.Add(new Setter(Control.TemplateProperty, template));
            menu.ItemContainerStyle = itemStyle;

            // The container style reaches only the menu's DIRECT items;
            // sub-items inside an item's popup find their style by implicit
            // lookup through the logical tree instead, so the same style is
            // planted in the menu's resources for them to find.
            menu.Resources.Add(typeof(MenuItem), itemStyle);
            return menu;
        }

        /// <summary>
        /// A separator wearing the house look — a one-pixel line in the menu's
        /// outline gray. Carries its own explicit style, which keeps the menu's
        /// MenuItem container style off it.
        /// </summary>
        public static Separator CreateSeparator()
        {
            var style = new Style(typeof(Separator));
            style.Setters.Add(new Setter(Control.OverridesDefaultStyleProperty, true));
            var template = new ControlTemplate(typeof(Separator));
            var line = new FrameworkElementFactory(typeof(Border));
            line.SetValue(Border.BackgroundProperty, new SolidColorBrush(SeparatorColor));
            line.SetValue(FrameworkElement.HeightProperty, 1.0);
            line.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 3, 4, 3));
            line.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
            template.VisualTree = line;
            style.Setters.Add(new Setter(Control.TemplateProperty, template));
            return new Separator { Style = style };
        }
    }
}
