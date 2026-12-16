#!/usr/bin/perl
# §7.1 fusa share of notes; §7.4 blocks ending at a suspension cadence re-derived from cadences.csv (non-evaded suspension cadences, n 9,806)
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub p { sprintf('%.2f%%', 100*shift) }
my ($n, $fusa, $sub) = (0,0,0);
open my $N, '<', "$res/notes.csv" or die; my $h = <$N>; while (<$N>) { chomp; tr/\r//d; my @c = split /,/; $n++; $fusa++ if $c[5] == 96; $sub++ if $c[5] < 192; } close $N;
printf "notes %d; fusae (96 ticks) %d = %s; notes shorter than a semiminim %d = %s\n", $n, $fusa, p($fusa/$n), $sub, p($sub/$n);
my (%ne, %all);
open my $C, '<', "$res/cadences.csv" or die; $h = <$C>; while (<$C>) { chomp; tr/\r//d; my @c = split /,/; next if $c[9] eq 'None'; push @{$all{$c[0]}}, $c[1]; push @{$ne{$c[0]}}, $c[1] if $c[7] eq 'False'; } close $C;
my %cnt; my $nb = 0; my $nearFlag = 0; my %agree;
open my $T, '<', "$res/triad_runs.csv" or die; $h = <$T>;
while (<$T>) { chomp; tr/\r//d; my @c = split /,/; next unless $c[11] eq 'True'; $nb++; my ($f,$S,$E,$flag) = ($c[0],$c[1],$c[2],$c[10] eq 'True'); $nearFlag++ if $flag;
  for my $set (['NE', $ne{$f}||[]], ['all susp', $all{$f}||[]]) { my ($lab, $ticks) = @$set;
    for my $v (['end within ±768 (2 minims)', sub { abs($_[0]-$E) <= 768 }], ['end within ±384', sub { abs($_[0]-$E) <= 384 }], ['end within ±192', sub { abs($_[0]-$E) <= 192 }], ['arrival in [E-768, E]', sub { $_[0] <= $E && $_[0] >= $E-768 }], ['arrival in [E, E+768]', sub { $_[0] >= $E && $_[0] <= $E+768 }], ['arrival == end', sub { $_[0] == $E }], ['arrival inside block [S,E]', sub { $_[0] >= $S && $_[0] <= $E }], ['arrival inside or within 768 after', sub { $_[0] >= $S && $_[0] <= $E+768 }]) {
      my $hit = grep { $v->[1]->($_) } @$ticks; my $k = "$lab | $v->[0]"; $cnt{$k}++ if $hit; $agree{$k}++ if (($hit ? 1 : 0) == ($flag ? 1 : 0)); } } }
close $T;
printf "blocks %d; NearCadence flag True %d = %s\n", $nb, $nearFlag, p($nearFlag/$nb);
for my $k (sort keys %cnt) { printf "  %-46s %5d = %s   (agrees with the NearCadence flag on %d of %d blocks)\n", $k, $cnt{$k}, p($cnt{$k}/$nb), $agree{$k}, $nb; }
