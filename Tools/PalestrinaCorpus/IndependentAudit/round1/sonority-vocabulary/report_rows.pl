#!/usr/bin/perl
# Builds the row table of the audit report from the recomputed values (taken from census_out.txt,
# transitions_out.txt, sevenths_out.txt, explore.pl) and applies the brief's tolerance rules:
#   pct   : AGREES when |printed - recomputed| <= 0.1 point; else DIFFERS
#   count : AGREES when equal; else DIFFERS
#   text  : verdict given explicitly
# A row may force a verdict with the 6th element. Prints markdown rows and a tally.
use strict; use warnings;
my @R;   # [line, claim, recomputed, kind, note, forced_verdict]
sub r { push @R, [@_]; }

# ---------------- 15.0 / 15.1 ----------------
r(1760, '248 distinct figures occur', 248, 'count', 'figure = distinct nonzero semitone intervals above the lowest sounding pitch, mod 12, per slice');
r(1770, 'figures holding at least 0.7% of sounding time: 17', 17, 'count', '17th = bare 4th at 0.7195%; 18th = 3,7,10 at 0.5457%; caption now matches the table');
r(1770, 'those 17 hold 87.66%', 87.66, 'pct', 'sum of the 17 shares, ticks / 92,209,728 sounding ticks');
my @t = (
 ['4,7',    29.02, 29.0175, 71392, 71392, 81.3, 81.34, 76.86, 18.1, 18.11, 2, 2],
 ['3,7',    15.76, 15.7496, 45523, 45523, 82.7, 82.72, 78.51, 16.9, 16.95, 2, 2],
 ['4',       5.82,  5.8270, 16426, 16425, 80.0, 79.98, 75.15, 19.2, 19.25, 2, 2],
 ['3',       5.66,  5.6574, 16574, 16572, 80.8, 80.81, 76.68, 18.8, 18.80, 2, 2],
 ['5,7',     5.16,  5.1635, 14475, 14475, 87.7, 87.73, 81.19, 12.3, 12.26, 2, 2],
 ['3,8',     4.91,  4.9170, 14375, 14375, 86.0, 86.03, 81.34, 13.8, 13.84, 2, 2],
 ['4,9',     4.68,  4.6759, 14118, 14118, 79.8, 79.80, 74.85, 20.1, 20.12, 2, 2],
 ['7',       4.13,  4.1342, 11703, 11701, 63.6, 63.62, 55.79, 35.5, 35.54, 2, 2],
 ['(none)',  2.97,  2.9682,  5770,  5768, 28.0, 28.02, 32.84, 70.2, 70.26, 2, 2],
 ['3,9',     1.97,  1.9705,  5803,  5803, 63.5, 63.46, 57.59, 36.5, 36.54, 2, 2],
 ['9',       1.63,  1.6259,  4829,  4829, 73.2, 73.14, 68.25, 26.8, 26.81, 2, 2],
 ['8',       1.51,  1.5115,  4363,  4361, 80.3, 80.27, 75.35, 19.5, 19.55, 2, 2],
 ['3,10',    1.09,  1.0872,  3530,  3530, 87.7, 87.62, 81.44, 12.3, 12.38, 1, 1],
 ['2,7',     1.05,  1.0519,  5236,  5236, 15.5, 15.51, 12.13, 84.5, 84.49, 1, 1],
 ['5,8',     0.84,  0.8403,  2558,  2558, 73.9, 73.93, 66.11, 25.9, 25.87, 2, 2],
 ['5,9',     0.74,  0.7454,  2364,  2364, 68.7, 68.71, 60.66, 31.0, 30.93, 2, 2],
 ['5',       0.72,  0.7195,  2952,  2952, 39.2, 39.16, 30.08, 60.7, 60.69, 1, 1],
);
my $line = 1775;
for my $x (@t) { my ($f,$sh,$msh,$sl,$msl,$st,$mst,$est,$on,$mon,$md,$mmd) = @$x;
    r($line, "$f share $sh%", sprintf('%.4f', $msh), 'pct', '');
    r($line, "$f slices ".commify($sl), $msl, 'count', $sl == $msl ? '' : 'the file also says '.commify($msl).'; the doc is stale against the 2026-10-24 re-run by '.($sl-$msl).' slice(s)');
    r($line, "$f struck $st%", sprintf('%.2f', $mst), 'pct', "time-weighted share of the figure's ticks in slices with >= 2 attacks; by slice count it is $est%");
    r($line, "$f one voice moves $on%", sprintf('%.2f', $mon), 'pct', 'time-weighted (Attacks == 1)');
    r($line, "$f med dur ${md}q", "${mmd}q", 'count', 'median slice duration');
    $line++; }
