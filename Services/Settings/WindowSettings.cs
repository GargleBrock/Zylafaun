namespace Zylafaun.Services.Settings
{
    public sealed class WindowSettings
    {
        public double Left { get; set; } = double.NaN;
        public double Top { get; set; } = double.NaN;
        public double Width { get; set; } = 1200;
        public double Height { get; set; } = 700;

        /// <summary>
        /// Stored as int to avoid JSON enum serialization issues.
        /// 0 = Normal, 1 = Minimized, 2 = Maximized.
        /// </summary>
        public int WindowState { get; set; } = 2; // Maximized

        public bool HasSavedLayout { get; set; }
    }
}
