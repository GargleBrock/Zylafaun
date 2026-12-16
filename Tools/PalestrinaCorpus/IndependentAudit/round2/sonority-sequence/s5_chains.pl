#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- finding 6.
# Counts C Major Triad <-> G Major Triad oscillation chains under every reading that could
# yield the printed 282: variant, length cut, ordering of the pair.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %c; my %pairs; my %len13;
open my $fh, '<', "$R/oscillation_chains.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$variant,$a,$b,$len,$rep,$start) = split /,/, $line;
    my $cg = ($a eq 'C Major Triad' && $b eq 'G Major Triad') ? 'C-first' : ($a eq 'G Major Triad' && $b eq 'C Major Triad') ? 'G-first' : '';
    if ($cg) {
        $c{$variant}{all}{$cg}++;
        $c{$variant}{ge4}{$cg}++ if $len >= 4;
        $c{$variant}{ge5}{$cg}++ if $len >= 5;
        $c{$variant}{eq3}{$cg}++ if $len == 3;
        $c{$variant}{eq4}{$cg}++ if $len == 4;
        $c{$variant}{rep2}{$cg}++ if $rep >= 2;
        $c{$variant}{"len$len"}{$cg}++;
    }
    $len13{"$variant: $a <-> $b (len $len, file $file)"}++ if $len >= 13;
    my $key = join(' <-> ', sort ($a,$b));
    $pairs{$variant}{all}{$key}++;
    $pairs{$variant}{ge4}{$key}++ if $len >= 4;
}
close $fh;
for my $v (sort keys %c) {
    print "variant $v:\n";
    for my $cut (sort keys %{$c{$v}}) {
        my $cf = $c{$v}{$cut}{'C-first'}||0; my $gf = $c{$v}{$cut}{'G-first'}||0;
        printf "  %-6s C-first %4d  G-first %4d  both %4d\n", $cut, $cf, $gf, $cf+$gf;
    }
}
print "\nlength >= 13 chains: ", join('; ', sort keys %len13), "\n";
for my $v (sort keys %pairs) {
    for my $cut ('all','ge4') {
        my $h = $pairs{$v}{$cut};
        my @top = (sort { $h->{$b} <=> $h->{$a} } keys %$h)[0..7];
        print "\ntop pairs, $v, $cut:\n"; printf "  %5d  %s\n", $h->{$_}, $_ for @top;
    }
}