r(1793, '231 unlisted figures', 231, 'count', '');
r(1793, 'unlisted hold 12.34%', 12.34, 'pct', '');
r(1794, 'figures between 0.10% and 0.7%: 39', 39, 'count', '');
r(1794, 'those 39 hold 9.53%', 9.53, 'pct', '');
r(1795, '3,7,10 0.55%', 0.5457, 'pct', ''); r(1795, '4,7,11 0.51%', 0.5059, 'pct', '');
r(1796, '2,4,7 0.49%', 0.4900, 'pct', ''); r(1796, '2,3,7 0.49%', 0.4864, 'pct', ''); r(1796, '3,5 0.43%', 0.4330, 'pct', '');
r(1796, 'figures below 0.10%: 192', 192, 'count', '17 + 39 + 192 = 248');
r(1797, 'those 192 hold 2.81%', 2.81, 'pct', '');
r(1798, 'caption history: until 2026-08-16 claimed "everything above 0.10%"', 'caption now reads "at least 0.7%" and is right', 'text', 'the specific check asked for: 17 figures >= 0.7% holding 87.66%; the 39 figures of the 0.10-0.7 band are described in the prose', 'AGREES');
r(1801, 'T 58.2%', 58.17, 'pct', 'by figure (10 triad figures) and by the slices.csv Class column alike');
r(1801, 'X 18.5%', 18.47, 'pct', ''); r(1801, 'D-imperfect 14.6%', 14.62, 'pct', ''); r(1801, 'D-open 4.9%', 4.85, 'pct', '');
r(1802, 'U 3.0%', 2.97, 'pct', ''); r(1802, 'D-dissonant 0.9%', 0.91, 'pct', '');
r(1802, '"§6.1 exactly, to the decimal"', 'section 6.1 prints 58.2 / 18.5 / 14.6 / 4.9 / 3.0 / 0.9', 'text', 'quote agrees with section 6.1 as printed', 'AGREES');
r(1803, 'figures making up T: 10', 10, 'count', '4,7 3,7 3,8 4,9 5,8 5,9 3,6 3,9 6,9 4,8');
r(1803, '226 make up X', 226, 'count', '');
r(1807, 'root-position major + minor 44.8%', 44.77, 'pct', '');
r(1809, 'six figures hold 65.9%', 65.84, 'pct', 'exact sum is 65.84 -> 65.8; the doc summed the rounded shares (65.85); inside tolerance');
r(1810, '6/4 both 1.58%', 1.5857, 'pct', 'exact sum 1.586 -> 1.59; the doc summed the rounded shares; inside tolerance');
r(1810, 'bare 4th 0.72%', 0.7195, 'pct', '');
r(1812, '5,7 is the fifth most common figure, ahead of both 6/3 triads', 'rank 5 (after 4,7 / 3,7 / 4 / 3); 3,8 and 4,9 rank 6 and 7', 'text', '', 'AGREES');
r(1813, '5,7 5.16% of sounding time', 5.1635, 'pct', ''); r(1813, '5,7 struck 87.7% of the time', 87.73, 'pct', 'time-weighted, as the words "of the time" say');
r(1814, '5,7 median duration one minim', '2q = one minim', 'text', '', 'AGREES');

