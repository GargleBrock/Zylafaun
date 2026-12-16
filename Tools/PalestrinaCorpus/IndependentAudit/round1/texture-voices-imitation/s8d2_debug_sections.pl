#!/usr/bin/perl
# §8.3 debugging aid: for the first few movements where my V1 sections and the file's subset_spans rows disagree, print both side by side,
# with each voice's first attack and last release, to see what rule the analyzer applied.
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $H = 1536; my $GRID = 384; my $OFF = 192; my $MINSAMP = 8;
my %rows; open my $S, '<', "$res/subset_spans.csv" or die; my $h = <$S>;
while (<$S>) { chomp; tr/\r//d; next unless length; /^([^,]*),(\d+),(\d+),(\d+),(\d+),(\d+),([^,]*),(.*)$/ or die; push @{$rows{$1}}, [$2,$3,$4,$5,$6,$7,$8]; } close $S;
my ($curf, %v, %name); my $shown = 0;
sub flush { my $f = shift; return unless $f; return if $shown >= 6; my @ranks = sort { $a <=> $b } keys %v; @{$v{$_}} = sort { $a->[0] <=> $b->[0] } @{$v{$_}} for @ranks; my $tv = @ranks; my $fend = 0; for my $r (@ranks) { for (@{$v{$r}}) { $fend = $_->[1] if $_->[1] > $fend } }
  my @ptr = (0) x $tv; my @runs; my ($prevKey, $runLen, $runStartK);
  for (my $k = 0; ; $k++) { my $t = $OFF + $GRID*$k; last if $t >= $fend; my $key = '';
    for my $i (0..$tv-1) { my $A = $v{$ranks[$i]}; my $pt = $ptr[$i]; while ($pt < @$A && $A->[$pt][1] < $t - $H) { $pt++ } $ptr[$i] = $pt; $key .= ($pt < @$A && $A->[$pt][0] <= $t + $H) ? 1 : 0; }
    if (defined $prevKey && $key eq $prevKey) { $runLen++ } else { push @runs, [$prevKey, $runStartK, $runLen] if defined $prevKey; $prevKey = $key; $runStartK = $k; $runLen = 1; } }
  push @runs, [$prevKey, $runStartK, $runLen] if defined $prevKey;
  my @mine; for my $r (@runs) { my ($key,$k0,$len) = @$r; my $n = ($key =~ tr/1//); next if $n == $tv || $len < $MINSAMP; my $start = $k0 == 0 ? 0 : $OFF + $GRID*$k0; my $end = $OFF + $GRID*($k0+$len); my @active = grep { substr($key,$_,1) eq '1' } 0..$tv-1; push @mine, [$start, $end, join('+', map { $ranks[$_] } @active)]; }
  my @theirs = map { [$_->[0], $_->[1], $_->[5]] } @{$rows{$f} || []};
  my $same = (@mine == @theirs) && !grep { $mine[$_][0] != $theirs[$_][0] || $mine[$_][1] != $theirs[$_][1] } 0..$#mine;
  return if $same; $shown++;
  print "\n== $f  (voices $tv, end $fend)\n"; for my $r (@ranks) { printf "   rank %d %-14s first attack %6d, last release %6d, notes %d, longest rest %d\n", $r, $name{$r}, $v{$r}[0][0], $v{$r}[-1][1], scalar(@{$v{$r}}), (sort { $b <=> $a } map { $v{$r}[$_][0] - $v{$r}[$_-1][1] } 1..$#{$v{$r}})[0] || 0; }
  print "   MINE : ", join(' | ', map { "$_->[0]-$_->[1] [$_->[2]]" } @mine), "\n"; print "   FILE : ", join(' | ', map { "$_->[0]-$_->[1] [$_->[2]]" } @theirs), "\n";
  %v = (); %name = (); }
open my $N, '<', "$res/notes.csv" or die; $h = <$N>;
while (<$N>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$voice,$rank,$on,$du) = @c[0,1,2,4,5]; if (defined $curf && $f ne $curf) { flush($curf); %v = (); %name = (); } $curf = $f; push @{$v{$rank}}, [$on, $on+$du]; $name{$rank} = $voice; last if $shown >= 6; }
flush($curf) if $shown < 6; close $N;
