using System;
using System.Collections;
using System.Reflection;
using AtBeatStyle = AlphaTab.Model.BeatStyle;
using AtBeatSubElement = AlphaTab.Model.BeatSubElement;
using AtColor = AlphaTab.Model.Color;
using AtNote = AlphaTab.Model.Note;
using AtScoreRenderer = AlphaTab.Rendering.ScoreRenderer;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Changes the engraved color of ONE note's notehead and accidental in a score that
    /// alphaTab has already laid out, without a re-layout. alphaTab resolves a note's
    /// color while laying out (it copies <c>Note.Style</c> into the notehead glyph's
    /// <c>ColorOverride</c> in <c>ScoreBeatGlyph.DoLayout</c>, verified in the decompiled
    /// 1.8.3 engine), so after the layout a style change on the model is invisible until
    /// the next full or partial re-layout. This class reaches the retained glyph through
    /// the renderer's layout and sets the override directly; the caller then asks the
    /// renderer to repaint that one system (<c>ScoreRenderer.RenderResult(id)</c>), which
    /// paints from the retained glyphs and reads the override.
    ///
    /// <para>The path is alphaTab's internal object graph, reached by reflection:
    /// renderer.Layout → GetRendererForBar("score", bar) → GetBeatContainer(beat) →
    /// OnNotes.NoteHeads._noteGlyphLookup[note.Id].ColorOverride, and
    /// PreNotes.Accidentals.Glyphs (the accidental standing at the notehead's Y).
    /// It is pinned to the alphaTab version the project references and guarded by
    /// <c>AlphaTabEngineHostSpikeTests</c>; when a member is missing <see cref="TryApply"/>
    /// returns false and the caller falls back to a re-layout.</para>
    /// </summary>
    public static class EngravedNoteRecolor
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>
        /// Colors (or with null restores) the STEM and FLAG of the note's beat. Unlike the
        /// notehead, alphaTab reads these from the beat's style while PAINTING
        /// (<c>ScoreBarRenderer</c> paints the stem and the flags under
        /// <c>ElementStyleHelper.Beat</c>), so the model style alone suffices and the next
        /// repaint shows it. A stem is one per beat, so a chord's stem takes the color of the
        /// note colored last; a beam is shared across beats and is left alone.
        /// </summary>
        public static void ApplyStemAndFlags(AtNote note, AtColor? color)
        {
            var beat = note.Beat;
            if (beat == null) return;
            if (color == null)
            {
                beat.Style = null;
                return;
            }
            var style = beat.Style ?? new AtBeatStyle();
            style.Colors.Set(AtBeatSubElement.StandardNotationStem, color);
            style.Colors.Set(AtBeatSubElement.StandardNotationFlags, color);
            beat.Style = style;
        }

        /// <summary>
        /// Sets (or with null clears) the color override on the note's retained notehead
        /// glyph and on the accidental glyph drawn for it. Returns false when the glyph
        /// could not be reached (not laid out, or an engine version whose internals moved);
        /// nothing is changed in that case.
        /// </summary>
        public static bool TryApply(AtScoreRenderer renderer, AtNote note, AtColor? color)
        {
            try
            {
                var layout = typeof(AtScoreRenderer).GetProperty("Layout", Any)?.GetValue(renderer);
                if (layout == null) return false;
                var bar = note.Beat?.Voice?.Bar;
                if (bar == null) return false;

                var getRenderer = layout.GetType().GetMethod("GetRendererForBar", Any);
                var barRenderer = getRenderer?.Invoke(layout, new object[] { "score", bar });
                if (barRenderer == null) return false;

                var container = barRenderer.GetType().GetMethod("GetBeatContainer", Any)
                    ?.Invoke(barRenderer, new object[] { note.Beat! });
                if (container == null) return false;

                var onNotes = container.GetType().GetProperty("OnNotes", Any)?.GetValue(container);
                var noteHeads = onNotes?.GetType().GetProperty("NoteHeads", Any)?.GetValue(onNotes);
                var lookup = noteHeads?.GetType().GetField("_noteGlyphLookup", Any)?.GetValue(noteHeads);
                if (lookup == null) return false;

                var has = lookup.GetType().GetMethod("Has", new[] { typeof(double) });
                var get = lookup.GetType().GetMethod("Get", new[] { typeof(double) });
                if (has == null || get == null) return false;
                if (!(bool)has.Invoke(lookup, new object[] { note.Id })!) return false;
                var headGlyph = get.Invoke(lookup, new object[] { note.Id });
                if (headGlyph == null) return false;

                var colorProp = headGlyph.GetType().GetProperty("ColorOverride", Any);
                if (colorProp == null) return false;
                colorProp.SetValue(headGlyph, color);

                // The accidental drawn for this note stands at the notehead's Y in the
                // beat's pre-notes group; nothing else ties the two glyphs together.
                double headY = Convert.ToDouble(headGlyph.GetType().GetProperty("Y", Any)?.GetValue(headGlyph) ?? double.NaN);
                var preNotes = container.GetType().GetProperty("PreNotes", Any)?.GetValue(container);
                var accidentals = preNotes?.GetType().GetProperty("Accidentals", Any)?.GetValue(preNotes);
                if (accidentals?.GetType().GetProperty("Glyphs", Any)?.GetValue(accidentals) is IEnumerable glyphs)
                {
                    foreach (var g in glyphs)
                    {
                        if (g == null || g.GetType().Name != "AccidentalGlyph") continue;
                        double y = Convert.ToDouble(g.GetType().GetProperty("Y", Any)?.GetValue(g) ?? double.NaN);
                        if (Math.Abs(y - headY) > 0.01) continue;
                        g.GetType().GetProperty("ColorOverride", Any)?.SetValue(g, color);
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