# ---------------- 15.2 ----------------
my %bd = (
 '4,7'  => [33.52, 1.27, 4.05, 8.70, 0.25, 18.85, 0.02, 16.31, 4.94, 0.67, 11.40, 0.02],
 '3,7'  => [28.30, 0.00, 14.77, 0.08, 2.91, 18.35, 0.00, 22.75, 0.00, 9.17, 3.66, 0.02],
 '5,7'  => [24.81, 0.00, 16.80, 2.71, 1.37, 7.31, 0.00, 39.23, 0.30, 2.82, 4.64, 0.02],
 '3,9'  => [11.46, 0.00, 30.91, 0.11, 2.18, 14.49, 0.00, 17.63, 0.00, 17.35, 5.69, 0.18],
 '3,10' => [6.42, 0.00, 33.55, 0.06, 7.80, 5.71, 0.04, 17.88, 0.00, 24.08, 2.26, 2.21],
 '7'    => [40.12, 0.74, 5.99, 4.22, 0.92, 19.02, 0.00, 15.78, 2.10, 3.42, 7.67, 0.02],
);
my %bdoc = (
 '4,7'  => [33.5, 4.0, 8.7, 0.2, 18.8, 16.3, 4.9, 0.7, 11.4],
 '3,7'  => [28.3, 14.8, 0.1, 2.9, 18.4, 22.8, 0.0, 9.1, 3.7],
 '5,7'  => [24.8, 16.8, 2.7, 1.4, 7.3, 39.2, 0.3, 2.8, 4.6],
 '3,9'  => [11.5, 30.9, 0.1, 2.2, 14.5, 17.6, 0.0, 17.3, 5.7],
 '3,10' => [6.4, 33.6, 0.1, 7.8, 5.7, 17.9, 0.0, 24.1, 2.3],
 '7'    => [40.1, 6.0, 4.2, 0.9, 19.0, 15.8, 2.1, 3.4, 7.7],
);
my @degs = (0,2,3,4,5,7,8,9,10); my %bl = ('4,7'=>1822,'3,7'=>1823,'5,7'=>1824,'3,9'=>1825,'3,10'=>1826,'7'=>1827);
for my $f ('4,7','3,7','5,7','3,9','3,10','7') { for my $i (0..8) { my $d = $degs[$i];
    r($bl{$f}, "$f on degree $d: $bdoc{$f}[$i]", sprintf('%.2f', $bd{$f}[$d]), 'pct', $f eq '4,7' && $d == 0 ? 'final from cadences.csv (Pc - DegreeRelFinal); 3 movements without cadences take the last slice\'s bass; the file is reproduced to the tick on all 1,288 rows' : ''); } }
r(1830, 'degrees 0+5+7 take 68.6% of the major triad', 68.68, 'pct', 'exact 68.68 -> 68.7; the doc summed rounded cells; inside tolerance');
r(1830, 'degrees 0+5+7 take 69.5% of the minor triad', 69.39, 'pct', 'exact 69.39 -> 69.4; the doc summed three rounded cells (28.3 + 18.4 + 22.8) and lands 0.11 away, just outside tolerance; nothing a reader would conclude changes');
r(1831, 'bare 5th on degree 0: 40.1%', 40.12, 'pct', 'and it is the highest degree-0 share of any listed figure');
r(1833, 'diminished 6/3 on degree 2: 30.9%', 30.91, 'pct', ''); r(1833, '7/3 on degree 2: 33.6%', 33.55, 'pct', '');

# ---------------- 15.3 ----------------
my %st = (
 '4,7'  => [22.13, 28.52, 19.63, 7.54, 57.69], '3,7' => [13.03, 18.44, 15.32, 1.08, 2.86], '5,7' => [4.35, 3.70, 4.87, 45.98, 0.06],
 '3,10' => [0.98, 0.58, 0.83, 13.40, 0.04], '3,9' => [1.65, 1.41, 1.51, 0.78, 18.14], '4,9' => [3.72, 4.91, 8.84, 0.44, 7.52], '(none)' => [10.68, 1.65, 0.54, 0.01, 0.00]);
my %sdoc = (
 '4,7' => [22.1, 28.5, 19.6, 7.5, 57.7], '3,7' => [13.0, 18.5, 15.4, 1.1, 2.9], '5,7' => [4.4, 3.7, 4.9, 46.0, 0.1],
 '3,10' => [1.0, 0.6, 0.8, 13.3, 0.1], '3,9' => [1.6, 1.4, 1.5, 0.8, 18.1], '4,9' => [3.7, 4.9, 8.8, 0.5, 7.5], '(none)' => [10.7, 1.6, 0.5, 0.0, 0.0]);
my @sn = ('opening','body','approach','suspension','arrival'); my %sl = ('4,7'=>1845,'3,7'=>1846,'5,7'=>1847,'3,10'=>1848,'3,9'=>1849,'4,9'=>1850,'(none)'=>1851);
for my $f ('4,7','3,7','5,7','3,10','3,9','4,9','(none)') { for my $i (0..4) {
    my $note = ''; $note = 'overlap-weighted: each slice split at the arrival ticks and at 2/4/8 quarters before them; reproduces the file to the tick on all 911 rows' if $f eq '4,7' && $i == 0;
    $note = 'at the edge of tolerance: 13.40 printed as 13.3' if $f eq '3,10' && $i == 3;
    r($sl{$f}, "$f in $sn[$i]: $sdoc{$f}[$i]%", sprintf('%.2f', $st{$f}[$i]), 'pct', $note); } }
