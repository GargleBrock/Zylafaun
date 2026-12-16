# Historical Polyphony: Source-Audited Rules and Generative Guidelines

> Stored 2026-08-03 (ruling C13): the user's research delivery for the C11
> standing program. The companion audit report
> (`HISTORICAL_POLYPHONY_RULES_AUDIT_REPORT_V1.md`) verifies its citations and
> lists corrections; read the two together — the audit's §7 edit list has NOT
> been folded into this text.

## Status and purpose

This is a first source-audited rule corpus for the requested sequence of styles. It is designed for later formalization in a compositional system, not as a conventional history survey.

A crucial distinction is maintained throughout:

- **T — Treatise rule:** explicitly stated or directly demonstrated in a contemporary or near-contemporary theoretical source.
- **R — Repertorial regularity:** a recurrent procedure identified through analysis of surviving music.
- **P — Pedagogical abstraction:** a later simplification, especially species-counterpoint and "Palestrina-style" teaching.
- **G — Generative heuristic:** an implementation rule inferred from T and R evidence. It is not represented as something a historical musician necessarily verbalized.

Each rule should also carry:

- `Scope`: genre, date range, region, number of voices, and source family.
- `Strength`: required, strongly preferred, ordinary, optional, rare, or disputed.
- `Confidence`: high, medium, or provisional.
- `SourceProfile`: the treatise, manuscript family, composer, or repertory sample from which the rule is drawn.

The principal historical warning is that the requested labels are heterogeneous. Early organum names a family of procedures; Ars antiqua and Ars nova partly name notational and intellectual systems; *contenance angloise* is a reception category; Ockeghem and Josquin name individual and internally varied practices; "Roman school" is an institutional-regional category. The implementation should therefore use a router and several specialized engines rather than a single counterpoint engine with different probability weights.

---

# I. Shared architecture

## 1. Three-level rule structure

### Level A: Representation and voice roles

This level determines what a note means in the selected historical system.

Examples:

- Whether duration is unmeasured, modally contextual, Franconian, or mensural.
- Whether the tenor is a chant, a rhythmicized chant segment, a cantus firmus, or an equal contrapuntal voice.
- Whether an unwritten voice is inferred through faburden or fauxbourdon.
- Whether coloration or mensuration changes the performed value of a written sign.

These are normally hard constraints. A Notre-Dame discant passage cannot be generated correctly if its rhythmic values are first interpreted through modern meter, and an Ars-nova motet cannot be generated correctly if talea and mensuration are added after surface notes have been composed.

### Level B: Local contrapuntal syntax

This level evaluates intervals, melodic motion, rhythmic placement, preparation, continuation, and cadential direction.

Examples:

- Boundary-tone behavior in *Musica enchiriadis* organum.
- Consonant successions in *Quilibet affectans* counterpoint.
- Tinctoris's distinction between simple and diminished counterpoint.
- Preparation and resolution of dissonance in sixteenth-century practice.

### Level C: Form-building procedure

This level determines how sections are made and related.

Examples:

- Switching among organum purum, copula, and discant.
- Constructing a clausula from a chant segment.
- Coordinating a talea and color.
- Organizing a ballata by ripresa–piedi–volta recurrence.
- Building a mass cycle around a cantus firmus.
- Generating points of imitation from successive text phrases.
- Articulating a Willaert madrigal through changes of contrapuntal technique even when cadences are scarce.

Contemporary treatises are less complete at this level. These procedures must often be tagged R or G.

## 2. General data model

A rule record should minimally contain:

```text
RuleId
StyleProfile
DateRange
Genre
VoiceCount
NotationSystem
VoiceRoles
EvidenceClass: T | R | P | G
Strength
Condition
RequiredAction | PreferredAction | Penalty
Exceptions
Source
SourceLocation
Confidence
```

A single musical event may be evaluated by several historical layers. For example, a dissonant minim in a Willaert motet may be legal under a general sixteenth-century diminution rule, preferred because it participates in a suspension chain, and additionally selected because it intensifies a particular contrapuntal section.

---

# II. Style profiles

# 1. Early organum

## Scope

Use separate profiles for:

1. *Musica enchiriadis* / *Scolica enchiriadis* practice.
2. Guido of Arezzo and related eleventh-century theory.
3. The *Ad organum faciendum* and Montpellier-organum treatise traditions.
4. Repertorial organum such as the Winchester Troper.

These sources are related but not interchangeable. A generator that averages them will produce no historically identifiable practice.

## A. *Musica enchiriadis* profile

### Hard or near-hard rules

1. **The pre-existing chant is the vox principalis.** The added line is the vox organalis. `[T: required]`
2. **Generate primarily note against note.** Rhythmic differentiation is not the defining compositional variable. `[T]`
3. **Treat unison, fourth, fifth, octave, and compounds according to the source's consonance system.** Do not import the later Renaissance classification of thirds and sixths. `[T]`
4. **When using organum at the fourth, detect the one scale position at which the nominal fourth becomes a tritone.** Literal parallelism must stop before that point. `[T]`
5. **Apply a boundary tone to the vox organalis when continued parallel motion would produce the defective fourth.** The organal voice remains stationary while the chant moves until safe parallel motion can resume. `[T/G]`
6. **Use occursus-like convergence at openings, endings, and selected articulations.** The voices may meet at the unison rather than remaining in constant parallel fourths. `[T]`
7. **Permit parallel perfect consonances.** Their systematic exclusion is a later contrapuntal norm and would falsify this profile. `[T]`

### Weighted guidance

1. Prefer the organal voice below the chant in the basic fourth-organum profile. `[T: source-specific]`
2. Use oblique motion principally as a consequence of boundary-tone behavior, not as random melodic independence. `[T/G]`
3. Slow, deliberate delivery is historically associated with the sweetness of organum in the *Enchiriadis* tradition; performance duration may therefore be expanded relative to chant-only delivery. `[T: performance guidance]`
4. Keep the phrase contour subordinate to the chant. The added voice should not behave like an independent Renaissance melody. `[G]`

### Do not encode

