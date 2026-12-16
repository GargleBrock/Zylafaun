# Audit Report: historical_polyphony_rules_source_audited_v1.md

> Stored 2026-08-03 (ruling C13) beside the corpus it audits
> (`HISTORICAL_POLYPHONY_RULES_SOURCE_AUDITED_V1.md`). Dashes and section signs
> restored from the upload's encoding damage; the text is otherwise verbatim.

**Audit date:** 3 August 2026
**Method:** Full read of all fourteen style profiles plus front matter, transition matrix, implementation priorities, and source list; targeted verification of every citation judged at risk of confabulation; verification of substantive claims against contemporary treatises (in translation/edition) and current secondary scholarship.

**Overall verdict:** The document is sound. Its central architectural thesis — heterogeneous historical labels require a router and specialized engines, not one weighted counterpoint engine — is correct and consistent with how current scholarship treats these repertories. The T/R/P/G evidence taxonomy is well applied. No rule in the document encodes a falsehood that would corrupt a generator. The findings below are: (§1) citations verified genuine, including several that looked suspicious; (§2) one substantive gap requiring correction; (§3) two profile conflations requiring splitting; (§4) evidence-class upgrades now available; (§5) precision improvements; (§6) items flagged as unverified pending edition access.

---

## 1. Citation verification results — all suspect items confirmed genuine

These were the items most likely to be confabulated. All check out.

**1.1 Peter Schubert's Willaert articles — VERIFIED.**
- "Sometimes the Music Wins: Text and Music in a Willaert Madrigal," *Music Theory Online* 27/4 (2021), doi:10.30535/mto.27.4.9.
- "Willaert's Elusive Counterpoint Explained" exists in *Music Theory Online* 28/4 (2022).
- The term *contrapunto fugato* used in the Willaert profile (II.12.C) is likewise real and has a dedicated study: Schubert, "Contrapunto Fugato: A First Step Toward Composing in the Mind," *Music Theory Spectrum* 42/2 (2020), 260–79. **Recommendation:** add this citation to Section V; it is the direct warrant for rule II.12.C (Early Willaert) no. 3.

**1.2 Jesse Rodin, *The Art of Counterpoint from Du Fay to Josquin* — VERIFIED.** Cambridge University Press; online publication 5 December 2024 (print 2025). This is a very recent monograph, which explains why it may have been accessible only in preview during the document's drafting. Its table of contents confirms two things directly relevant to the document: Part II is devoted to Tinctoris's *varietas* as an aesthetic paradigm, which retroactively strengthens the Du Fay shared-layer rule II.8.A.5 (*varietas* across parameters, tagged T/R — the T is Tinctoris, *Liber de arte contrapuncti* III, rule 8); and Appendix 1 is "Tinctoris's rules of counterpoint," a ready-made checklist for the fifteenth-century engine.

**1.3 Peter M. Lefferts, "Faburden" — VERIFIED, and the source of the document's faburden rules.** This is an encyclopedia entry in *Medieval England: An Encyclopedia*, ed. Paul Szarmach, M. Teresa Tavormina, and Joel T. Rosenthal (New York: Garland, 1998), available via UNL Digital Commons. Its description matches the document's rules II.7.B nearly verbatim: chant as the *mean* (middle voice), treble doubling a fourth above, faburden proper a third below the chant, dropping to a fifth below at beginnings, endings, and word-ends, yielding 6/3 chains bounded by 8/5 sonorities. See §5.2 below for one precision improvement this comparison exposes. The classic scholarly apparatus behind the entry, worth adding to Section V: Brian Trowell, "Faburden and Fauxbourdon," *Musica Disciplina* 13 (1959), 43–78; Trowell, "Faburden," *Grove Music Online* (2001); and for the most recent reopening of the debate, David Fallows, *Henry V and the Earliest English Carols: 1413–1440* (London: Routledge, 2018), ch. 6.

**1.4 Rob C. Wegman's *Musica enchiriadis* translation — VERIFIED.** *Musica enchiriadis: The Handbook of Music*, translation and commentary, distributed by the author (robcwegman.org). It sits legitimately beside Raymond Erickson, trans., *Musica enchiriadis and Scolica enchiriadis*, Music Theory Translation Series (New Haven: Yale University Press, 1995), which remains the citable print standard.

