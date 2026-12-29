# Idiom/Style

Chooses the second dimension of the counterpoint agent: the pitch **idiom**
the agent composes within, and the historical **style** that refines it. The
studio builds counterpoint agents, not finished counterpoint, so the idiom is
chosen here rather than read off a loaded composition.

The Idiom combo lists two base idioms. **Diatonic Modality** is the working
idiom — everything else on this page, and the whole studio behind it, serves
that choice. **12-Tone Row** is listed but not connected to the counterpoint
agent yet: choosing it offers the styles **Motivic** and **Serial** in the
Style combo. Serial is grayed — nothing exists behind that name anywhere in
the program. Motivic exists elsewhere in the program (the Motivic Row Studio
tab and the Composition Initialization window's idiom lane) but has not
reached this studio, so clicking it raises a message saying it is a stub and
selects nothing: the Configure Style bar stays grayed and no audit can deploy
the idiom. The style-period wheel shows the tone-row idiom's own two lanes:
Serial from 1923 (grayed, like its combo entry) and Motivic at 2026 — an
experimental methodology, so its year is the present — with the reticle
placed on it. Switching back to Diatonic Modality restores the modal lanes
and the year you left the reticle at.

The style-period wheel below the combo row is the picker's heart: a stack of
lanes, one per style, each spanning its historical dates. Scrub the years with
the thumb wheel at the right, the mouse wheel, or by dragging the lane
surface; the magenta reticle marks the current year, and concurrent styles
legitimately sit under it together. Styles that suit none of the textures on
the timeline stay visible but grayed, and are left out of the Style combo.

Choosing a style names it on the **Configure Style Refinement** bar below,
which opens once both an idiom and a style are chosen.

The style selected in the Style combo is the style an **Audit** deploys. The
combo lists only the styles present at the year under the reticle, so
scrubbing the wheel past the chosen style's period clears the choice; an
audit refuses to run until a style is chosen again — it never falls back
silently to an earlier or remembered pick.

The Style list holds styles and **style categories**. A category is marked ▸
and is not itself a style, only a name to find its styles by: a click on it opens
a second list beside it with them, and the style picked there is shown in the
Style box. Late Renaissance polyphony is a category holding four styles:
Palestrina, Byrd, Lassus and Gesualdo. Byrd is grey and cannot be picked, because
it has no values yet. An agent is saved under the name of its style, Palestrina,
Lassus or Gesualdo, and is composed with that style's values. Lassus's are
Palestrina's, except those already fitted, provisionally, to Lassus's music;
Gesualdo's are Lassus's, except those fitted, provisionally, to Gesualdo's music.

The **Style Library** button, under the wheel at the right, opens the Style
Library window on the style shown in the Style box. That window lists the
styles the program has values for and shows every value of a style; a value
changed there is the style's value from then on. If the window is already open
but out of sight (its minus button parks it in the lane at the right of the
piano roll), the button brings it back on screen. See the Style Library help
page (the "?" at the top left of that window).

## The schools and composers on the style wheel

The wheel carries twenty names, c. 750–1750. A year usually sits under several
names at once — overlapping spans are historical fact, not an error. Some names
were used in their own time (organum, ars nova, stile antico), some are later
retrospection (ars antiqua), and some are modern scholars' constructions
(Aquitanian polyphony, Burgundian); the entries below say which.

Honesty about the current build: the medieval-through-Palestrina names now
carry **loadable settings presets** — choosing one seeds the Configure Style
Refinement drawer with its researched dissonance method, interval table and slider baseline, and
those settings deploy. Four interval tables exist (Renaissance, medieval,
Enchiriadis, Franconian), and the two florid styles carry their own density
profiles. Every preset number is a draft awaiting your correction. What a
penalty bag cannot express — the fauxbourdon transform,
mensural rhythm and isorhythm, the imitation planner, cadence-form vocabulary,
polychoral structure — remains planned, and each entry below states its own
status plainly. English Tudor, Venetian and Stile antico have researched
profiles in `Design, etc/DIATONIC_MODALITY_STYLE_SETTINGS.md` but are not yet
seeded (outside the ordered medieval-to-Palestrina range).

### Plainchant (750–900, practice continuing throughout)

The Frankish–Roman chant repertory standardized under the Carolingians —
monophony, and the cantus-firmus source for everything to its right on the
wheel. The papal attribution behind the name "Gregorian" is legendary.

- **In the program:** the agent always adds voices, so this label stays grayed for every texture. It is context, not a polyphonic setting.
- **Sources:** Hiley, Western Plainchant (1993).

### Drone (contended) (750–900)

The chant sung over one low note, the final of its mode.

**What is contended:** that this was sung before organum. The opinion is widely
held, but no Western source from before the ninth century shows it, and the name
in the program says so. **What is documented:** the Scolica enchiriadis, late in
the ninth century, describes organum and, beside it, a melody accompanied by a
drone on the final of its mode (so Taruskin reads it). The earliest treatises
call singing in parts familiar and do not say how old it is. The Byzantine drone,
the ison, is first documented centuries later.

- **In the program:** the drone is sung an octave below the final, and there is no other added voice. With the texture "C.F. with drone" it sounds from beginning to end; with "C.F. with intermittent drone" it stops and begins again. The Style Library's value Sounding, under Drone profile, says how it is sung: one long note, a long note for each breath of the chant, or a note with every note of the chant. In a generated chant the last note before a breath is lengthened where it is too short to be heard as a close. The writing technique and the Soggetto source are not used in this style. Not written yet: a drone that moves from one degree of the mode to another.
- **Sources:** Taruskin, Oxford History of Western Music, vol. 1 (2005), chapter 5; Fuller, "Early Polyphony" (New Oxford History of Music II, 1990); Conomos, "Experimental Polyphony" (Early Music History 2, 1982).

### Early organum (890–1080)

The first written polyphony: a vox organalis added below the chant at the
fourth, fifth, or octave — strictly parallel, or oblique (the added voice
holding while the chant moves) to avoid the tritone, converging on a unison at
the phrase end (the occursus). Exactly three sanctioned simultaneities besides
the unison; thirds and sixths are not yet consonances.

- **In the program — live:** strict parallel organum, by the rules of Musica enchiriadis: the added voice sings a perfect fifth below every note of the chant. With more than one added voice, the added voice and the chant are doubled at the octave, as when men and boys sing together: with one voice below the chant and two above it, the voices are a fifth, a fourth and a fifth apart, from the lowest up. The Style Library's value Interval, under Organum profile, sets the fourth instead, which cannot be kept throughout: there the added voice stays on C or G where no perfect fourth is to be had, and meets the chant in unison at every breath, and a passage that stays mostly on E or B is sung without organum. The value Alternation, in the same place, gives organum in every other phrase or in the soloists' verses only: the piece then begins and ends with the chant alone. The window Drone and Early Organum, in the Asset Creation menu, sets the alternation and the interval of each added voice for one piece. A generated chant is in Pseudo-metric, and in it the last note before a breath is lengthened where it is too short to be heard as a close. The writing technique and the Soggetto source are not used in this style. Not written yet: the freer organum of Guido, of the treatise Ad organum faciendum and of the Winchester Troper.
- **Sources:** Musica enchiriadis (c. 850–900), ed. and trans. Rob C. Wegman; Musica enchiriadis and Scolica enchiriadis (trans. Erickson 1995); Guido of Arezzo, Micrologus (c. 1026, trans. Babb 1978).

### Aquitanian polyphony (1080–1160)

Florid organum of the twelfth-century Aquitanian sources: a melismatic upper
voice spun freely over held tenor notes, unmeasured. Scholarship now prefers
"Aquitanian" over the older "St. Martial school" — Fuller showed that label
named a library's collection, not a school.

- **In the program — live:** selecting this style switches realization to the florid species (several notes over each held cantus-firmus note) and to the medieval interval table, in which the fourth is a perfect consonance. Its preset seeds the medieval slider baseline, and its florid density profile is now the style's own data (the values the global draft was written from).
- **Sources:** Fuller, "The Myth of 'Saint Martial' Polyphony" (Musica Disciplina 33, 1979).

### Notre Dame polyphony (1160–1250)

The Parisian repertory of Léonin and Pérotin: organum purum (florid voice over
held tenor), discant (note-groups against a moving tenor, measured by the six
rhythmic modes), and three- and four-voice organa. Our chief near-contemporary
witness is the treatise known as Anonymous IV.

- **In the program — live:** same florid realization and medieval interval table as Aquitanian polyphony, and the two now differ: Notre Dame's preset carries a denser florid profile (organum purum's busier surface) and frees the parallel perfects its upper-voice repertory moves in. The deeper differentiators — the rhythmic modes in discant sections, and the three- and four-voice organum texture — remain planned.
- **Sources:** Anonymous IV (c. 1275, trans. Yudkin 1985); Wright, Music and Ceremony at Notre Dame of Paris (1989).

