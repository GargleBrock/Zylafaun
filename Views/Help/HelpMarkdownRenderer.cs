using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Zylafaun.Views.Help
{
    /// <summary>
    /// Renders a deliberately small subset of Markdown for the help system: ATX headers
    /// (#, ##, ###), bullet lists (-, •, *), inline **bold**, [links](url), and
    /// ![alt](image.png) images. No dependency; this is the complete vocabulary the help
    /// content uses.
    ///
    /// The result is a FlowDocument hosted in a read-only RichTextBox (user ruling,
    /// 2026-07-25): page text can be SELECTED and COPIED — right-click the selection and
    /// choose Copy, so no key chord is required — but never typed into or pasted over
    /// (IsReadOnly blocks both; the context menu's Cut/Paste stay disabled). Editing a
    /// topic still happens only through the help window's separate edit mode.
    ///
    /// Images are resolved relative to the markdown file's own folder and auto-fit to the
    /// available content width (shrunk if larger, never upscaled past native size).
    /// </summary>
    public static class HelpMarkdownRenderer
    {
        // Colours mirror the original hand-built help panels so the migrated content looks identical.
        // Frozen, so a page rendered on any thread may use them: an unfrozen shared brush
        // belongs to the first thread that touched it, and drawing it on another throws.
        private static readonly Brush HeaderBrush = FrozenBrush(0x02, 0xD1, 0xD4);
        private static readonly Brush SubHeaderBrush = Brushes.White;
        private static readonly Brush BodyBrush = FrozenBrush(0xCC, 0xCC, 0xCC);
        private static readonly Brush LinkBrush = FrozenBrush(0x02, 0xD1, 0xD4);

        private static Brush FrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        // The hanging indent for bullet paragraphs: wrapped lines align under the text,
        // the bullet glyph hangs to their left (mirrors the old two-column layout).
        private const double BulletIndent = 15;

        private static readonly Regex InlinePattern = new Regex(
            @"(?<bold>\*\*(?<bt>.+?)\*\*)|(?<img>!\[(?<ialt>[^\]]*)\]\((?<isrc>[^)]+)\))|(?<link>\[(?<ltext>[^\]]+)\]\((?<lurl>[^)]+)\))",
            RegexOptions.Compiled);

        /// <summary>
        /// Parse <paramref name="markdown"/> and return the rendered page: a read-only,
        /// selection-enabled RichTextBox sized to its content (the help window's own
        /// scroller does the scrolling).
        /// <paramref name="baseDirectory"/> is the folder the markdown lives in; image paths resolve against it.
        /// </summary>
        public static FrameworkElement Render(string markdown, string? baseDirectory)
        {
            var document = new FlowDocument
            {
                PagePadding = new Thickness(0),
                TextAlignment = TextAlignment.Left, // FlowDocument's default is Justify
                Background = Brushes.Transparent,
            };

            if (markdown != null)
                BuildBlocks(document.Blocks, markdown, baseDirectory);

            var box = new RichTextBox
            {
                Document = document,
                IsReadOnly = true,          // no typing, no pasting; Copy stays available
                IsDocumentEnabled = true,   // hyperlinks stay clickable while read-only
                Background = Brushes.Transparent,
                Foreground = BodyBrush,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                // The box never scrolls itself: it is sized to its content and the help
                // window's ScrollViewer scrolls the page.
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            };
            box.PreviewMouseWheel += ForwardWheelToParent;
            return box;
        }

        private static void BuildBlocks(BlockCollection blocks, string markdown, string? baseDirectory)
        {
            // HTML-style comments never render. The help window's "Insert note to Claude"
            // button writes <!-- FOR-CLAUDE: ... --> notes; those are correction directives
            // for a Claude session, not page content.
            markdown = Regex.Replace(markdown, "<!--.*?-->", string.Empty, RegexOptions.Singleline);

            // Normalise newlines and split into logical lines.
            string[] lines = markdown.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

            var paragraph = new List<string>();

            void FlushParagraph()
            {
                if (paragraph.Count == 0) return;
                string text = string.Join(" ", paragraph).Trim();
                paragraph.Clear();
                if (text.Length == 0) return;
                blocks.Add(BuildBodyParagraph(text, baseDirectory, new Thickness(0, 0, 0, 10)));
            }

            foreach (string raw in lines)
            {
                string line = raw.TrimEnd();
                string trimmed = line.TrimStart();

                if (trimmed.Length == 0)
                {
                    FlushParagraph();
                    continue;
                }

                // A standalone image line renders as its own block.
                if (trimmed.StartsWith("!["))
                {
                    FlushParagraph();
                    var img = TryBuildImageBlock(trimmed, baseDirectory);
                    if (img != null) blocks.Add(img);
                    continue;
                }

                if (trimmed.StartsWith("### "))
                {
                    FlushParagraph();
                    blocks.Add(BuildHeader(trimmed.Substring(4), 14, SubHeaderBrush, new Thickness(0, 8, 0, 4)));
                }
                else if (trimmed.StartsWith("## "))
                {
                    FlushParagraph();
                    blocks.Add(BuildHeader(trimmed.Substring(3), 16, SubHeaderBrush, new Thickness(0, 12, 0, 8)));
                }
                else if (trimmed.StartsWith("# "))
                {
                    FlushParagraph();
                    blocks.Add(BuildHeader(trimmed.Substring(2), 22, HeaderBrush, new Thickness(0, 0, 0, 14)));
                }
                else if (trimmed.StartsWith("- ") || trimmed.StartsWith("• ") || trimmed.StartsWith("* "))
                {
                    FlushParagraph();
                    blocks.Add(BuildBullet(trimmed.Substring(2), baseDirectory));
                }
                else
                {
                    paragraph.Add(trimmed);
                }
            }

            FlushParagraph();
        }

        private static Paragraph BuildHeader(string text, double size, Brush brush, Thickness margin)
        {
            var p = new Paragraph
            {
                Foreground = brush,
                FontSize = size,
                FontWeight = FontWeights.SemiBold,
                Margin = margin
            };
            AppendInline(p.Inlines, text, null);
            return p;
        }

        private static Paragraph BuildBullet(string text, string? baseDir)
        {
            var p = new Paragraph
            {
                Foreground = BodyBrush,
                Margin = new Thickness(BulletIndent, 0, 0, 6),
                TextIndent = -BulletIndent
            };
            p.Inlines.Add(new Bold(new Run("•  ")));
            AppendInline(p.Inlines, text, baseDir);
            return p;
        }

        private static Paragraph BuildBodyParagraph(string text, string? baseDir, Thickness margin)
        {
            var p = new Paragraph
            {
                Foreground = BodyBrush,
                Margin = margin
            };
            AppendInline(p.Inlines, text, baseDir);
            return p;
        }

        /// <summary>Append inline runs (bold, links, inline images) parsed from <paramref name="text"/>.</summary>
        private static void AppendInline(InlineCollection inlines, string text, string? baseDir)
        {
            int pos = 0;
            foreach (Match m in InlinePattern.Matches(text))
            {
                if (m.Index > pos)
                    inlines.Add(new Run(text.Substring(pos, m.Index - pos)));

                if (m.Groups["bold"].Success)
                {
                    inlines.Add(new Bold(new Run(m.Groups["bt"].Value)));
                }
                else if (m.Groups["img"].Success)
                {
                    var image = LoadImage(m.Groups["isrc"].Value, baseDir);
                    if (image != null) inlines.Add(new InlineUIContainer(image));
                    else inlines.Add(new Run(m.Groups["ialt"].Value));
                }
                else if (m.Groups["link"].Success)
                {
                    var link = new Hyperlink(new Run(m.Groups["ltext"].Value)) { Foreground = LinkBrush };
                    string url = m.Groups["lurl"].Value;
                    // A link to another glossary entry (D563) is not opened here: its click
                    // rises to the window showing the page, and the Glossary window selects
                    // the entry. Every other link goes to the web browser as before.
                    if (Zylafaun.Services.Help.GlossaryService.LinkedSlug(url) == null)
                        link.RequestNavigate += (_, e) => OpenUrl(e.Uri.AbsoluteUri);
                    try { link.NavigateUri = new Uri(url, UriKind.RelativeOrAbsolute); } catch { }
                    inlines.Add(link);
                }

                pos = m.Index + m.Length;
            }

            if (pos < text.Length)
                inlines.Add(new Run(text.Substring(pos)));
        }

        private static Block? TryBuildImageBlock(string line, string? baseDir)
        {
            var m = Regex.Match(line, @"^!\[(?<alt>[^\]]*)\]\((?<src>[^)]+)\)");
            if (!m.Success) return null;
            var image = LoadImage(m.Groups["src"].Value, baseDir);
            if (image == null)
            {
                return new Paragraph(new Run($"[missing image: {m.Groups["src"].Value}]"))
                {
                    Foreground = BodyBrush,
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(0, 0, 0, 10)
                };
            }
            return new BlockUIContainer(image) { Margin = new Thickness(0, 4, 0, 12) };
        }

        /// <summary>
        /// Load an image relative to the markdown's folder. Auto-fits to the content column:
        /// MaxWidth caps wide images; Stretch=Uniform plus StretchDirection=DownOnly prevents upscaling.
        /// </summary>
        private static Image? LoadImage(string src, string? baseDir)
        {
            try
            {
                string path = src;
                if (!Path.IsPathRooted(path) && baseDir != null)
                    path = Path.Combine(baseDir, src);

                if (!File.Exists(path)) return null;

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();

                return new Image
                {
                    Source = bmp,
                    Stretch = Stretch.Uniform,
                    StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    MaxWidth = bmp.PixelWidth // never upscale past native size; window width caps the rest
                };
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// The read-only box never scrolls itself, but its template scroller would still
        /// swallow the mouse wheel; hand the event to the parent so the page scrolls
        /// under the pointer.
        /// </summary>
        private static void ForwardWheelToParent(object sender, MouseWheelEventArgs e)
        {
            if (e.Handled || sender is not RichTextBox box || box.Parent is not UIElement parent)
                return;
            e.Handled = true;
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender,
            });
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
            }
            catch
            {
                // Ignore navigation failures silently, as the original help did.
            }
        }
    }
}
