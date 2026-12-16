#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 7 cross-check from the analyzer's
# own per-phrase file phrase_extrema.csv (outer-top, NoteCount >= 4): the
# MaxApproach / MaxDeparture columns classified, and the first/last-tenth shares
# of MaxPosFirst / MinPosFirst.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $in, '<', "$R/phrase_extrema.csv" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h;
my (%ma, %md, %cls); my $n = 0;
sub kind { my $v = shift; return $v if $v !~ /^[+-]?\d+$/; my $a = abs $v; return $a == 0 ? 'repeat' : $a <= 2 ? 'step' : 'leap' }
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  next unless $r[$c{Position}] eq 'outer-top' && $r[$c{NoteCount}] >= 4;
  $n++;
  $ma{$r[$c{MaxApproach}]}++; $md{$r[$c{MaxDeparture}]}++;
  $cls{'max approach: ' . kind($r[$c{MaxApproach}])}++;
  $cls{'max departure: ' . kind($r[$c{MaxDeparture}])}++;
  $cls{'min departure: ' . kind($r[$c{MinDeparture}])}++;
  $cls{'max first touch in first tenth'}++ if $r[$c{MaxPosFirst}] < 0.1;
  $cls{'min first touch in last tenth'}++ if $r[$c{MinPosFirst}] >= 0.9;
  $cls{'min first touch in first tenth'}++ if $r[$c{MinPosFirst}] < 0.1;
  $cls{'max touched once'}++ if $r[$c{MaxTouches}] == 1;
}
close $in;
print "outer-top phrases of >= 4 notes in phrase_extrema.csv: $n\n";
print "\nMaxApproach raw values (top 12):\n"; my $i=0; for (sort { $ma{$b} <=> $ma{$a} } keys %ma) { printf "  %-8s %6d\n", $_, $ma{$_}; last if ++$i >= 12 }
print "\nMaxDeparture raw values (top 12):\n"; $i=0; for (sort { $md{$b} <=> $md{$a} } keys %md) { printf "  %-8s %6d\n", $_, $md{$_}; last if ++$i >= 12 }
print "\nclassified:\n"; printf "  %-34s %6d  %5.1f%%\n", $_, $cls{$_}, 100*$cls{$_}/$n for sort keys %cls;
