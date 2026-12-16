#!/usr/bin/perl
# Minor pass, ledger row PS-19: table 5 row 1, "an entry inside [-1 minim, +1 breve]".
# (1) from positional_arrivals.csv: share of arrivals whose QuartersToNearestEntry is filled
#     (the analyzer fills it when a phrase entry lies in its window);
# (2) own count from phrases.csv: a phrase start in any voice with arrival-384 <= start <= arrival+1536.
# Usage: perl ps19_window.pl <Results folder>
use strict; use warnings;
my $R = shift or die "Results folder?\n";
my (%starts);
open my $ph, '<', "$R/phrases.csv" or die $!; <$ph>;
while (my $l = <$ph>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l;
    push @{$starts{$c[0]}}, $c[4];
}
close $ph;
$_ = [sort { $a <=> $b } @$_] for values %starts;
my (%n, %filled, %own, %minq);
open my $fh, '<', "$R/positional_arrivals.csv" or die $!; <$fh>;
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l;
    my ($file, $tick, $ev, $q) = @c[0, 1, 3, 4];
    $n{$ev}++;
    if (defined $q && $q ne '') { $filled{$ev}++; $minq{$ev}{$q}++; }
    my $hit = 0;
    for my $s (@{$starts{$file} || []}) {
        next if $s < $tick - 384; last if $s > $tick + 1536; $hit = 1; last;
    }
    $own{$ev}++ if $hit;
}
close $fh;
for my $ev (sort keys %n) {
    printf "Evaded=%s n=%d  file-filled %.2f%%  own [-384,+1536] %.2f%%\n",
        $ev, $n{$ev}, 100 * ($filled{$ev} || 0) / $n{$ev}, 100 * ($own{$ev} || 0) / $n{$ev};
    my @k = sort { $a <=> $b } keys %{$minq{$ev}};
    printf "  filled offsets range %s .. %s\n", $k[0], $k[-1];
}
