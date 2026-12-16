using System.Collections.Generic;
using Zylafaun.Models;
using AtColor = AlphaTab.Model.Color;
using AtNoteStyle = AlphaTab.Model.NoteStyle;
using AtNoteSubElement = AlphaTab.Model.NoteSubElement;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// Applies per-note engraving colors to a built Score through its
    /// <see cref="NotationBuildMap"/> (plan M4). alphaTab reads note styles at render
    /// time, so after applying or clearing colors the caller re-renders; nothing here
    /// touches a window (D78 placement). Colors land on the notehead and the accidental
    /// of every alphaTab note the ZyNote produced — a tied pair colors both segments —
    /// and, since D395's first amendment (his 2026-10-23 report that the stems did not
    /// highlight), on the stem and flag of the note's beat through
    /// <see cref="EngravedNoteRecolor.ApplyStemAndFlags"/>.
    /// </summary>
    public static class NotationNoteColoring
    {
        /// <summary>
        /// Sets the given notes' colors and removes the style from every previously
        /// colored note not in <paramref name="colors"/>. Returns how many rendered
        /// notes now carry a color.
        /// </summary>
        public static int Apply(NotationBuildMap map, IReadOnlyDictionary<ZyNote, AtColor> colors)
        {
            int applied = 0;
            foreach (var (rendered, source) in map.SourceOf)
            {
                if (colors.TryGetValue(source, out var color))
                {
                    var style = new AtNoteStyle();
                    style.Colors.Set(AtNoteSubElement.StandardNotationNoteHead, color);
                    style.Colors.Set(AtNoteSubElement.StandardNotationAccidentals, color);
                    rendered.Style = style;
                    EngravedNoteRecolor.ApplyStemAndFlags(rendered, color);
                    applied++;
                }
                else if (rendered.Style != null)
                {
                    rendered.Style = null;
                    EngravedNoteRecolor.ApplyStemAndFlags(rendered, null);
                }
            }
            return applied;
        }

        /// <summary>Removes every color this class set on the map's notes.</summary>
        public static void Clear(NotationBuildMap map)
        {
            foreach (var rendered in map.SourceOf.Keys)
            {
                rendered.Style = null;
                EngravedNoteRecolor.ApplyStemAndFlags(rendered, null);
            }
        }
    }
}
