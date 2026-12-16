# Traditional Rhythms

A library of fully defined, named rhythms compiled with the program, to select from.

A **traditional rhythm** is at least one measure long, carries the meter it is
written in, and stores an accent level on each attack outright. It has exactly one
realization: if two players both play it, their attacks fall in the same places.
That is what separates it from the two other kinds of thing the program holds — a
**rhythm cell**, which is a sequence of event lengths with no meter and no accents
and is shorter than a measure, and a **template**, which is a space of possible
rhythms rather than one rhythm.

The library ships with 17 entries.

## The four written as one bar of 2/4

Each of these is one complete measure in the notation its tradition uses. They are
often rebarred into half of a 4/4 bar in modern editions; that is a modern
convenience, not how they are transmitted.

- **Tresillo** — 3+3+2 over 8 sixteenths.
- **Habanera** — 3+1+2+2 over 8 sixteenths.
- **Cinquillo** — 2+1+2+1+2 over 8 sixteenths. Also the cinquillo cubano.
- **Alla Zoppa** — an eighth, an accented quarter, an eighth: 1+2+1 over 4 eighths.
  The accent falls off the beat, where the meter would give none. The name means
  limping, and that stress is the figure.

## Afro-Caribbean and Latin-derived

- **Double Tresillo** — 3+3+3+3+2+2 over 16 sixteenths, one bar of 4/4.
- **Son Clave 3-2** — the five clave strokes over two bars of 4/4 on an
  eighth-note lattice: 3+3+4+2+4.
- **Son Clave 2-3** — the same two bars in the other order: 2+4+3+3+4.
- **Rumba Clave 3-2** — 3+4+3+2+4 over the same two bars.
- **Rumba Clave 2-3** — 2+4+3+4+3.
- **6/8 Clave Son** — 2+2+3+2+3 over twelve eighths, two bars of 6/8. Also called
  the fume-fume.
- **Bembe Bell Timeline** — 2+2+1+2+2+2+1 over twelve eighths, one bar of 12/8.

The Bo Diddley beat is not a separate entry: it is the same five positions as
Son Clave 3-2, so pick that. The glossary entry "Bo Diddley Beat" explains the
relation between the two.

## Jazz and popular

- **Charleston** — beat 1 and the second beat's off-eighth: 3+5 over 8 eighths.
- **Reverse Charleston** — the first beat's off-eighth and beat 3.
- **Four-on-the-Floor Pattern** — a strike on each of four beats.
- **Two-Beat Pattern** — beats 1 and 3.
- **Backbeat Pattern** — accented strikes on beats 2 and 4. The accent is stored
  rather than computed: in 4/4 the meter accents beats 1 and 3, so nothing about
  the meter would produce this one.

## The one carrying its derivation

- **Bossa-Nova Timeline** — 3+3+4+3+3 over 16 sixteenths, one bar of 4/4, accented
  on the first and fourth attacks. Alone among the entries it carries the recipe
  that derives it, so it can be regenerated and edited at the recipe level in the
  Rhythm Generator panel. A recipe records how one fixed rhythm was derived; it
  does not make the entry a template.

## What is not here

The 27 rhythm cells — the six medieval rhythmic modes, the eighteen classical
metric feet, the Scotch Snap, the Gallop and the Reverse Gallop — are a separate
library and are not offered in this panel. Each is a sequence of event lengths and
nothing more: no meter, no bar count, no accents. A cell takes its accents from the
meter it is placed in and from where in the measure it falls, so the same cell reads
differently at a different position.
