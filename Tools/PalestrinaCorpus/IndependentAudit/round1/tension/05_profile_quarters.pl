#!/usr/bin/perl
# Profile tension_quarters.csv against tension_slices.csv: per-file quarter count vs slice span; zero rows; gaps.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
# slices: per file, last end tick and total sounding ticks
my (%lastEnd, %sound, %firstStart);
open my $sf, '<', $dir.'tension_slices.csv' or die $!;
my $hdr = <$sf>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr;
my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
while (my $l = <$sf>) {
    chomp $l; next unless length $l;
    my @c = split /,/, $l, -1;
    my ($f,$s,$d) = ($c[0], $c[$i{Start}], $c[$i{DurTicks}]);
    my $e = $s + $d;
    $lastEnd{$f} = $e if !defined $lastEnd{$f} || $e > $lastEnd{$f};
    $firstStart{$f} = $s if !defined $firstStart{$f} || $s < $firstStart{$f};
    $sound{$f} += $d;
}
close $sf;
# quarters
open my $qf, '<', $dir.'tension_quarters.csv' or die $!;
$hdr = <$qf>;
my (%qn, %qmax, %qmin, %zeros, %prevq, $nonconsec);
my $n = 0; $nonconsec = 0;
while (my $l = <$qf>) {
    chomp $l; next unless length $l;
    my ($f,$q,$t) = split /,/, $l;
    $n++;
    $qn{$f}++;
    $qmax{$f} = $q if !defined $qmax{$f} || $q > $qmax{$f};
    $qmin{$f} = $q if !defined $qmin{$f} || $q < $qmin{$f};
    $zeros{$f}++ if $t == 0;
    if (defined $prevq{$f} && $q != $prevq{$f}+1) { $nonconsec++; }
    $prevq{$f} = $q;
}
print "quarter rows=$n files=", scalar(keys %qn), " nonconsecutive=$nonconsec\n";
my ($eqCount, $diffCount, $sumSlackQ) = (0,0,0); my @ex;
for my $f (sort keys %qn) {
    my $spanQ = $lastEnd{$f}/192;
    my $soundQ = $sound{$f}/192;
    if ($qn{$f} == $spanQ) { $eqCount++ } else { $diffCount++; push @ex, sprintf("%s: quarters=%d qmin=%d qmax=%d spanQ=%.2f soundQ=%.2f firstStart=%d", $f, $qn{$f}, $qmin{$f}, $qmax{$f}, $spanQ, $soundQ, $firstStart{$f}) if @ex < 8; }
    $sumSlackQ += $qn{$f} - $soundQ;
}
print "files where quarter count == ceil span: $eqCount; differ: $diffCount; total (quarters - soundQ)=$sumSlackQ\n";
print "$_\n" for @ex;
my $z = 0; $z += $zeros{$_} for keys %zeros; print "zero-tension quarter rows=$z\n";
