#!/usr/bin/perl
# Round 2 `voice-crossing`, Finding 4: direct count, independent of my sweep — for each adjacent episode of
# crossing_episodes.csv, do BOTH voices have a note onset at StartTick, and does each attacking note follow a rest?
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %on;   # "File|ScoreIndex" -> { tick -> prevEnd (-1 first note) }
my %ends; # "File|ScoreIndex" -> [ends...]
open my $N, '<', "$R/notes.csv" or die; my $h = <$N>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c;
my ($iF, $iOn, $iDur, $iSI) = @ix{qw(File OnTick DurTicks ScoreIndex)};
my %notes;
while (<$N>) { s/\r?\n$//; my @a = split /,/, $_, -1; push @{$notes{"$a[$iF]|$a[$iSI]"}}, [$a[$iOn]+0, $a[$iOn]+$a[$iDur]]; }
close $N;
for my $k (keys %notes) { my @n = sort { $a->[0] <=> $b->[0] } @{$notes{$k}}; my $prevEnd = -1;
    for my $x (@n) { $on{$k}{$x->[0]} = $prevEnd; $prevEnd = $x->[1] > $prevEnd ? $x->[1] : $prevEnd; } }
%notes = ();
open my $E, '<', "$R/crossing_episodes.csv" or die; $h = <$E>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; @c = split /,/, $h; %ix = (); $ix{$c[$_]} = $_ for 0..$#c;
my (%cnt, %fromRest);
while (<$E>) { s/\r?\n$//; my @a = split /,/, $_, -1; next unless $a[$ix{PairKind}] eq 'adjacent';
    my ($f, $u, $l, $t, $en) = @a[ @ix{qw(File UpperScoreIndex LowerScoreIndex StartTick Entry)} ];
    my $ua = exists $on{"$f|$u"}{$t}; my $la = exists $on{"$f|$l"}{$t};
    my $uRest = $ua && ($on{"$f|$u"}{$t} < $t); my $lRest = $la && ($on{"$f|$l"}{$t} < $t);   # prevEnd < onset: a gap (or first note, prevEnd -1)
    my $who = ($ua && $la) ? 'both attack' : $ua ? 'upper attacks' : $la ? 'lower attacks' : 'neither';
    $cnt{$en}{$who}++;
    if ($en eq 're-entry' && $ua && $la) { $fromRest{ ($uRest && $lRest) ? 'both from rest' : $uRest ? 'upper from rest only' : $lRest ? 'lower from rest only' : 'neither from rest' }++; }
}
close $E;
for my $en (sort keys %cnt) { printf "%-12s %s\n", $en, join(', ', map { "$_=$cnt{$en}{$_}" } sort keys %{$cnt{$en}}); }
print "re-entry episodes where both attack, by who comes from a rest: ", join(', ', map { "$_=$fromRest{$_}" } sort keys %fromRest), "\n";
