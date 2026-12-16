#!/usr/bin/perl
# Audit sonority-sequence : how far the one MIDI motet differs between the 2026-08-19 skeleton and today's slices/notes,
# and which file carries the 4-quarter (2/2) bar in today's slices.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub rd { my $l = shift; chomp $l; $l =~ s/\r$//; return split /,/, $l; }
my $M = 'Sicut_cervus';

open my $E, '<', "$R/skeleton_entries.csv" or die $!; <$E>;
my ($n, $sum, $end, $minStart) = (0, 0, 0);
while (<$E>) { my @f = rd($_); next unless $f[0] =~ /$M/; $n++; $sum += $f[6]; my $e = $f[5] + $f[6]; $end = $e if $e > $end; $minStart = $f[5] if !defined $minStart || $f[5] < $minStart; }
close $E;
printf "AUG skeleton, motet: entries %d, sounding ticks %d, span %d..%d ticks (= %.1f breves of 1536)\n", $n, $sum, $minStart, $end, $end/1536;

open my $S, '<', "$R/slices.csv" or die $!; <$S>;
my (%measStart, %fileMax, %fileSum, %fileN, %msMotet);
while (<$S>) { my @f = rd($_); $fileN{$f[0]}++; $fileSum{$f[0]} += $f[2]; my $e = $f[1] + $f[2]; $fileMax{$f[0]} = $e if !exists $fileMax{$f[0]} || $e > $fileMax{$f[0]};
  $measStart{$f[0]}{$f[3]} = $f[1] if !exists $measStart{$f[0]}{$f[3]} || $f[1] < $measStart{$f[0]}{$f[3]}; }
close $S;
for my $f (keys %measStart) { my @ms = sort { $a <=> $b } values %{$measStart{$f}}; my %d; for my $i (1..$#ms) { $d{$ms[$i]-$ms[$i-1]}++; } my ($mode) = sort { $d{$b} <=> $d{$a} } keys %d;
  if ($mode == 768) { printf "TODAY slices: 4-quarter (2/2) bar file = %s (measures %d, bar diffs: %s)\n", $f, scalar(@ms), join(' ', map { "$_ x$d{$_}" } sort { $a <=> $b } keys %d); }
  if ($f =~ /$M/) { printf "TODAY slices, motet: slices %d, ticks %d, span to %d (= %.1f breves), measures %d, bar diffs %s\n", $fileN{$f}, $fileSum{$f}, $fileMax{$f}, $fileMax{$f}/1536, scalar(@ms), join(' ', map { "$_ x$d{$_}" } sort { $a <=> $b } keys %d); } }

open my $N, '<', "$R/notes.csv" or die $!; <$N>;
my (%vn, $nn, $nEnd);
while (<$N>) { my @f = rd($_); next unless $f[0] =~ /$M/; $nn++; push @{$vn{"$f[2]|$f[1]"}}, [$f[4], $f[5], $f[6]]; my $e = $f[4]+$f[5]; $nEnd = $e if !defined $nEnd || $e > $nEnd; }
close $N;
printf "TODAY notes, motet: notes %d, voices %d, span to %d ticks (= %.1f breves)\n", $nn, scalar(keys %vn), $nEnd, $nEnd/1536;
for my $vk (sort keys %vn) { my @s = map { "$_->[2]:$_->[1]" } sort { $a->[0] <=> $b->[0] } @{$vn{$vk}}; my @on = map { $_->[0] } sort { $a->[0] <=> $b->[0] } @{$vn{$vk}};
  # rest groups
  my @g; my @cur; my $pe; my @ids;
  for my $i (0..$#s) { my ($on, $dur) = ($on[$i], (split /:/, $s[$i])[1]); if (defined $pe && $on > $pe) { push @g, [@cur]; @cur = (); } push @cur, $i; my $e = $on+$dur; $pe = (defined $pe && $pe > $e) ? $pe : $e; }
  push @g, [@cur] if @cur;
  for my $grp (@g) { my @idx = @$grp; for my $w (3,4,5) { for (my $j = 0; $j + 2*$w <= @idx; $j++) { my $a = join(' ', @s[@idx[$j..$j+$w-1]]); my $b = join(' ', @s[@idx[$j+$w..$j+2*$w-1]]);
    printf "  motet window-%d repeat: voice %s at tick %d (measure ~%d): %s\n", $w, $vk, $on[$idx[$j]], int($on[$idx[$j]]/1536)+1, $a if $a eq $b; } } } }
