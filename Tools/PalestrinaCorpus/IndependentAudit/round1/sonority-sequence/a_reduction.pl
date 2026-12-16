#!/usr/bin/perl
# Audit sonority-sequence / §18.1 : the reduction.
#  - skeleton_exceptions.csv : total and by GrammarKind
#  - skeleton_entries.csv    : entry count, files, pauses, same-class across a pause
#  - short-sonority rule     : absorption count under several candidate definitions;
#                              writes the best-matching absorbed skeleton for scripts c/d
#  - cross-check             : dissonance_events.csv (2026-10-24 vintage) kind counts per file
#                              against skeleton_exceptions.csv (2026-08-19 vintage)
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-sequence";

# ---- exceptions ----
open my $X, '<', "$R/skeleton_exceptions.csv" or die $!;
my $h = <$X>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%xk, %xmode, %xfilekind, $xtot);
while (<$X>) { chomp; s/\r$//; my @f = split /,/; $xtot++; $xk{$f[8]}++; $xmode{$f[1]}++; $xfilekind{$f[0]}{$f[8]}++; }
close $X;
print "EXCEPTIONS total = $xtot\n";
printf "  %-18s %6d\n", $_, $xk{$_} for sort { $xk{$b} <=> $xk{$a} } keys %xk;
my $res = ($xk{neighbor}||0) + ($xk{passing}||0);
printf "  irregular-hold + other-struck + entered-from-rest + residue = %d\n", ($xk{'irregular-hold'}||0)+($xk{'other-struck'}||0)+($xk{'entered-from-rest'}||0)+$res;

# ---- entries ----
open my $E, '<', "$R/skeleton_entries.csv" or die $!;
$h = <$E>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (@ent, %files, %mode_of, $pauses, $samePause, $firstFalse, $firstTrue);
my ($prevFile, $prevClass) = ('', '');
while (<$E>) {
  chomp; s/\r$//; my @f = split /,/;
  # File,Mode,Class,RootPc,RootBasis,StartTick,DurTicks,Statements,PauseBefore
  push @ent, [@f];
  $files{$f[0]}++; $mode_of{$f[0]} = $f[1];
  if ($f[0] ne $prevFile) { if ($f[8] eq 'True') { $firstTrue++ } else { $firstFalse++ } }
  elsif ($f[8] eq 'True') { $pauses++; $samePause++ if $f[2] eq $prevClass; }
  ($prevFile, $prevClass) = ($f[0], $f[2]);
}
close $E;
printf "ENTRIES total = %d ; files = %d ; pauses (PauseBefore=True, not first of file) = %d ; first-of-file PauseBefore True/False = %d/%d\n",
  scalar(@ent), scalar(keys %files), $pauses||0, $firstTrue||0, $firstFalse||0;
printf "  same class on both sides of a general pause = %d\n", $samePause||0;
printf "  transitions (entries - files - pauses) = %d\n", scalar(@ent) - scalar(keys %files) - ($pauses||0);

# ---- short-sonority rule ----
# runs: split by file and by PauseBefore=True
my @runs; { my @cur; my $pf = '';
  for my $e (@ent) { if ($e->[0] ne $pf || $e->[8] eq 'True') { push @runs, [@cur] if @cur; @cur = (); } push @cur, $e; $pf = $e->[0]; }
  push @runs, [@cur] if @cur; }
printf "  runs (pause-delimited) = %d\n", scalar @runs;

sub absorb {
  my ($runs, $thr_le, $cascade, $stmt_mode, $collect) = @_;
  # $thr_le: 1 => dur <= 384 is short ; 0 => dur < 384 is short
  # $cascade: 1 => a merged entry may itself be absorbed later (stack re-check); 0 => merged entries are immune
  # $stmt_mode: 's13' => statements of merged = S1+S3 ; 's123' => S1+S2+S3
  my ($absorbed, %hist, @outall) = (0);
  for my $run (@$runs) {
    my @st;
    for my $e (@$run) {
      push @st, [ $e->[0], $e->[1], $e->[2], $e->[3], $e->[4], $e->[5], $e->[6], $e->[7], $e->[8], 0 ];  # [9] = merged flag
      while (@st >= 3) {
        my ($a, $b, $c) = @st[-3, -2, -1];
        my $short = $thr_le ? ($b->[6] <= 384) : ($b->[6] < 384);
        last unless $short && $a->[2] eq $c->[2];
        last if !$cascade && $b->[9];
        my $stm = $stmt_mode eq 's123' ? $a->[7] + $b->[7] + $c->[7] : $a->[7] + $c->[7];
        my $m = [ $a->[0], $a->[1], $a->[2], $a->[3], $a->[4], $a->[5], $a->[6] + $b->[6] + $c->[6], $stm, $a->[8], 1 ];
        splice @st, -3, 3, $m; $absorbed++;
      }
    }
    push @outall, @st if $collect;
    $hist{$_->[7]}++ for @st;
  }
  return ($absorbed, \%hist, \@outall);
}

# file's short-absorbed histogram for comparison
my %fileHist; open my $SH, '<', "$R/statement_histogram.csv" or die $!; <$SH>;
while (<$SH>) { chomp; s/\r$//; my @f = split /,/; $fileHist{$f[0]}{$f[1]} = $f[2]; } close $SH;

my $best; my $bestScore = -1;
for my $thr (0, 1) { for my $cas (1, 0) { for my $sm ('s13', 's123') {
  my ($n, $hist) = absorb(\@runs, $thr, $cas, $sm, 0);
  my $entries = 0; $entries += $_ for values %$hist;
  my $match = 1; my $diffs = 0;
  for my $s (keys %{$fileHist{'short-absorbed'}}) { $diffs++ if ($hist->{$s}||0) != $fileHist{'short-absorbed'}{$s}; }
  for my $s (keys %$hist) { $diffs++ if !exists $fileHist{'short-absorbed'}{$s}; }
  printf "  variant thr=%s cascade=%d stmts=%-4s : absorbed = %6d ; entries left = %6d ; histogram rows differing from statement_histogram.csv = %d\n",
    ($thr ? '<=384' : '<384 '), $cas, $sm, $n, $entries, $diffs;
  my $score = ($n == 15461 ? 1000 : 0) - $diffs;
  if ($score > $bestScore) { $bestScore = $score; $best = [$thr, $cas, $sm]; }
}}}
printf "  best variant: thr=%s cascade=%d stmts=%s\n", ($best->[0] ? '<=384' : '<384'), $best->[1], $best->[2];
my ($n, $hist, $out) = absorb(\@runs, @$best, 1);
open my $O, '>', "$OUT/absorbed_entries.csv" or die $!;
print $O "File,Mode,Class,RootPc,RootBasis,StartTick,DurTicks,Statements,PauseBefore\n";
print $O join(',', @{$_}[0..8]), "\n" for @$out;
close $O;
printf "  wrote %d absorbed-skeleton entries to absorbed_entries.csv (absorbed %d)\n", scalar(@$out), $n;
print "  my short-absorbed statement histogram vs file:\n";
for my $s (sort { $a <=> $b } keys %{{ %$hist, %{$fileHist{'short-absorbed'}} }}) {
  printf "    %2d : mine %6d  file %6d\n", $s, $hist->{$s}||0, $fileHist{'short-absorbed'}{$s}||0;
}

# ---- cross-check against dissonance_events.csv (today's vintage) ----
open my $D, '<', "$R/dissonance_events.csv" or die $!;
$h = <$D>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%dk, %dfilekind);
while (<$D>) { chomp; s/\r$//; my @f = split /,/; $dk{$f[11]}++; $dfilekind{$f[0]}{$f[11]}++; }
close $D;
print "DISSONANCE_EVENTS (2026-10-24) by Kind:\n";
printf "  %-20s %6d\n", $_, $dk{$_} for sort { $dk{$b} <=> $dk{$a} } keys %dk;
printf "  deleted-shape total (passing+neighbor+escape+cambiata+anticipation) = %d ; minus the 155+94 residue = %d  (doc 42,339)\n",
  $dk{passing}+$dk{neighbor}+$dk{escape}+$dk{cambiata}+$dk{anticipation},
  $dk{passing}+$dk{neighbor}+$dk{escape}+$dk{cambiata}+$dk{anticipation}-$res;
printf "  substituted total (suspension+appoggiatura) = %d (doc 31,785)\n", $dk{suspension}+$dk{appoggiatura};
printf "  exception-kind total (irregular-hold+other-struck+entered-from-rest) = %d (+ residue %d = %d) (doc 38,238)\n",
  $dk{'irregular-hold'}+$dk{'other-struck'}+$dk{'entered-from-rest'}, $res, $dk{'irregular-hold'}+$dk{'other-struck'}+$dk{'entered-from-rest'}+$res;
print "  per-file differences for the exception kinds (dissonance_events minus skeleton_exceptions):\n";
for my $kind ('irregular-hold', 'other-struck', 'entered-from-rest') {
  my %diff; my $sum = 0;
  for my $f (keys %{{ map { $_ => 1 } (keys %dfilekind, keys %xfilekind) }}) {
    my $d = ($dfilekind{$f}{$kind}||0) - ($xfilekind{$f}{$kind}||0);
    if ($d) { $diff{$f} = $d; $sum += $d; }
  }
  printf "    %-18s files differing = %d, net = %d\n", $kind, scalar(keys %diff), $sum;
  printf "      %+d  %s\n", $diff{$_}, $_ for (sort { abs($diff{$b}) <=> abs($diff{$a}) } keys %diff)[0..(keys %diff > 8 ? 7 : keys(%diff)-1)];
}
# the motet's own share of each kind today
my $motet = (grep { /Sicut_cervus/ } keys %dfilekind)[0];
print "  motet ($motet) kinds today: ", join(', ', map { "$_=$dfilekind{$motet}{$_}" } sort keys %{$dfilekind{$motet}}), "\n";
print "  motet skeleton exceptions (Aug): ", join(', ', map { "$_=$xfilekind{$motet}{$_}" } sort keys %{$xfilekind{$motet}||{}}), "\n";