**1.5 Cambridge History of Medieval Music chapter attributions — VERIFIED.** *The Cambridge History of Medieval Music*, ed. Mark Everist and Thomas Forrest Kelly, 2 vols. (Cambridge: CUP, 2018): ch. 26 "Early Polyphony" (James Grier); ch. 27 "Notre Dame" (Edward H. Roesner); ch. 31 "The Thirteenth-Century Motet" (Rebecca A. Baltzer); ch. 35 "Trecento I: Secular Music" (Michael Scott Cuthbert). All match the document. Note the Trecento chapter author is Cuthbert, not Pirrotta; the document lists Pirrotta separately as "later Trecento scholarship," which is acceptable but should read "earlier" — Pirrotta's foundational work (*The Music of Fourteenth-Century Italy*, CMM 8) predates the current synthesis.

**1.6 Other list items verified without incident:** Erickson (1995); Sarah Fuller, "Organum — discantus — contrapunctus in the Middle Ages," in *The Cambridge History of Western Music Theory*, ed. Thomas Christensen (Cambridge: CUP, 2002), ch. 15; Susan Rankin, "Winchester Polyphony: The Early Theory and Practice of Organum," in *Music in the Medieval English Liturgy*, ed. Susan Rankin and David Hiley (Oxford: Clarendon, 1993); Leo Treitler, "Regarding Meter and Rhythm in the Ars Antiqua," *The Musical Quarterly* 65 (1979); Cumming, "Renaissance Improvisation and Musicology," *Music Theory Online* 19/2 (2013); Cumming and Schubert, "The Origins of Pervasive Imitation," in *The Cambridge History of Fifteenth-Century Music*, ed. Anna Maria Busse Berger and Jesse Rodin (Cambridge: CUP, 2015); Zarlino trans. Marco/Palisca (Yale, 1968); Schubert, *Modal Counterpoint, Renaissance Style*, 2nd ed. (Oxford: OUP, 2008); Fitch, *Renaissance Polyphony* (Cambridge: CUP, 2020); Jeppesen (both titles); Tinctoris in the Early Music Theory critical edition (Ronald Woodley et al.).

---

## 2. Substantive gap requiring correction

**2.1 The Enchiriadis profile omits organum at the fifth and composite (octave-doubled) organum.** The document's rules II.1.A.4–5 encode only the fourth-organum apparatus (tritone detection, boundary tone). But *Musica enchiriadis* (chs. 10–18) and *Scolica enchiriadis* distinguish two symphonia-based procedures with different properties:

- **Organum at the fifth (diapente):** strictly parallel throughout, with *no* boundary-tone mechanism, because in the Daseian scale system — disjunct tetrachords of identical tone–semitone–tone structure — corresponding degrees a fifth apart are always perfect. It is the fourth that becomes defective at specific scale positions.
- **Organum at the fourth (diatessaron):** the modified procedure the document already encodes (boundary tone, convergence, oblique motion).
- **Composite organum:** either or both voices may be doubled at the octave, producing three- and four-voice textures. This is explicitly demonstrated in the treatise (`[T]`) and is entirely absent from the document.

**Corrected rule set to insert as II.1.A, Hard rules 4a–4c:**

> 4a. **Route between fifth-organum and fourth-organum subprocedures.** In the fifth-organum subprocedure, generate strict parallel motion without boundary-tone logic. `[T: required]`
> 4b. **Apply tritone detection and the boundary tone only in the fourth-organum subprocedure.** The defect is a consequence of the Daseian scale's disjunct T–S–T tetrachord structure; the boundary tone is tied to tetrachord position, not to an abstract interval check. `[T]`
> 4c. **Permit octave doubling of either or both voices (composite organum) as a texture option in both subprocedures.** `[T]`

*Sources:* Erickson trans. (1995), chapters on symphoniae and organum; Wegman trans. and commentary; Fuller, CHWMT ch. 15. The generative consequence is material: a fifth-organum engine with an accidentally inherited boundary-tone mechanism would produce oblique motion the source never licenses.

---

## 3. Profile conflations requiring splitting

