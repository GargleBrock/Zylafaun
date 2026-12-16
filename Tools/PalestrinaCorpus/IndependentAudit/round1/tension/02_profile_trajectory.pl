#!/usr/bin/perl
# Profile trajectory_cells.csv: Dist values, anchors, SoundDurTicks, Attacks.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/trajectory_cells.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%dist, %anchors, %sd, %files, %attacks, %dss); my $n = 0;
my %sumT; my %cnt;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    $n++;
    my $d = $c[$i{Dist}];
    $dist{$d}++;
    $anchors{"$c[$i{File}]|$c[$i{AnchorTick}]"}++;
    $sd{$c[$i{SoundDurTicks}]}++;
    $files{$c[$i{File}]}++;
    $attacks{$c[$i{Attacks}]}++;
    $sumT{$d} += $c[$i{Tension}]; $cnt{$d}++;
}
print "rows=$n files=", scalar(keys %files), " anchors=", scalar(keys %anchors), "\n";
print "Dist: ", join(' | ', map {"$_=$dist{$_}"} sort {$a<=>$b} keys %dist), "\n";
print "SoundDurTicks: ", join(' | ', map {"$_=$sd{$_}"} sort {$a<=>$b} keys %sd), "\n";
print "Attacks: ", join(' | ', map {"$_=$attacks{$_}"} sort {$a<=>$b} keys %attacks), "\n";
print "mean Tension by Dist (unweighted over cells):\n";
for my $d (sort {$a<=>$b} keys %cnt) { printf "  %s: %.2f (n=%d)\n", $d, $sumT{$d}/$cnt{$d}, $cnt{$d}; }
