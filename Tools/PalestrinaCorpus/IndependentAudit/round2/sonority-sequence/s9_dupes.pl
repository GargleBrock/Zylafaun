#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- side check for finding 4.
# skeleton_exceptions.csv carries no Rank column, so two same-named voices (two tenors) at a
# unison give identical (file,voice,pitch,tick) rows. Count such coincidences in today's
# dissonance_events.csv under the same key, and count kern files with duplicate voice names.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my (%seen, %dupe, %seen_rank);
open my $fh, '<', "$R/dissonance_events.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$voice,$rank,$pos,$tick,$meas,$beat,$dur,$pitch,$name,$struck,$kind,$bc) = split /,/, $line;
    $dupe{$kind}++ if $seen{"$file|$voice|$pitch|$tick|$kind"}++;
}
close $fh;
print "today's events: duplicate (file,voice,pitch,tick) rows by kind, Rank ignored: ", join(', ', map {"$_=$dupe{$_}"} sort keys %dupe), "\n";
my %names;
open $fh, '<', "$R/notes.csv" or die $!; <$fh>;
while (my $line = <$fh>) { $line =~ s/\r?\n$//; my ($file,$voice,$rank) = split /,/, $line; $names{$file}{$voice}{$rank} = 1; }
close $fh;
my $files_with_dupe_names = 0; my $pairs = 0;
for my $f (keys %names) { my $d = 0; for my $v (keys %{$names{$f}}) { $d++ if keys %{$names{$f}{$v}} > 1; } $files_with_dupe_names++ if $d; $pairs += $d; }
print "movements with a voice name used by more than one part: $files_with_dupe_names (shared names: $pairs)\n";
