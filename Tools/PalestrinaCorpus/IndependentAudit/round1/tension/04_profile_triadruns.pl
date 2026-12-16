#!/usr/bin/perl
# Profile triad_runs.csv: IsBlock counts, DurQuarters of blocks, NearCadence, files.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/triad_runs.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%isb, %files, @bd, %nc); my $n = 0; my $sumq = 0; my $sumqb = 0; my $minblock;
while (my $l = <$fh>) {
    chomp $l; next unless length $l;
    my @c = split /,/, $l, -1;
    $n++;
    my $b = $c[$i{IsBlock}];
    $isb{$b}++;
    $files{$c[$i{File}]}++;
    my $q = $c[$i{DurQuarters}];
    $sumq += $q;
    if ($b eq 'True') { push @bd, $q; $sumqb += $q; $minblock = $q if !defined $minblock || $q < $minblock; $nc{$c[$i{NearCadence}]}++; }
}
@bd = sort {$a<=>$b} @bd;
print "rows=$n files=", scalar(keys %files), "\n";
print "IsBlock: ", join(' | ', map {"$_=$isb{$_}"} sort keys %isb), "\n";
print "sum DurQuarters all runs=$sumq; blocks=$sumqb; min block dur=$minblock; median block=", $bd[int(@bd/2)], " max=", $bd[-1], "\n";
print "NearCadence among blocks: ", join(' | ', map {"$_=$nc{$_}"} sort keys %nc), "\n";
