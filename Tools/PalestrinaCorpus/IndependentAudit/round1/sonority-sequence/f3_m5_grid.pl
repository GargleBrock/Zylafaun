#!/usr/bin/perl
# Audit sonority-sequence / §18.6 M5 : whole-texture literal repeat, from notes.csv, with window starts on a finer grid.
# Definition tested (variant B of f2): every voice's content in [T, T+W) is identical to [T-W, T) — same pitches, same
# onsets relative to the window, same durations clipped to the window, same attacked/held status — and each window holds
# at least one attack. Grid = candidate window starts (multiples of the grid step).
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub rd { my $l = shift; chomp $l; $l =~ s/\r$//; return split /,/, $l; }

my (%srKey, %srFile, %srMeas); open my $SR, '<', "$R/slice_repeats.csv" or die $!; <$SR>;
while (<$SR>) { my @f = rd($_); $srKey{"$f[0]|$f[3]"} = $f[4]; } close $SR;

open my $N, '<', "$R/notes.csv" or die $!; <$N>;
my (%byFile, %barLen);
while (<$N>) { my @f = rd($_); push @{$byFile{$f[0]}{"$f[2]|$f[1]"}}, [$f[4], $f[5], $f[6], $f[8]]; }
close $N;
# measure of a tick: from slices.csv (today's vintage)
open my $S, '<', "$R/slices.csv" or die $!; <$S>; my %measAt;
while (<$S>) { my @f = rd($_); $measAt{$f[0]}{$f[1]} = $f[3]; } close $S;
sub measureOf { my ($file, $t) = @_; return $measAt{$file}{$t} if exists $measAt{$file}{$t}; my $best; for my $s (keys %{$measAt{$file}}) { $best = $s if $s <= $t && (!defined $best || $s > $best); } return defined $best ? $measAt{$file}{$best} : -1; }

sub scan { my ($W, $grid, $needAttack, $needSlice) = @_;
  my ($count, $matched, %files, $m13, @extra, %mine);
  for my $file (sort keys %byFile) { my %sig; my %att;
    for my $vk (sort keys %{$byFile{$file}}) {
      for my $x (@{$byFile{$file}{$vk}}) { my ($on, $dur, $p) = @$x; my $end = $on + $dur;
        my $s0 = $on - $W; $s0 = int($s0 / $grid) * $grid; $s0 += $grid while $s0 + $W <= $on; $s0 = 0 if $s0 < 0;
        for (my $s = $s0; $s < $end; $s += $grid) {
          my $a = $on > $s ? $on : $s; my $b = $end < $s + $W ? $end : $s + $W; next if $b <= $a;
          my $att = $on >= $s ? 1 : 0; $sig{$s} .= sprintf("%s:%d:%d:%d:%d;", $vk, $a - $s, $b - $a, $p, $att); $att{$s} += $att; } } }
    for my $s (sort { $a <=> $b } keys %sig) { my $prev = $s - $W; next unless exists $sig{$prev}; next if $needAttack && !($att{$s} && $att{$prev});
      next if $needSlice && !exists $measAt{$file}{$s};
      if ($sig{$s} eq $sig{$prev}) { $count++; $files{$file} = 1; $mine{"$file|$s"} = 1; if (exists $srKey{"$file|$s"}) { $matched++; } else { push @extra, "$file|$s"; } my $m = measureOf($file, $s); $m13++ if $m >= 1 && $m <= 3; } } }
  my @missing = grep { !$mine{$_} } keys %srKey;
  return ($count, $matched, scalar(keys %files), $m13||0, \@extra, \@missing); }

my @specs = @ARGV && $ARGV[0] eq 'slice'
  ? ([768, 384, 1, 1], [768, 192, 1, 1], [768, 96, 1, 1], [1536, 384, 1, 1], [1536, 96, 1, 1], [1536, 96, 0, 1])
  : ([768, 768, 1, 0], [768, 768, 0, 0], [768, 384, 1, 0], [768, 384, 0, 0], [768, 192, 1, 0], [768, 192, 0, 0], [768, 96, 1, 0], [768, 96, 0, 0], [1536, 1536, 1, 0], [1536, 1536, 0, 0], [1536, 768, 1, 0], [1536, 768, 0, 0], [1536, 384, 1, 0], [1536, 384, 0, 0], [1536, 192, 1, 0], [1536, 192, 0, 0]);
for my $spec (@specs) {
    my ($c, $m, $nf, $m13, $extra, $missing) = scan(@$spec);
    printf "W=%4d grid=%4d attack-required=%d window-must-start-at-a-slice=%d : repeats %5d in %4d files ; measures 1-3 : %3d ; slice_repeats rows reproduced %3d/111 ; extra %d ; missing %d\n", @$spec, $c||0, $nf||0, $m13||0, $m||0, scalar(@$extra), scalar(@$missing);
    if ($spec->[0] == 768 && $spec->[1] == 384 && $spec->[2]) { print "   extra: $_\n" for @$extra[0..(@$extra > 12 ? 11 : $#$extra)]; print "   missing: $_\n" for @$missing; }
  }