r(1853, 'station share opening 17.2%', 17.18, 'pct', ''); r(1853, 'body 59.6%', 59.60, 'pct', ''); r(1853, 'approach 6.8%', 6.80, 'pct', '');
r(1853, 'suspension 3.5%', 3.546, 'pct', '3,270,144 ticks'); r(1854, 'arrival 3.6%', 3.551, 'pct', '3,274,752 ticks');
r(1854, 'after the last arrival 9.3%', 9.32, 'pct', 'includes the 43 movements with no arrival at all (0.80% of time), which section 13.1 says are excluded; the doc does not say so here');
r(1856, '5,7 takes 46.0% of the suspension cell', 45.98, 'pct', ''); r(1857, 'against 3.7% of body time', 3.70, 'pct', '');
r(1857, 'a twelvefold concentration', '12.4x', 'text', '', 'AGREES');
r(1857, '3,10 takes 13.3%', 13.40, 'pct', 'edge of tolerance'); r(1858, 'against 0.6%', 0.58, 'pct', '');
r(1858, 'a twentyfold concentration', '23x (13.40 / 0.58); 22x from the printed figures', 'text', 'understated; "twentyfold" is loose rather than wrong', 'AGREES');
r(1858, 'three fifths of the suspension cell is those two figures', '59.4%', 'text', '', 'AGREES');
r(1862, 'major triad takes 57.7% of the arrival cell', 57.69, 'pct', ''); r(1862, 'twice its corpus share', '1.99x (57.69 / 29.02)', 'text', '', 'AGREES');
r(1863, 'diminished 6/3 takes 18.1% of arrival', 18.14, 'pct', ''); r(1863, 'against 1.4% of body time', 1.41, 'pct', '');
r(1865, 'section 14 concentration near cadences 2.0x', 'section 14.5 prints 2.0x', 'text', 'quote', 'AGREES');
r(1866, 'the concentration is thirteenfold', '12.9x', 'text', '', 'AGREES');
r(1868, 'unison 10.7% of opening time', 10.68, 'pct', ''); r(1868, 'against 1.6% of body time', 1.65, 'pct', '');

# ---------------- 15.4 ----------------
my @t4 = (
 [1875,'5,7',   14475,14475, 87.7,87.73,81.19, 12.3,12.26,18.80, '1 minim',2, '1 minim',2, '2 minims',4],
 [1876,'3,10',   3530, 3530, 87.7,87.62,81.44, 12.3,12.38,18.56, '1 crotchet',1, '1 minim',2, '2 minims',4],
 [1877,'2,7',    5236, 5236, 15.5,15.51,12.13, 84.5,84.49,87.87, '1 crotchet',1, '1 crotchet',1, '2 minims',4],
 [1878,'3,7,10', 2087, 2087, 58.7,58.70,45.86, 41.3,41.30,54.14, '1 crotchet',1, '1 minim',2, '2 minims',4],
 [1879,'4,7,11', 1982, 1982, 56.4,56.43,44.50, 43.6,43.57,55.50, '1 crotchet',1, '1 minim',2, '1 minim',2],
 [1880,'2,4,7',  2297, 2297, 23.5,23.56,21.16, 76.5,76.44,78.84, '1 crotchet',1, '1 crotchet',1, '1 minim',2],
 [1881,'3,5',    2181, 2181, 27.6,27.60,25.63, 72.4,72.40,74.37, '1 crotchet',1, '1 crotchet',1, '1 minim',2],
 [1882,'4,5,7',  1794, 1794,  9.7, 9.66, 8.19, 90.3,90.34,91.81, '1 crotchet',1, '1 crotchet',1, '1 minim',2],
);
for my $x (@t4) { my ($ln,$f,$ev,$mev,$st,$tw,$evs,$on,$ontw,$onev,$md,$mdq,$p9,$p9q,$mx,$mxq) = @$x;
    r($ln, "$f events ".commify($ev), $mev, 'count', 'slices carrying the figure (the figure-run count is '.($f eq '5,7' ? '14,305' : $f eq '3,10' ? '3,517' : 'within 1% of it').')');
    r($ln, "$f struck (>=2 attack) $st%", "$tw% of the figure's TIME; $evs% of its events", 'text', 'the table is headed "events" but the share is time-weighted; by event count the value is '.sprintf('%.1f', $evs), 'DEFINITION-DEPENDENT');
    r($ln, "$f one voice moves $on%", "$ontw% of time; $onev% of events", 'text', 'same weighting question', 'DEFINITION-DEPENDENT');
    r($ln, "$f med $md", "${mdq}q", 'text', '', 'AGREES'); r($ln, "$f p90 $p9", "${p9q}q (nearest rank)", 'text', '', 'AGREES'); r($ln, "$f max $mx", "${mxq}q", 'text', '', 'AGREES'); }
