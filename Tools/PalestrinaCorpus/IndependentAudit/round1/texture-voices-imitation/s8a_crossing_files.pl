#!/usr/bin/perl
# §8.1 crossing — aggregates from crossing_pairs.csv and crossing_rank_episodes.csv
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub p { sprintf('%.2f%%', 100*shift) }
sub norm { my $n = lc shift; $n =~ s/[\d\s]//g; return $n; }
my (%both, %inv, %uni, %ep, %rows, %nameBoth, %nameInv, %nameEp);
open my $P, '<', "$res/crossing_pairs.csv" or die; my $h = <$P>;
my $totalrows = 0;
while (<$P>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$u,$l,$k,$bs,$it,$ip,$ut,$e) = @c; $totalrows++;
  $both{$k} += $bs; $inv{$k} += $it; $uni{$k} += $ut; $ep{$k} += $e; $rows{$k}++;
  my $key = "$k: $u over $l"; $nameBoth{$key} += $bs; $nameInv{$key} += $it; $nameEp{$key} += $e; }
close $P;
print "crossing_pairs rows: $totalrows\n";
for my $k (sort keys %both) { printf "%-12s pairs %5d  inverted %s  unison %s  episodes %d\n", $k, $rows{$k}, p($inv{$k}/$both{$k}), p($uni{$k}/$both{$k}), $ep{$k}; }
my ($B,$I,$U,$E) = (0,0,0,0); for (keys %both) { $B += $both{$_}; $I += $inv{$_}; $U += $uni{$_}; $E += $ep{$_}; } printf "ALL pairs: inverted %s unison %s episodes %d\n", p($I/$B), p($U/$B), $E;
print "\nnamed pairs (inverted share of shared time, episodes):\n";
for my $key (sort { $nameBoth{$b} <=> $nameBoth{$a} } keys %nameBoth) { printf "  %-40s %s  (shared %d ticks, episodes %d)\n", $key, p($nameInv{$key}/$nameBoth{$key}), $nameBoth{$key}, $nameEp{$key}; }
# check equal-named rows: are names equal after normalisation? and adjacency consistency cannot be checked here
my $neq = 0; open $P, '<', "$res/crossing_pairs.csv" or die; $h = <$P>; while (<$P>) { chomp; tr/\r//d; my @c = split /,/; $neq++ if $c[3] eq 'equal-named' && norm($c[1]) ne norm($c[2]); } close $P; print "equal-named rows whose names differ after normalisation: $neq\n";

# episodes
my (%len, %dep, %posU, %posL, %n);
open my $R, '<', "$res/crossing_rank_episodes.csv" or die; $h = <$R>; my $nr = 0;
while (<$R>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$u,$l,$k,$st,$dt,$dq,$md,$pu,$pl) = @c; $nr++;
  push @{$len{$k}}, $dq; push @{$dep{$k}}, $md; push @{$len{ALL}}, $dq; push @{$dep{ALL}}, $md;
  my $du = int($pu*10); $du = 9 if $du > 9; my $dl = int($pl*10); $dl = 9 if $dl > 9;
  $posU{$k}[$du]++; $posL{$k}[$dl]++; $posU{ALL}[$du]++; $posL{ALL}[$dl]++; $n{$k}++; $n{ALL}++; }
close $R; print "\ncrossing_rank_episodes rows: $nr\n";
for my $k (sort keys %n) { printf "%-12s n %5d  median length %s q (ticks-based DurQuarters)  median depth %s semis\n", $k, $n{$k}, median(@{$len{$k}}), median(@{$dep{$k}}); }
print "\nposition in UPPER voice's phrase, share by decile (1..10):\n";
for my $k (sort keys %n) { printf "  %-12s %s\n", $k, join(' ', map { sprintf('%5.1f', 100*($posU{$k}[$_]||0)/$n{$k}) } 0..9); }
print "position in LOWER voice's phrase, share by decile (1..10):\n";
for my $k (sort keys %n) { printf "  %-12s %s\n", $k, join(' ', map { sprintf('%5.1f', 100*($posL{$k}[$_]||0)/$n{$k}) } 0..9); }
# alternative decile with pos==1.0 in last decile and boundaries by ceil
