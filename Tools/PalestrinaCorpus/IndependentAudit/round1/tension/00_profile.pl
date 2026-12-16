#!/usr/bin/perl
# Profile tension_slices.csv: distinct values per categorical column, ranges of numeric ones.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open my $fh, '<', $f or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr;
my @h = split /,/, $hdr;
my %idx; $idx{$h[$_]} = $_ for 0..$#h;
my %cat; my %min; my %max; my $n = 0; my %files;
my @catcols = qw(BeatClass Class Quality Inversion InBlock Ceiling Voices Attacks DistinctPitches PcCount);
my @numcols = qw(Start DurTicks Measure Beat MovementPos Tension);
my $sumdur = 0;
while (my $line = <$fh>) {
    chomp $line; next unless length $line;
    my @c = split /,/, $line, -1;
    $n++;
    $files{$c[0]}++;
    for my $k (@catcols) { $cat{$k}{$c[$idx{$k}]}++; }
    for my $k (@numcols) {
        my $v = $c[$idx{$k}];
        $min{$k} = $v if !defined $min{$k} || $v < $min{$k};
        $max{$k} = $v if !defined $max{$k} || $v > $max{$k};
    }
    $sumdur += $c[$idx{DurTicks}];
}
print "rows=$n files=", scalar(keys %files), " sumDurTicks=$sumdur (quarters=", $sumdur/192, ")\n";
for my $k (@catcols) {
    my @ks = sort { ($a =~ /^-?[\d.]+$/ && $b =~ /^-?[\d.]+$/) ? $a <=> $b : $a cmp $b } keys %{$cat{$k}};
    print "$k: ", join(' | ', map { "$_=$cat{$k}{$_}" } @ks), "\n";
}
for my $k (@numcols) { print "$k: min=$min{$k} max=$max{$k}\n"; }
# count of columns check: Pitches may hold spaces? show a sample