r(1884, 'Not one non-triadic figure in the corpus is ever formed by a release alone', '2 of 73,959 dissonant slices begin with no attack', 'text',
  'Kyrie 65 bar 50 (a release that leaves the 5/4 figure as it was) and Agnus I of Mass 73 bar 28, where two voices release out of a 2/5/7 set and leave the new dissonant figure 2,4 - a genuine counterexample; the census file itself lists 2,4 with HeldShare 0.22', 'DIFFERS (MINOR)');
r(1885, 'the held column is 0.0% for every row', '0.00-0.01% for the eight rows of the table', 'text', 'true at the printed precision (5,7 has one held slice in 14,475)', 'AGREES');
r(1889, 'struck ones: 5,7 and 3,10 at 87.7%', '87.73 / 87.62 (time); 81.2 / 81.4 (events)', 'text', '', 'DEFINITION-DEPENDENT');
r(1892, 'moved-into ones: 2,7 at 84.5%', '84.49 (time); 87.9 (events)', 'text', '', 'DEFINITION-DEPENDENT');
r(1893, '4,5,7 at 90.3%', '90.34 (time); 91.8 (events)', 'text', '', 'DEFINITION-DEPENDENT');
r(1893, '2,4,7 at 76.5%', '76.44 (time); 78.8 (events)', 'text', '', 'DEFINITION-DEPENDENT');

# ---------------- 15.5 ----------------
r(1902, 'onsets of a sonority carrying a seventh above the bass: 22,996', 22996, 'count', 'onset = first slice of a run of one bass-relative figure holding interval 10 or 11; the file\'s 22,996 rows are matched tick for tick (a stricter "new 7th where none sounded before" gives 22,169)');
r(1902, '5.53% of sounding time', 5.53, 'pct', '5,095,200 ticks');
r(1904, 'never at a movement opening, not once in 1,319 movements', '0 of 22,996 at the first slice; 0 at the first slice with 2+ voices', 'text', '', 'AGREES');
r(1905, 'at a phrase opening 444 times', '444 when any voice attacking at the onset begins a phrase; 9 when the seventh-forming voice itself must begin a phrase', 'text', 'the file\'s PhraseOpening flag is reproduced row for row under the first reading', 'DEFINITION-DEPENDENT');
r(1905, '1.9% of its onsets', 1.93, 'pct', '444 / 22,996');
r(1906, '43.9% struck with the seventh-forming voice attacking', 43.93, 'pct', 'a note at interval 10 or 11 above the bass attacks at the onset tick; reproduces the file\'s Unprepared flag on all 22,996 rows');
r(1906, '10,102 of them', 10102, 'count', '');
r(1908, 'that file is 2.5 MB', '2,488,858 bytes', 'text', '', 'AGREES');
r(1912, 'onsets on the crotchet (of 22,996): 16,472', 16472, 'count', 'Beat not in {1,3,5,7} (in 3/2 movements beat 5 counts as weak, not strong)');
r(1912, '5,297 on the strong minim', 5297, 'count', ''); r(1913, '1,227 on the weak minim', 1227, 'count', '');
r(1917, 'falls from 5.53% to 3.79%', 3.79, 'pct', 'rebuilt timeline from notes.csv minus the 42,590 ornament notes; 3.79% of the canonical and of the raw sounding time alike');
r(1918, 'the removal takes away 31.4% of it', 31.44, 'pct', '');
r(1918, 'two thirds survive', '68.6%', 'text', '', 'AGREES');

