# MIDI

The MIDI drop bar of the **Settings → Audio/MIDI** dialog holds the MIDI
device choices, the plugin instrument (ruling D611) and the open composition's
playback output toggles (ruling D281). Its neighbor, the Audio bar, holds the soundfont engine's controls;
opening either bar closes the other, and the dialog reopens with whichever
bar you last left open.

## Keyboard

The row of piano keys at the top of the bar uses two of the devices chosen
below it: the device of **MIDI out port 1** and the **MIDI in device**. Play a
note on the MIDI in device and its key lights for as long as the note is held,
and the note is sent on to the device of MIDI out port 1, where it sounds.
Click a key with the mouse and its note is sent to the device of MIDI out
port 1 for as long as the button is held; drag along the keys and the note
follows the pointer. The keys drawn are five octaves, C2 to C7; a note outside
them lights nothing but is still sent on. The keyboard sends nothing to MIDI
out port 2 or MIDI out port 3.

With **(none)** as MIDI out port 1 the keys still light but nothing sounds, and
the line at the bottom left of the dialog says so. Where the MIDI in device and
the device of MIDI out port 1 are the same instrument, each note played on it
is sent back to it and sounds twice unless its local control is off. The
keyboard writes nothing into any composition and does not use the soundfont
engine.

## Devices

**MIDI out port 1**, **MIDI out port 2** and **MIDI out port 3** name the three
output devices that playback sends notes to when the composition's MIDI Out
toggle is on. Each staff of a composition has a MIDI number, 1 to 48 — the
**Channel** value in the staff's channel entry, in the Sketch's Voice / Surface
Channel Creation drawer — and the number decides which port the staff is sent
to:

- **MIDI out port 1** carries the staves numbered 1 to 16.
- **MIDI out port 2** carries the staves numbered 17 to 32.
- **MIDI out port 3** carries the staves numbered 33 to 48.

Each port sends its sixteen staves to its own device as MIDI channels 1 to 16:
on port 2, number 17 goes out as MIDI channel 1 and number 32 as MIDI channel
16; on port 3, number 33 goes out as MIDI channel 1 and number 48 as MIDI
channel 16. A port left on **(none)** sends nothing: its staves are not sent
over MIDI, and the other ports still send theirs.

One device can be chosen for one port only. If you pick a device that another
port already has, the pick is not made: the list goes back to the entry it
showed before, and the line at the bottom left of the dialog names the port
that has the device. To give that device to a different port, first choose
**(none)** or another device in the list of the port that has it.

**MIDI in device** names the input the application listens to.

All four lists show every device Windows offers, headed by **(none)**, which
closes that port or the input. Choices are stored in your settings by device
NAME, so they survive restarts and unplugged hardware. A chosen device that is
switched off leaves its port, or the input, closed and is listed as
**(not present)**; when it is switched on, it is opened within a few seconds,
with no restart, and the four lists are read again while this window is open.
A pick in any of the lists takes effect at once, so the keyboard above can try
MIDI out port 1 and the MIDI in device; it is written to your settings when
you press OK, and Cancel puts back the devices the dialog opened with.

What goes out: note on/off with velocity, and aftertouch. Aftertouch goes out
as polyphonic key pressure, as mod wheel movements or as Expression
(controller 11) movements, whichever is set for the voice's MIDI number (see
Aftertouch below). To give one voice of a composition another: right-click one
of its notes in the piano roll, click **Channel Properties**, and choose under
**Aftertouch message**. In the same window, **Expression** sets how loudly the
voice's instrument plays; it is sent when playback starts. A voice whose
**Mod wheel lane** is checked there sends that lane's line as its mod wheel.
Each staff goes out on the port and MIDI channel its MIDI number
gives it, as listed above. No program changes are sent — set the receiving
synth's patches on the synth itself.

What comes in: note on/off with velocity only; every other message kind is
discarded. Each received note lights its key on the keyboard above and is
written to the Inspector log as one line, so a connected keyboard can be
confirmed working in either place. To write what you play into a composition,
use the MIDI page of the piano roll's keypad.

## Note range

An instrument sounds only the notes it has. Tell the program which those are,
and a note that a staff's own instrument does not have is played by one that
does.

1. Under **MIDI number**, pick the number the instrument listens on.
2. Under **From**, pick its lowest note.
3. Under **To**, pick its highest note.
4. Do the same for each of the other instruments, then press OK.

