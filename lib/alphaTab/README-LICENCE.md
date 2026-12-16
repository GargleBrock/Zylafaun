# Licences for alphaTab and alphaSkia

Zylafaun renders staff notation with **alphaTab**, taken as the NuGet packages `AlphaTab`
and `AlphaTab.Windows`, version 1.8.3. Those packages bring in **alphaSkia**, alphaTab's
drawing backend, as `AlphaSkia` and `AlphaSkia.Native.Windows`, version 3.4.135. None of the
packages is kept in this folder: NuGet restores them at build time, and the build places
`AlphaTab.dll`, `AlphaTab.Windows.dll`, `AlphaSkia.dll` and `AlphaSkia.Native.Windows.dll`
beside `Zylafaun.exe`, with the native `libalphaskia.dll` under `runtimes\win-*\native\`.
This folder holds the licence terms that travel with them.

| package | version | copyright and licence | licence text |
|---|---|---|---|
| `AlphaTab` | 1.8.3 | Copyright © 2025, Daniel Kuschny and Contributors. Mozilla Public License 2.0 | `LICENSE-MPL-2.0.txt` |
| `AlphaTab.Windows` | 1.8.3 | as above | `LICENSE-MPL-2.0.txt` |
| `AlphaSkia` | 3.4.135 | Copyright (c) 2023, Daniel Kuschny. BSD 3-Clause License | `LICENSE-alphaSkia-BSD-3-Clause.txt` |
| `AlphaSkia.Native.Windows` (`libalphaskia.dll`) | 3.4.135 | as above; compiled into it are Google's **Skia** (Copyright (c) 2011 Google Inc., BSD 3-Clause) and **HarfBuzz** (MIT, many holders) | `LICENSE-alphaSkia-BSD-3-Clause.txt`, whose later sections are those libraries' own notices |

The copyright and licence lines were read out of each package's own `.nuspec` metadata
(`<license type="expression">MPL-2.0</license>` and `BSD-3-Clause`), not from documentation;
alphaSkia's `.nuspec` says 2025 where its LICENSE file says 2023, and the file is quoted
above. The MPL text is the Mozilla Foundation's own, from <https://www.mozilla.org/MPL/2.0/>;
the alphaSkia text is the LICENSE file of <https://github.com/CoderLine/alphaSkia>. Both
were fetched 2026-10-24.

## What the licences ask

The Mozilla Public License 2.0 is a file-level licence. It asks two things of a program
that ships alphaTab:

- **Tell the user** that the alphaTab code is under this licence, and where its source and
  the licence text can be had. This file, the text beside it, and `About ▸ Acknowledgments`
  inside the program do that. Source: <https://github.com/CoderLine/alphaTab>.
- **Share any changes made to alphaTab's own files** under the same licence. Zylafaun makes
  none: the packages are shipped as obtained, and the program's notation code
  (`Views/Controls/AlphaTabEngineHost.cs`, `Services/Notation/CompositionToAlphaTab.cs`)
  calls alphaTab's public API from outside. The rest of Zylafaun stays under its own
  licence (GPL v3, `LICENSE.txt` in the source tree), which the MPL permits for a
  "Larger Work".

The BSD 3-Clause and MIT terms covering alphaSkia, Skia and HarfBuzz ask that their
copyright notices and disclaimers accompany the binaries. The alphaSkia licence text beside
this file carries all three.

None of them asks for a credit on the rendered staves, and alphaTab draws none.

## Where the credits are shown to a user

`About ▸ Acknowledgments` inside the program, under **Third-Party Libraries**. That dialog
is the user-facing record and is kept complete first; this file is what accompanies the
binaries.