# ---------------- 15.6 ----------------
r(1933, 'passing 32,023', 32025, 'count', 'dissonance_events.csv Kind = passing; section 4.0.1 prints 32,025; the doc is stale here by 2');
r(1933, 'neighbor 7,944', 7944, 'count', ''); r(1933, 'escape 1,502', 1502, 'count', 'section 4.0.1 prints 1,501 for the same class - the two sections disagree; the file says 1,502');
r(1933, 'cambiata 659', 659, 'count', ''); r(1933, 'anticipation 460', 460, 'count', '');
r(1933, 'total 42,588 tones', 42590, 'count', 'each event is one distinct note (42,590 keys match 42,590 notes one to one), so "tones" is right; the total is stale by 2');
r(1937, '21,706 sandwich collapses', '21,696 (chained A-X-A-X-A) / 21,686 (single pass)', 'text', 'not carried by any file; my run and transition counts match today\'s file exactly, so the 10 missing collapses are most likely the 2026-10-24 re-read of the motet', 'DIFFERS (MINOR)');
r(1940, '147 general-pause crossings', 146, 'count', 'the file\'s canonical general-pause row has 146; stale by 1');
r(1942, '205,424 canonical runs', 205432, 'count', 'runs - 1,319 movements + 146 pauses = 204,259 transitions, the file\'s total; stale by 8');
r(1942, '204,252 canonical transitions', 204259, 'count', 'the file\'s canonical total is 204,259; stale by 7');
r(1942, '220,101 raw runs', 220109, 'count', 'reproduced only WITH the sandwich collapse applied (23,590 collapses); without it the raw stream has 267,289 runs; stale by 8');
r(1942, '218,917 raw transitions', 218924, 'count', 'the file\'s raw total is 218,924 and is reproduced only with the sandwich applied; without it 266,104');
my @mrows = (
 [1949,'major triad',   [28.1,23.5,9.5,6.7,7.8,4.1,2.0,1.5,16.7], [28.1,23.5,9.5,6.7,7.8,4.1,2.0,1.5,16.7], 53872, 53877],
 [1950,'minor triad',   [27.2,19.3,5.3,8.9,10.0,5.2,0.9,4.5,18.7], [27.2,19.3,5.3,8.9,10.0,5.2,0.9,4.5,18.65], 41790, 41793],
 [1951,'3rd/6th maj',   [23.9,15.3,7.2,11.0,11.7,5.2,7.3,0.8,17.6], [23.9,15.3,7.2,11.0,11.7,5.2,7.3,0.8,17.6], 20588, 20589],
 [1952,'3rd/6th min',   [16.3,16.0,12.1,8.6,14.4,6.0,9.3,1.1,16.4], [16.3,16.0,12.1,8.6,14.4,6.0,9.3,1.1,16.4], 18982, 18983],
 [1953,'bare 5th/4th',  [20.1,14.9,25.1,19.6,4.3,6.3,3.4,0.7,5.7], [20.1,14.9,25.1,19.6,4.3,6.3,3.4,0.7,5.7], 18663, 18663],
 [1954,'add-2 set',     [60.7,23.9,3.4,2.9,5.5,0.1,0.2,0.6,2.7], [60.7,23.9,3.38,2.9,5.5,0.1,0.2,0.6,2.7], 8911, 8911],
 [1955,'unison/octave', [14.0,10.9,16.5,17.0,20.5,2.8,11.0,0.3,7.0], [14.03,10.9,16.5,17.0,20.5,2.8,11.0,0.3,7.0], 7670, 7668],
 [1956,'dim triad',     [33.3,21.7,14.8,4.7,13.1,4.2,0.4,0.1,7.7], [33.3,21.7,14.8,4.7,13.14,4.15,0.4,0.07,7.7], 5874, 5874],
);
my @cols = ('-> major triad','-> minor triad','-> 3rd/6th maj','-> 3rd/6th min','-> bare 5th','-> add-2','-> unison','-> dim triad','-> other');
for my $m (@mrows) { my ($ln,$name,$doc,$mine,$n,$mn) = @$m;
    for my $i (0..8) { r($ln, "$name $cols[$i] $doc->[$i]%", $mine->[$i], 'pct', $i == 0 && $name eq 'major triad' ? 'every named cell of the canonical matrix equals the file to the count once ornament notes are matched by (File, Rank, Tick, Pitch)' : ($i == 8 ? 'other = all classes outside the eight, general pause included' : '')); }
    r($ln, "$name n = ".commify($n), $mn, 'count', $n == $mn ? '' : 'the file\'s row total is '.commify($mn).'; stale'); }
