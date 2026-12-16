#!/usr/bin/perl
# Round-2 verifier `tension`: Findings 7 (T10 opening shares), 8 (T15 triad-above-ceiling denominators),
# 10 (above-11.5 time inside Infinity-ceiling slices, split 6 vs 7+ pitches), 15 (decile triad shares).
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open(my $fh, '<', $f) or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my (%first, %rows);
my ($ticks, $triadTicks, $triadAbove, $above, $aboveCard) = (0,0,0,0,0);
my (%compAbove, %aboveByDp);
my (@decT, @decTT, @decTri); # by MovementPos bucket
my (@xT, @xTT, @xTri);       # exact time partition (needs movement end)
my %end;
my @all;
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next unless length $l;
    my @a = split /,/, $l, -1;
    my ($file, $s, $d, $t, $c, $cls, $qual, $inv, $dp, $mp) = @a[$ix{File}, $ix{Start}, $ix{DurTicks}, $ix{Tension}, $ix{Ceiling}, $ix{Class}, $ix{Quality}, $ix{Inversion}, $ix{DistinctPitches}, $ix{MovementPos}];
    $ticks += $d;
    my $isAbove = $t > 11.5 + 1e-9;
    $above += $d if $isAbove;
    $aboveCard += $d if $isAbove && $c !~ /inf/i;
    $aboveByDp{$dp} += $d if $isAbove && $c =~ /inf/i;
    if ($cls eq 'T') { $triadTicks += $d; if ($isAbove) { $triadAbove += $d; $compAbove{"$qual/$inv"} += $d; } }
    # first slice per file (Finding 7)
    if (!defined $first{$file} || $s < $first{$file}[0]) { $first{$file} = [$s, $a[$ix{Voices}], $dp, $a[$ix{PcCount}], $cls]; }
    # deciles by MovementPos bucket (Finding 15)
    my $dec = int($mp * 10); $dec = 9 if $dec > 9;
    $decT[$dec] += $d; $decTT[$dec] += $d * $t; $decTri[$dec] += $d if $cls eq 'T';
    my $e = $s + $d; $end{$file} = $e if !defined $end{$file} || $e > $end{$file};
    push @all, [$file, $s, $d, $t, $cls eq 'T' ? 1 : 0];
}
close $fh;
# Finding 7
my ($n, $v1, $dp1, $pc1, $u) = (0,0,0,0,0);
for my $file (keys %first) { $n++; my $r = $first{$file}; $v1++ if $r->[1] == 1; $dp1++ if $r->[2] == 1; $pc1++ if $r->[3] == 1; $u++ if $r->[4] eq 'U'; }
printf "Finding 7: movements %d; first slice Voices=1: %d (%.1f%%); DistinctPitches=1: %d (%.1f%%); PcCount=1: %d (%.1f%%); Class U: %d (%.1f%%)\n",
    $n, $v1, 100*$v1/$n, $dp1, 100*$dp1/$n, $pc1, 100*$pc1/$n, $u, 100*$u/$n;
# Finding 8
printf "Finding 8: triad time above 11.5 = %.3f%% of TRIAD time, %.3f%% of ALL sounding time\n", 100*$triadAbove/$triadTicks, 100*$triadAbove/$ticks;
for my $k (sort keys %compAbove) { printf "   %-14s %.3f%% of all sounding time, %.3f%% of triad time\n", $k, 100*$compAbove{$k}/$ticks, 100*$compAbove{$k}/$triadTicks; }
# Finding 10 support
printf "Finding 10: above 11.5 = %.3f%% of time (flat); %.3f%% against Ceiling column; difference %.3f points\n", 100*$above/$ticks, 100*$aboveCard/$ticks, 100*($above-$aboveCard)/$ticks;
for my $dp (sort { $a <=> $b } keys %aboveByDp) { printf "   above-11.5 time in Infinity-ceiling slices with %d distinct pitches: %.3f points\n", $dp, 100*$aboveByDp{$dp}/$ticks; }
# Finding 15: deciles by MovementPos bucket
print "Finding 15 (bucket by MovementPos of slice start):\n  mean:  ", join(' ', map { sprintf "%.2f", $decTT[$_]/$decT[$_] } 0..9), "\n  triad: ", join(' ', map { sprintf "%.2f", 100*$decTri[$_]/$decT[$_] } 0..9), "\n";
# exact time partition
for my $r (@all) {
    my ($file, $s, $d, $t, $tri) = @$r; my $L = $end{$file};
    for my $k (0..9) {
        my $lo = $L * $k / 10; my $hi = $L * ($k+1) / 10;
        my $a = $s > $lo ? $s : $lo; my $b = ($s+$d) < $hi ? ($s+$d) : $hi;
        next unless $b > $a;
        $xT[$k] += $b-$a; $xTT[$k] += ($b-$a)*$t; $xTri[$k] += ($b-$a) if $tri;
    }
}
print "Finding 15 (exact time partition of each movement into tenths):\n  mean:  ", join(' ', map { sprintf "%.2f", $xTT[$_]/$xT[$_] } 0..9), "\n  triad: ", join(' ', map { sprintf "%.2f", 100*$xTri[$_]/$xT[$_] } 0..9), "\n";
# midpoint bucketing
my (@mT, @mTT, @mTri);
for my $r (@all) {
    my ($file, $s, $d, $t, $tri) = @$r; my $L = $end{$file};
    my $k = int((($s + $d/2) / $L) * 10); $k = 9 if $k > 9;
    $mT[$k] += $d; $mTT[$k] += $d*$t; $mTri[$k] += $d if $tri;
}
print "Finding 15 (bucket by slice midpoint):\n  mean:  ", join(' ', map { sprintf "%.2f", $mTT[$_]/$mT[$_] } 0..9), "\n  triad: ", join(' ', map { sprintf "%.2f", 100*$mTri[$_]/$mT[$_] } 0..9), "\n";
# how does MovementPos relate to Start / end?
my ($chk, $maxdev) = (0, 0);
open($fh, '<', $f) or die $!; <$fh>;
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1; my $mp = $a[$ix{Start}] / $end{$a[$ix{File}]}; my $dev = abs($mp - $a[$ix{MovementPos}]); $maxdev = $dev if $dev > $maxdev; $chk++; }
close $fh;
printf "MovementPos vs Start/movement-end: max deviation %.5f over %d rows\n", $maxdev, $chk;