- A universal rule that every early organum proceeds only in parallel fourths.
- A universal prohibition of voice crossing.
- Modern chord roots or harmonic-function labels.
- A global ban on consecutive fifths or octaves.

## B. Guido / eleventh-century free-organum profile

This profile should increase contrary and oblique motion, permit a wider range of interval successions, and strengthen directed convergence at phrase endings. Because the theoretical and repertorial witnesses do not form one uniform grammar, rules must be attached to a specific source profile rather than labeled merely "free organum."

Recommended implementation:

1. Start and end on a perfect consonance selected by the source profile. `[T/R]`
2. Use contrary and oblique motion more freely than in the basic *Enchiriadis* parallel-fourth procedure. `[T/R]`
3. Treat phrase-end approach formulas as stored two-voice cells. `[G]`
4. Allow the organal voice to cross or change registral relation only when the selected treatise or repertory profile permits it. `[T/R]`

## C. *Ad organum faciendum* / Montpellier profile

The pedagogical summaries of these traditions show a more varied interval vocabulary and specific opening and closing patterns.

1. Select an opening interval from the profile-specific allowed set: unison or octave in one procedure, with fourth or fifth available in another. `[T]`
2. Use fourths and fifths as principal intermediate consonances, but permit profile-specific thirds and sixths where attested. `[T]`
3. Store endings as interval successions rather than as abstract "cadences"; examples include 4–1, 4–5, 5–8, and 6–8 patterns in source summaries. `[T/G]`
4. Distinguish a syllable-bearing structural note from an internal organal melisma. `[T/R]`
5. Apply any reported phrase-length restriction only to the specific treatise profile; do not universalize it to the whole eleventh or twelfth century. `[T]`

## D. Winchester repertory profile

The Winchester evidence should be modeled as repertorial practice constrained but not exhausted by treatise rules.

1. The chant remains structurally prior. `[R]`
2. The organal contour is conditioned by the chant, commonly using parallel, oblique, and converging motion. `[R]`
3. Treat theoretical rules as reconstruction constraints, not proof that every actual organal gesture was mechanically derived from them. `[R]`
4. Permit multiple valid organal responses to similar chant gestures. `[R/G]`

**Confidence:** high for the distinction among source profiles; medium for any unified "early-organum grammar."

---

# 2. Aquitanian polyphony

## Scope

Aquitanian polyphony comprises several manuscript and repertory families. It includes florid organum, more coordinated discant-like writing, and polyphonic *versus*. "Saint-Martial style" should not be treated as one centrally codified school.

## Hard structural rules

1. **Assign the lower voice a structural role.** In florid organum it sustains or prolongs pitches while the upper voice unfolds a longer span. `[R: strong]`
2. **Make each lower-voice pitch a local structural domain.** The upper-voice span over that pitch has an opening, continuation, and directed exit to the next lower pitch. `[G from R]`
3. **Do not impose a complete Notre-Dame rhythmic-mode interpretation on the repertory.** Pitch may be more securely transmitted than exact duration. `[R: required caution]`
4. **Separate florid and discant-like modules.** The relative activity of the voices is a first-order stylistic parameter. `[R]`

## Local contrapuntal guidance

1. Prefer stable consonance at the beginning and end of an upper-voice span over a tenor pitch. `[R/G]`
2. Permit internal passing or ornamental clashes when melodic continuity and the uncertain rhythmic surface make them plausible. Do not classify them with fully developed sixteenth-century dissonance categories. `[R/G]`
3. Shape the upper voice as a coherent melody with directed contour, local climax, and return; avoid merely enumerating consonant pitches over a drone. `[R/G]`
4. Increase stepwise motion within melismas while allowing controlled leaps at structural turns. `[R/G]`
5. Treat the change of the lower structural pitch as a higher-weight event than most internal upper notes. `[G]`

## Form and genre

1. In *versus*, coordinate musical sections with the repeated or strophic poetic design where the source warrants it. `[R]`
2. Permit cauda-like melismatic extensions and voice-exchange procedures in appropriate subprofiles. `[R]`
3. Do not assume that every Aquitanian item is chant-derived in exactly the same way as liturgical organum. `[R]`

## Implementation model

A useful generator is nested:

```text
LowerStructuralPitchSequence
    -> UpperSpanGrammar for each pitch
    -> SpanBoundaryConsonance
    -> InternalMelodicElaboration
    -> Optional DiscantCompression
```

**Confidence:** medium-high for the florid/discant distinction; medium for detailed rhythmic rules; manuscript-specific evidence is essential.

---

# 3. Notre-Dame polyphony

## Scope

The Notre-Dame module requires separate engines for organum purum, discant/clausula, copula, conductus, and multi-voice organa. The transmitted repertory was revised and recomposed; the Magnus liber should not be imagined as a single fixed authorial text.

## A. Texture router

1. **Select texture by chant segment and compositional function.** `[R: required]`
2. **Permit alternate versions of the same passage in different textures.** A sustained-tone passage in one source can correspond to discant in another. `[R]`
3. **Do not generate an entire organum using one global texture.** `[G: strong]`

## B. Organum purum

1. Place the chant tenor in very long, structurally governing durations. `[R]`
2. Generate the duplum as extended melodic spans over individual tenor notes. `[R]`
3. Treat coordination points—tenor changes, phrase beginnings, and phrase endings—as more constrained than the interior of the span. `[R/G]`
4. Permit substantial surface freedom and do not force all duplum rhythm into the six rhythmic modes. The rhythm of organum purum remains a major interpretive problem. `[R: required caution]`
5. Maintain melodic direction in the duplum through contour, registral return, and local motivic recurrence. `[R/G]`

## C. Discant and clausula

1. Rhythmicize the tenor. `[R/T]`
2. Place all active voices within a measured/modal rhythmic organization. `[T/R]`
3. Construct the tenor from a chant segment, often repeated or patterned. `[R]`
4. Generate upper voices against the full tenor rhythmic cycle rather than against isolated verticalities. `[G]`
5. Weight consonance most strongly at structurally accented positions in the modal pattern. `[T/R/G]`
6. Permit dissonance at less stable positions when produced by controlled melodic motion. `[R/G]`
7. End the clausula with directed convergence to a locally stable perfect sonority. `[R]`
8. Allow clausulae to exist as detachable or substitute modules and, where historically appropriate, as bases for texted motets. `[R]`

