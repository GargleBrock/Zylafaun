using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Services.Editing;

/// <summary>
/// Whole-state capture for the sketch surface's undo/redo (ruling D199) — the
/// same recording shape ISS-147 settled for the piano roll's note edits: the
/// state is serialized before and after a gesture and an undo entry puts one
/// of the two texts back, so no gesture needs a hand-written inverse and the
/// recording cannot rot as the gestures grow.
/// <para>
/// The capture is TWO things taken at the same moment: the sketch FORM, and
/// the composition's CHANNEL RESOURCE POOL (D199 first amendment, his order —
/// the channel drawer's gestures write into both, and restoring one without
/// the other would put back half of what a gesture did). The pool's NextId
/// travels with it, so an id freed by an undo is never reissued to a
/// different definition.
/// </para>
/// </summary>
public static class SketchFormSnapshot
{
    // A form holds sections with their attribute lanes, so it needs the very
    // converters the composition file and the form-template store need.
    // ORDER MATTERS — see CompositionFileService.
    private static readonly JsonSerializerOptions Options = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters =
        {
            new ZySymbolJsonConverter(),
            new AttributeTypeJsonConverter(),
            new JsonStringEnumConverter(),
            new ZyAttributeJsonConverter(),
        },
    };

    /// <summary>The two states side by side, as one serializable envelope.</summary>
    private sealed class SnapshotDto
    {
        public FormDefinition Form { get; set; } = new();
        public int NextChannelId { get; set; } = 1;
        public List<ChannelResource> ChannelResources { get; set; } = new();

        /// <summary>The composition's local palette (D199 fourth amendment); absent
        /// from a capture taken without one.</summary>
        public List<ZyAttribute>? Palette { get; set; }
    }

    /// <summary>
    /// The form's and the channel pool's whole state as one text, compact,
    /// deterministic. With <paramref name="palette"/> given — the composition's
    /// local palette, the row of palette buttons — the palette is captured beside
    /// them (D199 fourth amendment), so a button added or deleted is an edit too.
    /// </summary>
    public static string Capture(FormDefinition form, ChannelResourcePool pool,
        IReadOnlyList<ZyAttribute>? palette = null) =>
        JsonSerializer.Serialize(new SnapshotDto
        {
            Form = form,
            NextChannelId = pool.NextId,
            ChannelResources = pool.Resources.ToList(),
            Palette = palette?.ToList(),
        }, Options);

    /// <summary>
    /// The form a captured state holds, read on its own (a fresh object, nothing restored);
    /// null when the text cannot be read. The Sketch reads the names of the sections a change
    /// took away from the state before it (D544).
    /// </summary>
    public static FormDefinition? ReadForm(string? snapshot)
    {
        if (string.IsNullOrEmpty(snapshot)) return null;
        try { return JsonSerializer.Deserialize<SnapshotDto>(snapshot, Options)?.Form; }
        catch (JsonException) { return null; }
    }

    /// <summary>
    /// A captured state with the time signatures, tempos and styles <paramref name="read"/> names set as
    /// <paramref name="form"/> now has them (D487 fifth amendment: a change made in the score is no
    /// edit of the Sketch, so the state its Cancel goes back to takes it too). A level the capture
    /// does not hold is passed over; the text itself when it cannot be read.
    /// </summary>
    public static string WithRead(string snapshot, FormDefinition form, IReadOnlyList<SketchSettingRead> read)
    {
        SnapshotDto? state;
        try { state = JsonSerializer.Deserialize<SnapshotDto>(snapshot, Options); }
        catch (JsonException) { return snapshot; }
        if (state == null) return snapshot;
        foreach (var (member, time, tempo, style) in read)
        {
            if (member is null)
            {
                if (time) state.Form.TimeSignature = form.TimeSignature?.Copy();
                if (tempo) state.Form.InitialTempo = form.InitialTempo?.Copy();
                if (style) state.Form.Style = form.Style?.Copy();
            }
            else if (SketchLeaves.FindById(state.Form, member.Id) is { } held)
            {
                if (time) held.TimeSignature = member.TimeSignature?.Copy();
                if (tempo) held.InitialTempo = member.InitialTempo?.Copy();
                if (style) held.Style = member.Style?.Copy();
            }
        }
        return JsonSerializer.Serialize(state, Options);
    }

    /// <summary>
    /// After an undo or a redo has put <paramref name="restored"/> back: a level's time signature,
    /// tempo or style that the edit undone or redone did not touch — the same in the states either side of it,
    /// <paramref name="restored"/> and <paramref name="otherSide"/> — stays as it was just before,
    /// in <paramref name="justBefore"/> (D487 fifth amendment: it may have been changed in the score
    /// since, which the Sketch's Ctrl+Z does not take back).
    /// </summary>
    public static void KeepUntouchedTimesTemposAndStyles(FormDefinition restored, FormDefinition? otherSide, FormDefinition? justBefore)
    {
        if (otherSide == null || justBefore == null) return;
        if (SketchTimeTempoMirror.Same(restored.TimeSignature, otherSide.TimeSignature))
            restored.TimeSignature = justBefore.TimeSignature?.Copy();
        if (SketchTimeTempoMirror.Same(restored.InitialTempo, otherSide.InitialTempo))
            restored.InitialTempo = justBefore.InitialTempo?.Copy();
        if (SketchStyleSetting.Same(restored.Style, otherSide.Style)) restored.Style = justBefore.Style?.Copy();
        foreach (var member in SketchLeaves.AllMembers(restored))
        {
            if (SketchLeaves.FindById(otherSide, member.Id) is not { } other
                || SketchLeaves.FindById(justBefore, member.Id) is not { } now) continue;
            if (SketchTimeTempoMirror.Same(member.TimeSignature, other.TimeSignature)) member.TimeSignature = now.TimeSignature?.Copy();
            if (SketchTimeTempoMirror.Same(member.InitialTempo, other.InitialTempo)) member.InitialTempo = now.InitialTempo?.Copy();
            if (SketchStyleSetting.Same(member.Style, other.Style)) member.Style = now.Style?.Copy();
        }
    }

    /// <summary>
    /// Puts a captured state back INTO the given form and pool — the objects
    /// themselves are kept, because they are the composition's own
    /// <c>SketchForm</c> and <c>ChannelResources</c> (rulings A19, D165) and
    /// everything holding references to them must go on holding these. Their
    /// contents are replaced whole, so every member and resource object is
    /// fresh; references into the old ones are stale after this returns.
    /// False, with both untouched, when the text cannot be read. With
    /// <paramref name="palette"/> given, that list's contents are replaced by the
    /// captured palette (emptied when the capture held none).
    /// </summary>
    public static bool RestoreInto(FormDefinition form, ChannelResourcePool pool, string snapshot,
        List<ZyAttribute>? palette = null)
    {
        SnapshotDto? restored;
        try
        {
            restored = JsonSerializer.Deserialize<SnapshotDto>(snapshot, Options);
        }
        catch (JsonException)
        {
            return false;
        }
        if (restored == null) return false;

        form.Name = restored.Form.Name;
        form.Description = restored.Form.Description;
        form.TopLevelForms.Clear();
        form.TopLevelForms.AddRange(restored.Form.TopLevelForms);
        form.TimelineAttributes.Clear();
        form.TimelineAttributes.AddRange(restored.Form.TimelineAttributes);
        form.ChannelInstantiations.Clear();
        form.ChannelInstantiations.AddRange(restored.Form.ChannelInstantiations);
        form.TimeSignature = restored.Form.TimeSignature;
        form.KeySignature = restored.Form.KeySignature;
        form.InitialTempo = restored.Form.InitialTempo;
        form.Style = restored.Form.Style;
        form.Members.Clear();
        form.Members.AddRange(restored.Form.Members);

        pool.Clear();
        foreach (var resource in restored.ChannelResources)
            pool.Restore(resource);
        // The captured counter is authoritative — it is never below what
        // Restore just bumped to, and holding it keeps a freed id from being
        // reissued to a different definition after an undo.
        pool.NextId = System.Math.Max(pool.NextId, restored.NextChannelId);

        if (palette != null)
        {
            palette.Clear();
            if (restored.Palette != null) palette.AddRange(restored.Palette);
        }
        return true;
    }
}