### Ars antiqua (1250–1320)

The Franconian and Petronian motet era. Franco of Cologne's treatise fixes, for
the first time, an unambiguous duration in the note shape itself, and grades
the intervals: unison and octave perfect; fifth and fourth intermediate; thirds
imperfect; the sixths still discords. The name is the next generation's
retrospection ("the ancients").

- **In the program — preset live:** the Franconian interval table now exists (sixths dissonant, thirds imperfect, fourth a concord) and the preset seeds it with a busier-surface baseline over two upper voices. Mensural rhythm is still planned at generator scale — until then this is a note-against-note approximation.
- **Sources:** Franco of Cologne, Ars cantus mensurabilis (c. 1280, in Strunk, Source Readings); Apel, The Notation of Polyphonic Music (1961).

### Ars nova (1315–1377)

The French fourteenth century — Vitry's circle and Machaut. Its own name, from
the treatise tradition. Tempus and prolation make duple and triple division
equal citizens; isorhythm builds large forms from a repeating rhythm pattern
(talea) laid against a repeating pitch series (color) of a different length;
the double-leading-tone cadence and directed ficta sharpen closure.

- **In the program — preset live:** its preset reads the fourth as dissonant against the lowest voice and consonant above (the classification the program's pair-role model already implements) and loosens the suspension rows — syncopated dissonance entering the language. The mensural apparatus and isorhythm remain planned; the talea/color pair fits this program's tree as a rhythm assignment near the root.
- **Sources:** Vitry (attrib.), Ars nova (c. 1320); Bent, "Musica Recta and Musica Ficta" (Musica Disciplina 26, 1972); Apel (1961).

### Ars subtilior (1377–1420)

The late-century mannerist refinement — nested proportions, simultaneous
conflicting mensurations. The name is modern, coined by Ursula Günther in 1963.

- **In the program — deliberate skip:** the project's standing decision is to build nothing here; the practice is a dead end that was superseded, not absorbed. The name stays on the wheel as context.
- **Sources:** Günther, "Das Ende der Ars Nova" (Die Musikforschung 16, 1963).

### Trecento polyphony (1330–1420)

The Italian fourteenth century — Landini above all: a florid cantus over a
slower tenor, chains of parallel imperfect consonances, and the under-third
cadence (the seventh degree stepping down to the sixth before reaching the
final — the figure modern writers name after Landini).

- **In the program — preset live:** its preset frees the parallel-imperfect chains (that limit rule is wired now) over the medieval table. The under-third cadence still needs a license of its own, and whether this style should also realize florid (like the organum styles) is an open question for you; it stays note-against-note meanwhile.
- **Sources:** Taruskin, Oxford History of Western Music, vol. 1 (2005).

### Contenance angloise (1400–1453)

The English sound the continent absorbed in the early fifteenth century —
thirds and sixths as full consonances, dissonance made scarce. The phrase is
contemporary: Martin le Franc, crediting Du Fay's and Binchois's new sweetness
to Dunstaple's example. This is the largest single shift the consonance
boundary ever made: the working set becomes unison–third–fifth–sixth–octave,
and the fourth is demoted toward dissonant-in-context.

- **In the program — preset live:** its preset is the dissonance-scarcity bag — the strictest unlicensed-dissonance value on the wheel, every device license narrowed, six-three chains freed — with the chant flanked above and below. At this program's three-class resolution the panconsonant table coincides with the Renaissance classification; the fauxbourdon-family transform (a slider bag cannot produce a chain of parallel six-three sonorities) remains planned.
- **Sources:** Martin le Franc, Le Champion des Dames (c. 1440–42); Besseler, Bourdon und Fauxbourdon (1950); Strohm, The Rise of European Music (1993).

### Burgundian — the Du Fay generation (1420–1470)

Du Fay and Binchois: fauxbourdon (chant on top, a written lower sixth, a sung
middle fourth), the cyclic cantus-firmus mass, and the cadential 4–3
suspension becoming the cadence's motor alongside the octave-leap and
under-third forms. The label "Burgundian" is contested — Fallows and Strohm
showed the leading figures were not Burgundian court employees — but it stays
on the wheel for familiarity.

- **In the program — preset live:** its preset centers the suspension grammar — the 4-3 the freest row, as the cadence's motor. The fauxbourdon transform, the cadence-form vocabulary and cadential ficta are planned.
- **Sources:** Fallows, Dufay (1982); Strohm (1993); Besseler (1950).

### Franco-Flemish polyphony (umbrella, 1450–1560)

The family name over the three generation spans below it. This label carries
no settings of its own: selecting it resolves to the generation under the
reticle year — Ockeghem through 1484, Josquin through 1519, Gombert–Willaert
from 1520 (a provisional reading, yours to correct).

### Ockeghem (1450–1485)

Long overlapping lines that hide their seams: interior cadences elided, phrase
ends staggered so the texture never breathes in all voices at once, the
contratenor sinking into a true bass register, imitation present but sparse,
canonic artifice reserved for special works.

- **In the program — preset live:** its preset loosens resolution immediacy and softens the stepwise preference toward the long unarched line. Its signature still needs machinery we do not have: a cadence-evasion parameter, register control for the low bass, and a light degree of imitation.
- **Sources:** Reese, Music in the Renaissance (1959); Strohm (1993).

### Josquin (1480–1521)

Pervasive imitation crystallizes: the point of imitation becomes the default
structural unit, voices enter in pairs, cadences align with the text's
syntax.

- **In the program — preset live:** its preset is near the strict baseline with the suspension rows freed further. The style itself is gated on an imitation planner — the largest single absence this whole page meets; the program composes voices against fixed voices but cannot yet plan imitative entries.
- **Sources:** Sherr (ed.), The Josquin Companion (2000); Reese (1959).

### Gombert–Willaert (1520–1560)

The generation before Palestrina: continuous, non-cadencing imitative
polyphony in five and six voices, few simultaneous rests, suspension chains —
the texture Palestrina inherits and regularizes with stricter dissonance
treatment.

- **In the program — preset live:** essentially the strict Renaissance baseline with the suspensions freest and the fullest texture on the wheel (four free voices around the cantus). Like Josquin, gated on imitation machinery to be itself; cadence evasion has no parameter yet.
- **Sources:** Reese (1959); Jeppesen, The Style of Palestrina and the Dissonance (1946), for the practice it precedes.

### Late Renaissance polyphony (1550–1600)

The era of Palestrina, Lassus and Byrd, three masters of three schools: Palestrina
of the Roman school, Byrd of the English, Lassus of the Franco-Flemish. This entry
holds the three as styles; it is an era, not a school. Jeppesen's name for the
repertory is "classical vocal polyphony"; the program says "Late Renaissance",
because "Classical" also names the later era of Haydn and Mozart.

- **In the program — baseline live:** this entry is a name to find its styles by and has no settings of its own. Palestrina has the settings fitted to Palestrina's music, the same settings as the Roman school entry. Lassus has settings of its own: Palestrina's, except those already fitted, provisionally, to Lassus's music. Beside Palestrina, Lassus repeats a note more often, also on the weak crotchets, moves less by step, leaps more in the lowest voice, writes fewer dissonances, has more complete triads and more major ones, crosses the voices less, moves the harmony more by falling fifths, keeps all the voices sounding longer, ornaments the suspension at a cadence more often, and often repeats a closing passage. Byrd has no settings yet. A three-point control that mixes the three masters is designed and waits until Byrd's and Lassus's settings exist.
- **Sources:** Jeppesen (1946); Jeppesen, Counterpoint (1939).

### Roman school (1550–1620)

Palestrina and the Roman orbit (Victoria among the Spaniards in it): the
strict-baseline reading of sixteenth-century dissonance treatment — stepwise
dissonance on weak positions, suspensions prepared at consonance and resolved
down by step, the codified cambiata, the fourth dissonant against the bass.

- **In the program — preset live:** its preset is exactly the strict Renaissance baseline (the Jeppesen reading), and it is the same data object as the triangle's Palestrina corner default — one source of truth, two access points, enforced in the code.
- **Sources:** Jeppesen (1946); Zarlino, Le istitutioni harmoniche (1558, part III trans. Marco and Palisca 1968).

### English Tudor polyphony (1540–1623)

Taverner to Tallis to Byrd. Within the shared continental grammar, the
audible English signatures: the cross-relation tolerated and even relished,
and the "English cadence" — the raised and natural forms of the seventh
degree sounding in close conflict at the close.

- **In the program:** researched profile drafted, not yet seeded — outside the current medieval-to-Palestrina integration. The English cadence needs a false-relation license of its own — the existing mi-contra-fa rule can only punish the figure, not license it as a named device.
- **Sources:** Kerman, The Masses and Motets of William Byrd (1981); Morley, A Plain and Easy Introduction to Practical Music (1597).

### Venetian school (1550–1610)

Willaert to the Gabrielis at San Marco: cori spezzati — divided choirs in
antiphonal exchange — and a homophonic, declamatory manner beside the
imitative one.

- **In the program:** researched profile drafted, not yet seeded — outside the current medieval-to-Palestrina integration; for single-choir motets the Gombert–Willaert preset is the honest stand-in (Willaert is that generation). The polychoral signature is structurally out of reach — it exceeds the five-voice ceiling and the single-cantus-firmus shape — and is recorded as a known gap, not approximated.
- **Sources:** Carver, Cori spezzati (1988).

### Stile antico (1600–1750)

The old style carried forward consciously after 1600 — the prima pratica of
the Artusi–Monteverdi controversy, kept alive in church polyphony and
codified for teaching by Fux, whose species counterpoint is this program's
own default judgment.

- **In the program — fully available by hand:** choose the species-table judgment and set the constraint sliders to their strictest; the drafted preset does exactly this but is not yet seeded (outside the current medieval-to-Palestrina integration). The one style on the wheel whose historically honest machinery already exists in full.
- **Sources:** Fux, Gradus ad Parnassum (1725, species portion trans. Mann as The Study of Counterpoint); Monteverdi, "Dichiaratione" (1607); Artusi (1600).

## Sources

Primary (period treatises and documents):

- Boethius, De institutione musica (c. 500–524). Trans. Calvin M. Bower as Fundamentals of Music (Yale, 1989). The consonance-ratio doctrine behind the earliest interval grading.
- Musica enchiriadis and Scolica enchiriadis (anonymous, c. 850–900). Trans. Raymond Erickson (Yale, 1995). Parallel and oblique organum.
- Guido of Arezzo, Micrologus (c. 1026). Trans. Warren Babb in Hucbald, Guido, and John on Music (Yale, 1978). Free organum and the occursus.
- Anonymous IV (c. 1275). Trans. Jeremy Yudkin, The Music Treatise of Anonymous IV (1985). Léonin, Pérotin, and the Notre Dame practice.
- Franco of Cologne, Ars cantus mensurabilis (c. 1280). In Strunk, Source Readings in Music History (rev. Treitler, 1998). Mensural notation and the interval grading with dissonant sixths.
- Philippe de Vitry (attributed), Ars nova (c. 1320). Tempus and prolation.
- Martin le Franc, Le Champion des Dames (c. 1440–42). The contenance angloise passage.
- Johannes Tinctoris, Liber de arte contrapuncti (1477). Trans. Albert Seay, The Art of Counterpoint (1961). Fifteenth-century dissonance regulation.
- Gioseffo Zarlino, Le istitutioni harmoniche (1558). Part III trans. Marco and Palisca, The Art of Counterpoint (1968). The sixteenth-century synthesis.
- Thomas Morley, A Plain and Easy Introduction to Practical Music (1597). English practice, including cadence figures.
- Giovanni Maria Artusi, L'Artusi, overo Delle imperfettioni della moderna musica (1600), and Claudio Monteverdi's "Dichiaratione" (1607) — the prima/seconda pratica distinction that names the stile antico.
- Johann Joseph Fux, Gradus ad Parnassum (1725). Species portion trans. Alfred Mann, The Study of Counterpoint (1943). The codification this program's Renaissance interval table implements.

Modern scholarship:

- Knud Jeppesen, The Style of Palestrina and the Dissonance (2nd ed., 1946), and Counterpoint: The Polyphonic Vocal Style of the Sixteenth Century (trans. Haydon, 1939). The primary source for the strict-baseline settings.
- David Hiley, Western Plainchant: A Handbook (1993).
- Sarah Fuller, "The Myth of 'Saint Martial' Polyphony," Musica Disciplina 33 (1979).
- Craig Wright, Music and Ceremony at Notre Dame of Paris, 500–1550 (1989).
- Willi Apel, The Notation of Polyphonic Music, 900–1600 (5th ed., 1961).
- Ursula Günther, "Das Ende der Ars Nova," Die Musikforschung 16 (1963).
- David Fallows, Dufay (1982).
- Reinhard Strohm, The Rise of European Music, 1380–1500 (1993).
- Heinrich Besseler, Bourdon und Fauxbourdon (1950).
- Gustave Reese, Music in the Renaissance (rev. ed., 1959).
- Richard Sherr, ed., The Josquin Companion (2000).
- Joseph Kerman, The Masses and Motets of William Byrd (1981).
- Anthony F. Carver, Cori spezzati: The Development of Sacred Polychoral Music to the Time of Schütz (1988).
- Margaret Bent, "Musica Recta and Musica Ficta," Musica Disciplina 26 (1972).
- Carl Dahlhaus, Studies on the Origin of Harmonic Tonality (trans. Gjerdingen, 1990). The argument that this repertory's closure is modal-contrapuntal, not early tonality.
- Richard Taruskin, The Oxford History of Western Music, vol. 1 (2005).
