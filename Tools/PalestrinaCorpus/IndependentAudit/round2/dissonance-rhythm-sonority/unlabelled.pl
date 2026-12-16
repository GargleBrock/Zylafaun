#!/usr/bin/perl
# unlabelled.pl -- Finding 21 refutation attempt: does the number in a kern file name identify the Mass?
# Group labelled kern movements by that number and count the distinct Mass labels per number.
use strict; use warnings;
my $D = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/dissonance-rhythm-sonority';
my (%bynum, %mode); my @five;
open my $mf, '<', "$D/map.tsv" or die $!;
while (<$mf>) { chomp; my ($f, $m, $w) = split /\t/; next unless $f =~ /\.krn$/; my ($base) = $f =~ /([^\\]+)\.krn$/;
    my ($num) = $base =~ /_(\d+)_[a-z]$/; unless (defined $num) { ($num) = $base =~ /_(\d+)(?:_|$)/ } $num //= '?';
    if ($w eq 'UNLABELLED') { push @five, [$base, $num, $m] } else { $bynum{$num}{$w}++ } }
close $mf;
my $single = grep { scalar(keys %{$bynum{$_}}) == 1 } keys %bynum; my $multi = grep { scalar(keys %{$bynum{$_}}) > 1 } keys %bynum;
print "numbers seen: ", scalar(keys %bynum), " ; mapping to one Mass: $single ; to several: $multi\n";
for my $n (sort { $a <=> $b } grep { scalar(keys %{$bynum{$_}}) > 1 } keys %bynum) { print "  number $n -> ", join(' | ', map { "$_ x$bynum{$n}{$_}" } sort keys %{$bynum{$n}}), "\n" if $n <= 20 }
for my $f (@five) { my ($base, $num, $m) = @$f; my $h = $bynum{$num} || {}; print "$base (mode $m): number $num is carried by ", join(' | ', map { "$_ x$h->{$_}" } sort keys %$h) || 'nothing else', "\n" }
