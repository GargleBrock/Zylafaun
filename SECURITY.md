# Security

Zylafaun runs on your own computer and works offline. It has no accounts, no telemetry,
no update check, no advertising and no cloud service. The composing assistants are
ordinary code inside the program: they do not contact an AI service.

**The program's own code contains nothing that connects to the internet, and it opens no
network port.** An automatic test checks the compiled program for this every time the
project's tests are run.

## Reporting a security problem

Please report it privately, not in a public issue:

**[Report a vulnerability](https://github.com/GargleBrock/Zylafaun/security/advisories/new)**
(you need a GitHub account)

Helpful things to include:

- what you did, what happened, and what you think an attacker could gain
- the commit you built from, and your Windows version
- the file that causes the problem, if there is one

Zylafaun has one author, so no reply time is promised. Please allow a reasonable time for
a fix before publishing the details.

Ordinary bugs with no security side belong in the public
[issues](https://github.com/GargleBrock/Zylafaun/issues).

## Supported versions

Only the newest state of the `master` branch is supported. Fixes are made there and are
not carried back to older commits.

There are no ready-made downloads yet. The only official source is
<https://github.com/GargleBrock/Zylafaun>. An installer or a built copy offered anywhere
else does not come from this project.

## When the network can still be involved

The program makes no connection itself, but these actions can lead Windows or another
program to make one.

| What | When | What happens |
|---|---|---|
| Web links | You click a link in the Acknowledgments or Licence window | Windows opens the address in your web browser |
| Installing SynfulOrchestra (optional plugin, not part of Zylafaun) | You press Install under Tools, SynfulOrchestra | Windows opens the download address on synful.com in your web browser, which downloads the file. Zylafaun only looks for it in your Downloads folder |
| Network drives and cloud folders | You open a file window, or open or save a file on such a drive | Windows contacts the server. The file windows list every drive, including mapped network drives |
| Surge XT (optional plugin, installed separately) | You ask for one of its sounds | It is loaded into Zylafaun and runs with the same rights. Zylafaun cannot limit what it does |
| MIDI ports | You send MIDI to a port that Windows or a driver carries over a network | The notes travel over that network |
| Windows itself | At any time, by your Windows settings | For example, error reporting or antivirus checks |

### Building from source

Building is separate from running, and it does use the internet:

- `dotnet build`, `dotnet run` and `dotnet test` download packages from nuget.org when they
  are not already on your computer.
- Microsoft's .NET SDK sends its own usage data to Microsoft. To turn that off, set the
  environment variable `DOTNET_CLI_TELEMETRY_OPTOUT` to `1`.
- Two scripts in `Tools/PalestrinaCorpus/Corpus` download music files for research. Neither
  the program nor the build runs them.

## What the program does on your computer

- **Rights.** It runs with your ordinary Windows rights and never asks for administrator
  rights.
- **Files.** It keeps its settings and libraries in your Windows user profile, and saves
  compositions where you choose. Nothing is encrypted: anyone who can read a composition
  file can read what is in it.
- **Log.** It writes `startup-log.txt` beside the program. The log can hold the full names
  of files you opened, which may include your Windows account name. Read it before you
  attach it to a public issue.
- **Other programs.** It starts Microsoft's MIDI tool (`midi.exe`, from Windows MIDI
  Services), if installed, to see whether the Kontakt instrument is listening. It can also
  start itself again.
- **SynfulOrchestra's setup.** When you press Install under Tools, SynfulOrchestra,
  Zylafaun starts the setup program its maker, Synful, publishes. That program may ask for
  administrator rights. It carries no digital signature, so Zylafaun first compares the file
  (SHA-256) with the one that stood on synful.com on 30 December 2026, and asks you before it
  starts any other. It keeps the mark by which Windows knows a file from the internet, so
  Windows makes its own checks too.
- **Its own program file.** In a development (Debug) build, the "speeded-up code" setting
  changes one mark in `Zylafaun.dll` and restarts the program. The file's checksum changes
  when that happens.
- **A second copy.** In a Release build, a second copy passes the name of the file it was
  given to the copy already running, and then ends. It uses a Windows named pipe for this,
  open only to your own Windows account.

## Opening files from other people

- **Compositions (`.zycomp`)** are plain JSON data. They hold no scripts or macros and no
  names of files to load. A window layout stored inside one is read as XML; it cannot fetch
  a web address or read another file.
- **MIDI files** are read by the program's own importer.
- **SoundFonts (`.sf2`)** are read by FluidSynth, a library written in C, where a damaged
  or hostile file can do more harm than in the rest of the program. **Use only SoundFonts
  from sources you trust.**

### The bundled sound libraries

The folder `lib/FluidSynth` holds FluidSynth 2.6.4. When it was put there, on 27 December
2026, that was the newest release, and every
[security notice](https://github.com/FluidSynth/fluidsynth/security/advisories) its authors
had published was fixed in it. A test fails if an older version is put back.

FluidSynth contains a small network server. Zylafaun never starts it.

FluidSynth reads some sound files through libsndfile 1.2.2, the newest release of that
library. A published notice, CVE-2024-50612, concerns its code for writing Ogg Vorbis
files. Zylafaun does not use it to write files.

## How these statements were checked

On 27 December 2026, by the project itself and not by an outside auditor:

- The source was searched for networking code of every usual kind. None was found in the
  program.
- The compiled program was examined. It refers to no .NET networking library and to no
  Windows one.
- The libraries it uses were examined. One, SharpVectors, can fetch a picture or style
  sheet that an SVG drawing links to. The program gives it only drawings built into
  Zylafaun, and none of them has such a link.
- 31 of the project's SVG drawings name a w3.org address in their header. All 31 were drawn
  with network activity being recorded: there was none. A test drawing with a real link was
  recorded correctly, which shows that the recording works.

- The program was started and watched for 25 seconds. It made no connection and opened no
  port. No music was played during that time.

The second and third checks are repeated by the tests in
`Tests/Zylafaun.Tests/WorksOfflineTests.cs`.

If you find that any statement here is wrong, that is itself worth a report.