Where several instruments have the note, it goes to the one whose range is
nearest the staff's own. A note that none of them has stays with its own staff.
A number left at C-1 to G9 is taken to have every note, and no note of another
staff is sent to it.

A note played by another instrument has that instrument's mod wheel, so while
the two sound together they are equally loud.

The ranges are kept on this computer and hold for every composition. They
change what is sent over MIDI out. The soundfont engine and an exported MIDI
file keep every note with its own staff.

## Aftertouch

Instruments take aftertouch in different ways, and some ignore key pressure.
Tell the program once how each instrument takes it, and every composition plays
that way.

1. Under **MIDI number**, pick the number the instrument listens on.
2. Under **Aftertouch message**, pick the message it follows: **Key pressure**,
   **Mod wheel** or **Expression**.
3. With **Mod wheel**, set **Highest mod wheel value**. Lower it when the
   instrument sings or plays too loudly.
4. Do the same for each of the other instruments, then press OK. It is heard
   from the next press of Play.

These settings are kept on this computer. A voice with a message of its own,
chosen in its **Channel Properties** window, keeps it, and it is saved with the
composition.

## Mod wheel position

With some instruments the mod wheel sets the tone. This puts it in the same
place at the start of every composition.

1. Under **MIDI number**, pick the number the instrument listens on.
2. Check the box beside **Mod wheel position** and move the slider.
3. Do the same for each of the other instruments, then press OK. It is heard
   from the next press of Play.

A voice with a **Mod wheel lane** follows its lane instead (see
[Function Lanes](function-lanes.md)). So that a note's velocity and aftertouch
change the volume and leave the tone alone, set **Aftertouch message** to
**Expression**.

## Plugin instrument

**Plugin instrument** chooses a VST3 instrument plugin for the **Plugin** button
below to play through. The list shows **(none)** first, then every VST3 plugin
installed on this computer. The choice is kept on this computer when you press
OK, not in any composition.

The plugin plays the staves with MIDI numbers 1 to 16, on its MIDI channels 1 to
16. It is sent what a MIDI out port is sent: each note with its velocity, and the
mod wheel and Expression of its channel. The rows from **MIDI number** to **Mod
wheel position** above hold for it as they do for a MIDI out port.

SynfulOrchestra plays every staff, each with the instrument it is named for, and the rows from
**MIDI number** to **Mod wheel position** do not act on it (see
[Install SynfulOrchestra](install-synfulorchestra.md)). Any other plugin sounds as it
starts. A plugin's own window cannot be opened from Zylafaun yet, and the staves numbered 17 to 48 are not sent to any plugin but SynfulOrchestra. A large plugin takes some
seconds to load the first time a composition plays through it.

## Playback outputs

The **Soundfont**, **MIDI Out** and **Plugin** buttons act on THE COMPOSITION OPEN
IN THE PIANO ROLL, not on your settings: each independently turns that destination
on (teal label) or off (white) for its playback — any of them, or none,
where none plays silently while the cursor still moves. With Plugin on, the
composition plays through the plugin chosen under Plugin instrument above; its
sound is added to the soundfont engine's and has the same reverb. The single notes
you hear while you work follow the three buttons too: a note you click, drag, step
to or place, and the notes the cursor crosses when you drag it. With MIDI Out on,
each staff is sent to the device of its MIDI out port, as listed under Devices
above; a port left on **(none)** sends nothing, and with no device open on any
of the three ports nothing is sent and the Inspector log says so at Play. The
three are saved with the composition. With no composition open, the three buttons are
disabled;
asset-mode playback always uses the soundfont engine. Changes apply when you
press OK, from the next press of Play.

While Kontakt is open and listening to the device of one of the MIDI out ports,
every composition plays with MIDI Out on and Soundfont off. This is not saved
with the composition: when Kontakt closes, each one plays through its own saved
pair again. To hear a composition another way while Kontakt is open, change the
buttons and press OK; your choice holds for that composition until Kontakt
closes, and is saved with it. Load an instrument in Kontakt before you play: an
empty Kontakt makes no sound.

## SynfulOrchestra: Vibrato

With **Vibrato** off, SynfulOrchestra plays the open composition without vibrato. It
is on in a new composition and off in a piece composed in
[Lully's Style](lullys-style.md). It is saved with the composition, and changes no
other plugin and no other output.
