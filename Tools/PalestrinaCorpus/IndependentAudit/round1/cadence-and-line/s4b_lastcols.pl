#!/usr/bin/perl
# s4b_lastcols.pl -- re-read the last columns of ambitus.csv, movement_extrema.csv, phrase_extrema.csv with CR stripped
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub median { my @s = sort { $a <=> $b } @_; return 'n/a' unless @s; return (@s % 2) ? $s[$#s/2] : ($s[@s/2-1]+$s[@s/2])/2; }
sub pc { my ($a,$b) = @_; return $b ? sprintf("%.1f", 100*$a/$b) : 'n/a'; }
sub readcsv { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/[\r\n]+$//; $h =~ s/"//g; my @h = split /,/, $h; my @rows; while (my $l = <$fh>) { $l =~ s/[\r\n]+$//; $l =~ s/"//g; my @c = split /,/, $l, -1; my %r; $r{$h[$_]} = $c[$_] for 0..$#h; push @rows, \%r; } close $fh; return (\@h, \@rows); }
my ($h3, $am) = readcsv("$R/ambitus.csv");
my %ab; push @{$ab{$_->{Position}}}, $_ for @$am;
for my $pos ('outer-top','internal','outer-bottom') { my @v = @{$ab{$pos}}; my $tw1 = grep { $_->{TessituraWidth} == $_->{P90}-$_->{P10} } @v; my $tw2 = grep { $_->{TessituraWidth} == $_->{P95}-$_->{P05} } @v; printf "ambitus %s: TessituraWidth median %s; ==P90-P10 in %d of %d; ==P95-P05 in %d\n", $pos, median(map { $_->{TessituraWidth} } @v), $tw1, scalar(@v), $tw2; }
my ($h2, $me) = readcsv("$R/movement_extrema.csv");
my @top = grep { $_->{Position} eq 'outer-top' } @$me; my $sum = 0; $sum += $_->{PhraseCount} for @top; print "movement_extrema outer-top PhraseCount sum = $sum; median PhraseCount = ", median(map { $_->{PhraseCount} } @top), "\n";
my ($h1, $pe) = readcsv("$R/phrase_extrema.csv");
my @q = grep { $_->{Position} eq 'outer-top' && $_->{NoteCount} >= 4 } @$pe; my $n = @q;
my %md; $md{ ($_->{MinDeparture} =~ /^[+-]?[12]$/) ? 'step' : ($_->{MinDeparture} =~ /^[+-]?\d+$/ && abs($_->{MinDeparture}) >= 3) ? 'leap' : $_->{MinDeparture} }++ for @q;
print "phrase_extrema outer-top MinDeparture classes: ", join("; ", map {"$_: " . pc($md{$_},$n) . "%"} sort { $md{$b} <=> $md{$a} } keys %md), "\n";
my $minlast = grep { $_->{MinPosLast} == 1 } @q; print "  MinPosLast == 1 (min is the last note): ", pc($minlast,$n), "%; MaxPosLast == 1: ", pc(scalar(grep { $_->{MaxPosLast} == 1 } @q),$n), "%\n";
