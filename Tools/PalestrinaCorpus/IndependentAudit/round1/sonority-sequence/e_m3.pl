#!/usr/bin/perl
# Audit sonority-sequence / §18.5 : M3 harmonic rhythm.
#  - duration bins from skeleton_entries.csv vs harmonic_rhythm.csv ; shares ; per-mode mean and changes per breve
#  - change positions : from change_positions.csv (shares) and recomputed by mapping entry StartTick to slices.csv Beat
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";

sub bin { my $d = shift;
  return 'under-half-minim' if $d < 192; return 'half-to-minim' if $d < 384; return 'minim-to-3sm' if $d < 576;
  return '3sm-to-semibreve' if $d < 768; return 'semibreve-to-3minims' if $d < 1152; return '3minims-to-breve' if $d < 1536;
  return 'breve-to-long' if $d < 3072; return 'long-or-more'; }
my @order = ('under-half-minim','half-to-minim','minim-to-3sm','3sm-to-semibreve','semibreve-to-3minims','3minims-to-breve','breve-to-long','long-or-more');

open my $E, '<', "$R/skeleton_entries.csv" or die $!; my $h = <$E>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%bin, %binMode, %modeDur, %modeN, $tot, @ent, %fileDur, %fileN);
while (<$E>) { chomp; s/\r$//; my @f = split /,/; my $b = bin($f[6]); $bin{$b}++; $binMode{$f[1]}{$b}++; $modeDur{$f[1]} += $f[6]; $modeN{$f[1]}++; $tot++; push @ent, [@f]; $fileDur{$f[0]} += $f[6]; $fileN{$f[0]}++; }
close $E;
my %fbin; open my $H, '<', "$R/harmonic_rhythm.csv" or die $!; <$H>; while (<$H>) { chomp; s/\r$//; my @f = split /,/; $fbin{$f[0]}{$f[1]} = $f[2]; } close $H;
print "DURATION BINS (plain), mine vs harmonic_rhythm.csv summed over modes:\n";
my $diffs = 0;
for my $b (@order) { my $fs = 0; $fs += $fbin{$_}{$b}||0 for keys %fbin; printf "  %-22s %6d  (%.2f%%)   file %6d\n", $b, $bin{$b}||0, 100*($bin{$b}||0)/$tot, $fs; }
for my $m (keys %binMode) { for my $b (@order) { $diffs++ if ($binMode{$m}{$b}||0) != ($fbin{$m}{$b}||0); } }
print "  per-mode bin cells differing from file = $diffs\n";
printf "  longer than a breve (breve-to-long + long-or-more) = %d (%.2f%%)\n", ($bin{'breve-to-long'}||0)+($bin{'long-or-more'}||0), 100*(($bin{'breve-to-long'}||0)+($bin{'long-or-more'}||0))/$tot;
printf "  semibreve class (semibreve-to-3minims) = %.2f%% ; semibreve-to-breve (two bins) = %.2f%%\n", 100*($bin{'semibreve-to-3minims'}||0)/$tot, 100*(($bin{'semibreve-to-3minims'}||0)+($bin{'3minims-to-breve'}||0))/$tot;
print "PER MODE mean entry duration and changes per breve of skeleton time:\n";
for my $m (sort keys %modeN) { my $mean = $modeDur{$m}/$modeN{$m}; printf "  %-12s n %6d  mean %6.1f ticks = %.2f minims ; 1536/mean = %.2f changes per breve\n", $m, $modeN{$m}, $mean, $mean/384, 1536/$mean; }
my $allMean = 0; $allMean += $modeDur{$_} for keys %modeDur; $allMean /= $tot; printf "  ALL mean %.1f ticks = %.2f minims ; %.2f changes per breve\n", $allMean, $allMean/384, 1536/$allMean;

# ---- slices : beat map and per-file span ----
open my $S, '<', "$R/slices.csv" or die $!; $h = <$S>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%beatAt, %measStart, %span0, %span1, %slStart);
while (<$S>) { chomp; s/\r$//; my @f = split /,/; # File,StartTick,DurTicks,Measure,Beat,...
  $beatAt{$f[0]}{$f[1]} = $f[4]; push @{$slStart{$f[0]}}, $f[1];
  $measStart{$f[0]}{$f[3]} = $f[1] if !exists $measStart{$f[0]}{$f[3]} || $f[1] < $measStart{$f[0]}{$f[3]};
  $span0{$f[0]} = $f[1] if !exists $span0{$f[0]} || $f[1] < $span0{$f[0]}; my $end = $f[1]+$f[2]; $span1{$f[0]} = $end if !exists $span1{$f[0]} || $end > $span1{$f[0]}; }
close $S;
my %barQ;
for my $f (keys %measStart) { my @ms = sort { $a <=> $b } values %{$measStart{$f}}; my %d; for my $i (1..$#ms) { $d{$ms[$i]-$ms[$i-1]}++; } my ($mode) = sort { $d{$b} <=> $d{$a} } keys %d; $barQ{$f} = $mode/192; }
my %barHist; $barHist{$barQ{$_}}++ for keys %barQ; print "bar lengths in quarters (files): ", join(', ', map { "$_:$barHist{$_}" } sort keys %barHist), "\n";
# changes per breve of movement span
print "PER MODE entries per breve of movement span (slices.csv, today's vintage):\n";
my (%mSpan, %mN); for my $f (keys %fileN) { my $m = $ent[0][1]; }
my %modeOf; $modeOf{$_->[0]} = $_->[1] for @ent;
for my $f (keys %fileN) { $mSpan{$modeOf{$f}} += ($span1{$f}-$span0{$f}); $mN{$modeOf{$f}} += $fileN{$f}; }
printf "  %-12s %.2f\n", $_, $mN{$_}/($mSpan{$_}/1536) for sort keys %mN;

# ---- change positions ----
my %fcp; my $fcpTot = 0; open my $CP, '<', "$R/change_positions.csv" or die $!; <$CP>;
my (%q, %bc); while (<$CP>) { chomp; s/\r$//; my @f = split /,/; $fcp{"$f[0],$f[1],$f[2]"} = $f[3]; $fcpTot += $f[3]; $q{$f[1]} += $f[3]; $bc{$f[2]} += $f[3]; } close $CP;
print "CHANGE_POSITIONS.csv total = $fcpTot\n";
printf "  quarter %-3s %6d  %.2f%%\n", $_, $q{$_}, 100*$q{$_}/$fcpTot for sort { ($a eq 'off') <=> ($b eq 'off') || $a <=> $b } keys %q;
printf "  class %-14s %6d  %.2f%%\n", $_, $bc{$_}, 100*$bc{$_}/$fcpTot for sort keys %bc;
my $even = 0; $even += $q{$_} for (2,4,6,8); printf "  even quarters total %.2f%% ; even + off = %.2f%%\n", 100*$even/$fcpTot, 100*($even+$q{off})/$fcpTot;
# recompute: entries excluding first-of-file and PauseBefore=True
my (%my, $myTot, $unmapped, $exact, $interp, %unknownMode); my $pf = '';
for my $e (@ent) {
  my $isFirst = $e->[0] ne $pf; $pf = $e->[0];
  next if $isFirst || $e->[8] eq 'True';
  my $file = $e->[0]; my $t = $e->[5]; my $beat;
  if (exists $beatAt{$file}{$t}) { $beat = $beatAt{$file}{$t}; $exact++; }
  else { # containing slice
    my @s = @{$slStart{$file}}; my $lo = 0; my $hi = $#s; while ($lo < $hi) { my $mid = int(($lo+$hi+1)/2); if ($s[$mid] <= $t) { $lo = $mid } else { $hi = $mid-1 } }
    if ($s[$lo] <= $t) { $beat = $beatAt{$file}{$s[$lo]} + ($t-$s[$lo])/192; $interp++; } else { $unmapped++; next; }
  }
  my $bq = $barQ{$file}; my ($qp, $cls);
  if ($beat != int($beat)) { $qp = 'off'; $cls = 'off-quarter'; }
  else { $qp = $beat;
    if ($bq == 8) { $cls = ($qp == 1 || $qp == 5) ? 'strong-quarter' : ($qp == 3 || $qp == 7) ? 'weak-quarter' : 'off-quarter'; }
    elsif ($bq == 6) { $cls = ($qp == 1) ? 'strong-quarter' : ($qp == 3 || $qp == 5) ? 'weak-quarter' : 'off-quarter'; }
    elsif ($bq == 4) { $cls = ($qp == 1 || $qp == 3) ? 'strong-quarter' : 'weak-quarter'; }
    else { $cls = "bar$bq"; } }
  $my{"$e->[1],$qp,$cls"}++; $myTot++;
}
printf "RECOMPUTED change positions: total %d (exact slice-start matches %d, interpolated %d, unmapped %d)\n", $myTot, $exact||0, $interp||0, $unmapped||0;
my $cellDiff = 0; my $absDiff = 0;
for my $k (sort keys %{{ %my, %fcp }}) { my $d = ($my{$k}||0) - ($fcp{$k}||0); if ($d) { $cellDiff++; $absDiff += abs $d; printf "  cell %-36s mine %6d file %6d (%+d)\n", $k, $my{$k}||0, $fcp{$k}||0, $d; } }
print "  cells differing = $cellDiff ; sum |diff| = $absDiff\n";
my (%mq, %mbc); for my $k (keys %my) { my ($m, $qp, $cls) = split /,/, $k; $mq{$qp} += $my{$k}; $mbc{$cls} += $my{$k}; }
printf "  mine quarter %-3s %.2f%%\n", $_, 100*$mq{$_}/$myTot for sort { ($a eq 'off') <=> ($b eq 'off') || $a <=> $b } keys %mq;
printf "  mine class %-14s %.2f%%\n", $_, 100*$mbc{$_}/$myTot for sort keys %mbc;
