# texture.pl — finding 23: time-weighted sounding voices per decile (spans at or above the floor, silence 0),
# at the arrival and one minim later, recomputed from notes.csv.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
my $spans = load_spans();
my ($fh, $ix) = open_csv('notes.csv'); my (%ev); while (<$fh>) { s/\r?\n$//; my @f = split /,/; my $file = $f[$ix->{File}]; next unless $spans->{$file}; push @{$ev{$file}}, [ $f[$ix->{OnTick}], 1 ], [ $f[$ix->{OnTick}] + $f[$ix->{DurTicks}], -1 ] } close $fh;
my (@sum, @ticks, $at, $after, $narr);
for my $file (keys %ev) { my @e = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @{$ev{$file}};
    # step function: segments [t0, t1) with count c
    my @seg; my $c = 0; my $prev = $e[0][0]; for my $x (@e) { if ($x->[0] > $prev) { push @seg, [$prev, $x->[0], $c]; $prev = $x->[0] } $c += $x->[1] }
    my $voices_at = sub { my ($t) = @_; my $n = 0; for my $s (@seg) { last if $s->[0] > $t; $n = $s->[2] if $s->[0] <= $t && $t < $s->[1] } return $n };
    for my $sp (@{$spans->{$file}}) { $narr++; $at += $voices_at->($sp->[1]); $after += $voices_at->($sp->[1] + 384); next if $sp->[2] < 8;
        my $len = $sp->[1] - $sp->[0]; for my $d (0..9) { my ($a, $b) = ($sp->[0] + $len * $d / 10, $sp->[0] + $len * ($d + 1) / 10);
            for my $s (@seg) { next if $s->[1] <= $a; last if $s->[0] >= $b; my ($x, $y) = ($s->[0] > $a ? $s->[0] : $a, $s->[1] < $b ? $s->[1] : $b); $sum[$d] += ($y - $x) * $s->[2] } $ticks[$d] += $b - $a } } }
print "time-weighted voices per decile: ", join(' ', map { sprintf '%.3f', $sum[$_] / $ticks[$_] } 0..9), "\n";
print "decile ticks: ", join(' ', map { sprintf '%.0f', $ticks[$_] } 0..9), "\n";
printf "at arrival %.3f, one minim later %.3f (over %d span ends)\n", $at / $narr, $after / $narr, $narr;
