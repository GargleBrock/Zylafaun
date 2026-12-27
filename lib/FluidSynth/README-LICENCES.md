# Licences for the native binaries in this folder

Three binaries are shipped here. All are other people's work under licences that require
their terms to travel with the files. This folder holds those terms.

Every version and copyright line below was read out of the binary's own version resource,
not from documentation, so it describes the exact files present rather than whatever the
upstream project currently releases.

| binary | library | version | copyright and licence | licence text |
|---|---|---|---|---|
| `libfluidsynth-3.dll` | FluidSynth | 2.6.4 | Copyright © 2003–2026 Peter Hanappe and others. Licensed under the terms of the LGPL v2.1 | `COPYING.LESSER-LGPL-2.1.txt` |
| `sndfile.dll` | libsndfile | 1.2.2 | Copyright © 1999–2012 Erik de Castro Lopo and others. Licensed LGPL | `COPYING.LESSER-LGPL-2.1.txt` |
| `SDL3.dll` | SDL | 3.2.10 | Copyright © 1997–2026 Sam Lantinga. zlib licence | `LICENSE-SDL3-zlib.txt` |

All three come from the project's own release `fluidsynth-v2.6.4-win10-x64-cpp11.zip`
(<https://github.com/FluidSynth/fluidsynth/releases/tag/v2.6.4>), whose SHA-256 checksum
was compared with the one GitHub publishes on 2026-12-27. FluidSynth 2.6.4 does not load
`SDL3.dll`. The command-line tool `fluidsynth.exe` in that release is left out: the
program never runs it, and it can open a network port (ruling D602).

## Source code

The LGPL asks that the user be able to obtain the library's source and to relink the
program against their own build of it. Both conditions are met here:

- **Source** is available from the upstream projects:
  FluidSynth — <https://github.com/FluidSynth/fluidsynth>;
  libsndfile — <https://github.com/libsndfile/libsndfile>;
  SDL — <https://github.com/libsdl-org/SDL>.
- **Relinking** needs nothing special. These are dynamically loaded shared libraries.
  Anyone who wants to run Zylafaun against their own build of FluidSynth or libsndfile can
  replace the DLL in this folder with theirs; nothing is statically linked and nothing is
  compiled into `Zylafaun.dll`.

## Modification

This project does not modify these binaries. They are shipped as obtained. Nothing here is
an altered version in the sense the zlib licence's clause 2 and the LGPL's clause 2 use the
word.

## Where the credits are shown to a user

`About ▸ Acknowledgments` inside the program, under **Bundled Native Libraries**. That
dialog is the user-facing record and is kept complete first; this file is what accompanies
the binaries themselves, which is what the LGPL actually requires.
