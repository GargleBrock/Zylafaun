# Diatonic Modality — the Style Timeline (research for the Idiom drawer's date wheel)

**Status:** RESEARCH DELIVERABLE — 2026-07-07, commissioned by the user for the Idiom bar's
drawer control in the Counterpoint Agent Studio. Names and dates below are sourced from
standard musicological literature (bibliography at the end); provenance is given per name.
**Companions:** `PostChant_to_PreFranco-Flemish_Theory.md` + ISSUES.md ISS-094 (the station/dial
machinery this vocabulary indexes), ISS-093 (the Palestrina/Byrd/Lassus triangle at the right
end), ISS-100 (the Idiom dimension; this control lives in its drawer).

## 1. The control this feeds (user specification, 2026-07-07)

Clicking the Idiom bar opens the idiom/style control. Arriving there we already hold a
**texture** (handed in) and an **environment**. The first idiom is named **Diatonic Modality**
(user ruling — replaces looser working names). Within it, the *style* axis is historical
progression, and styles narrow the period to something tractable. UI concept: a **thumb scroll
wheel of dates**; beside it a **text box** (container-wide minus left/right margins) scrolling
the style names in step; a **center reticle** with a label displaying the year.

## 2. Two structural facts the control must absorb

- **Concurrency — year→style is one-to-many.** Several styles run in parallel lanes
  (Trecento beside Ars nova; English polyphony beside the early Burgundians; the late-1500s
  national schools all at once). A single linear name-per-year mapping falsifies the history.
  The data model should be **overlapping spans with a lane tag**; at a given reticle year the
  box may legitimately show two or three names.
- **Provenance is mixed.** Some names are contemporary terms (*ars nova*, *contenance
  angloise*, *prima pratica*), some are near-contemporary retrospection (*ars antiqua*), and
  many are 19th–20th-century historiographical constructions (*Notre Dame school*,
  *Burgundian school*, *Franco-Flemish generations*). All are academically standard; each row
  below states which kind it is. Where scholarship has actively contested a name, the
  preferred replacement is given.

**Alignment with ISS-094 (do not fork the machinery):** ISS-094's settled conclusion is
*period ≠ sub-idiom; technique → sub-idiom* — the generative machinery is the station/dial
chain. This timeline is the **historiographical index layer over the same territory**: wheel
names are display vocabulary that will *resolve to* station presets/dial settings, never a
second rule system.

## 3. The mainline (chronological spine)

Dates are conventional scholarly bracketings, all "c."; boundaries are gradients, not walls.

| Span | Style name (wheel label) | Provenance of the name | Anchors |
|---|---|---|---|
| 750–900 → (practice continues throughout) | **Plainchant** (Frankish–Roman synthesis; "Gregorian") | "Gregorian" is traditional, its papal attribution legendary; academically standard (Hiley) | Carolingian chant standardization; the CF source for everything rightward |
| 750–900 | **Drone (contended)** (added 2026-12-28, ruling C211) | Modern label; the mark "contended" is his order | The *Scolica enchiriadis* (late ninth century) describes a melody over "a drone on the final of the mode" (Taruskin, vol. 1, ch. 5). That it was sung before organum is conjecture: no Western source before the ninth century shows it |
| 890–1080 | **Early organum** (parallel & oblique) | Contemporary term (*organum*) | *Musica enchiriadis* c. 890s; Guido, *Micrologus* c. 1026; Winchester Troper c. 1000 |
| 1080–1160 | **Aquitanian polyphony** (florid organum, *versus*) | Modern term — **preferred over "St. Martial school,"** which Fuller (1979) showed to be a library's collection, not a school | Aquitanian MS layers c. 1100–1150s; Codex Calixtinus c. 1170 |
| 1160–1250 | **Notre Dame polyphony** (Parisian organum & discant) | Modern label, universal in the literature; near-contemporary witness is Anonymous IV (c. 1275) | Léonin fl. 1160s–80s, Pérotin fl. c. 1200; *Magnus liber organi*; rhythmic modes |
| 1250–1320 | **Ars antiqua** (Franconian–Petronian motet era) | Near-contemporary retrospection — the *ars nova* generation's "antiqui" (Jacobus of Liège defends them) | Franco of Cologne, *Ars cantus mensurabilis* c. 1280; Petrus de Cruce; Montpellier Codex |
| 1315–1377 | **Ars nova** (French) | **Contemporary term** (treatise title-tradition c. 1322, Vitry-attributed — attribution itself debated) | *Roman de Fauvel* c. 1316; Machaut d. 1377; isorhythm; new mensural system |
| 1377–1420 | **Ars subtilior** | Modern — coined by Ursula Günther (1963, "Das Ende der Ars nova") to replace the pejorative "mannered style" | Chantilly Codex; Avignon/Foix orbit. (ISS-094 deliberately builds no generator here; the name still belongs on the wheel) |
| 1420–1470 | **Burgundian polyphony** (the **Du Fay–Binchois generation**) | Modern construct and **contested** — Fallows and Strohm both showed the leading figures were not Burgundian court employees; "Du Fay generation" is the safer scholarly framing. Keep "Burgundian" as the wheel label only if familiarity outweighs precision | Du Fay d. 1474, Binchois d. 1460; fauxbourdon; the cyclic cantus-firmus mass takes hold |
| 1450–1485 | **Franco-Flemish: Ockeghem generation** | Modern historiography — the "Netherlandish schools" frame originates in Kiesewetter's 1826 prize essay (*Die Verdienste der Niederländer um die Tonkunst*); the generation scheme is Besseler/Reese | Ockeghem d. 1497; Busnoys; canonic artifice, low contratenor → true bass |
| 1480–1521 | **Franco-Flemish: Josquin generation** | Same historiography; "Josquin generation" is ubiquitous in the literature | Josquin d. 1521; Obrecht, Isaac, La Rue; **pervasive imitation crystallizes** |
| 1520–1560 | **Franco-Flemish: Gombert–Willaert generation** | Same historiography | Gombert, Clemens non Papa, Willaert; continuous non-cadencing imitative texture (the ISS-094 "pre-Palestrina preset") |
| 1550–1600 | **Classical vocal polyphony** (the Palestrina–Lassus–Byrd era; splits into national schools, §4) | "Classical polyphony" is Jeppesen's frame; the school names are standard | Palestrina d. 1594, Lassus d. 1594, Byrd d. 1623 — **the ISS-093 triangle** |
| 1600–1750 (tail) | **Stile antico / prima pratica** | **Contemporary terms** — the Artusi–Monteverdi controversy (1600); *prima/seconda pratica* declared in Monteverdi's 1605 preface + the 1607 *Dichiaratione* | The idiom persists as a conscious archaic register (church polyphony, species pedagogy → Fux 1725). **Right edge of the wheel**: past it, music leaves diatonic modality |