## D. Copula

Because medieval descriptions and modern interpretations of copula are not entirely uniform, use a profile rather than a hard universal definition.

1. Maintain a sustained or slowly moving tenor relative to a rhythmically patterned upper voice. `[T/R]`
2. Use repeated or grouped upper-voice rhythmic figures to produce coherence. `[R/G]`
3. Position the texture between the freedom of organum purum and the coordinated movement of discant. `[G]`

## E. Conductus

1. Use a newly composed tenor rather than a chant-derived tenor in the ordinary conductus profile. `[R]`
2. Coordinate text declamation more closely among voices than in the motet. `[R]`
3. Distinguish syllabic cum littera sections from melismatic sine littera/cauda sections. `[R]`
4. Build caudae as separate high-complexity rhythmic and contrapuntal modules. `[R/G]`

**Confidence:** high for the need for separate textures; medium for exact organum-purum rhythm and copula realization.

---

# 4. Ars antiqua

## Scope

Treat Ars antiqua as a notational and repertorial umbrella, not a single style. At minimum route among late organum/clausula, conductus, early motet, Franconian motet, and Petronian motet.

## A. Notation and rhythm

1. In modal-notation profiles, derive duration partly from ligature context and rhythmic mode. `[T]`
2. In Franconian profiles, permit note shapes to convey durational value with greater independence from modal context. `[T]`
3. Maintain ternary perfection where required by the selected notational system; do not translate the repertory directly into modern accentual meter before contrapuntal generation. `[T/G]`

## B. Motet construction

1. Select or construct the tenor first as the principal structural carrier. `[R: strong]`
2. Derive the tenor from a pre-existing segment in the principal sacred profile; allow secular or other borrowed tenors only in appropriate subprofiles. `[R]`
3. Assign a rhythmic pattern to the tenor before writing upper voices. `[R/G]`
4. Give motetus and triplum distinct rhythmic-density and registral profiles. `[R]`
5. Permit simultaneous different texts and languages where the genre profile warrants it. `[R]`
6. Coordinate major cadences and sectional endings even when the upper texts remain independent. `[R/G]`
7. In Petronian profiles, create explicit rhythmic stratification: very slow tenor, intermediate motetus, highly subdivided triplum. `[R]`
8. Allow hocket, refrain citation, and repeated modules as profile-specific formal devices rather than universal features. `[R]`

## C. Counterpoint

1. Evaluate consonance relative to rhythmic position and voice hierarchy. `[T/R]`
2. Give perfect consonances high structural weight at openings, important modal accents, and closures. `[T/R]`
3. Permit imperfect consonances as active connective sonorities. `[T/R]`
4. Admit dissonance through controlled melodic movement and less stable rhythmic placement; do not yet apply a complete Zarlino/Palestrina dissonance taxonomy. `[R/G]`
5. Avoid a modern chord-by-chord root progression model. `[G: required caution]`

## D. Conductus and other genres

Conductus should remain a separate engine: coordinated text, newly composed tenor, and distinct cauda procedures. Do not derive it from the motet by merely deleting one text.

**Confidence:** high for notational and voice-role distinctions; medium for generalized counterpoint across the entire century.

---

# 5. Ars nova

## Scope

Ars nova is partly a system of mensural representation and partly a set of French fourteenth-century practices. Separate motet, Mass movement, and formes-fixes song profiles. Isorhythm is important but is not the defining procedure of every Ars-nova composition.

## A. Mensural engine

1. Build a hierarchy of modus, tempus, and prolatio—or the appropriate simplified subset—before generating surface rhythm. `[T: required]`
2. Permit both binary and ternary divisions according to mensuration. `[T]`
3. Interpret imperfection, alteration, dots, coloration, and proportion contextually. `[T]`
4. Permit syncopation to displace a note across its expected mensural location while preserving the underlying mensural calculation. `[T]`
5. Do not equate mensuration sign with a modern time signature. `[G: required caution]`

## B. Isorhythmic motet

1. Define a tenor pitch sequence and a tenor duration sequence as separately manipulable structures. `[R/G]`
2. Permit their lengths to differ, creating changing alignments across repetitions. `[R/G]`
3. Apply talea-like rhythmic recurrence to the tenor and, in suitable works, to additional voices. `[R]`
4. Permit color repetition, truncation, extension, or proportional restatement according to the selected composer/work-family profile. `[R]`
5. Use diminution or mensural change across large sections only in later or specifically attested profiles. `[R]`
6. Treat upper voices as structurally consequential; do not assume that all form resides in the tenor. Modern scholarship has shown that an exclusively tenor-centered description is insufficient. `[R]`

## C. Counterpoint and cadence

1. Use imperfect consonances more continuously than in early organum. `[T/R]`
2. Preserve directed contrary motion into cadential unison or octave. `[T/R]`
3. Represent cadential semitone inflection through a musica-ficta layer rather than by forcing every pitch into a fixed modern scale. `[T/R/G]`
4. Permit syncopated dissonance and cross-rhythm when mensurally justified. `[T/R]`
5. Keep tenor, contratenor, and upper-voice functions distinct in the motet profile. `[R]`

## D. Formes fixes

1. Generate the poetic-musical repetition scheme before surface counterpoint. `[R/G]`
2. Maintain separate rondeau, virelai, and ballade form graphs. `[R]`
3. Associate refrain recurrence with literal or controlled musical repetition. `[R]`
4. Use a separate Machaut song profile: upper-voice lyricism, supporting lower voices, and form-specific cadential placement should not be replaced by isorhythmic-motet procedures. `[R]`

**Confidence:** high for mensural infrastructure; high for the need for genre separation; medium for generalized "Ars-nova harmony."

---

# 6. Trecento polyphony

## Scope

The Trecento engine should route among madrigal, caccia, ballata, sacred song, and later hybrid/French-influenced profiles. Italian notation and genre form are first-order constraints.

## A. Shared tendencies

