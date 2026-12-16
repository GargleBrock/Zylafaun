#!/usr/bin/perl
# near4.pl -- Finding 19/20: onset-within shares at W = 192, 384, 576, 768 for slices (all, struck, T), quarter
# positions, sounding time inside the windows, and same-pc-set runs. Tests the hypothesis that the baseline is
# an onset share whose window constant doubled (10.0 -> 17.1).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub hdr { my $fh = shift; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h; return \%ix }
my %arr; open my $cf, '<', "$R/cadences.csv" or die $!; my $cix = hdr($cf);
while (my $l = <$cf>) { chomp $l; my @f = split /,/, $l, -1; next if $f[$cix->{Evaded}] eq 'True' || $f[$cix->{Susp}] eq 'None'; push @{$arr{$f[$cix->{File}]}}, $f[$cix->{Tick}] }
close $cf; for (keys %arr) { my %u; $u{$_} = 1 for @{$arr{$_}}; $arr{$_} = [ sort { $a <=> $b } keys %u ] }
sub near { my ($A, $s, $e, $W) = @_; return 0 unless $A; my ($lo, $hi) = (0, scalar(@$A) - 1); my $lim = $s - $W; while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] < $lim) { $lo = $m + 1 } else { $hi = $m - 1 } } return ($lo < @$A && $A->[$lo] <= $e + $W) ? 1 : 0 }
sub wtime { my ($A, $W, $spans) = @_; return 0 unless $A; my @win; for my $a (@$A) { if (@win && $a - $W <= $win[-1][1]) { $win[-1][1] = $a + $W } else { push @win, [$a - $W, $a + $W] } }
    my $t = 0; my $j = 0; for my $sp (@$spans) { my ($s, $e) = @$sp; while ($j < @win && $win[$j][1] <= $s) { $j++ } my $k = $j; while ($k < @win && $win[$k][0] < $e) { my $lo = $win[$k][0] > $s ? $win[$k][0] : $s; my $hi = $win[$k][1] < $e ? $win[$k][1] : $e; $t += $hi - $lo if $hi > $lo; $k++ } } return $t }
my %acc; sub tally { my ($n, $h, $w) = @_; $w //= 1; $acc{$n}[0] += $w if $h; $acc{$n}[1] += $w }
my @W = (192, 384, 576, 768);
open my $sf, '<', "$R/slices.csv" or die $!; my $six = hdr($sf); my $cur = ''; my @rows;
sub process { my ($file, $rows) = @_; return unless @$rows; my $A = $arr{$file}; my $end = $rows->[-1][0] + $rows->[-1][1];
    my @spans = map { [$_->[0], $_->[0] + $_->[1]] } @$rows; my $sound = 0; $sound += $_->[1] for @$rows;
    for my $W (@W) { my $wt = wtime($A, $W, \@spans); tally("sounding time inside windows W=$W", 1, $wt); $acc{"sounding time inside windows W=$W"}[1] += $sound - $wt;
        for (my $t = 0; $t < $end; $t += 192) { tally("quarter positions within W=$W (closed)", near($A, $t, $t, $W)) } }
    my ($cs, $ce, $ck); my @sets;
    for my $r (@$rows) { my ($s, $d, $cls, $att, $pcs) = @$r; my $e = $s + $d;
        for my $W (@W) { my $hs = near($A, $s, $s, $W); tally("slices onset within W=$W (count)", $hs); tally("slices onset within W=$W (time)", $hs, $d); tally("struck slices onset within W=$W", $hs) if $att > 0; tally("T slices onset within W=$W", $hs) if $cls eq 'T'; tally("slices overlap W=$W (count)", near($A, $s, $e, $W)) }
        if (defined $cs && $s == $ce && $pcs eq $ck) { $ce = $e } else { push @sets, [$cs, $ce] if defined $cs; ($cs, $ce, $ck) = ($s, $e, $pcs) } }
    push @sets, [$cs, $ce] if defined $cs;
    for my $c (@sets) { my ($s, $e) = @$c; for my $W (@W) { tally("same-pc-set runs onset within W=$W", near($A, $s, $s, $W)); tally("same-pc-set runs overlap W=$W", near($A, $s, $e, $W)) } } }
while (my $l = <$sf>) { chomp $l; my @f = split /,/, $l, -1; my $file = $f[$six->{File}]; if ($file ne $cur) { process($cur, \@rows); @rows = (); $cur = $file }
    push @rows, [ $f[$six->{StartTick}], $f[$six->{DurTicks}], $f[$six->{Class}], $f[$six->{Attacks}], $f[$six->{Pcs}] ] }
process($cur, \@rows); close $sf;
for my $k (sort keys %acc) { my ($h, $t) = @{$acc{$k}}; printf "%-50s %.2f%%\n", $k, 100*($h // 0)/$t }
