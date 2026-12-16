#!/usr/bin/perl
# mass_check.pl -- test whether the number in a kern file name identifies its Mass, list the files
# that outer_motion_events.csv does not carry, and write modes_map2.tsv with their Mass filled in.
use strict; use warnings;
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
open my $M, '<', "$OUT/modes_map.tsv" or die; my $h = <$M>; my @rows;
my (%massNums, %numMasses);
while (<$M>) { chomp; my @f = split /\t/; push @rows, \@f; my ($file, $mode, $fin, $mass, $folder) = @f;
    my ($num) = $file =~ /_(\d+)/; $num //= 'none';
    next if $mass eq 'Palestrina_Kern' || $mass eq 'Motets';
    $massNums{$mass}{$num}++; $numMasses{$num}{$mass}++; }
close $M;
for my $m (sort keys %massNums) { my @n = keys %{$massNums{$m}}; print "Mass with several numbers: $m -> @n\n" if @n > 1; }
for my $n (sort keys %numMasses) { my @m = keys %{$numMasses{$n}}; print "number shared by several Masses: $n -> @m\n" if @m > 1; }
printf "%d Masses, %d numbers\n", scalar keys %massNums, scalar keys %numMasses;
open my $O, '>', "$OUT/modes_map2.tsv" or die; print $O $h;
for my $r (@rows) { my ($file, $mode, $fin, $mass, $folder) = @$r;
    if ($mass eq 'Palestrina_Kern') { my ($num) = $file =~ /_(\d+)/; my @m = keys %{$numMasses{$num // 'none'}};
        if (@m == 1) { print "assign $file (number $num, mode $mode) -> $m[0]\n"; $mass = $m[0]; } else { print "CANNOT assign $file (number ", $num // 'none', "): @m\n"; } }
    print $O join("\t", $file, $mode, $fin, $mass, $folder), "\n"; }
close $O;
