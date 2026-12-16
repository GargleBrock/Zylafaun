using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using AvalonDock.Layout;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Makes a docking tab follow its content's <see cref="LayoutContent.IsEnabled"/> (D425).
    /// AvalonDock's own flag leaves the VS2013 theme's document tab drawn and clickable as
    /// before, and selecting the disabled content still succeeds (both measured 2026-11-02).
    /// Set on the element the main window's document header template builds, this binds the
    /// tab's own IsEnabled to the content's, so a disabled tab takes no click, drag or close.
    /// </summary>
    public static class DocumentTabEnabled
    {
        public static readonly DependencyProperty FollowsContentProperty =
            DependencyProperty.RegisterAttached(
                "FollowsContent", typeof(bool), typeof(DocumentTabEnabled),
                new PropertyMetadata(false, OnFollowsContentChanged));

        public static bool GetFollowsContent(DependencyObject element)
            => (bool)element.GetValue(FollowsContentProperty);

        public static void SetFollowsContent(DependencyObject element, bool value)
            => element.SetValue(FollowsContentProperty, value);

        private static void OnFollowsContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not FrameworkElement element) return;
            element.Loaded -= BindTab;
            element.DataContextChanged -= RebindTab;
            if (e.NewValue is not true) return;
            element.Loaded += BindTab;
            element.DataContextChanged += RebindTab;
            if (element.IsLoaded) BindTab(element, null!);
        }

        private static void RebindTab(object sender, DependencyPropertyChangedEventArgs e)
            => BindTab(sender, null!);

        private static void BindTab(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement element) return;
            if (element.DataContext is not LayoutContent content) return;
            var tab = FindAncestor<TabItem>(element);
            if (tab == null) return;
            BindingOperations.SetBinding(tab, UIElement.IsEnabledProperty,
                new Binding(nameof(LayoutContent.IsEnabled)) { Source = content });
        }

        private static T? FindAncestor<T>(DependencyObject start) where T : DependencyObject
        {
            for (var node = VisualTreeHelper.GetParent(start); node != null; node = VisualTreeHelper.GetParent(node))
                if (node is T hit) return hit;
            return null;
        }
    }
}
