#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Finding 9: can a movement's Mass be recovered from the CSVs?
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %files; { open my $fh, '<', "$R/slices.csv" or die; <$fh>; while (my $l = <$fh>) { my ($f) = split /,/, $l, 2; $files{$f} = 1 } }
my %byNumber;
for my $f (keys %files) { my ($base) = $f =~ /([^\\\/]+)\.(?:krn|mid)$/; my ($kind, $num) = $base =~ /^([A-Za-z]+(?:_I{1,2})?)_?(\d+)?/; $num //= 'none';
    $byNumber{$num}{$kind // $base}++; }
my $n15 = $byNumber{'15'} || {};
print "distinct movements: ", scalar(keys %files), "\n";
print "file-name number 15 carries: ", join(', ', map { "$_ x$n15->{$_}" } sort keys %$n15), "\n";
my $multi = grep { my $k = $byNumber{$_}; grep { $k->{$_} > 1 } keys %$k } keys %byNumber;
print "numbers whose movements repeat a movement type (so the number is not one Mass): $multi of ", scalar(keys %byNumber), "\n";
# corpus_overlap.csv scope
open my $co, '<', "$R/corpus_overlap.csv" or die; my $h = <$co>; my (%works, $rows); while (my $l = <$co>) { $rows++; my ($w) = split /,/, $l, 2; $works{$w}++ }
print "corpus_overlap.csv rows=$rows distinct Work values=", scalar(keys %works), ": ", join('; ', sort keys %works), "\n";
# which CSV headers carry a work/mass column?
opendir my $d, $R or die; for my $f (sort grep { /\.csv$/ } readdir $d) { open my $fh, '<', "$R/$f" or next; my $hd = <$fh> // ''; print "   header with Work/Mass column: $f: $hd" if $hd =~ /\b(Work|Mass)\w*\b/i; }
