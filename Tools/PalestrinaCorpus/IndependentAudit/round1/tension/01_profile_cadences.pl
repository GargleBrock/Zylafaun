#!/usr/bin/perl
# Profile cadences.csv: Evaded x Susp, KernelCount, files, ticks alignment.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/cadences.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
my (%ev, %susp, %combo, %kc, %files, %evk, %tickmod, %mf, %fs, %beat);
my $n = 0;
while (my $l = <$fh>) {
    $l =~ s/[\r\n]+$//; next unless length $l;
    my @c = split /,/, $l, -1;
    $n++;
    $ev{$c[$i{Evaded}]}++;
    $susp{$c[$i{Susp}]}++;
    $combo{"$c[$i{Evaded}]|$c[$i{Susp}]|len=$c[$i{SuspLenQ}]"}++;
    $kc{$c[$i{KernelCount}]}++;
    $files{$c[$i{File}]}++;
    $evk{$c[$i{EvasionKind}]}++;
    $tickmod{$c[$i{Tick}] % 192}++;
    $mf{$c[$i{MovementFinal}]}++;
    $fs{$c[$i{FullStop}]}++;
    $beat{"$c[$i{Evaded}]|$c[$i{Susp}]|beat=$c[$i{Beat}]"}++;
}
print "rows=$n files=", scalar(keys %files), "\n";
print "Evaded: ", join(' | ', map {"$_=$ev{$_}"} sort keys %ev), "\n";
print "Susp: ", join(' | ', map {"$_=$susp{$_}"} sort keys %susp), "\n";
print "Evaded|Susp|len:\n"; print "  $_=$combo{$_}\n" for sort keys %combo;
print "KernelCount: ", join(' | ', map {"$_=$kc{$_}"} sort {$a<=>$b} keys %kc), "\n";
print "EvasionKind: ", join(' | ', map {"$_=$evk{$_}"} sort keys %evk), "\n";
print "Tick mod 192: ", join(' | ', map {"$_=$tickmod{$_}"} sort {$a<=>$b} keys %tickmod), "\n";
print "MovementFinal: ", join(' | ', map {"$_=$mf{$_}"} sort keys %mf), "\n";
print "FullStop: ", join(' | ', map {"$_=$fs{$_}"} sort keys %fs), "\n";
print "Beat by Evaded|Susp:\n"; print "  $_=$beat{$_}\n" for sort keys %beat;