1. Give the upper voice melodic primacy in the principal secular profiles. `[R: strong]`
2. Keep the tenor structurally and contrapuntally active; do not reduce it to modern chord roots. `[R]`
3. Permit extensive melismas at line endings and formal articulations. `[R]`
4. Use thirds and sixths freely while directing major cadences toward perfect consonances. `[R]`
5. Implement Italian mensural division and its changes as a distinct rhythm engine. `[T/R]`

## B. Madrigal

1. Use the same music for successive stanzas according to the poetic form. `[R]`
2. Follow with a contrasting ritornello. `[R]`
3. Mark verse-line endings through cadence, melisma, or both. `[R]`
4. In early two-voice profiles, preserve a relatively prominent superius over a supporting tenor. `[R]`
5. Allow later three-voice and French-influenced variants through separate date profiles. `[R]`

## C. Caccia

1. Construct a strict or near-strict canon between the two upper voices. `[R: required for canonical profile]`
2. Add a freer supporting tenor after or around the canonic pair. `[R/G]`
3. Permit rapid declamation, overlapping words, cries, and energetic rhythmic figures when text setting is active. `[R]`
4. Ensure that the canonic delay remains contrapuntally viable over the full imitated span. `[G]`

## D. Ballata

1. Encode the form as ripresa–piedi–volta–ripresa recurrence rather than as a through-composed sequence. `[R: required]`
2. Coordinate cadence hierarchy with the formal graph. `[R/G]`
3. Allow two- and three-voice textures by date and composer profile. `[R]`
4. Favor a prominent cantus and rhythmically less florid lower voices in the principal Landini-era profile. `[R]`

## E. Landini cadence

1. Store the decorated upper-voice cadence as an option within the broader medieval 6–8 cadential family. `[R]`
2. Weight it by composer, genre, and date. `[R/G]`
3. Never require it at every cadence, and never use its modern name as evidence that Landini invented or monopolized it. `[R: required caution]`

**Confidence:** high for formal structures; medium-high for generalized melodic and contrapuntal weights.

---

# 7. Contenance angloise

## Scope

*Contenance angloise* is a Continental description of an English-associated sonorous manner, not a surviving English rulebook. It should be a reception/style layer, with separate faburden and English-discant procedures beneath it.

## A. Sonority profile

1. Increase the frequency and duration of imperfect consonances, especially thirds, sixths, and tenths. `[R]`
2. Retain perfect consonances at major beginnings, endings, and structural articulations. `[R]`
3. Favor smooth successions that yield frequent 6/3-like sonorities without interpreting them as modern functional triads. `[R/G]`
4. Permit parallel imperfect consonances. `[R]`
5. Maintain melodic independence sufficient to prevent the style from becoming block-chord harmonization. `[G]`

## B. English faburden

1. Start with a chant-bearing voice. `[T/R]`
2. Place the faburden principally a third below the chant. `[T/R]`
3. Use a fifth below at beginnings, endings, and selected word endings, producing bounding 8/5 sonorities around chains of 6/3 sonorities. `[T/R]`
4. Generate the remaining voice according to the specific faburden procedure. `[T/R/G]`
5. Treat faburden primarily as an improvised or performable method, not simply as a written texture. `[R]`

## C. Continental fauxbourdon

1. Keep fauxbourdon distinct from faburden. `[R: required]`
2. In the standard profile, write the outer voices mainly in sixths. `[R]`
3. Derive or supply the middle voice a fourth below the upper voice, yielding first-inversion sonorities. `[R]`
4. Modify the parallel pattern at cadences to arrive at stable perfect intervals. `[R/G]`
5. Attach the procedure to specific liturgical, declamatory, or sectional functions; do not use it as the default texture of every Du Fay work. `[R]`

## Do not encode

- "English sweetness" as a vague global probability without explicit interval and voice-role consequences.
- Faburden and fauxbourdon as synonyms.
- Modern major/minor harmonic syntax.

**Confidence:** high for the faburden/fauxbourdon distinction; medium for any single global *contenance* grammar.

---

# 8. Burgundian / Du Fay

## Scope

Use Du Fay as the actual compositional profile; "Burgundian" should remain a broad routing label. Du Fay's output requires distinct engines for chansons, fauxbourdon, chant settings, isorhythmic motets, freely composed motets, and cyclic masses.

## A. Shared Du Fay layer

1. Establish a strong cantus–tenor framework before filling the remaining voices. `[R/G]`
2. Treat the contratenor as flexible: it completes sonorities, changes registral disposition, and can cross or alternate functional position. `[R]`
3. Use imperfect consonances for flow and perfect consonances for stronger articulation. `[T/R]`
4. Preserve clear cadential goals while allowing local redirection and evasion. `[R]`
5. Apply *varietas* across melodic interval, rhythm, texture, register, cadence, imitation, and rests. `[T/R/G]`
6. Avoid excessive immediate repetition unless demanded by form or borrowed material. `[T/R]`

## B. Chanson profile

1. Generate the formes-fixes structure before counterpoint. `[R]`
2. Give the cantus a relatively distinctive melodic role. `[R]`
3. Use relatively clear, compact phrases and cadence placement appropriate to the poetic form. `[R]`
4. Keep the tenor and contratenor active and contrapuntally necessary. `[R]`
5. Allow characteristic cadential double-leading-tone or related fifteenth-century patterns only where the repertory/date profile warrants them. `[R]`

## C. Fauxbourdon profile

Use the dedicated fauxbourdon engine above; it is a sectional procedure, not Du Fay's universal style.

## D. Isorhythmic ceremonial motet

1. Construct the tenor architecture first. `[R]`
2. Coordinate talea/color or analogous large-scale repetition with proportional sectional design. `[R/G]`
3. Allow upper voices their own motivic and rhetorical organization. `[R]`
4. Reserve this highly architectural profile for the appropriate earlier and ceremonial works. `[R]`

## E. Cantus-firmus mass

1. Select a borrowed melody and define its placement, mensural treatment, and movement-by-movement recurrence. `[R]`
2. Use the cantus firmus as an architectural constraint, not merely as a quoted tune. `[R/G]`
3. Permit head motives and other cross-movement correspondences. `[R]`
4. Vary the contrapuntal environment around repeated structural material. `[R/G]`

