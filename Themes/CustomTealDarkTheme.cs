using AvalonDock.Themes;
using System;
using System.Windows;

namespace Zylafaun
{
    /// <summary>
    /// Custom AvalonDock theme based on VS2013 Dark with teal accent color (#3CABAD)
    /// </summary>
  public class CustomTealDarkTheme : Theme
  {
        public override Uri GetResourceUri()
        {
      return new Uri(
                "/Zylafaun;component/Styles/CustomTealDarkTheme.xaml",
          UriKind.Relative);
        }
    }
}
