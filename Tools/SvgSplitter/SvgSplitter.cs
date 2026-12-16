using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace Zylafaun.Tools.SvgSplitter
{
 // Simple utility to split an SVG sprite into separate files, either by <symbol id> or top-level <g id>
 // Usage example in code: SvgSplitOptions.BySymbolIds(["icon-note","icon-clef"]).
 public static class SvgSplitter
 {
 public static void SplitBySymbols(string inputSvgPath, string outputDir, IEnumerable<string>? specificIds = null)
 {
 if (!File.Exists(inputSvgPath)) throw new FileNotFoundException(inputSvgPath);
 Directory.CreateDirectory(outputDir);

 XDocument doc = XDocument.Load(inputSvgPath);
 XNamespace svg = "http://www.w3.org/2000/svg";

 var viewBox = (string?)doc.Root?.Attribute("viewBox") ?? "002424";

 var symbols = doc.Descendants(svg + "symbol").ToList();
 if (specificIds != null && specificIds.Any())
 {
 var set = new HashSet<string>(specificIds);
 symbols = symbols.Where(s => set.Contains((string?)s.Attribute("id") ?? string.Empty)).ToList();
 }

 foreach (var sym in symbols)
 {
 var id = (string?)sym.Attribute("id") ?? "icon";
 var file = Path.Combine(outputDir, SanitizeFileName(id) + ".svg");
 var single = new XElement(svg + "svg",
 new XAttribute("xmlns", svg.NamespaceName),
 new XAttribute("viewBox", viewBox),
 sym.Elements());
 var xdoc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), single);
 xdoc.Save(file);
 }
 }

 public static void SplitByTopGroups(string inputSvgPath, string outputDir, IEnumerable<string>? specificIds = null)
 {
 if (!File.Exists(inputSvgPath)) throw new FileNotFoundException(inputSvgPath);
 Directory.CreateDirectory(outputDir);

 XDocument doc = XDocument.Load(inputSvgPath);
 XNamespace svg = "http://www.w3.org/2000/svg";

 var root = doc.Root ?? throw new InvalidOperationException("Invalid SVG");
 var viewBox = (string?)root.Attribute("viewBox") ?? "002424";

 // Top-level <g id="..."> groups only
 var groups = root.Elements(svg + "g").ToList();
 if (specificIds != null && specificIds.Any())
 {
 var set = new HashSet<string>(specificIds);
 groups = groups.Where(g => set.Contains((string?)g.Attribute("id") ?? string.Empty)).ToList();
 }

 int counter =0;
 foreach (var g in groups)
 {
 var id = (string?)g.Attribute("id") ?? $"group_{++counter}";
 var file = Path.Combine(outputDir, SanitizeFileName(id) + ".svg");
 var single = new XElement(svg + "svg",
 new XAttribute("xmlns", svg.NamespaceName),
 new XAttribute("viewBox", viewBox),
 g.Elements());
 var xdoc = new XDocument(new XDeclaration("1.0", "utf-8", "yes"), single);
 xdoc.Save(file);
 }
 }

 private static string SanitizeFileName(string name)
 {
 foreach (var c in Path.GetInvalidFileNameChars())
 {
 name = name.Replace(c, '_');
 }
 return name;
 }
 }

 public sealed record SvgSplitPlan(string Input, string Output, IReadOnlyList<string> Ids, bool UseSymbols);

 public static class SvgSplitOptions
 {
 public static SvgSplitPlan BySymbolIds(string input, string output, params string[] ids)
 => new(input, output, ids, true);

 public static SvgSplitPlan ByTopGroupIds(string input, string output, params string[] ids)
 => new(input, output, ids, false);

 public static void Execute(SvgSplitPlan plan)
 {
 if (plan.UseSymbols)
 SvgSplitter.SplitBySymbols(plan.Input, plan.Output, plan.Ids);
 else
 SvgSplitter.SplitByTopGroups(plan.Input, plan.Output, plan.Ids);
 }
 }
}