## Date subprofiles

- Early Du Fay: stronger medieval/isorythmic inheritance and frequent interaction with Italian and English practices.
- Middle Du Fay: expanded cyclic and cantus-firmus procedures.
- Late Du Fay: increasingly integrated four-voice counterpoint and mature mass technique.

These should be soft historical profiles, not abrupt boundaries.

**Confidence:** high for genre separation; medium-high for a shared Du Fay layer.

---

# 9. Franco-Flemish polyphony: year-sensitive router

## Function

This label should not directly generate notes. It should select and blend composer- and genre-specific profiles.

## Routing dimensions

The minimum router should use:

```text
Year
Composer or School
Genre
Sacred/Secular
VoiceCount
BorrowedMaterialType
TextLanguage
Region/Institution
NotationProfile
```

## Suggested chronological blend

- **c. 1450–1480:** Ockeghem/Busnoys and related cantus-firmus, chanson, and flexible-imitation profiles dominate.
- **c. 1480–1520:** increase Josquin/Obrecht/Isaac-type point-of-imitation and phrase articulation.
- **c. 1520–1560:** increase Gombert/Willaert-type continuous or technique-driven imitation, denser voice equality, and reduced dependence on exposed cantus–tenor frameworks.

Use broad crossfades and genre overrides. A late cantus-firmus mass need not behave like a contemporary motet; a chanson can retain older voice hierarchy after sacred motets have become more imitative.

## Historical transition variables

1. `ImitationParticipation`: number of voices entering with related material.
2. `EntryDelay`: from stretto fuga to more extended subject presentations.
3. `PhraseSynchronization`: asynchronous to more coordinated text-phrase articulation, with later Gombert again increasing continuity through overlap.
4. `CadentialExposure`: concealed/partial to clear/full, then to overlapped or deemphasized in dense mid-century textures.
5. `VoiceEquality`: cantus–tenor framework to broadly equal motivic participation.
6. `BorrowedMaterialVisibility`: structural tenor to paraphrase/distributed borrowing.
7. `TextureContrast`: exposed duos/trios/full texture versus continuous saturation.

**Confidence:** high that a router is required; medium for the exact chronological weight curves.

---

# 10. Ockeghem

## Scope

Ockeghem's masses, motets, and chansons need separate genre profiles. The central correction is to reject the old claim that his norm is later-style continuous imitation.

## A. Melody

1. Generate long, continuously unfolding lines with delayed closure. `[R: strong]`
2. Permit irregular phrase lengths. `[R]`
3. Use a wide ambitus and gradual registral exploration. `[R]`
4. Avoid obligatory short, easily segmented soggetti. `[R/G]`
5. Permit local melodic sequences or patterns, but prevent them from imposing regular periodic phrasing. `[R/G]`

## B. Imitation

1. Use graded similarity rather than binary identity. `[R/G: important]`
2. Permit imitation to preserve only the opening contour, interval skeleton, or rhythmic impulse. `[R]`
3. Allow entry interval and continuation to change. `[R]`
4. Overlap imitative material with free continuation so that the imitation can be perceptible without becoming a discrete exposition. `[R/G]`
5. Reduce the frequency of four-voice, text-synchronous points of imitation relative to a Josquin or Gombert profile. `[R]`

## C. Phrase and cadence

1. Give each voice an independent phrase clock. `[G from R]`
2. Permit cadences in a subset of voices while other voices continue. `[R]`
3. Permit evaded, weakened, or overlapped cadences. `[R]`
4. Reduce full-texture rests and simultaneous full stops except at major formal boundaries. `[R/G]`
5. Use cadence strength as a hierarchy rather than a binary event. `[G]`

## D. Lower voices and sonority

1. Give the lowest voice a genuine long-range melodic contour. `[R]`
2. Avoid treating the bassus as a root-producing harmonic foundation. `[G: required caution]`
3. Permit registral crossing and changing intervallic roles within the four-voice fabric. `[R]`

## E. Canonic and mensural architecture

1. For the Missa Prolationum profile, generate the canonic/mensural plan before the sounding surface. `[R: required]`
2. Allow the interval of canon and mensural relation to change systematically by movement or section. `[R]`
3. For the Missa Cuiusvis toni profile, treat modal realization and ficta as constrained performer/composer variables rather than fixed modern keys. `[R/G]`
4. Keep these exceptional works as dedicated architectures, not general Ockeghem defaults. `[R]`

**Confidence:** high for long lines, imprecise imitation, and asynchronous cadence; medium for exact probabilistic parameters until corpus measurements are made.

---

# 11. Josquin

## Scope and attribution

Use securely attributed works as the primary corpus. The Josquin canon has undergone major contraction and revision; older complete editions contain doubtful works that can distort a style model.

## A. Point-of-imitation engine

1. Derive a concise soggetto from a text phrase, chant segment, solmization device, or borrowed model. `[R]`
2. Define entry interval, entry delay, voice order, and degree of exactness. `[G from R]`
3. Present the subject in several voices, but permit free continuation after the recognizably imitative opening. `[R]`
4. Allow pairs of voices to enter together or in paired imitation. `[R]`
5. End or dissolve the point when enough entries have established the material; do not require continuous saturation. `[R/G]`
6. Associate a new textual phrase with a new or transformed soggetto in motet profiles. `[R]`

## B. Texture and rhetoric

1. Alternate full texture with duos, trios, paired voices, and homorhythmic passages. `[R: strong]`
2. Use rests and changes of voice participation to articulate form. `[R]`
3. Permit conspicuous repetition when it clarifies text, structure, or rhetoric. `[R]`
4. Increase syllabic coordination and homorhythm at selected textual statements. `[R]`
5. Preserve contrast among contrapuntal sections rather than applying one continuous texture. `[R/G]`

## C. Cadence and form

1. Use clearer full-stop cadences and phrase articulation than the default Ockeghem profile. `[R]`
2. Coordinate important cadences with textual and sectional boundaries. `[R]`
3. Retain weaker internal cadences, evasions, and overlaps. `[R]`
4. Treat cadence plan, texture plan, and soggetto plan as interacting but independent layers. `[G]`

