#!/usr/bin/perl
# TN-6: duration-weighted mean tension by Voices, with slice counts, time shares and movements.
# Usage: perl tn6_voices.pl <path to Results/tension_slices.csv>
use strict; use warnings;
my $f = shift or die "usage: perl tn6_voices.pl tension_slices.csv\n";
open my $in, '<', $f or die "$f: $!\n";
my $h = <$in>; $h =~ s/^\x{FEFF}|^\xEF\xBB\xBF//; $h =~ s/\r?\n$//;
my @c = split /,/, $h; my %ix; @ix{@c} = 0..$#c;
my (%n, %t, %w, %mov); my $tot = 0;
while (my $l = <$in>) {
    $l =~ s/\r?\n$//;
    my @v = split /,/, $l;
    my ($v, $d, $x) = ($v[$ix{Voices}], $v[$ix{DurTicks}], $v[$ix{Tension}]);
    $n{$v}++; $t{$v} += $d; $w{$v} += $d * $x; $tot += $d; $mov{$v}{$v[$ix{File}]} = 1;
}
printf "%s\t%s\t%s\t%s\t%s\n", 'voices', 'slices', 'time%', 'mean', 'movements';
for my $v (sort { $a <=> $b } keys %n) {
    printf "%d\t%d\t%.3f\t%.3f\t%d\n", $v, $n{$v}, 100 * $t{$v} / $tot, $w{$v} / $t{$v}, scalar keys %{$mov{$v}};
}
printf "total ticks %d\n", $tot;
