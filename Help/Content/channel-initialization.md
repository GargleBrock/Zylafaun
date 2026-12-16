# Voice / Surface Channel Initialization

Sets the properties of one channel — its one definition in the composition's
channel resource pool, so everything using the channel sees what is set here.
In the sketch it is part of the Voice / Surface Channel Creation drawer,
under the row of channel buttons, with no bar of its own. Its controls are
disabled until a clef is chosen: a channel-creation button opens the new
channel's entry here, and a double-click on a channel in the drawer's list
opens that channel's entry; the entry starts from the channel's current
values.

- **Channel Name** — the channel's name, shown in the channel list and the
  score.
- **Clef Type** — the clef the channel's staff carries: Treble, Treble 8va,
  Treble 8vb, Treble 15mb, Alto (C), Tenor (C), Soprano (C), Baritone (F),
  Bass, Percussion and Drum Map.
  Picking a clef sets the Range to that clef's usual range. The last entry,
  Drum Map, is a percussion channel whose notes name drum-map sounds.
- **Range** — beside the clef: the lowest (From) and highest (To) pitches the
  channel may sound, as MIDI note numbers with their note names. The 128
  pitches are too many for one list on the screen, so each list opens on the
  eleven octaves, C-1 – B-1 to C9 – G9, each marked ▸: a click on an octave
  opens its notes beside it, and a click on a note sets it.
- **Transposition** — one lane holding the display transposition in octaves
  and semitones (concert pitch is unchanged; the offsets only move where
  notes are drawn), then Channel and Instrument.
  Channel is the staff's MIDI number, 1 to 48. The list opens on three groups,
  1–16, 17–32 and 33–48, each marked ▸: a click on a group opens its numbers
  beside it, and a click on a number sets it. The number decides where the
  staff's notes sound. In the soundfont engine the staff sounds on a channel
  of its own. Over MIDI the group is the port: numbers 1 to 16 go to the
  device chosen for MIDI out port 1 in Settings, Audio/MIDI, as MIDI channels
  1 to 16; numbers 17 to 32 go to port 2, and 33 to 48 to port 3, each again
  as MIDI channels 1 to 16. Numbers 10, 26 and 42 are the percussion channels
  of their ports. Staves that hold the same number all sound on that one
  channel. Where two of them sound the same note at once, it lasts until the
  later of the two ends.
  Instrument is the General MIDI instrument used to audition the channel.
- **Display Color** — the color that marks this channel's notes and its row in
  channel lists. A new channel starts in the color most distinct from the
  colors the composition's channels already carry; Choose Color… sets any
  other.

Each list is a drop list: a black box with no chevron, just wide enough for
its longest entry. A click anywhere on the box opens it; a click on an entry
picks it, and a click outside closes it unchanged.

In the sketch's drawer each change reaches the channel as it is made and
shows in the channel list at once: a color chosen, a choice in any list, and
the name when its box is left. Nothing is written while the name is empty or
the lowest pitch is above the highest.

**OK** checks the entry (a name is required; the lowest pitch must not be
above the highest) and closes it. **Cancel** puts back everything the channel
held when its entry opened, then closes it. Either way the controls are
disabled again until the next clef is chosen. Pressing Enter never closes the
entry. In the sketch's drawer the two buttons stand at the right end of the
black lane across the drawer's foot; in the Surface Channel Initialization
window, at its lower right.