**3.1 "Guido / eleventh-century free-organum profile" (II.1.B) conflates two distinct theoretical witnesses.** The document's instruction to "increase contrary and oblique motion" is not accurate for Guido himself and is accurate for a later author:

- **Guido of Arezzo, *Micrologus* (c. 1026), chs. 18–19:** diaphonia remains predominantly parallel and oblique at the fourth (Guido's preferred "soft" diaphony), with the *occursus* — his term — governing convergence to the unison at phrase endings, subject to specific approach rules. Contrary motion is not a governing principle here.
- **John of Afflighem (Johannes "Cotto"), *De musica cum tonario* (c. 1100):** this is the treatise that explicitly elevates contrary motion (*motus contrarius*) to the primary principle of organum, alongside a freer interval vocabulary.

**Correction:** split II.1.B into a Guido profile (parallel/oblique at the fourth, occursus machinery, `[T]`) and a John-of-Afflighem profile (contrary-motion priority, `[T]`). The document's existing caveat ("rules must be attached to a specific source profile") already points the right direction; the split completes it.

*Sources:* Warren Babb, trans., *Hucbald, Guido, and John on Music: Three Medieval Treatises*, ed. Claude V. Palisca (New Haven: Yale University Press, 1978) — contains both *Micrologus* and *De musica*; Fuller, CHWMT ch. 15; Fuller, "Theoretical Foundations of Early Organum Theory," *Acta Musicologica* 53 (1981).

**3.2 The occursus term (II.1.A.6).** The document's phrasing "occursus-like convergence" for the Enchiriadis profile is defensibly cautious and should be kept — but a note should record that *occursus* is Guido's term; the Enchiriadis treatises describe the convergence phenomenon without it. This matters for the document's own T-tagging discipline: tagging Enchiriadis convergence `[T]` is correct for the *behavior*, but the *label* belongs to the Guido profile.

**3.3 The "Ars nova treatise" (Section V and II.5).** The treatise transmitted under Vitry's name is now widely regarded as a compilation of student *reportationes* rather than an authorial text; core mensural doctrine is equally (and more securely) witnessed in Johannes de Muris, *Notitia artis musicae* (1321). The document's rules are unaffected — the mensural hierarchy of II.5.A is solid `[T]` either way — but a source-audited corpus should not treat "Vitry, Ars nova" as a unitary treatise witness. *Source:* Sarah Fuller, "A Phantom Treatise of the Fourteenth Century? The Ars Nova," *The Journal of Musicology* 4 (1985–86), 23–50. Add de Muris to Section V.

---

## 4. Evidence-class upgrades now available

**4.1 Gombert continuity rules (II.12.B) can be upgraded from [R] to [T/R].** There is a near-contemporary treatise witness: Hermann Finck, *Practica musica* (Wittenberg, 1556), praises Gombert as the model of the modern style, specifically for avoiding rests/pauses and writing music full of both concord and imitation. This is precisely the document's "continuity policy" (rules B.1–B.2, B.6) stated by a sixteenth-century theorist. Add Finck to Section V and re-tag.

**4.2 Isorhythm caution (II.5.B.6) — supply the citations the claim silently relies on.** The rule "an exclusively tenor-centered description is insufficient" is correct current scholarship but currently floats without attribution. The warrant: the term *isorhythm* itself is a modern coinage (Friedrich Ludwig, 1904); the decisive critiques are Margaret Bent, "What Is Isorhythm?" in *Quomodo cantabimus canticum? Studies in Honor of Edward H. Roesner* (Middleton, WI: American Institute of Musicology, 2008), and Anna Zayaruznaya's work on upper-voice form, esp. *The Monstrous New Art: Divided Forms in the Late Medieval Motet* (Cambridge: CUP, 2015) and *Upper-Voice Structures and Compositional Process in the Ars Nova Motet* (RMA Monographs, 2018). Adding these converts a bare assertion into an audited rule.

**4.3 Council of Trent correction (II.14.C.2) — supply the citation.** The document's "required correction" is right and canonical; its warrant is Craig Monson, "The Council of Trent Revisited," *Journal of the American Musicological Society* 55/1 (2002), 1–37 (the 1562 canon addressed only the exclusion of anything "lascivious or impure"; no ban on polyphony, no Palestrina mandate), with the *Missa Papae Marcelli* legend dismantled in Lewis Lockwood, ed., *Palestrina: Pope Marcellus Mass*, Norton Critical Scores (New York, 1975), drawing on Jeppesen.

**4.4 Josquin attribution caution (II.11, Scope) — supply the citations.** The canon contraction is real and severe; warrant: the New Josquin Edition critical commentary; Joshua Rifkin's attribution studies (e.g., "Problems of Authorship in Josquin," in *Proceedings of the International Josquin Symposium Utrecht 1986*); Jesse Rodin, *Josquin's Rome* (New York: OUP, 2012); David Fallows, *Josquin* (Turnhout: Brepols, 2009). The Josquin Research Project (Stanford; Rodin, dir.) is the practical corpus tool for the attribution-controlled corpus the document calls for in Section VI.4.

**4.5 Ad organum faciendum phrase model (II.1.C) — an available [T] structure the document doesn't yet use.** The treatise itself articulates a three-part phrase syntax — *inceptio, medium, copulatio* (beginning, middle, cadence) — with interval repertories specified per position, plus enumerated *modi organizandi*. This maps directly onto the document's own Level B/C architecture and should be encoded as the profile's native form grammar rather than the current flat rule list. It is also worth encoding that in this tradition the organal voice characteristically sits *above* the chant — a register inversion relative to the Enchiriadis profile that the document leaves unspecified. *Sources:* Hans Heinrich Eggebrecht and Frieder Zaminer, *Ad organum faciendum: Lehrschriften der Mehrstimmigkeit in nachguidonischer Zeit* (Mainz: Schott, 1970); Jay A. Huff, ed./trans., *Ad organum faciendum & Item de organo*, Musical Theorists in Translation 8 (Brooklyn: Institute of Mediaeval Music, n.d.).

---

## 5. Precision improvements (no error, sharper rule)

**5.1 Winchester profile (II.1.D):** add the concrete constraints that make this profile implementable: the repertory is the ~174 two-voice organa of Cambridge, Corpus Christi College 473 (the second Winchester Troper), notated in non-diastematic neumes — so *every* pitch-specific generative rule for this profile is a reconstruction resting on Rankin's methodology, and should carry `Confidence: provisional` at the pitch level even where contour rules are `[R]`. *Sources:* Rankin (1993); Rankin, *The Winchester Troper: Facsimile Edition and Introduction* (London: Stainer & Bell, 2007).

**5.2 Faburden (II.7.B):** rule 1 ("Start with a chant-bearing voice") under-specifies the voicing that the cited source (Lefferts 1998) states outright: the chant is the *middle* voice (the mean); the treble doubles it a fourth above throughout; the faburden proper is the *lowest* voice. Rule 4 ("Generate the remaining voice according to the specific faburden procedure") can then be replaced by the explicit treble rule. Also worth encoding from the primary source — the anonymous "Sight of Faburden" treatise (London, British Library, Lansdowne 763) as reconstructed by Trowell — the *sight* mechanism itself: the faburdener imagines his part against the chant and transposes, which is the historical warrant for rule 5 (improvised/performable method) and a natural fit for the generator's two-tier representation (sighted vs. sounded pitch).

**5.3 Landini cadence (II.6.E):** the caution is correct; make it citable: the under-third (décime) figure is pervasive in fourteenth- and early fifteenth-century repertory including Machaut, and the eponym is a modern historiographical convenience. Any standard treatment of the cadence in Grove ("Cadence") or in Trecento scholarship suffices; the rule needs no strengthening, only a source line.

**5.4 Fauxbourdon (II.7.C):** rule 3's "first-inversion sonorities" is acceptable shorthand given the document's global ban on modern triadic interpretation, but the rule set should record the notational-practical fact that defines the genre: only cantus and tenor are written; the middle voice is supplied in performance a fourth below the cantus per the canon "a fauxbourdon." Earliest secure exemplar: the communion of Du Fay's *Missa Sancti Jacobi* (late 1420s). *Sources:* Bukofzer, "Fauxbourdon Revisited," *The Musical Quarterly* 38 (1952); Besseler, *Bourdon und Fauxbourdon* (1950); Ann Besser Scott, "The Beginnings of Fauxbourdon: A New Interpretation," *JAMS* 24 (1971); Fallows (2018), ch. 6, for the current state of the faburden–fauxbourdon priority question — which remains genuinely contested, so the document is right to encode the two as distinct procedures without encoding a derivation direction.

**5.5 Quilibet affectans (I, Level B example):** supply the apparatus: the treatise family is edited in Coussemaker, *Scriptorum de musica medii aevi* III; the standard modern study of the fourteenth–fifteenth-century *contrapunctus* teaching it belongs to is Klaus-Jürgen Sachs, *Der Contrapunctus im 14. und 15. Jahrhundert* (Wiesbaden, 1974); for the directed-progression logic the document's Ars-nova cadence rules depend on, add Sarah Fuller, "Tendencies and Resolutions: The Directed Progression in Ars Nova Music," *Journal of Music Theory* 36 (1992), 229–58.

**5.6 Scolica enchiriadis performance rule (II.1, Weighted 3):** the "slow, deliberate delivery" rule is genuinely in the source (the *Scolica*'s instruction that this style be sung with measured slowness, *morositas*) — attach it specifically to *Scolica enchiriadis* rather than "the Enchiriadis tradition" generally, per the document's own source-profile discipline.

---

## 6. Items flagged unverified (edition access required)

**6.1 The ending patterns "4–1, 4–5, 5–8, 6–8" (II.1.C.3).** Convergence to unison and octave, sometimes approached from a third or sixth, is well attested for this tradition; "5–8" and "6–8" are unproblematic. But "4–5" as an *ending* succession is anomalous — a phrase ending on a fifth having approached from a fourth would be unusual for a copulatio, and I could not verify it without the Eggebrecht–Zaminer or Huff edition in hand. Recommend: keep the rule but mark this one pattern `Confidence: provisional` until checked against the edition. (If it originated as a transcription of a *medium*-position succession rather than a copulatio, that would explain it.)

**6.2 Section V's "Roesner and related Notre-Dame scholarship."** Fine as a placeholder, but for the organum purum rhythm caution (II.3.B.4) the specific warrant worth pinning is Roesner's work on performance of Parisian organum (e.g., "The Performance of Parisian Organum," *Early Music* 7 (1979)) plus his CHMM chapter. The rhythm-of-organum-purum problem is real and remains open; the document's `[R: required caution]` tag is exactly right.

**6.3 Copula (II.3.D).** The document's decision to use a profile rather than a hard definition is correct — Johannes de Garlandia places copula "between discant and organum," and Anonymous IV's account differs; the standard study is Fritz Reckow, *Die Copula* (Wiesbaden, 1972). Add to Section V.

---

## 7. Summary of required edits, in priority order

1. Insert fifth-organum / composite-organum rules into II.1.A (§2.1) — the only correction affecting generative output.
2. Split II.1.B into Guido and John-of-Afflighem profiles (§3.1).
3. Encode inceptio–medium–copulatio and above-chant register in II.1.C (§4.5); flag the "4–5" ending (§6.1).
4. Re-tag Gombert B.1/B.2/B.6 to [T/R] on Finck's witness (§4.1).
5. Specify faburden voicing per Lefferts/Trowell (§5.2).
6. Add the *Ars nova* phantom-treatise caution and de Muris (§3.3).
7. Add citations: Bent and Zayaruznaya (isorhythm), Monson and Lockwood (Trent), Rifkin/Rodin/Fallows/NJE (Josquin attribution), Schubert MTS 2020 (contrapunto fugato), Babb/Palisca (Guido and John), Eggebrecht–Zaminer and Huff, Sachs and Fuller 1992 (contrapunctus), Reckow (copula), Rankin 2007 and CCC 473 specifics (Winchester), Trowell 1959/2001 and Fallows 2018 (faburden/fauxbourdon), Finck 1556 (Gombert).
8. Change "later Trecento scholarship" to "earlier" for Pirrotta, or re-order (§1.5).

Nothing in the document requires retraction. The architecture, the evidence taxonomy, the router thesis, the Trent correction, the Josquin attribution caution, the Ockeghem anti-imitation correction, and the faburden/fauxbourdon separation are all consistent with the current state of the field.
