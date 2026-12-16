# Periodicity Rhythms — User Guide

## What this is

Schillinger's rhythm theory (from *The Schillinger System of Musical Composition*) builds complex rhythms out of simple ones by layering two or more evenly-spaced pulse streams and combining where they land. This module generates and audits rhythms built that way.

## The core idea: interference

Take two simple, perfectly regular pulses:

- **Generator A**: a hit every 2 units
- **Generator B**: a hit every 3 units

Play them together and mark every instant either one hits. You get a repeating pattern:

```
Time:   0 1 2 3 4 5 (6=repeat)
A:      X . X . X .
B:      X . . X . .
Result: X . X X X .
```

This combined pattern is called the **resultant**. It repeats once both generators have lined back up on the same beat — that happens after `lcm(A, B)` units (6, in this case). Schillinger called this **interference**: two regular cycles crossing each other and interfering to produce an irregular-sounding but perfectly deterministic rhythm.

This is the generative engine behind a lot of rhythmic irregularity in 20th-century concert and film music (Schillinger taught Gershwin, and the technique shows up constantly in minimalism and prog).

## What you can do with it

**Generate**: Pick two or more generators (e.g. 2 and 3, or 3 and 4, or 2, 3, and 5) and the tool produces the resultant rhythm — the full attack pattern, and the duration pattern between attacks (which is the part you actually play/program).

**Audit**: Give the tool a rhythm — hand-written, imported, or edited — and it will tell you:
- Is this actually a clean resultant of some set of simple generators, or not?
- What's the *shortest* repeating unit in this pattern? (You may have written something you think is 8 beats long that's actually just 4 beats repeated — the tool catches that.)
- If it is a resultant, what generators produced it?

This second use is the important one for composition work: it lets you take a rhythm from any source and check whether it has hidden regularity, redundancy, or a shorter true cycle than you intended.

## Practical notes

- **Coprime generators** (no common factor, e.g. 2 and 3, or 3 and 5) give you the densest, most "irregular-sounding" resultants — every beat before the cycle repeats is distinct.
- **Generators sharing a factor** (e.g. 2 and 4) give sparser, more redundant resultants — 4 is already inside the cycle of 2, so it adds little. The tool will flag this as low-information.
- **More than two generators** works the same way — all get superimposed, resultant length is the lcm of all of them. Three or more generators (e.g. 2, 3, 5) is where Schillinger's technique starts producing genuinely rich, asymmetric rhythms.
- The resultant is *only* the onset pattern (which instants are struck). What Schillinger called "growth" — varying note durations, accents, or reordering the pattern — is a separate step applied on top, not part of generation itself.

## What this is not

This is not meter, and it's not a substitute for phrasing or accent judgment — a resultant is raw material. Musical placement (where the downbeat falls, how it phrases against text or line, dynamic shaping) still needs to be layered on afterward, the same way Schillinger himself treated interference as a generative sketch, not a finished rhythm.
