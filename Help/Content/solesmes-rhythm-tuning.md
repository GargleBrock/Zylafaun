# Solesmes rhythm tuning

The four dimensions of Mocquereau's method. Three are tunable; the first is
fixed. Every control carries its own description on hover; this page covers what
the four dimensions are.

**Space** accepts the page (as OK does); **Esc** cancels it (as Cancel does).

## Tempo

**Crotchet**, at the top of the page — how long a crotchet (quarter note) lasts, in
milliseconds, from 200 to 800; 400 at start. Every other note value follows from it
by halving and doubling (at 400: quaver 200 ms, minim 800 ms, semibreve 1,600 ms).
It sets the tempo written on the melody, which is the tempo it plays at, and the
timing of the breath marks and the rests at mid-phrase cadences, which fall after
the same number of seconds sung.

One value serves every rhythm: the same slider stands at the top of the
Pseudo-metric and Free Metric page and of the Semiological page.
It takes effect at the next Generate and is kept with the melody on Save Asset.
Reset sets it back to 400; the Default, Expressive and Equalist presets leave it
alone.

## ① Subdivision — indivisibility

**Fixed, with no controls.** The elementary value — the primary beat — is
indivisible. Solesmes admits no subdivision of the beat, so there is nothing to
tune at this level. The dimension is listed because it is one of the four, not
because anything can be set.

## ② Aggregation — ictus grouping (rhythme ondulant)

Binary and ternary groups of elementary values. Enabling ictus grouping layers
this on top of the shaping by melodic direction; it does not replace it.

## ③ Duration — lengthenings

The episema, the cadence broadenings, the mora vocis on the final, the neume
articulations (quilisma, liquescent, oriscus) and the closure broadening over the
end of the melody.

## ④ Pacing — agogics

The smoothing and the word and phrase accent boosts.

**The shaping by melodic direction is not on this page.** Ascending runs
quickening and descending runs slowing — the arsis and thesis of the line — are
set by the **Thesis Ritardando** and **Arsis Urgency** sliders in the
**Arsis / Thesis** drawer of Chant Suite Properties, with every other arsis–thesis
tempo control (since 2026-11-05). The Default, Expressive and Equalist presets
no longer change that shaping.
