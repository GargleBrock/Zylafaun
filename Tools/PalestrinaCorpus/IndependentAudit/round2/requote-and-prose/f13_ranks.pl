#!/usr/bin/perl
# Finding 13: from ambitus.csv (one row per voice per movement) count movements that have a Rank-6
# voice, and the census of movements by voice count.
use strict; use warnings;
my $f = shift or die "usage: f13_ranks.pl ambitus.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my (%voices, %hasRank6, %maxRank, %ranks);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1;
    my ($file, $rank, $name) = ($v[$ix{File}], $v[$ix{Rank}] + 0, $v[$ix{Voice}]);
    $voices{$file}++;
    $hasRank6{$file} = 1 if $rank == 6;
    $maxRank{$file} = $rank if !defined $maxRank{$file} || $rank > $maxRank{$file};
    push @{$ranks{$file}}, "$rank=$name";
}
my %census; $census{$voices{$_}}++ for keys %voices;
printf "movements %d; voices %d\n", scalar(keys %voices), eval { my $s = 0; $s += $_ for values %voices; $s };
print "census by voice count: ", join(', ', map { "$_ voices: $census{$_}" } sort { $a <=> $b } keys %census), "\n";
printf "movements with a Rank-6 voice: %d\n", scalar(keys %hasRank6);
my $ge7 = grep { $voices{$_} >= 7 } keys %voices;
printf "movements with >= 7 voices: %d\n", $ge7;
my @gap = grep { $maxRank{$_} + 1 != $voices{$_} } keys %voices;
printf "movements whose max rank + 1 != voice count (non-contiguous ranks): %d\n", scalar @gap;
printf "  %s: %d voices, ranks %s\n", $_, $voices{$_}, join(' ', @{$ranks{$_}}) for @gap;
