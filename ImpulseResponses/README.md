# Impulse Responses

Drop a `.wav` impulse response in this folder to use it as the convolution
reverb's room. The first `*.wav` found here (alphabetical) is loaded
automatically the next time playback starts; with no file present, the engine
uses its built-in synthetic stone-room response.

No impulse responses are shipped with Zylafaun. The built-in stone room is the
reverb; a user may add rooms of their own here. (The six recorded rooms once kept
here were removed on 2026-11-12, before the repository was made public: two
distributed only as "freeware", four from OpenAIR whose per-room licences could
not be confirmed.)

How it's used:

- The convolution reverb node (`Services/Playback/Convolution/`) resolves this
  folder at startup — beside the executable, or by walking up to the project
  root (here), or the current working directory.
- Stereo or mono WAVs are both fine; mono is duplicated to both channels.
- Any sample rate works — it's resampled to 44.1 kHz. Files longer than ~20 s
  are truncated.
- The reverb dialog's **Size** trims the tail, **Damping** darkens it,
  **Width** sets the wet stereo spread, and **Level** sets the dry/wet mix —
  so one IR covers a range of rooms.

A good source of real-space impulse responses (cathedrals, abbeys, chapels —
fitting for chant):

- OpenAIR — https://www.openair.hosted.york.ac.uk/ (Creative Commons; each room's
  contributor chooses its licence, so read it on the room's own page)

Just copy a downloaded IR here and rename it so it sorts first if you keep
several. Nothing else is needed.
