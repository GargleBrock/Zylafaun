# Round 2 — adversarial verification of the round-1 findings (ISS-166, 2026-10-24)

A round-1 auditor has reported findings against a section of the measurement documents. Your job
is the second adversarial round the documents' own standard requires: take each finding and try
to REFUTE it. A finding becomes a defect only if it survives you.

## Rules

- The rules of independence in `../round1/AUDIT_BRIEF.md` bind you too: raw CSVs only, your own
  Perl, no analyzer source, no analyzer reports, no version-control commands. Read that brief
  first.
- Read the round-1 REPORT (`../round1/<name>.md`) — its Findings list and the table rows it
  cites — but do NOT read the round-1 auditor's scripts (`../round1/<name>/`). Your code must be
  your own, written from the document's words and the CSV columns, so that a shared
  misreading cannot pass twice.
- Keep your scripts in `round2/<name>/`.

## For each finding

1. Restate in one sentence what the document says and what the auditor says.
2. Recompute the figure(s) yourself. Where the auditor says a figure is DEFINITION-DEPENDENT,
   try the definitions named and at least one more plausible one.
3. Look for a reading under which the document is right: a different population, denominator,
   unit, rounding, or vintage (the motet Sicut cervus was re-read in original values on
   2026-10-24; a figure may equal the count with that movement's rows excluded or in the old
   frame — test that where the auditor claims it).
4. Verdict: CONFIRMED (the document is wrong as printed, under every reasonable reading),
   REFUTED (the document is right; say exactly how the auditor erred), or UNDECIDED (the
   document does not pin down a definition and reasonable readings disagree; name them).
5. Severity: agree or disagree with the auditor's MATERIAL / MINOR call, with one sentence why.
   MATERIAL means a reader relying on the printed figure would conclude something different.

## Report

Write `round2/<name>.md`: one block per finding (restatement, your recomputation, verdict,
severity, one plain-language sentence a non-programmer can follow), then a summary table
`finding # | verdict | severity`. Return the summary table and any finding you REFUTED, with the
reason, in your final message.