## D. Large-scale procedures

Use separate architectures for:

- Cantus-firmus mass.
- Paraphrase or chant-distribution mass.
- Imitation/parody mass.
- Canon.
- Soggetto cavato or solmization subject.
- Motet based on sequential text-derived points.

## Do not encode

- Josquin as the universal inventor of pervasive imitation.
- Every phrase as a four-voice fugue-like exposition.
- Text expression as the sole determinant of musical organization.

**Confidence:** high for point-of-imitation, texture contrast, and attribution caution; medium for a single global "Josquin style" because his secure repertory is highly varied.

---

# 12. Gombert–Willaert

These require two profiles sharing a mid-sixteenth-century contrapuntal foundation.

# A. Shared foundation

1. Increase voice equality. `[R]`
2. Increase the proportion of phrases involving imitation or motivic recurrence in multiple voices. `[R]`
3. Permit points to overlap before a full cadence. `[R]`
4. Use prepared syncopation and suspension chains more continuously than in many fifteenth-century profiles. `[R]`
5. Increase average texture density. `[R]`
6. Reduce dependence on an exposed cantus–tenor skeleton while retaining local contrapuntal frameworks. `[R/G]`

# B. Gombert profile

1. Keep voices in near-continuous motion. `[R: strong]`
2. Begin new imitative material before preceding material has completely closed. `[R]`
3. Reduce the frequency and salience of full cadences. `[R]`
4. Permit cadences to be masked by continuing voices. `[R]`
5. Use motivic proliferation and varied recurrence rather than isolated, crystalline expositions. `[R]`
6. Maintain dense full or near-full textures for long spans. `[R]`
7. Use textural reduction sparingly and therefore make it structurally significant when it occurs. `[G from R]`

Gombert's "pervasive imitation" should be implemented as a continuity policy, not merely as a high number of literal subject entries.

# C. Willaert profile

Willaert requires early and late subprofiles.

## Early/medium Willaert

1. Build sections from repeated and varied soggetti. `[R]`
2. Use modules—recurrent contrapuntal combinations—in selected passages. `[R]`
3. Use *contrapunto fugato*: repeated placement of a short soggetto against different locations in a longer one. `[R]`
4. Permit inganno and solmization-preserving transformation. `[R]`
5. Let musical repetitions create large shapes partly independent of textual meaning. `[R]`

## Late *Musica nova* Willaert

1. Permit unusually dense, continuous counterpoint. `[R]`
2. Reduce reliance on exposed tuneful soggetti, obvious imitation, regular cadences, and conspicuous rhythmic patterns. `[R]`
3. Break long melodies into small recurring fragments when evaluating motivic coherence. `[R/G]`
4. Differentiate poetic sections by changing contrapuntal technique even when cadence and texture do not change. `[R: strong]`
5. Let soggetti move freely among voices and appear in varied, fragmented, transposed, or recombined forms. `[R]`
6. Maintain a layer of purely musical organization alongside text response. `[R]`

## Distinguishing control

```text
ContinuityHigh + CadenceLow + TechniqueStable + FullTextureHigh -> Gombert-like
ContinuityHigh + CadenceLow + TechniqueChangesBySection -> late Willaert-like
ClearSoggetti + Modules + ContrapuntoFugato -> early Willaert-like
```

**Confidence:** high for the broad distinction; medium for quantitative thresholds.

---

# 13. Classical polyphony

## Definition

Here "classical polyphony" is interpreted as a generalized mature sixteenth-century vocal-polyphonic grammar, not eighteenth-century Classical-period counterpoint. It should provide shared syntax from which composer, region, and genre profiles depart.

The historical foundation should come from Tinctoris, Zarlino, other Renaissance counterpoint treatises, and repertorial study. Jeppesen and species counterpoint belong in a separate pedagogical layer.

## A. Consonance framework

1. Classify unison, fifth, octave, and compounds as perfect consonances in the principal historical framework. `[T]`
2. Classify thirds, sixths, and compounds as imperfect consonances. `[T]`
3. Exclude seconds, sevenths, fourths above the bass or relevant reference voice, and augmented/diminished intervals from structurally stable note-against-note positions unless a profile-specific theory permits them. `[T/G]`
4. Distinguish interval class from contrapuntal function: the fourth can be treated differently depending on bass/reference relation and voice context. `[T/R]`
5. Avoid consecutive perfect consonances in the same pair of voices in mature contrapuntal profiles. `[T/R]`
6. Approach exposed perfect consonances preferentially by contrary or oblique motion. `[T/R]`
7. Permit successions of imperfect consonances, but penalize mechanical uniformity. `[T/R/G]`

## B. Melodic grammar

1. Prefer stepwise motion. `[T/R]`
2. Permit small consonant leaps freely enough to maintain variety. `[T/R]`
3. Penalize repeated large leaps and uncompensated registral drift. `[R/P/G]`
4. After a large leap, prefer stepwise reversal or a return toward the central ambitus. `[R/P]`
5. Restrict diminished and augmented melodic intervals unless created by controlled ficta or expressive profile. `[T/R]`
6. Maintain a singable ambitus appropriate to voice type and mode. `[R]`
7. Avoid long mechanical sequences, excessive repeated notes, and aimless oscillation. `[T/R/G]`

## C. Dissonance grammar

Dissonance must be represented as a role with an obligation, not merely as an illegal vertical interval.

### Passing tone

- Enter by step.
- Occur in a rhythmically weaker or appropriately diminished position.
- Continue by step in the same direction.
- Connect consonant structural points.

### Neighbor tone

- Leave a consonance by step.
- Return by step to the same structural pitch.
- Prefer weak or less stable rhythmic placement.

### Suspension

- Prepare as a consonance.
- Retain or tie into a dissonant position.
- Resolve by the profile-appropriate step, ordinarily downward in the standard suspension categories.
- Permit the other voice to move at preparation, dissonance, or resolution according to the contrapuntal pattern.

### Anticipation

- Introduce the coming consonant pitch early in a weaker rhythmic position.
- Resolve by remaining while the other voices arrive.

### Cambiata-like figure