## 4. Parallel lanes (concurrent with the spine)

| Span | Style name | Lane | Notes |
|---|---|---|---|
| 1330–1420 | **Trecento polyphony** | Italian | Landini d. 1397; Squarcialupi Codex; runs beside Ars nova + subtilior |
| 1400–1453 | **English polyphony — *la contenance angloise*** | English | The Old Hall era (MS compiled c. 1415–21, repertory reaching back past 1400) through Dunstaple's death (1453); the phrase is contemporary (Martin le Franc, *Le Champion des Dames*, c. 1440–42, crediting Du Fay/Binchois's new sweetness to Dunstaple's example); imported the triadic third/sixth sonority the continent then absorbed |
| 1550–1620 | **Roman school** | Italian–Roman | Palestrina, Victoria (the Spanish masters largely in its orbit) |
| 1550–1610 | **Venetian school** | Italian–Venetian | Willaert → the Gabrielis; *cori spezzati* / polychoral |
| 1540–1623 | **English Tudor polyphony** | English | Taverner → Tallis → Byrd; recusant Latin polyphony |

**Deliberately excluded from the wheel:** *musica reservata* (attested c. 1550s but its meaning
is genuinely unresolved in the sources — unusable as a span label); genre names (madrigal,
motet, chanson — genres, not styles: the texture/genre axis is handed to us, the wheel is
style-period only); macro-period names ("Medieval," "Renaissance" — art-history borrowings too
coarse for the wheel's purpose, though fine as faint background bands).

## 5. Data shape suggested by the research

Each entry: `(startYear, endYear, label, laneTag, provenanceClass, stationRef?)` — where
`provenanceClass ∈ {contemporary, retrospective, modern}` (could drive a subtle visual cue),
and `stationRef` optionally names the ISS-094 station / ISS-093 triangle the label resolves to,
so the wheel stays display vocabulary over the dial machinery. Overlapping spans are legal and
expected; the reticle year highlights every span containing it.

## 6. Bibliography (the academic justification)

- **New Grove / Grove Music Online** — articles *Organum*, *Ars antiqua*, *Ars nova*,
  *Ars subtilior*, *Burgundian*, *Franco-Flemish*, *Sources, MS*.
- **D. Hiley**, *Western Plainchant: A Handbook* (Oxford, 1993).
- **R. Hoppin**, *Medieval Music* (Norton, 1978).
- **S. Fuller**, "The Myth of 'Saint Martial' Polyphony" (*Musica Disciplina*, 1979); *Aquitanian
  Polyphony of the Eleventh and Twelfth Centuries* (diss., Berkeley, 1969).
- **U. Günther**, "Das Ende der Ars nova" (*Die Musikforschung*, 1963) — coined *ars subtilior*.
- **G. Reese**, *Music in the Middle Ages* (1940); *Music in the Renaissance* (1954) — the
  generation scheme's English-language standard.
- **H. Besseler**, *Die Musik des Mittelalters und der Renaissance* (1931) — the generation
  scheme's origin.
- **R. G. Kiesewetter**, *Die Verdienste der Niederländer um die Tonkunst* (prize essay, 1826) —
  origin of the "Netherlandish schools" historiography.
- **D. Fallows**, *Dufay* (1982); **R. Strohm**, *The Rise of European Music 1380–1500* (1993) —
  the critique of "Burgundian school."
- **A. Atlas**, *Renaissance Music* (Norton, 1998); **R. Taruskin**, *Oxford History of Western
  Music*, vol. 1.
- **K. Jeppesen**, *The Style of Palestrina and the Dissonance* — "classical vocal polyphony."
- **C. Dahlhaus**, *Untersuchungen über die Entstehung der harmonischen Tonalität* (1968) — the
  Palestrina-is-not-early-tonality correction already pinned in ISS-094.
