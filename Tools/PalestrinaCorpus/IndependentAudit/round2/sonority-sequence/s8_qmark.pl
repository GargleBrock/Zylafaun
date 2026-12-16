#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- finding 3, the "?"-in-name classes.
# For every skeleton entry whose class name carries "?" (an unnamed base chord plus an added
# tone), look up the raw slice that begins at the entry's start tick in today's slices.csv
# and list the distinct raw pitch-class sets per class. Raw sets are only indicative (the
# reduction may have changed the set), so this is a spot check, not a proof.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
my %want; my %count;
open my $fh, '<', "$R/skeleton_entries.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//; my ($file,$mode,$class,$rootpc,$basis,$start,$dur,$st,$pause) = split /,/, $line;
    next unless $class =~ /\?/; next if $file eq $MOTET;
    $want{"$file|$start"} = $class; $count{$class}++;
}
close $fh;
my %sets;
open $fh, '<', "$R/slices.csv" or die $!; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h;
my %ix; $ix{$H[$_]} = $_ for 0..$#H;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//; my @f = split /,/, $line; my $k = "$f[0]|$f[1]";
    next unless exists $want{$k};
    $sets{$want{$k}}{$f[$ix{Pcs}]}++;
}
close $fh;
for my $c (sort { $count{$b} <=> $count{$a} } keys %count) {
    my $s = $sets{$c} || {};
    printf "%-14s %3d entries, %3d found at a raw slice start, %d distinct raw sets: %s\n", $c, $count{$c},
        eval { my $t=0; $t+=$_ for values %$s; $t }, scalar(keys %$s), join(' | ', map {"$_ x$s->{$_}"} sort { $s->{$b} <=> $s->{$a} } keys %$s);
}
