using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using AtBar = AlphaTab.Model.Bar;
using AtFont = AlphaTab.Model.Font;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;
using AtTextAlign = AlphaTab.Platform.TextAlign;
using AtTextBaseline = AlphaTab.Platform.TextBaseline;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Draws a chant mode's letter (D408) where alphaTab would draw a key signature. alphaTab
    /// has no such sign, so the score is built with a PLACEHOLDER signature on the chant
    /// bars (<see cref="CompositionToAlphaTab"/> picks sharps or flats wide enough for the
    /// letter, on letters the chant does not alter), which makes alphaTab reserve the room
    /// at every line start and at every change; once a system is laid out, and before it is
    /// painted, this class empties the placeholder's key-signature glyph and puts the letter
    /// and its subscript in it: the letter set in the Aboensis font registered with the Skia
    /// backend, the subscript in the system's Segoe UI (D408 third amendment). The staff's
    /// clef sign before it is drawn as it is (D408 sixth amendment, 2026-11-22: the letter
    /// no longer carries the clef as a superscript in the clef sign's place).
    /// Where a chant bar is followed by a bar in C, alphaTab would cancel the placeholder
    /// with naturals; those are emptied too.
    ///
    /// <para>The path is alphaTab's internal object graph, reached by reflection as
    /// <see cref="EngravedNoteRecolor"/> does: renderer.Layout → GetRendererForBar("score",
    /// bar) → _preBeatGlyphs.Glyphs → the KeySignatureGlyph, whose children are replaced by
    /// TextGlyphs. Pinned to alphaTab 1.8.3; when a member is missing nothing is changed and
    /// the placeholder's sharps or flats show (a visible failure, guarded by
    /// <c>ChantModeLetterTests</c>).</para>
    /// </summary>
    public static class EngravedModeLetters
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>The value registered for a bar whose placeholder cancellation is to be emptied.</summary>
        private sealed class Cancellation { public static readonly Cancellation Instance = new(); }

        private static readonly ConditionalWeakTable<AtBar, object> Marks = new();

        private static readonly object FontLock = new();
        private static object? _typeface;   // kept alive: the native typeface is released when collected
        private static bool _fontTried;

        /// <summary>Registers a chant bar built with a placeholder signature: its letter and subscript.</summary>
        public static void Register(AtBar bar, ChantModeMark mark) => Marks.AddOrUpdate(bar, mark);

        /// <summary>
        /// The same, with the mode's own signature as a count along the circle of fifths
        /// (sharps positive, flats negative): what <see cref="ShowAccidentals"/> draws in the
        /// letter's place while the left button is held on it (D408 tenth amendment).
        /// </summary>
        public static void Register(AtBar bar, ChantModeMark mark, int keyFifths)
        {
            Marks.AddOrUpdate(bar, mark);
            KeyFifths.AddOrUpdate(bar, keyFifths);
        }

        // The mode's own signature of a registered bar (a boxed count of fifths).
        private static readonly ConditionalWeakTable<AtBar, object> KeyFifths = new();

        // Where a bar's signature was drawn, a mode's letter or a key's sharps or flats: the
        // key-signature glyph's left edge from the bar's own left edge, and its width, in the units
        // of the bounds tables.
        private static readonly ConditionalWeakTable<AtBar, DrawnPlace> Places = new();

        /// <summary>Where a bar's key signature stands, a mode's letter or sharps or flats: its
        /// room's left edge, counted from the left edge of the bar's lines, and its width, in
        /// the units of the bounds tables.</summary>
        public sealed record DrawnPlace(double X, double Width);

        /// <summary>The place of the signature drawn in a bar; null for a bar that draws none (its
        /// key has no sharps or flats, or it is neither a line's first bar nor a change).</summary>
        public static DrawnPlace? DrawnPlaceOf(AtBar bar)
            => bar != null && Places.TryGetValue(bar, out var place) ? place : null;

        /// <summary>
        /// D408 tenth amendment (2026-12-12, his "When the left mouse button is held down while
        /// the mouse cursor is over the key signature, the accidentals for the key/mode show
        /// instead of the signature"): puts into the laid-out bar's key-signature place the
        /// sharps or flats of the mode's own signature (<paramref name="show"/>), or the letter
        /// again. Nothing is laid out again: the caller repaints the bar's system. Call on the
        /// renderer's thread. Returns false when the bar draws no letter or the engine's
        /// internals cannot be reached (the letter then stays).
        /// </summary>
        public static bool ShowAccidentals(AtScoreRenderer renderer, AtBar bar, bool show)
        {
            if (renderer == null || bar == null) return false;
            try
            {
                if (!Marks.TryGetValue(bar, out var value) || value is not ChantModeMark mark) return false;
                if (!Places.TryGetValue(bar, out _)) return false;
                var barRenderer = RendererFor(renderer, bar);
                var keyGlyph = barRenderer == null ? null : FindKeySignatureGlyph(barRenderer);
                if (keyGlyph?.GetType().GetProperty("Glyphs", Any)?.GetValue(keyGlyph) is not IList children) return false;
                if (!show) return EnsureFont() && FillWithMark(barRenderer!, keyGlyph, children, mark);
                int fifths = KeyFifths.TryGetValue(bar, out var boxed) && boxed is int f ? f : 0;
                return FillWithAccidentals(barRenderer!, keyGlyph, children, fifths, bar);
            }
            catch
            {
                return false;   // an engine whose internals moved: the letter stays
            }
        }

        /// <summary>The staff clef a bar's key signature is placed for.</summary>
        private static Zylafaun.Models.Theory.ClefType ClefOf(AtBar bar) => bar.Clef switch
        {
            AlphaTab.Model.Clef.F4 => Zylafaun.Models.Theory.ClefType.BassF,
            AlphaTab.Model.Clef.C3 => Zylafaun.Models.Theory.ClefType.AltoC,
            AlphaTab.Model.Clef.C4 => Zylafaun.Models.Theory.ClefType.TenorC,
            _ => Zylafaun.Models.Theory.ClefType.TrebleG,
        };

        // Replaces what stands in the key signature's place by the sharps or flats of a
        // signature, each on its line or space for the bar's clef, as the engine itself sets
        // a key signature: one AccidentalGlyph after another, the glyph's gap between them.
        // A signature of none leaves the place empty.
        internal static bool FillWithAccidentals(object barRenderer, object keyGlyph, IList children, int fifths, AtBar bar)
        {
            if (AccidentalGlyphType == null || barRenderer.GetType().GetMethod("GetScoreY", new[] { typeof(double) }) == null) return false;
            double gap = Convert.ToDouble(keyGlyph.GetType().GetProperty("Gap", Any)?.GetValue(keyGlyph) ?? 0.0);
            var type = fifths > 0 ? AlphaTab.Model.AccidentalType.Sharp : AlphaTab.Model.AccidentalType.Flat;

            var made = AccidentalGlyphs(barRenderer, bar, fifths, type);
            double x = 0;
            foreach (var glyph in made)
            {
                AccidentalGlyphType.GetProperty("X", Any)?.SetValue(glyph, x);
                AccidentalGlyphType.GetProperty("Renderer", Any)?.SetValue(glyph, barRenderer);
                AccidentalGlyphType.GetMethod("DoLayout", Any, Type.EmptyTypes)?.Invoke(glyph, null);
                x += Convert.ToDouble(AccidentalGlyphType.GetProperty("Width", Any)?.GetValue(glyph) ?? 0.0) + gap;
            }

            children.Clear();
            foreach (var glyph in made) children.Add(glyph);
            return true;
        }

        private static readonly Type? AccidentalGlyphType =
            typeof(AtScoreRenderer).Assembly.GetType("AlphaTab.Rendering.Glyphs.AccidentalGlyph");

        /// <summary>
        /// The signs of a signature as the engine's own accidental glyphs, in writing order, each on
        /// its line or space for the bar's clef; not yet set beside one another. Empty for a
        /// signature of none. A cancelled signature takes naturals on the same places.
        /// </summary>
        internal static System.Collections.Generic.List<object> AccidentalGlyphs(
            object barRenderer, AtBar bar, int fifths, AlphaTab.Model.AccidentalType type)
        {
            var made = new System.Collections.Generic.List<object>();
            var getScoreY = barRenderer.GetType().GetMethod("GetScoreY", new[] { typeof(double) });
            if (getScoreY == null || AccidentalGlyphType == null) return made;
            double lines = bar.Staff != null ? Math.Max(1, bar.Staff.StandardNotationLineCount) : 5;
            double bottomStep = 2 * (lines - 1);
            foreach (int position in KeySignatureSpelling.StaffPositions(fifths, ClefOf(bar)))
            {
                // Positions count half-spaces up from the bottom line; the engine's steps count down from the top line.
                double y = (double)getScoreY.Invoke(barRenderer, new object[] { bottomStep - position })!;
                made.Add(Activator.CreateInstance(AccidentalGlyphType, Any, null, new object?[] { 0.0, y, type, 1.0 }, null)!);
            }
            return made;
        }

        /// <summary>
        /// The size the engraving is drawn at (the Notation's Size slider; 1 is 100%). A glyph's
        /// place and width are in the engine's own units; the bounds tables, and a press on the
        /// drawing, are in those times this size.
        /// </summary>
        internal static double SizeOf(object barRenderer)
            => (barRenderer.GetType().GetProperty("Settings", Any)?.GetValue(barRenderer) as AlphaTab.Settings)?.Display.Scale ?? 1.0;

        // The key-signature glyph's left edge from the bar renderer's own, and its width, as drawn.
        private static DrawnPlace? PlaceOf(object barRenderer, object keyGlyph)
        {
            var pre = FindField(barRenderer.GetType(), "_preBeatGlyphs")?.GetValue(barRenderer);
            if (pre == null) return null;
            double X(object o) => Convert.ToDouble(o.GetType().GetProperty("X", Any)?.GetValue(o) ?? 0.0);
            double width = Convert.ToDouble(keyGlyph.GetType().GetProperty("Width", Any)?.GetValue(keyGlyph) ?? 0.0);
            double size = SizeOf(barRenderer);
            return width > 0 ? new DrawnPlace((X(pre) + X(keyGlyph)) * size, width * size) : null;
        }

        /// <summary>Registers a bar in C right after a chant bar: alphaTab's naturals cancelling the placeholder are emptied.</summary>
        public static void RegisterCancellation(AtBar bar) => Marks.AddOrUpdate(bar, Cancellation.Instance);

        /// <summary>The mark registered for a bar, if any (tests).</summary>
        public static ChantModeMark? MarkOf(AtBar bar)
            => Marks.TryGetValue(bar, out var v) ? v as ChantModeMark : null;

        /// <summary>
        /// Registers the Aboensis font with alphaTab's Skia backend, once. The file ships
        /// beside the exe in Resources\Fonts. Returns false when it cannot be found or loaded.
        /// </summary>
        public static bool EnsureFont()
        {
            lock (FontLock)
            {
                if (_fontTried) return _typeface != null;
                _fontTried = true;
                try
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "Resources", "Fonts", ChantModeLetter.FontFileName);
                    if (!File.Exists(path)) return false;
                    _typeface = AlphaSkia.AlphaSkiaTypeface.Register(File.ReadAllBytes(path));
                }
                catch
                {
                    _typeface = null;
                }
                return _typeface != null;
            }
        }

        /// <summary>
        /// Puts the letters into the laid-out bars <paramref name="firstMasterBar"/> to
        /// <paramref name="lastMasterBar"/> of every track (one system, as alphaTab's
        /// PartialLayoutFinished reports it). Call on the renderer's thread before the system
        /// is painted. Returns the number of key-signature glyphs changed.
        /// </summary>
        public static int Apply(AtScoreRenderer renderer, AlphaTab.Model.Score? score, double firstMasterBar, double lastMasterBar)
        {
            if (renderer == null || score == null || firstMasterBar < 0) return 0;
            int changed = 0;
            try
            {
                var layout = typeof(AtScoreRenderer).GetProperty("Layout", Any)?.GetValue(renderer);
                var getRenderer = layout?.GetType().GetMethod("GetRendererForBar", Any);
                if (layout == null || getRenderer == null) return 0;
                bool fontReady = EnsureFont();

                foreach (var track in score.Tracks)
                foreach (var staff in track.Staves)
                {
                    int last = (int)Math.Min(lastMasterBar, staff.Bars.Count - 1);
                    for (int i = (int)firstMasterBar; i <= last; i++)
                    {
                        var bar = staff.Bars[i];
                        // A key's sharps or flats are drawn at a line's start and at a change:
                        // only there is a place looked for (D408 eleventh amendment).
                        bool registered = Marks.TryGetValue(bar, out var value);
                        if (!registered && i != (int)firstMasterBar && i > 0
                            && bar.KeySignature == staff.Bars[i - 1].KeySignature)
                        {
                            Places.Remove(bar);
                            continue;
                        }
                        var barRenderer = getRenderer.Invoke(layout, new object[] { "score", bar });
                        if (barRenderer == null) continue;
                        var keyGlyph = FindKeySignatureGlyph(barRenderer);
                        // A bar that began a line in an earlier layout and draws no signature in
                        // this one has no place any more.
                        if (keyGlyph == null || PlaceOf(barRenderer, keyGlyph) == null) Places.Remove(bar);
                        if (keyGlyph == null) continue;
                        if (keyGlyph.GetType().GetProperty("Glyphs", Any)?.GetValue(keyGlyph) is not IList children
                            || children.Count == 0)
                            continue;   // no signature drawn in this bar (not a line start, no change)

                        if (!registered)
                        {
                            // Sharps, flats or the naturals of a change to C: left as they are,
                            // their place kept for a press on them (D408 eleventh amendment).
                            if (PlaceOf(barRenderer, keyGlyph) is { } drawn) Places.AddOrUpdate(bar, drawn);
                            continue;
                        }

                        if (value is ChantModeMark mark)
                        {
                            if (!fontReady) continue;   // the placeholder shows: a visible failure
                            if (FillWithMark(barRenderer, keyGlyph, children, mark))
                            {
                                changed++;
                                // Where the letter stands, for a press on it (D408 tenth amendment).
                                if (PlaceOf(barRenderer, keyGlyph) is { } place) Places.AddOrUpdate(bar, place);
                            }
                        }
                        else
                        {
                            children.Clear();
                            changed++;
                        }
                    }
                }
            }
            catch
            {
                // An engine whose internals moved: the placeholder shows.
            }
            return changed;
        }

        /// <summary>The type names of the glyphs inside a laid-out bar's key-signature glyph
        /// (tests): "TextGlyph" twice once the letter stands there; null when unreachable.</summary>
        internal static string[]? KeySignatureContents(AtScoreRenderer renderer, AtBar bar)
        {
            var layout = typeof(AtScoreRenderer).GetProperty("Layout", Any)?.GetValue(renderer);
            var barRenderer = layout?.GetType().GetMethod("GetRendererForBar", Any)?.Invoke(layout, new object[] { "score", bar });
            var keyGlyph = barRenderer == null ? null : FindKeySignatureGlyph(barRenderer);
            if (keyGlyph?.GetType().GetProperty("Glyphs", Any)?.GetValue(keyGlyph) is not IList children) return null;
            var names = new string[children.Count];
            for (int i = 0; i < children.Count; i++) names[i] = children[i]?.GetType().Name ?? "";
            return names;
        }

        /// <summary>The type names of the glyphs a laid-out bar draws before its notes (tests):
        /// "ClefGlyph" where it draws a clef sign; null when unreachable.</summary>
        internal static string[]? PreBeatGlyphNames(AtScoreRenderer renderer, AtBar bar)
        {
            var barRenderer = RendererFor(renderer, bar);
            var pre = barRenderer == null ? null : FindField(barRenderer.GetType(), "_preBeatGlyphs")?.GetValue(barRenderer);
            if (pre?.GetType().GetProperty("Glyphs", Any)?.GetValue(pre) is not IEnumerable glyphs) return null;
            var names = new System.Collections.Generic.List<string>();
            foreach (var g in glyphs) names.Add(g?.GetType().Name ?? "");
            return names.ToArray();
        }

        /// <summary>A laid-out bar's renderer on the standard-notation staff (tests); null when unreachable.</summary>
        internal static object? RendererFor(AtScoreRenderer renderer, AtBar bar)
        {
            var layout = typeof(AtScoreRenderer).GetProperty("Layout", Any)?.GetValue(renderer);
            return layout?.GetType().GetMethod("GetRendererForBar", Any)?.Invoke(layout, new object[] { "score", bar });
        }

        private static object? FindKeySignatureGlyph(object barRenderer)
        {
            var pre = FindField(barRenderer.GetType(), "_preBeatGlyphs")?.GetValue(barRenderer);
            if (pre?.GetType().GetProperty("Glyphs", Any)?.GetValue(pre) is not IEnumerable glyphs) return null;
            foreach (var g in glyphs)
                if (g != null && g.GetType().Name == "KeySignatureGlyph") return g;
            return null;
        }

        private static FieldInfo? FindField(Type? type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var f = type.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        // Replaces the placeholder accidentals with the letter and its subscript. The whole
        // mark stands inside the staff (D408 tenth amendment): the letter's ink, descender
        // included, from just inside the top line to just inside the bottom line; the
        // subscript at its right, its baseline just inside the bottom line.
        // The mark takes the key signature's room only, after the clef sign, which is drawn
        // as it is (D408 sixth amendment, 2026-11-22; the superscript naming the clef, and
        // the letter taking the clef sign's room, are withdrawn). A mark wider than the room
        // is set smaller to fit, the smaller letter centred on the staff.
        internal static bool FillWithMark(object barRenderer, object keyGlyph, IList children, ChantModeMark mark)
        {
            var rendererType = barRenderer.GetType();
            var getScoreY = rendererType.GetMethod("GetScoreY", new[] { typeof(double) });
            var metrics = rendererType.GetProperty("SmuflMetrics", Any)?.GetValue(barRenderer) as AlphaTab.EngravingSettings;
            var textGlyphType = typeof(AtScoreRenderer).Assembly.GetType("AlphaTab.Rendering.Glyphs.TextGlyph");
            if (getScoreY == null || metrics == null || textGlyphType == null) return false;

            double space = metrics.OneStaffSpace;
            double lines = 5;
            var barProp = rendererType.GetProperty("Bar", Any)?.GetValue(barRenderer) as AtBar;
            if (barProp?.Staff != null) lines = Math.Max(1, barProp.Staff.StandardNotationLineCount);
            double bottomStep = 2 * (lines - 1);

            double room = Convert.ToDouble(keyGlyph.GetType().GetProperty("Width", Any)?.GetValue(keyGlyph) ?? 0.0);
            double gap = Convert.ToDouble(keyGlyph.GetType().GetProperty("Gap", Any)?.GetValue(keyGlyph) ?? 0.0);
            room = Math.Max(0, room - gap);
            double needed = ChantModeLetter.WidthStaffSpaces(mark) * space;
            double scale = needed > room && needed > 0 ? room / needed : 1.0;

            // D408 tenth amendment: the whole mark inside the staff. The letter's ink, its
            // descender included, is centred on the staff; the subscript's baseline stands
            // just inside the bottom line. A mark set smaller for want of room stays centred
            // on the staff.
            double letterSize = ChantModeLetter.LetterSizeStaffSpaces(mark.Letter) * space * scale;
            double scriptSize = ChantModeLetter.SubscriptSizeStaffSpaces * space * scale;
            double bottomLineY = (double)getScoreY.Invoke(barRenderer, new object[] { bottomStep })!;
            double letterBaseline = bottomLineY
                - ChantModeLetter.LetterBaselineAboveBottomLineStaffSpaces(mark.Letter) * space * scale
                - (1 - scale) * (lines - 1) * space / 2;
            double subBaseline = bottomLineY
                - ChantModeLetter.SubscriptBaselineAboveBottomLineStaffSpaces * space * scale
                - (1 - scale) * (lines - 1) * space / 2;

            double letterX = ChantModeLetter.LeftOverhangEm(mark.Letter) * letterSize;
            var letter = NewTextGlyph(textGlyphType, barRenderer, letterX, letterBaseline, mark.Letter, letterSize);
            if (letter == null) return false;
            double letterWidth = Convert.ToDouble(textGlyphType.GetProperty("Width", Any)?.GetValue(letter) ?? 0.0);
            var subscript = NewTextGlyph(textGlyphType, barRenderer, letterX + letterWidth, subBaseline,
                mark.Subscript, scriptSize, ChantModeLetter.ScriptFontFamily);
            if (subscript == null) return false;

            children.Clear();
            children.Add(letter);
            children.Add(subscript);
            return true;
        }

        private static object? NewTextGlyph(Type textGlyphType, object barRenderer, double x, double y, string text, double size,
            string family = ChantModeLetter.FontFamily)
        {
            var font = new AtFont(family, size);
            var glyph = Activator.CreateInstance(textGlyphType, Any, null,
                new object?[] { x, y, text, font, AtTextAlign.Left, (AtTextBaseline?)AtTextBaseline.Alphabetic, null }, null);
            if (glyph == null) return null;
            textGlyphType.GetProperty("Renderer", Any)?.SetValue(glyph, barRenderer);
            textGlyphType.GetMethod("DoLayout", Any, Type.EmptyTypes)?.Invoke(glyph, null);
            return glyph;
        }
    }
}
