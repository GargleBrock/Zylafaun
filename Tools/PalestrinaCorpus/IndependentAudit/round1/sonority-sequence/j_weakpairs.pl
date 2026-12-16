#!/usr/bin/perl
# Audit sonority-sequence / §18.7 : rank the tag pairs (ordered and unordered) by transition count, to check the claim that
# triad<->third-or-sixth-dyad are "the biggest weak classes".
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my %strong = map { $_ => 1 } ('triad-or-larger', 'fifth-dyad', 'fourth-dyad');
open my $T, '<', "$R/root_motion_transitions.csv" or die $!; <$T>;
my (%o, %u, $tot);
while (<$T>) { chomp; s/\r$//; my @f = split /,/; $o{"$f[1] -> $f[2]"} += $f[4]; $u{join(' <> ', sort ($f[1], $f[2]))} += $f[4]; $tot += $f[4]; }
close $T;
print "ordered tag pairs (top 10):\n"; my @ok = sort { $o{$b} <=> $o{$a} } keys %o;
printf "  %7d  %5.2f%%  %s%s\n", $o{$_}, 100*$o{$_}/$tot, $_, (grep({ !$strong{$_} } split / -> /, $_) ? '  [weak]' : '') for @ok[0..9];
print "unordered tag pairs (top 8):\n"; my @uk = sort { $u{$b} <=> $u{$a} } keys %u;
printf "  %7d  %5.2f%%  %s\n", $u{$_}, 100*$u{$_}/$tot, $_ for @uk[0..7];