r(1958, 'every row but one sends at least 32% to a major or minor triad', 'lowest is 3rd/6th min at 32.2%; unison 24.9%', 'text', '', 'AGREES');
r(1960, 'add-2 to major triad 60.7%', 60.7, 'pct', ''); r(1960, 'diminished triad to a triad 55.0%', 55.0, 'pct', '33.3 + 21.7');
r(1961, 'the unison at 24.9%', 24.95, 'pct', '1,913 / 7,668');
r(1962, 'unison 33.5% to a third or sixth', 33.44, 'pct', 'exact 33.44 -> 33.4; the doc summed rounded cells'); r(1962, '20.5% to a bare fifth', 20.5, 'pct', '');
r(1963, 'the diminished triad never follows itself (0.1%)', '4 of 5,874 = 0.07%', 'text', '"never" with four cases, as the bracketed 0.1% concedes', 'AGREES');
r(1963, 'the add-2 set 0.1%', 0.10, 'pct', '9 of 8,911');
r(1965, 'bare 5th 44.7% to a third or sixth', 44.68, 'pct', '');
r(1968, 'root motion n = 53,333', 53339, 'count', 'triad-to-triad run pairs with the augmented triad admitted (144 pairs); 53,195 without it; the 6 extra are the motet, re-read 2026-10-24 (its own count moved 95 -> 101)');
r(1968, '5th-class 46.1%', 46.1, 'pct', 'with the augmented triad\'s root taken as the lowest pitch class of its set; 46.2 excluding augmented triads or rooting them on the bass');
r(1969, 'step 24.6%', 24.6, 'pct', ''); r(1969, '3rd-class 27.9%', 27.9, 'pct', ''); r(1969, 'tritone 1.2%', 1.2, 'pct', ''); r(1969, 'same root 0.1%', 0.1, 'pct', '');
r(1969, 'raw slices, n = 52,259', 52265, 'count', 'raw runs WITH the sandwich applied, augmented admitted; the 6 extra are the motet; the unit is runs, not slices');
r(1970, 'raw 5th-class 46.8%', 46.8, 'pct', '46.9 when augmented triads are excluded');
r(1972, 'section 6.5 cross-check 48.8% on 59,546 events', 'section 6.5 prints 48.8% / 59,546', 'text', 'quote agrees; my raw runs WITHOUT the sandwich give 48.8% on 59,461', 'AGREES');
r(1979, 'the old G row pooled 300 Mixolydian with 202 Dorian movements', '300 Mixolydian + 202 Dorian movements have final G (plus the motet)', 'text', '', 'AGREES');
r(1980, 'its 21,705 transitions', 21711, 'count', '21,610 in the 502 kern movements + 101 in the motet; with the motet\'s pre-re-read 95 the doc\'s figure is recovered exactly');
r(1981, 'a bucket is reported at >= 15 distinct works', 'cannot be checked', 'text', 'no CSV carries the Mass a movement belongs to (corpus_overlap.csv covers only the five contested Masses; the file-name number is not a Mass)', 'NOT RECOMPUTABLE');
my @modes = (
 [1986,'Dorian',    360,360, 53, 14405,14405, [47.2,23.9,27.3,1.4],[47.2,23.9,27.3,1.4]],
 [1987,'Mixolydian',346,346, 56, 13729,13729, [47.5,24.4,26.9,1.1],[47.5,24.4,26.9,1.1]],
 [1988,'Aeolian',   223,223, 54,  9327, 9327, [45.2,24.5,28.7,1.4],[45.2,24.5,28.7,1.4]],
 [1989,'Lydian',    174,174, 25,  6831, 6831, [44.2,25.3,29.6,0.8],[44.2,25.3,29.6,0.8]],
 [1990,'Ionian',     94, 94, 28,  4483, 4483, [46.6,24.6,27.7,1.2],[46.6,24.6,27.7,1.2]],
 [1991,'Phrygian',  117,117, 16,  4343, 4343, [42.8,26.8,29.2,1.0],[42.8,26.8,29.2,1.0]],
);
for my $m (@modes) { my ($ln,$name,$mov,$mmov,$w,$n,$mn,$doc,$mine) = @$m;
    r($ln, "$name $mov movements", $mmov, 'count', 'mode per file from skeleton_entries.csv');
    r($ln, "$name $w works", 'cannot be checked', 'text', 'Mass identity is not in the CSVs', 'NOT RECOMPUTABLE');
    r($ln, "$name n = ".commify($n), $mn, 'count', 'augmented triads admitted, as in the pooled figure');
    my @lab = ('5th-class','step','3rd-class','tritone'); for my $i (0..3) { r($ln, "$name $lab[$i] $doc->[$i]%", $mine->[$i], 'pct', ''); } }