- Treat as a multi-event melodic schema, not as an isolated "licensed dissonance."
- Store exact interval and metric patterns by composer/profile because modern textbooks disagree in labeling related figures.

### Other diminutions

- Admit escaped, cambiata-related, or accented figures only under a source- or repertory-attested profile.
- Assign higher penalty than ordinary passing or suspension dissonance.

## D. Cadence

1. Represent a cadence as a directed two-voice core expanding or contracting to a perfect consonance. `[T/R]`
2. Add supporting voices without obscuring the essential cadential motion unless evasion or overlap is intended. `[R/G]`
3. Use musica ficta to create the directed semitone where historically appropriate. `[T/R]`
4. Distinguish cadence strength by:
   - final interval;
   - number of participating voices;
   - rhythmic arrival;
   - presence of rests afterward;
   - text completion;
   - modal degree;
   - registral placement;
   - whether another voice overlaps.
5. Reserve strongest cadences for major formal divisions. `[R/G]`
6. Permit partial, evaded, and overlapping cadences as ordinary structural devices. `[R]`

## E. Imitation and formal procedure

1. Start with a soggetto or contrapuntal module. `[T/R]`
2. Define allowable transpositions through the modal/hexachordal environment rather than modern key equivalence. `[T/R]`
3. Support strict canon, stretto fuga, periodic entries, free imitation, paired imitation, and non-imitative counterpoint as separate procedures. `[T/R]`
4. Build a section by choosing a presentation type, continuation method, cadence goal, and texture plan. `[R/G]`
5. Let changes of contrapuntal technique, texture, register, and cadence articulate form. `[R]`
6. Use repetition and variation together; do not treat *varietas* as a prohibition of all recurrence. `[T/R]`

## F. Modal and pitch organization

1. Store final, cleffing, ambitus, cadence field, and characteristic pitch behavior. `[T/R]`
2. Avoid treating mode as a modern scalar key assigned identically to every voice. `[R/G]`
3. Apply ficta through local contrapuntal obligations—avoiding mi contra fa, perfecting cadences, and correcting diminished/augmented relations—subject to source/profile. `[T/R]`
4. Keep editorial accidentals separate from written accidentals and generated sounding pitch. `[G: required]`

## G. Pedagogical layer

Jeppesen/Fux-style rules are useful for training and constraint testing but must be tagged P.

Examples:

- Species separation of note-against-note, two-against-one, four-against-one, suspensions, and florid counterpoint.
- Highly regularized melodic leap-recovery rules.
- Simplified metric placement of dissonance.

These are valuable as a competence curriculum and debugging grammar, but they must not be treated as a complete model of an actual sixteenth-century composition.

**Confidence:** high for the general syntax; medium for any composer-independent weighting.

---

# 14. Roman school

## Scope

The Roman school is an institutional and repertorial grouping centered on Roman chapels and composers associated with them. It is not synonymous with Palestrina and not reducible to the Council-of-Trent legend. Use a shared Roman sacred profile plus composer profiles for Palestrina, Victoria, Nanino, Anerio, and others.

## A. Shared Roman sacred profile

1. Use Latin liturgical text and genre to control large-scale sectional design. `[R]`
2. Align major cadences and texture changes with syntactic or liturgical divisions. `[R]`
3. Alternate imitation with more syllabic or homorhythmic declamation. `[R]`
4. Use homorhythm selectively for clarity and rhetorical emphasis, not as a universal replacement for polyphony. `[R]`
5. Maintain smooth melodic and dissonance control. `[R]`
6. Prefer carefully prepared suspension chains over conspicuous unprepared clashes. `[R]`
7. Reduce extreme rhythmic, registral, and chromatic behavior relative to more experimental madrigal profiles, while allowing work- and composer-specific exceptions. `[R/G]`
8. Preserve cadence hierarchy and long-range modal coherence. `[R]`

## B. Palestrina profile

1. Favor balanced melodic arches and controlled ambitus. `[R/P]`
2. Use a high proportion of stepwise motion with carefully integrated leaps. `[R/P]`
3. Prepare and resolve suspensions with exceptional regularity. `[R/P]`
4. Place ordinary passing dissonances in relatively weak positions, while admitting a wider repertorial vocabulary than simplified species exercises suggest. `[R/P]`
5. Use overlapping imitation but retain audible phrase and cadence hierarchy. `[R]`
6. Alternate full texture with reduced groups to clarify structure and text. `[R]`
7. Use chant paraphrase, cantus firmus, and borrowed polyphonic models according to genre. `[R]`
8. Avoid making every sonority complete or triadic; linear counterpoint remains primary. `[R/G]`

## C. Text intelligibility and Trent

1. Treat text clarity as a local parameter involving declamation, texture, repetition, and cadence. `[R]`
2. Do not encode a historical rule that the Council of Trent ordered the elimination of polyphony or prescribed Palestrina's exact style. `[R: required correction]`
3. Permit dense counterpoint where textual and liturgical conditions allow it. `[R]`
4. Increase syllabic coordination at important doctrinal or rhetorical statements through a selectable Roman-reform profile. `[R/G]`

## D. Other Roman composers

- **Victoria:** separate profile with stronger rhetorical contrast, distinctive harmonic/pitch inflection, and Spanish/Roman interaction.
- **Nanino/Anerio:** separate institutional and chronological profiles.
- **Polychoral Roman practice:** later profile with spatial or choir-group alternation; do not force it into the Palestrina four-voice engine.

**Confidence:** high that Roman school is not one grammar; medium-high for the shared sacred layer; composer-specific rules require separate corpus extraction.

---

# III. Cross-style transition matrix

