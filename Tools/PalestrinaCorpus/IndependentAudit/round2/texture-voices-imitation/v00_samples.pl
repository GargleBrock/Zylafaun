#!/usr/bin/perl
# v00_samples.pl - print the first three data rows of each CSV used in this verification
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
for my $f (qw(triad_runs slices notes subset_spans imitation_entries subject_census subject_head_shapes phrases cadences)) {
    open my $fh, '<', "$dir/$f.csv" or die "$f: $!";
    print "== $f\n";
    my $n = 0;
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//;
        print "$l\n" if $n >= 1 && $n <= 3;
        last if ++$n > 3;
    }
    close $fh;
}