r(1993, 'unclassified 4 movements', 4, 'count', ''); r(1993, 'unclassified 3 works', 'cannot be checked', 'text', '', 'NOT RECOMPUTABLE'); r(1993, 'unclassified 120 transitions', 120, 'count', '');
r(1994, 'the movement with no key signature: 95 transitions', 101, 'count', 'the MIDI motet, re-read in original values on 2026-10-24 (brief: data vintage); the pre-re-read 95 reconciles the pooled 53,333 and the G-row 21,705 exactly');
r(1996, 'spread 4.7 points', 4.7, 'pct', '47.5 - 42.8');
r(1997, 'standard errors 1.1 (Dorian, Mixolydian) and 1.9 (Phrygian)', 'section 6.2 prints 49.4% +/-1.1 and 45.7% +/-1.9', 'text', 'quote agrees', 'AGREES');
r(1998, 'about two standard errors apart', '4.7 / sqrt(1.1^2 + 1.9^2) = 2.1', 'text', '', 'AGREES');
r(1999, '20.7-point family split', '71.2 - 50.5 = 20.7 (section 6.2 / section 10 item 21)', 'text', 'quote agrees', 'AGREES');

# ---------------- 15.7 ----------------
r(2005, 'the raw-slice table (no removal, no sandwich)', 'the published raw table is reproduced exactly (218,924 transitions, all nine row totals, 1,152 cells) only when the sandwich collapse IS applied; with no removal and no sandwich the stream has 267,289 runs and 266,104 transitions', 'text', 'the description of the bound is wrong: it isolates the ornament removal only, not both filters', 'DIFFERS (MATERIAL)');
r(2008, 'the raw reading has 7% more runs', '220,109 / 205,432 = 1.071 for the table as published; 1.30 for a true no-sandwich raw', 'text', 'true of the table, not of the reading the words describe', 'AGREES');
r(2008, 'sends 23.6% of major-triad transitions to other', 23.6, 'pct', 'other measured against the RAW table\'s own eight commonest classes (4/2 set in, unison out); against the canonical eight it is 24.4%');
r(2009, 'against the canonical 16.7%', 16.7, 'pct', '');
r(2009, 'promotes the 4/2 set into the eight commonest classes, where canonically it is not', 'raw: 4/2 set 8th (5,342) above unison (4,713); canonical: 9th (4,055) below unison (7,668)', 'text', '', 'AGREES');
r(2012, '260 diminished-triad runs dissolved', 260, 'count', 'raw runs of one diminished set with no run of that set surviving the removal anywhere in their span');
r(2012, 'of 6,417 diminished-triad runs', 6417, 'count', 'maximal chains of contiguous slices with the same diminished pitch-class set; equals section 14');
r(2013, '4.1%', 4.05, 'pct', '');

# ---------------- 15.8 ----------------
r(2030, 'start-tick binning left the arrival cell holding 0.3%', 0.31, 'pct', 'binning each slice by the cell its start tick falls in');
r(2031, 'instead of 3.6%', 3.55, 'pct', 'overlap weighting');
r(2032, 'the sampled timeline agrees to a tenth of a point', 'cannot be checked', 'text', 'an internal cross-check of the analyzer; nothing in the CSVs carries it', 'NOT RECOMPUTABLE');

# ---------------- print ----------------
sub commify { my $n = reverse shift; $n =~ s/(\d{3})(?=\d)/$1,/g; return scalar reverse $n; }
my %tally; my $i = 0;
print "| # | doc line | claim as printed | recomputed | verdict | note |\n|---|---|---|---|---|---|\n";
for my $row (@R) { my ($ln,$claim,$rec,$kind,$note,$forced) = @$row; $i++;
    my $v;
    if (defined $forced) { $v = $forced; }
    elsif ($kind eq 'count') {
        # take the LAST number in the claim as the printed count
        my @nums = $claim =~ /(\d[\d,]*)/g; my $pn = $nums[-1]; $pn =~ s/,//g; my $rn = $rec; $rn =~ s/[^0-9.]//g; $v = ($pn == $rn) ? 'AGREES' : 'DIFFERS (MINOR)'; $rec = commify($rec); }
    elsif ($kind eq 'pct') { my @nums = $claim =~ /(\d+(?:\.\d+)?)/g; my $pn = $nums[-1]; $v = (abs($pn - $rec) <= 0.1 + 1e-9) ? 'AGREES' : 'DIFFERS (MINOR)'; }
    else { $v = 'AGREES'; }
    my $vk = $v; $vk =~ s/ \(.*//; $tally{$vk}++;
    print "| $i | $ln | $claim | $rec | $v | $note |\n"; }
print "\nTALLY: ", join('  ', map {"$_ = $tally{$_}"} sort keys %tally), "  (rows = $i)\n";
my $mat = grep { $_->[5] && $_->[5] =~ /MATERIAL/ } @R; print "material = $mat\n";