| Dimension | Early organum | Notre Dame / Ars antiqua | Ars nova / Trecento | Du Fay / 15th c. | Ockeghem / Josquin | Gombert / Willaert | Classical / Roman |
|---|---|---|---|---|---|---|---|
| Structural carrier | Chant | Chant tenor / rhythmic tenor | Mensural tenor or poetic form | Cantus–tenor / cantus firmus | Distributed, composer-specific | Equalized imitative fabric | Soggetto, module, chant/model |
| Rhythm | Unmeasured / local | Modal, then Franconian | Mensural, proportional | Mensural | Mensural | Mensural | Tactus/mensural syntax |
| Main consonance logic | Perfect symphoniae | Perfect structural accents, growing imperfect use | Imperfect flow to perfect cadence | Imperfect flow, perfect articulation | Dense imperfect flow with distinct cadence profiles | Continuous imperfect fabric and suspensions | Mature consonance/dissonance grammar |
| Dissonance model | Defective interval avoidance | Rhythmic/ornamental | Mensural placement and syncopation | Diminished counterpoint | Composer-specific diminution | Dense prepared/linear treatment | Explicit functional categories |
| Imitation | Not primary | Local/repetitive | Limited or genre-specific | Emerging/improvisable | Ockeghem graded; Josquin points | Pervasive or technique-driven | Fully diversified |
| Phrase articulation | Chant phrase | Texture and tenor segment | Mensural/formal section | Cadence and poetic form | Ockeghem asynchronous; Josquin clearer | Gombert overlapped; Willaert technique-based | Cadence/text/texture hierarchy |
| Large-scale engine | Chant conditioning | Texture switching / clausula | Isorhythm or poetic form | Cantus firmus / formes fixes | Canon, points, borrowing | Continuous imitation / sectional technique | Imitation, mode, text, cadence |

---

# IV. Recommended implementation priorities

## Phase 1: historically necessary engines

1. Pitch and chant-relative interval engine for early organum.
2. Sustained-tenor span engine for Aquitanian and organum purum.
3. Rhythmic-mode and clausula engine.
4. Franconian and Ars-nova mensural interpreter.
5. Form graph engine for formes fixes and Trecento genres.
6. Faburden/fauxbourdon transformations.
7. Cadence and musica-ficta obligation engine.
8. Soggetto/imitation presentation engine.
9. Cantus-firmus and cyclic-mass architecture.
10. Texture and phrase-overlap planner.

## Phase 2: composer differentiation

1. Du Fay genre router.
2. Ockeghem asynchronous phrase/cadence profile.
3. Josquin point-of-imitation and texture-contrast profile.
4. Gombert continuity profile.
5. Early and late Willaert technique profiles.
6. General sixteenth-century syntax.
7. Palestrina and broader Roman sacred profiles.

## Phase 3: corpus calibration

For each profile, measure rather than assume:

- interval succession distributions at structural positions;
- cadence targets and strengths;
- voice-entry order and delay;
- exact versus varied imitation;
- phrase overlap;
- note density by voice;
- suspension categories;
- texture occupancy;
- registral range and crossing;
- recurrence of contrapuntal modules;
- relationship among text phrase, cadence, and rest.

These measurements should tune soft preferences only. They should not replace historically explicit hard constraints.

---

# V. Principal sources consulted or used as the research foundation

## Early and medieval polyphony

- *Musica enchiriadis* and *Scolica enchiriadis*, trans. Raymond Erickson; also Rob C. Wegman's translated text and commentary.
- Sarah Fuller, "Organum—discantus—contrapunctus in the Middle Ages," in *The Cambridge History of Western Music Theory*.
- James Grier, "Early Polyphony," in *The Cambridge History of Medieval Music*.
- Susan Rankin, "Winchester Polyphony: The Early Theory and Practice of Organum."
- Edward H. Roesner and related Notre-Dame scholarship; the Notre-Dame chapter in *The Cambridge History of Medieval Music*.
- Rebecca A. Baltzer, "The Thirteenth-Century Motet," in *The Cambridge History of Medieval Music*.
- Franco of Cologne, *Ars cantus mensurabilis*.
- Leo Treitler, "Regarding Meter and Rhythm in the Ars Antiqua."
- The Ars-nova treatise tradition and modern scholarship on mensuration and isorhythm.
- "Trecento I: Secular Music," in *The Cambridge History of Medieval Music*; Nino Pirrotta and later Trecento scholarship.

## Fifteenth century

- Peter M. Lefferts, "Faburden."
- Scholarship on fauxbourdon and English/Continental relations, including Besseler, Bukofzer, and later revisions.
- Johannes Tinctoris, *Liber de arte contrapuncti*, in the Early Music Theory project's critical edition and translation.
- Julie E. Cumming, "Renaissance Improvisation and Musicology."
- Julie E. Cumming and Peter Schubert, "The Origins of Pervasive Imitation."
- Jesse Rodin, *The Art of Counterpoint from Du Fay to Josquin*.
- *The Cambridge History of Fifteenth-Century Music*, especially chapters on Du Fay, Ockeghem, Josquin, improvisation, imitation, mensuration, and the polyphonic Mass.

## Sixteenth century

- Gioseffo Zarlino, Part III of *Le istitutioni harmoniche*, trans. Guy A. Marco and Claude V. Palisca as *The Art of Counterpoint*.
- Peter Schubert, *Modal Counterpoint, Renaissance Style* and analytical studies of Willaert.
- Peter Schubert, "Sometimes the Music Wins: Text and Music in a Willaert Madrigal."
- Peter Schubert, "Willaert's Elusive Counterpoint Explained."
- Fabrice Fitch, *Renaissance Polyphony*.
- Knud Jeppesen, *Counterpoint* and *The Style of Palestrina and the Dissonance*, used as repertorial/pedagogical synthesis rather than contemporary authority.
- Noel O'Regan and related scholarship on music and the Counter-Reformation.

---

# VI. Limits of this version

This version substantially improves the historical architecture and the distinction between evidence classes, but it is not yet a complete source-extraction database. Several major monographs and critical editions are accessible only in preview or bibliographic form. Consequently:

1. Rules derived directly from accessible treatises are relatively strong.
2. Broad repertorial claims supported by Cambridge, Oxford, MTO, and other academic sources are strong but not yet quantified for every composer.
3. Detailed probability values, cadence frequencies, and genre-specific exception rates still require direct corpus measurement.
4. Ockeghem, Josquin, Gombert, Willaert, and the Roman composers each need work-level attribution-controlled corpora before numerical thresholds are assigned.
5. The next research pass should transform this prose corpus into individual rule records with source locations, exceptions, and test examples.
