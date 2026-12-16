#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`.
# Finding 1: recount the §2 figures from today's cadences.csv, then test the
#   round-1 explanation (figures predate the 2026-10-24 re-run) by (a) removing
#   the motet's rows and (b) putting the motet's rows back into their OLD frame:
#   SuspLenQ halved, ornament units halved, beat 5 -> beat 3 (4/4 bar of 768).
# Finding 2: phrase counts at thresholds 96/192/384 from the within-voice gaps in
#   notes.csv, today and with the motet's gaps halved (old frame).
# Finding 11: the 2-3 rows with CantizansAbove = True; the Name letters in notes.csv.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub rd { my $f = shift; open my $in, '<', "$R/$f" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h; return ($in, \%c) }
sub pct { my ($a,$b) = @_; sprintf '%.2f%%', 100*$a/$b }

# ---------- Finding 1 ----------
my ($in, $c) = rd('cadences.csv');
my (%T, %K, %O);   # T = today (all rows), K = kern only (motet excluded), O = old frame (motet rows re-framed)
my @motet;         # the motet's rows, for printing
sub tally {
  my ($H, $pop, $slen, $beat, $orn, $pf, $fs, $evk, $bm) = @_;
  $H->{"pop|$pop"}++;
  if ($pop eq 'susp') {
    $H->{"slen|$slen"}++;
    $H->{"beat|$beat"}++;
    $H->{'orn|-1:4'}++ if $orn eq '-1:4';
    $H->{'orn|-2:4'}++ if $orn eq '-2:4';
    $H->{'orn|plain'}++ if $orn eq '-1:4' || $orn eq '-2:4';
  }
  if ($pop eq 'plain') { $H->{'plain|pf-or-stop'}++ if $pf eq 'True' || $fs eq 'True' }
  if ($pop eq 'evaded') { $H->{"evk|$evk"}++; $H->{'evk|lower-leaps(any)'}++ if $evk =~ /^lower-leaps/ }
}
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my ($file,$tick,$meas,$beat,$ev,$evk,$susp,$slen,$orn,$pf,$fs,$bm) = @r[$c->{File},$c->{Tick},$c->{Measure},$c->{Beat},$c->{Evaded},$c->{EvasionKind},$c->{Susp},$c->{SuspLenQ},$c->{Ornament},$c->{PhraseFinal},$c->{FullStop},$c->{BassMotion}];
  my $isM = $file !~ /\.krn$/;
  my $pop = $ev eq 'True' ? 'evaded' : ($susp eq 'None' ? 'plain' : 'susp');
  tally(\%T, $pop, $slen, $beat, $orn, $pf, $fs, $evk, $bm);
  if (!$isM) { tally(\%K, $pop, $slen, $beat, $orn, $pf, $fs, $evk, $bm); tally(\%O, $pop, $slen, $beat, $orn, $pf, $fs, $evk, $bm) }
  else {
    push @motet, [$pop, $tick, $meas, $beat, $susp, $slen, $orn, $pf, $fs, $evk, $bm];
    # old frame: ticks halved -> suspension length in quarters halved, ornament units halved,
    # the 4/2 bar of 8 quarters becomes a 4/4 bar of 4: beat b -> (b-1)/2 + 1
    my $oslen = $slen / 2;
    my $obeat = ($beat - 1) / 2 + 1;
    my $oorn = join ' ', map { my ($p,$u) = split /:/; "$p:" . $u/2 } split / /, $orn;
    tally(\%O, $pop, $oslen, $obeat, $oorn, $pf, $fs, $evk, $bm);
  }
}
close $in;
print "== FINDING 1: cadences.csv recounts.  T = today, K = motet rows excluded, O = motet rows in the OLD frame\n";
printf "motet rows: %d  (susp %d, plain %d, evaded %d)\n", scalar(@motet), (scalar grep { $_->[0] eq 'susp' } @motet), (scalar grep { $_->[0] eq 'plain' } @motet), (scalar grep { $_->[0] eq 'evaded' } @motet);
my @keys = ('pop|susp','pop|plain','plain|pf-or-stop','pop|evaded','evk|cantizans-deflected','evk|lower-voice-rests','evk|lower-leaps(any)','evk|lower-steps-up','evk|lower-restruck','slen|2','slen|1','beat|1','beat|5','beat|3','orn|-1:4','orn|-2:4','orn|plain');
my %doc = ('pop|susp'=>9806,'pop|plain'=>44757,'plain|pf-or-stop'=>7065,'pop|evaded'=>16725,'evk|cantizans-deflected'=>5124,'evk|lower-voice-rests'=>3867,'evk|lower-leaps(any)'=>3866,'evk|lower-steps-up'=>2442,'evk|lower-restruck'=>1168,'beat|1'=>6083,'beat|5'=>3640,'orn|-1:4'=>6904,'orn|-2:4'=>1278);
printf "%-26s %8s %8s %8s %8s\n", 'figure', 'doc', 'today', 'no-motet', 'old-frame';
for my $k (@keys) { printf "%-26s %8s %8d %8d %8d\n", $k, (defined $doc{$k} ? $doc{$k} : '-'), $T{$k}//0, $K{$k}//0, $O{$k}//0 }
my $N = $T{'pop|susp'};
print "\nshares over 9,806 (denominator today = $N):\n";
for my $k ('slen|2','slen|1','orn|plain') { printf "%-12s doc %s   today %s   no-motet-numerator %s   old-frame %s\n", $k, ($k eq 'slen|2' ? '91.8%' : $k eq 'slen|1' ? '8.0%' : '83.4%'), pct($T{$k},$N), pct($K{$k},$N), pct($O{$k},$N) }
printf "arrival on strong minim (beat 1 or 5): doc 99.2%%   today %s   old-frame %s\n", pct($T{'beat|1'}+$T{'beat|5'},$N), pct($O{'beat|1'}+$O{'beat|5'},$N);
printf "downbeat : mid-bar ratio: doc 1.67   today %.2f   old-frame %.2f\n", $T{'beat|1'}/$T{'beat|5'}, $O{'beat|1'}/$O{'beat|5'};
printf "evasion share: doc 63.0%%   today %s   (16,725 vs 9,806 would be %s)\n", pct($T{'pop|evaded'}, $T{'pop|evaded'}+$N), pct(16725, 16725+9806);
print "\nthe motet's completed suspension cadences today:\n";
printf "  tick %6d  m.%3d beat %s  %-9s len %-4s orn %-20s bass %s\n", @{$_}[1,2,3,4,5,6,10] for grep { $_->[0] eq 'susp' } @motet;

# ---------- Finding 2 ----------
my %gapT; my %gapM; my $voices = 0;
my ($nin, $nc) = rd('notes.csv');
my (%last);
while (my $l = <$nin>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my ($file,$rank,$on,$dur) = @r[$nc->{File},$nc->{Rank},$nc->{OnTick},$nc->{DurTicks}];
  my $k = "$file|$rank";
  if (!exists $last{$k}) { $voices++ }
  else { my $g = $on - $last{$k}; if ($g > 0) { if ($file =~ /\.krn$/) { $gapT{$g}++ } else { $gapM{$g}++ } } }
  $last{$k} = $on + $dur;
}
close $nin;
print "\n== FINDING 2: phrase counts = voices ($voices) + within-voice gaps >= threshold\n";
for my $th (96, 192, 384) {
  my $today = $voices; my $old = $voices;
  for my $g (keys %gapT) { $today += $gapT{$g} if $g >= $th; $old += $gapT{$g} if $g >= $th }
  for my $g (keys %gapM) { $today += $gapM{$g} if $g >= $th; $old += $gapM{$g} if $g/2 >= $th }
  printf "threshold %4d: today %d   old frame (motet gaps halved) %d\n", $th, $today, $old;
}
print "motet gaps < 768 today (would have been < 384 in the old frame): ", join(', ', map {"$_ x$gapM{$_}"} sort { $a <=> $b } grep { $_ < 768 } keys %gapM), "\n";
print "kern gaps in [192,383]: ", join(', ', map {"$_ x$gapT{$_}"} sort { $a <=> $b } grep { $_ >= 192 && $_ < 384 } keys %gapT), "\n";

# ---------- Finding 11 ----------
print "\n== FINDING 11\n";
($in, $c) = rd('cadences.csv');
my (%tt);
while (my $l = <$in>) { $l =~ s/\r?\n$//; my @r = split /,/, $l, -1; next unless $r[$c->{Evaded}] eq 'False' && $r[$c->{Susp}] eq 'TwoThree'; $tt{$r[$c->{CantizansAbove}]}++ }
close $in;
printf "completed 2-3 cadences: CantizansAbove=True %d, False %d (total %d)\n", $tt{True}//0, $tt{False}//0, ($tt{True}//0)+($tt{False}//0);
