#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 4 / T11 — what values the −0 cell holds under the last-NONZERO anchor
# (the method that reproduces the printed 7.45), versus the last-SOUNDING anchor.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my %end;
{
    open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1; my $e = $a[$ix{Start}]+$a[$ix{DurTicks}]; $end{$a[$ix{File}]} = $e if !defined $end{$a[$ix{File}]} || $e > $end{$a[$ix{File}]}; }
    close $fh;
}
my %q;
{
    open(my $fh, '<', $dir.'tension_quarters.csv') or die $!; <$fh>;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my ($f, $qi, $t) = split /,/, $l, -1; $q{$f}[$qi] = $t; }
    close $fh;
}
my (%hN, %hS); my ($sumN, $sumS, $n) = (0,0,0);
for my $f (keys %q) { my @v = @{$q{$f}}; my $ls = int(($end{$f}-1)/192); my $nz = $#v; while ($nz >= 0 && $v[$nz] == 0) { $nz--; }
    $hN{$v[$nz]}++; $hS{$v[$ls]}++; $sumN += $v[$nz]; $sumS += $v[$ls]; $n++; }
printf "cell -0 from the last NONZERO quarter: mean %.2f; values: %s\n", $sumN/$n, join(', ', map { "$_ x $hN{$_}" } sort { $hN{$b} <=> $hN{$a} } keys %hN);
printf "cell -0 from the last SOUNDING quarter: mean %.2f; values: %s\n", $sumS/$n, join(', ', map { "$_ x $hS{$_}" } sort { $hS{$b} <=> $hS{$a} } keys %hS);
my $pullFifth = 0; my $pullThird = 0; my $pullOct = 0;
$pullFifth = ($hN{'1.000'}||0) * (8.2 - 1.0) / $n; $pullThird = ($hN{'3.400'}||0) * (8.2 - 3.4) / $n; $pullOct = ($hS{'0.000'}||0) * 8.2 / $n;
printf "pull below 8.20 at cell -0 (nonzero anchor): bare fifths (1.00) %.2f points, 3rds/6ths (3.40) %.2f points; octaves (0.00) contribute 0.00 under this anchor (they would pull %.2f under the sounding anchor)\n", $pullFifth, $pullThird, $pullOct;
