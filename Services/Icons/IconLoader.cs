using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Xml.Linq;

namespace Zylafaun.Services.Icons
{
    // SVG icon loader using SharpVectors via reflection to avoid hard dependency.
    // Supports sprite fragments: pack://application:,,,/Assets/Icons/sprite.svg#icon-id
    public static class IconLoader
    {
        public static ImageSource? Load(string packUri)
        {
            try
            {
                var uri = new Uri(packUri, UriKind.Absolute);
                var fragment = uri.Fragment; // like "#icon-id"

                // Resolve base URI (remove fragment) and probe direct and ;component forms
                Uri? baseUri = TryResolveBasePackUri(uri);
                if (baseUri == null) return null;

                using var baseStream = Application.GetResourceStream(baseUri)?.Stream;
                if (baseStream == null) return null;

                Stream streamToRead = baseStream;
                MemoryStream? tmp = null;

                if (!string.IsNullOrEmpty(fragment) && fragment.StartsWith("#"))
                {
                    var id = fragment.Substring(1);
                    tmp = ExtractFragment(baseStream, id);
                    if (tmp == null) return null;
                    streamToRead = tmp;
                }

                // Try to resolve SharpVectors types via reflection
                var settingsType = Type.GetType("SharpVectors.Renderers.Wpf.WpfDrawingSettings, SharpVectors.Wpf");
                var readerType = Type.GetType("SharpVectors.Converters.StreamSvgReader, SharpVectors.Wpf")
                                 ?? Type.GetType("SharpVectors.Converters.FileSvgReader, SharpVectors.Wpf");
                if (settingsType == null || readerType == null)
                {
                    tmp?.Dispose();
                    return null; // SharpVectors not available
                }

                var settings = Activator.CreateInstance(settingsType);
                TrySetProperty(settings!, "IncludeRuntime", false);
                TrySetProperty(settings!, "TextAsGeometry", true);
                TrySetProperty(settings!, "OptimizePath", true);

                var reader = Activator.CreateInstance(readerType, args: new[] { settings });
                if (reader == null)
                {
                    tmp?.Dispose();
                    return null;
                }

                var readMethod = readerType.GetMethod("Read", new[] { typeof(Stream) });
                if (readMethod == null)
                {
                    tmp?.Dispose();
                    return null;
                }
                var drawing = readMethod.Invoke(reader, new object[] { streamToRead });
                tmp?.Dispose();
                if (drawing is not DrawingGroup dg) return null;

                return new DrawingImage(dg);
            }
            catch
            {
                return null;
            }
        }

        private static Uri? TryResolveBasePackUri(Uri original)
        {
            try
            {
                var left = original.GetLeftPart(UriPartial.Path);
                var noFrag = new Uri(left, UriKind.Absolute);
                // Try direct
                if (Application.GetResourceStream(noFrag) != null) return noFrag;

                // Try inserting ;component
                var asm = Assembly.GetExecutingAssembly().GetName().Name ?? string.Empty;
                var pathIndex = left.IndexOf(",,,/", StringComparison.Ordinal);
                if (pathIndex > 0)
                {
                    var prefix = left.Substring(0, pathIndex + 4); // include ,,,/
                    var path = left.Substring(pathIndex + 4);
                    var withComp = new Uri($"{prefix}{asm};component/{path}", UriKind.Absolute);
                    if (Application.GetResourceStream(withComp) != null) return withComp;
                }
            }
            catch { }
            return null;
        }

        public static DrawingImage? LoadSvgDrawing(string packUri)
        {
            return Load(packUri) as DrawingImage;
        }

        private static MemoryStream? ExtractFragment(Stream spriteStream, string id)
        {
            try
            {
                spriteStream.Position = 0;
                var doc = XDocument.Load(spriteStream);
                XNamespace svg = "http://www.w3.org/2000/svg";
                XNamespace xlink = "http://www.w3.org/1999/xlink";
                var root = doc.Root; if (root == null) return null;
                var viewBox = (string?)root.Attribute("viewBox") ?? "0 0 24 24";

                var allSymbols = root.Descendants(svg + "symbol").ToList();
                var sym = allSymbols.FirstOrDefault(e => (string?)e.Attribute("id") == id);
                XElement? selectedContent = null;
                if (sym != null)
                {
                    selectedContent = new XElement("container", sym.Elements());
                }
                else
                {
                    var grp = root.Elements(svg + "g").FirstOrDefault(e => (string?)e.Attribute("id") == id);
                    if (grp != null) selectedContent = new XElement("container", grp.Elements());
                }
                if (selectedContent == null) return null;

                var defs = new XElement(svg + "defs", allSymbols.Select(s => new XElement(s))); // clone symbols for internal <use>
                var outSvg = new XElement(svg + "svg",
                    new XAttribute("xmlns", svg.NamespaceName),
                    new XAttribute(XNamespace.Xmlns + "xlink", xlink.NamespaceName),
                    new XAttribute("viewBox", viewBox),
                    defs,
                    selectedContent.Elements()
                );
                var outDoc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), outSvg);
                var ms = new MemoryStream();
                outDoc.Save(ms);
                ms.Position = 0;
                return ms;
            }
            catch
            {
                return null;
            }
        }

        private static void TrySetProperty(object obj, string name, object value)
        {
            try
            {
                var p = obj.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.CanWrite) p.SetValue(obj, value);
            }
            catch { }
        }
    }
}
