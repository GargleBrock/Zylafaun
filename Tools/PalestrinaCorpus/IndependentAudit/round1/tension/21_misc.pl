#!/usr/bin/perl
# Misc: §4(c) raises at three decimals; diminished-triad figures quoted at lines 574-575 (aug4 voicing 61.4%, expands 16%) from diminished_triads.csv;
# 6+-pitch slices and the Ceiling column; the above-11.5 time among Ceiling=Infinity slices.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
{
    open my $fh, '<', $dir.'tension_slices.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    my ($W, %adm, %admX, %admT, $infW, $infAbove, %ceilByDP) = (0);
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        my ($t,$d,$cl,$dp,$ce) = ($c[$i{Tension}]+0, $c[$i{DurTicks}]+0, $c[$i{Class}], $c[$i{DistinctPitches}], $c[$i{Ceiling}]);
        $W += $d;
        $ceilByDP{"$dp|$ce"}++;
        if ($ce eq 'Infinity') { $infW += $d; $infAbove += $d if $t > 11.5+1e-9; }
        for my $R (12.5, 14.0, 15.0, 15.5) { next unless $t > 11.5+1e-9 && $t <= $R+1e-9; $adm{$R} += $d; $admX{$R} += $d if $cl eq 'X'; $admT{$R} += $d if $cl eq 'T'; }
    }
    close $fh;
    print "== §4(c) at three decimals ==\n";
    printf "R=%.1f newly admitted=%.3f%% X=%.3f%% T=%.3f%%\n", $_, 100*$adm{$_}/$W, 100*$admX{$_}/$W, 100*$admT{$_}/$W for (12.5, 14.0, 15.0, 15.5);
    print "\n== Ceiling column by DistinctPitches ==\n";
    print join(' | ', map { "$_=$ceilByDP{$_}" } sort keys %ceilByDP), "\n";
    printf "Ceiling=Infinity slices: %.2f%% of time, of which above 11.5 = %.3f%% of all time (flat 19.52 - cardinality 18.57 = 0.95)\n", 100*$infW/$W, 100*$infAbove/$W;
}
{
    open my $fh, '<', $dir.'diminished_triads.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    my (%voicing, %resByVoicing, %inv, %invQ, $n, $sumQ);
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1; $n++;
        $voicing{$c[$i{TritoneVoicing}]}++; $resByVoicing{$c[$i{TritoneVoicing}]}{$c[$i{Resolution}]}++;
        $inv{$c[$i{Inversion}]}++; $invQ{$c[$i{Inversion}]} += $c[$i{DurQuarters}]; $sumQ += $c[$i{DurQuarters}];
    }
    close $fh;
    print "\n== diminished_triads.csv: runs=$n ==\n";
    printf "voicing %s: %d (%.1f%%)\n", $_, $voicing{$_}, 100*$voicing{$_}/$n for sort keys %voicing;
    for my $v (sort keys %resByVoicing) { my $tot = $voicing{$v}; print "  $v resolutions: ", join(' ', map { sprintf("%s=%.1f%%", $_, 100*$resByVoicing{$v}{$_}/$tot) } sort keys %{$resByVoicing{$v}}), "\n"; }
    printf "inversion %s: runs %.1f%% time %.1f%%\n", $_, 100*$inv{$_}/$n, 100*$invQ{$_}/$sumQ for sort keys %inv;
}
