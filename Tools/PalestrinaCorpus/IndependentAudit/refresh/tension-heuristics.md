# Refresh change log — `Design, etc/PALESTRINA_TENSION_HEURISTICS.md` (T)

His ruling of 2026-10-24 (`IndependentAudit/REFRESH_BRIEF.md`): refresh every stale count and share
to today's data, in place. Applied to T: the staleness rows TN-3, TN-5, TN-12 (and TN-9 as far as it
concerns T's own block counts, which TN-3 already covers), plus the correction of §1.3's
re-derivation claim. Nothing else in T was touched (not TN-1, 2, 4, 6–8, 10, 11, 13–16, not RP-7,
not RP-8).

**Line numbers.** "before" is the line in T as it stood before this refresh (the numbering the
ledger cites); "after" is the same line now. The §1.3 sentence adds five lines, so every later line
sits five lower.

**Sources.** Every new value is taken from a round-2 report; no recomputation was needed, so there
is no script folder. R2-T = `round2/tension.md`; R2-RP = `round2/requote-and-prose.md`.

| line (before → after) | ledger ID | old text | new text | source |
|---|---|---|---|---|
| 125 → 125–130 | TN-3, TN-5, TN-12 (the verifier's note under the tension block; R2-T Finding 16) | `statistics of T10. All agreed with the analyzer.` | `` statistics of T10. All agreed with the analyzer. Not every figure was re-quoted after the 2026-10-24 re-run of §1.1, however: seven in §2, §3 and §5 — the counts of evaded kernels, spans, other-struck and escape events and full-window blocks, the gap p90 and the excursion rate — still printed values that the re-run's files do not give, and are missing from §1.1's list of moved figures. They were refreshed on 2026-10-24 after the ISS-166 independent audit (`Tools\PalestrinaCorpus\IndependentAudit\LEDGER.md`, rows TN-3, TN-5 and TN-12). `` | R2-T Findings 3, 5, 12, 16; LEDGER tension block |
| 222 → 227 | TN-3 | `there are 16,725` evaded ones besides | `there are 16,727` evaded ones besides | R2-T Finding 3 (evaded rows 16,727); R2-RP Finding 9 |
| 249 → 254 | TN-3 | `**7,056 spans** between` | `**7,053 spans** between` | R2-T Finding 3 (spans 4–64 q: 7,053) |
| 296 → 301 | TN-12 | `\| flat 11.5 \| 68,030 \| 28.4 \|` | `\| flat 11.5 \| 68,030 \| 28.3 \|` | R2-T Finding 12 (28.331 per 100 minims) |
| 306 → 311 | TN-5 | `quarter, p90 12.5 quarters.` | `quarter, p90 13 quarters.` | R2-T Finding 5 (13 under nearest-rank, type 7 and type 6) |
| 351 → 356 | TN-3 (also RP-10) | `\| other-struck \| 1,543 \|` | `\| other-struck \| 1,542 \|` | R2-T Findings 2 and 3; R2-RP Finding 10 |
| 353 → 358 | TN-3 (also RP-10) | `\| escape \| 1,501 \|` | `\| escape \| 1,502 \|` | R2-T Findings 2 and 3; R2-RP Finding 10 |
| 364 → 369 | TN-3, TN-9 (also RP-9) | `**7,700** chordal blocks` | `**7,710** chordal blocks` | R2-T Findings 3 and 9; R2-RP Finding 9 |
| 423 → 428 (T3) | TN-12 | `28.4 excursions per 100 minims` | `28.3 excursions per 100 minims` | R2-T Finding 12 |
| 475 → 480 (T8) | TN-3 | `Over 7,056 spans` | `Over 7,053 spans` | R2-T Finding 3 |
| 517 → 522 (T12) | TN-3, TN-9 | `over 7,700 blocks;` | `over 7,710 blocks;` | R2-T Findings 3 and 9 |
| 641 → 646 (§5 caveat 4) | TN-3 (same figure as line 222; outside the ledger's cited lines) | `16,725 evaded preparations` | `16,727 evaded preparations` | R2-T Finding 3 |

## Checked and left unchanged

- **63.0% evaded** (lines 223 and 642 before): 16,727 / (16,727 + 9,806) = 63.04%, prints 63.0%
  as before (R2-T Finding 3). The 9,806 completed cadences are current.
- **Median 28 quarters** of the spans (lines 250 and 475 before): 28 over 7,053 (R2-RP Finding 18).
- **"These are the same numbers"** (line 300 before), against the old corpus's 28.3: with the rate
  now 28.3 it is exactly true, so no wording change was needed. T holds no "beats the old 28.3 by a
  tenth" text; that phrase is the round-1 auditor's reading of 28.4 against 28.3, and it falls with
  the refresh without any edit.
- **14.2 per 100 quarters** (line 302 before): today 14.165, prints 14.2 — unchanged.
- **The other columns** of the other-struck and escape rows (median duration, mean, median, above
  11.5) all reproduce today (R2-T Finding 2).
- **25.5% block time** (line 372 before): current (R2-RP Finding 9); TN-9's citation of it needs
  nothing.
- **§1.1's list of moved figures** (lines 64–72) was not edited; the new §1.3 sentence says the
  seven refreshed figures are missing from it.
- **Line 609's "12.5"** is a ceiling value in §4(c), not the gap p90; untouched.
