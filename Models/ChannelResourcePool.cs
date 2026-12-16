using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Theory;

namespace Zylafaun.Models
{
    /// <summary>
    /// One defined surface/event channel — a staff the composition can draw on
    /// (rulings D165/D168): its name, clef, pitch range, transposition, MIDI
    /// settings and display color. A resource is a DEFINITION only; it stands in
    /// the score nowhere until a division or first-level section instantiates it
    /// (<see cref="Sketch.FormTimelineMember.ChannelInstantiations"/>).
    /// </summary>
    public sealed class ChannelResource
    {
        /// <summary>
        /// The resource's identity within its composition: a small integer the
        /// pool assigns once and never reuses. Instantiations reference this, so
        /// renaming a channel breaks nothing.
        /// </summary>
        public int Id { get; set; }

        public string Name { get; set; } = "";
        public ClefType ClefType { get; set; } = ClefType.TrebleG;
        public int LowestPitch { get; set; }
        public int HighestPitch { get; set; } = 127;
        public int OctaveOffset { get; set; }
        public int SemitoneOffset { get; set; }
        public int MidiChannel { get; set; } = 1;
        public int MidiProgram { get; set; } = 1;

        /// <summary>Display color as an ARGB hex string (e.g. "#FF1DDDE0").</summary>
        public string DisplayColor { get; set; } = "#FF1DDDE0";

        /// <summary>
        /// D522: true once he has chosen this channel's color in the color window. A new
        /// channel starts in an automatic color (D484) with this false; the color window
        /// shows a patch for a channel only once its color has been chosen, and the patch
        /// of the channel being colored, while false, as an empty outline.
        /// </summary>
        public bool ColorChosen { get; set; }

        public override string ToString() => Name;
    }

    /// <summary>
    /// The composition's pool of channel resources (rulings D165/D168): every
    /// surface/event channel the composition has defined, whether or not any part
    /// of the score currently uses it. ONE pool per composition — a Soprano
    /// instantiated at two divisions is one resource sounding in two spans, not
    /// two staves sharing a name.
    /// <para>
    /// Channels are defined here from the sketch window's channel drawer (D168:
    /// the Voice / Surface Channel Creation machinery, moved out of the
    /// Composition Initialization dialog). The pool itself never touches the
    /// score: materializing instantiated resources into real channels is
    /// <see cref="Composition.SyncSurfaceChannelsToInstantiations"/>'s job.
    /// </para>
    /// </summary>
    public sealed class ChannelResourcePool
    {
        private readonly List<ChannelResource> _resources = new();

        /// <summary>
        /// The next Id to assign. Persisted with the pool so an id freed by a
        /// deletion is never reissued to a different definition.
        /// </summary>
        public int NextId { get; set; } = 1;

        /// <summary>The defined channels, in definition order.</summary>
        public IReadOnlyList<ChannelResource> Resources => _resources;

        /// <summary>Adds a definition, assigning its Id. Returns the resource.</summary>
        public ChannelResource Add(ChannelResource resource)
        {
            if (resource is null) throw new ArgumentNullException(nameof(resource));
            resource.Id = NextId++;
            _resources.Add(resource);
            return resource;
        }

        /// <summary>
        /// Re-adds a definition carrying its own Id — the load path. NextId is
        /// bumped past it so later additions never collide.
        /// </summary>
        public void Restore(ChannelResource resource)
        {
            if (resource is null) throw new ArgumentNullException(nameof(resource));
            _resources.Add(resource);
            if (resource.Id >= NextId) NextId = resource.Id + 1;
        }

        public ChannelResource? Find(int id) => _resources.FirstOrDefault(r => r.Id == id);

        public bool Remove(int id) => _resources.RemoveAll(r => r.Id == id) > 0;

        public void Clear()
        {
            _resources.Clear();
            NextId = 1;
        }
    }
}
