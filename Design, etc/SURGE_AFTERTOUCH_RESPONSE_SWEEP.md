# Surge XT factory library — aftertouch response sweep (2026-08-25)

Which of the 637 installed factory patches audibly respond to aftertouch, measured,
not guessed. Cited by **ISS-195**; the raw sweep harness lived in the session
scratchpad (recipe below), the numbers here are the durable copy.

## Method

Per patch, four offline renders through `ZyClapHost.dll` at 48 kHz: one 2-second
middle-C note (velocity 0.8), events every 10 ms.

1. Two renders with pressure held at 0 — their RMS disagreement is the patch's own
   **drift** (random elements, free-running oscillators; byte identity is never
   expected from Surge).
2. One render with a **per-note** pressure ramp 0→1 (CLAP note expression,
   `ZY_EVENT_PRESSURE`).
3. One render with a **channel** pressure ramp 0→1 (MIDI channel-pressure 0xD0 via
   CLAP MIDI event, `ZY_EVENT_CHANNEL_PRESSURE`, ABI type 4, commit 8d39c315).

**Response** = |ramp RMS − flat RMS| / flat RMS. A patch counts as a responder only
when response ≥ 5%, response ≥ 2 × drift, response − drift ≥ 5%, and the louder of
flat/ramp reaches RMS 0.005 (excludes near-silent unstable measurements).

**Caveats.** The measure detects LOUDNESS change only — a patch routing pressure
purely to brightness or filter color at constant level reads as a non-responder, so
every count below is a floor, not a ceiling. One note, one pitch, one velocity; a
patch whose pressure routing engages only elsewhere in its range is missed. The
channel sweep ran one process per patch after an in-process run died intermittently
(native crash after ~75 renders, not patch-specific, not reproduced in isolation);
the isolated run had 0 crashes.

## Results

- **Per-note pressure: 28 / 637 respond** (about 1 in 23).
- **Channel pressure: 78 / 637 respond** (about 1 in 8).
- **Overlap: 10 respond to both; 68 respond ONLY to channel; 18 ONLY to per-note.**
- **Union: 96 / 637** (about 1 in 7) are aftertouch-expressive if the host sends
  both forms.

### Per-note responders (response %, drift %, patch)

```
   49.1     0.0  Splits\Split Personality
   38.5     1.8  MPE\The Elephant Told You
   29.0    12.3  Tutorials\Formula Modulator\09 Example - Crossfading Oscillators
   19.6     3.6  Polysynths\Bolibompa
   15.6     6.3  Pads\Sawteeth
   13.1     1.1  Plucks\Scrape Pluck
   12.3     2.4  Pads\Newton Was Evil
   11.5     1.9  Leads\Clean Shit
   10.7     0.7  Basses\Crush Bass
   10.5     0.4  Pads\Primes
   10.4     4.5  Leads\Boll
    9.9     0.1  Polysynths\Super Jupiter
    9.8     2.8  Plucks\Trancy
    9.4     3.5  Plucks\Harmonics 1
    9.4     1.0  Plucks\Icebreaker
    9.3     0.0  Plucks\Saw Pluck
    9.1     1.4  Pads\Canadians
    8.6     3.0  Plucks\Wire
    8.4     1.4  Polysynths\Anthemish 2
    7.9     1.0  Leads\Turbo Solo
    7.5     0.0  Leads\Violini Solo
    6.9     0.0  Pads\Bell Pad
    6.8     0.9  Leads\Later
    6.8     0.2  Sequences\Evilish
    6.6     1.6  Leads\Fyllo Dual
```
(plus 3 more between 5% and 6.6% — the full machine list is regenerable by the
recipe below)

### Channel responders, top 20 (response %, drift %, patch)

```
  286.9    20.0  FX\Aliens
  171.1     0.0  MPE\Coteaux du Giennois
  146.7     1.4  MPE\Baritonosaurus Saxus
  108.8    39.2  Polysynths\Phasey
   98.9     0.0  MPE\Lead With A Bell Attack
   89.6    18.3  Sequences\Distorted Glassy Seq
   78.0     2.3  Pads\Xbox 2
   72.4     6.3  Pads\Xbox 1
   71.6     0.2  Pads\Safety
   60.3     0.0  Leads\Semi-clip
   55.6     4.6  Plucks\Good Childhood
   50.5     0.0  Basses\Smoothie
   49.7    22.0  Plucks\Bell 2
   47.3     3.5  Pads\Pad 7
   42.5    13.6  Sequences\S&H Classic
   41.4     0.6  MPE\The Elephant Told You
   39.6     7.8  Pads\Still
   29.0     3.1  Pads\Bell Pad
   28.5     3.0  Leads\Chatter
   27.1     0.0  Leads\Banter
```
(58 more channel responders between 5% and 27%)

## Regeneration recipe

A console exe P/Invoking ZyClapHost.dll (LoadPlugin → LoadPresetFile → Initialize →
ProcessBlock loop → Destroy), one process per patch for crash isolation, emitting
one `resp/drift/flat/ramp/path` line per patch; filter and rank with the thresholds
above. The 2026-08-25 session's scratchpad `pressurecheck/Program.cs` is the worked
example; it is ~120 lines and rewritable from this description.
