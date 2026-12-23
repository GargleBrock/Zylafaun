using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The styles a level of the sketch sets for itself (D599 and its first amendment): the style
    /// of all its voices, and the voices that stand in another one, since "some channels will be
    /// on one idiom, while other channels are on a different one". A style is named by its ID in the
    /// composition's <see cref="CompositionIdiomSet"/>, 0 = α, 1 = β, 2 = γ: Composition
    /// Initialization ties each ID to one idiom and one style of it ("once the idiom style has been
    /// defined in composition initialization, the idiom can remain tacit").
    /// </summary>
    public sealed class SketchStyleSetting
    {
        /// <summary>The style ID of every voice not named in <see cref="Voices"/>.</summary>
        public int Style { get; set; }

        /// <summary>
        /// The voices standing in another style: the voice's Id in the composition's
        /// <see cref="ChannelResourcePool"/>, and its style ID. Sorted, so that the same setting
        /// is always written the same way.
        /// </summary>
        public SortedDictionary<int, int> Voices { get; set; } = new();

        public SketchStyleSetting Copy() => new() { Style = Style, Voices = new SortedDictionary<int, int>(Voices) };

        /// <summary>True when both are null, or both put every voice in the same style.</summary>
        public static bool Same(SketchStyleSetting? a, SketchStyleSetting? b) =>
            a is null || b is null ? a is null && b is null
            : a.Style == b.Style && Apart(a).SequenceEqual(Apart(b));

        private static IEnumerable<KeyValuePair<int, int>> Apart(SketchStyleSetting setting) =>
            setting.Voices.Where(v => v.Value != setting.Style);
    }

    /// <summary>
    /// Reads the styles in force at any level of the sketch (D599), on the rule time signatures
    /// and keys follow (D487 first amendment): a level that sets its own governs itself and
    /// everything inside it, down to the next level inside that sets its own; a level that sets
    /// none follows the nearest enclosing level that does, then the composition, then the
    /// composition's starting style (<see cref="Starting"/>), which with one style defined is
    /// that one, everywhere. What a level sets is the whole of its assignment, its voices'
    /// included. A setting naming an ID that holds none is passed over.
    /// <para>
    /// The score's own style changes (<see cref="ZyStyleChange"/>) are the truth, as its key
    /// signatures are: what a level holds here is a view of them at its first bar and an editor of
    /// them (<c>SketchStyleMirror</c>).
    /// </para>
    /// </summary>
    public static class SketchStyles
    {
        /// <summary>
        /// The style that stands wherever nothing is set: the only one defined; with more, the
        /// one of the greatest weight, the earliest installed on a tie. Null with none.
        /// </summary>
        public static IdiomIdRecord? Starting(CompositionIdiomSet? styles) =>
            styles?.Assigned.OrderByDescending(r => r.Weight).ThenBy(r => r.CreatedAt).FirstOrDefault();

        /// <summary>
        /// The setting in force at <paramref name="member"/> (null = the composition itself) and
        /// the level it comes from; null when the composition has no style.
        /// </summary>
        public static SketchSignatureSource<SketchStyleSetting>? At(
            FormDefinition form, FormTimelineMember? member, CompositionIdiomSet styles) =>
            Starting(styles) is { } starting
                ? SketchSignatures.Resolve(form, member, m => Standing(m.Style, styles), Standing(form?.Style, styles),
                    new SketchStyleSetting { Style = starting.Id })
                : null;

        /// <summary>
        /// What <paramref name="member"/> would follow if it set none of its own; for the
        /// composition itself, the starting style. Null when the composition has no style.
        /// </summary>
        public static SketchSignatureSource<SketchStyleSetting>? Inherited(
            FormDefinition form, FormTimelineMember? member, CompositionIdiomSet styles)
        {
            if (member != null) return At(form, SketchSignatures.Enclosing(form, member), styles);
            return Starting(styles) is { } starting
                ? new SketchSignatureSource<SketchStyleSetting>(new SketchStyleSetting { Style = starting.Id }, null)
                : null;
        }

        /// <summary>
        /// The style one voice stands in at <paramref name="member"/>; <paramref name="voice"/> is
        /// its Id in the pool, null for a staff no voice of the sketch made, which stands in the
        /// level's style. Null when the composition has no style.
        /// </summary>
        public static IdiomIdRecord? Of(FormDefinition form, FormTimelineMember? member, int? voice, CompositionIdiomSet styles) =>
            At(form, member, styles) is { } setting ? styles[Of(setting.Value, voice, styles)] : null;

        /// <summary>The style ID of one voice under a setting; a voice's own that is no longer
        /// there gives way to the level's.</summary>
        public static int Of(SketchStyleSetting setting, int? voice, CompositionIdiomSet styles) =>
            voice is int v && setting.Voices.TryGetValue(v, out int own) && IsDefined(own, styles) ? own : setting.Style;

        /// <summary>
        /// Sets the style of all the level's voices; <paramref name="member"/> null is the
        /// composition. A voice set apart stays apart unless it stood in this very style. A level
        /// that followed takes as its own what it followed first. False when that ID holds none.
        /// </summary>
        public static bool Set(FormDefinition form, FormTimelineMember? member, int style, CompositionIdiomSet styles)
        {
            if (!IsDefined(style, styles) || MakeOwn(form, member, styles) is not { } own) return false;
            own.Style = style;
            foreach (int voice in own.Voices.Where(v => v.Value == style).Select(v => v.Key).ToList()) own.Voices.Remove(voice);
            return true;
        }

        /// <summary>Sets one voice's style at a level; the level's own style takes the voice back
        /// among the rest. False when that ID holds none.</summary>
        public static bool SetVoice(FormDefinition form, FormTimelineMember? member, int voice, int style, CompositionIdiomSet styles)
        {
            if (!IsDefined(style, styles) || MakeOwn(form, member, styles) is not { } own) return false;
            if (style == own.Style) own.Voices.Remove(voice);
            else own.Voices[voice] = style;
            return true;
        }

        /// <summary>The level's own setting, made from what it follows when it has none.</summary>
        private static SketchStyleSetting? MakeOwn(FormDefinition form, FormTimelineMember? member, CompositionIdiomSet styles)
        {
            if (Standing(member is null ? form.Style : member.Style, styles) is { } standing) return standing;
            if (Inherited(form, member, styles) is not { } followed) return null;
            var own = followed.Value.Copy();
            if (member is null) form.Style = own;
            else member.Style = own;
            return own;
        }

        /// <summary>
        /// Takes the styles off every member (D599): a form saved to the form library is used in
        /// other compositions, whose α, β and γ are other styles.
        /// </summary>
        public static void TakeOff(IEnumerable<FormTimelineMember> members)
        {
            foreach (var member in members)
            {
                member.Style = null;
                if (SketchFormOperations.ChildrenOf(member) is { } inside) TakeOff(inside);
            }
        }

        /// <summary>True when the ID holds a style of this composition.</summary>
        public static bool IsDefined(int id, CompositionIdiomSet styles) =>
            id is >= 0 and < CompositionIdiomSet.Capacity && styles.IsAssigned(id);

        private static SketchStyleSetting? Standing(SketchStyleSetting? setting, CompositionIdiomSet styles) =>
            setting != null && IsDefined(setting.Style, styles) ? setting : null;
    }
}
