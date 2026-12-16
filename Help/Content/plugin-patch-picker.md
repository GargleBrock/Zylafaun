# Plugin Patch Picker

Chooses which patch (preset) a hosted plugin instrument uses when Zylafaun
renders notes through it. Opened from **Settings → Plugin Patch...** in the main
window. One plugin is supported today: **Surge XT**, whose CLAP build must be
installed at its standard location.

## What the dialog shows

The **Plugin** box picks whose patch library is listed. The **Category** box
lists the folders found on disk for that plugin — the factory library's own
folders first (Basses, Keys, Leads, MPE, Pads, …), then any third-party and
user folders that exist. The list below shows that category's patches by name.

The listed files come from the plugin's standard locations. For Surge XT:

- the factory library installed with the plugin
  (`C:\ProgramData\Surge XT\patches_factory`),
- the third-party library beside it (`patches_3rdparty`),
- your own saves (`Documents\Surge XT\Patches`), which exist once you have
  saved a patch in Surge's own editor.

A folder that does not exist is simply absent from the Category box.

## Audition

**Audition** renders one two-second middle-C note through the highlighted patch
and plays it, so a patch can be heard without opening Surge. **Audition with
Pressure** plays the same note with a per-note pressure value rising from
silence-level 0 to full 1 across the note — if the patch routes pressure to
something (loudness, filter, brightness), the tone changes audibly along the
note; if the two buttons sound identical, the patch ignores pressure. Whether a
patch responds to pressure is a property saved inside the patch itself; it is
set in Surge's own editor, not here.

The sound starts after a short delay (up to about a second): the note is
rendered by the plugin first and then played.

## Choose

**Choose** stores the highlighted patch's file path as the application's plugin
patch and closes the dialog. The choice is an application setting, saved with
the audio settings — it is not written into any composition. Plugin renders from
then on load this patch; when no choice has ever been made, renders use the
plugin's own startup patch.

**Cancel** closes the dialog and leaves the stored choice unchanged.

## What this dialog does not do

Patches are chosen here, never created or edited — Surge's standalone editor
remains the only place a patch is made or modified. Picking a patch also does
not by itself route any composition's playback through the plugin; the surfaces
that render through plugins are separate and are wired to read this choice.
