#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 11 (tenth-by-tenth means of §2.5 / T8), Finding 13 (the T8 line),
# and the motet old-frame test for Finding 3's 7,056 spans.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my $MOTET = 'Sicut_cervus';
my %sl;
{
    open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1;
        push @{$sl{$a[$ix{File}]}}, [$a[$ix{Start}], $a[$ix{Start}]+$a[$ix{DurTicks}], $a[$ix{Tension}]]; }
    close $fh;
}
for my $f (keys %sl) { @{$sl{$f}} = sort { $a->[0] <=> $b->[0] } @{$sl{$f}}; }
my %q;
{
    open(my $fh, '<', $dir.'tension_quarters.csv') or die $!; <$fh>;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my ($f, $qi, $t) = split /,/, $l, -1; $q{$f}[$qi] = $t; }
    close $fh;
}
my %arr;
{
    open(my $fh, '<', $dir.'cadences.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1;
        push @{$arr{$a[$ix{File}]}}, $a[$ix{Tick}] if $a[$ix{Evaded}] eq 'False' && $a[$ix{Susp}] ne 'None'; }
    close $fh;
}
# spans
my @spans; # [file, t1, t2]
for my $f (sort keys %arr) { my %s; my @t = grep { !$s{$_}++ } sort { $a <=> $b } @{$arr{$f}};
    for my $i (1..$#t) { my $g = ($t[$i]-$t[$i-1])/192; push @spans, [$f, $t[$i-1], $t[$i]] if $g >= 4 && $g <= 64; } }
printf "spans (distinct arrivals, 4..64 q): %d\n", scalar @spans;
# motet old-frame test
{
    my @t = sort { $a <=> $b } @{$arr{(grep { /$MOTET/ } keys %arr)[0]}}; my %s; @t = grep { !$s{$_}++ } @t;
    my @g = map { ($t[$_]-$t[$_-1])/192 } 1..$#t;
    my $now = grep { $_ >= 4 && $_ <= 64 } @g; my $half = grep { $_/2 >= 4 && $_/2 <= 64 } @g; my $dbl = grep { $_*2 >= 4 && $_*2 <= 64 } @g;
    printf "motet: %d completed suspension arrivals, gaps (q): %s; in 4..64 now %d; if the old frame halved them %d; if it doubled them %d\n", scalar @t, join(' ', @g), $now, $half, $dbl;
}
# time-weighted mean of tension over [a,b) in a file from slices
sub meanOver { my ($f, $a, $b) = @_; my $s = $sl{$f}; my ($tk, $tt) = (0, 0);
    # binary search for first slice with end > a
    my ($lo, $hi) = (0, scalar(@$s)); while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($s->[$m][1] <= $a) { $lo = $m+1 } else { $hi = $m } }
    for (my $i = $lo; $i < @$s && $s->[$i][0] < $b; $i++) { my $x = $s->[$i][0] > $a ? $s->[$i][0] : $a; my $y = $s->[$i][1] < $b ? $s->[$i][1] : $b; next unless $y > $x; $tk += $y-$x; $tt += ($y-$x)*$s->[$i][2]; }
    return ($tk, $tt); }
sub tenths { my ($label, $offsetStart, $offsetEnd, $mode, $skipMotet) = @_;
    my (@T, @TT, @perSpan, $n);
    for my $sp (@spans) { my ($f, $t1, $t2) = @$sp; next if $skipMotet && $f =~ /$MOTET/; my $a0 = $t1 + $offsetStart; my $b0 = $t2 + $offsetEnd; next unless $b0 > $a0; $n++;
        my @m;
        for my $k (0..9) { my $a = $a0 + ($b0-$a0)*$k/10; my $b = $a0 + ($b0-$a0)*($k+1)/10; my ($tk, $tt) = meanOver($f, $a, $b);
            $T[$k] += $tk; $TT[$k] += $tt; $m[$k] = $tk ? $tt/$tk : undef; }
        push @perSpan, \@m; }
    my @pooled = map { $T[$_] ? $TT[$_]/$T[$_] : 0 } 0..9;
    my @avg; for my $k (0..9) { my ($s, $c) = (0, 0); for (@perSpan) { next unless defined $_->[$k]; $s += $_->[$k]; $c++; } $avg[$k] = $c ? $s/$c : 0; }
    printf "%-44s n=%d pooled: %s | per-span averaged: %s\n", $label, $n, join(' ', map { sprintf "%.2f", $_ } @pooled), join(' ', map { sprintf "%.2f", $_ } @avg);
    return @pooled; }
print "printed row:                                 7.98 9.41 9.95 10.16 10.63 10.41 11.09 11.40 12.20 11.96\n";
my @base = tenths('[arrival, next arrival)', 0, 0, 'slices', 0);
tenths('[arrival, next arrival) without the motet', 0, 0, 'slices', 1);
tenths('[arrival+1q, next arrival)', 192, 0, 'slices', 0);
tenths('[arrival, next arrival+1q)', 0, 192, 'slices', 0);
tenths('[arrival+1q, next arrival+1q)', 192, 192, 'slices', 0);
tenths('[arrival+2q, next arrival)', 384, 0, 'slices', 0);
tenths('[arrival-1q, next arrival-1q)', -192, -192, 'slices', 0);
tenths('[arrival+1q, next arrival-1q)', 192, -192, 'slices', 0);
tenths('[arrival-2q, next arrival-2q)', -384, -384, 'slices', 0);
# quarter-grid variants: cells i in [q1, q2), tenth = floor(10*(i-q1)/(q2-q1))
for my $v ([0,0], [1,0], [0,1], [1,1], [-1,-1]) {
    my ($o1, $o2) = @$v; my (@S, @C, @Smid, @Cmid);
    for my $sp (@spans) { my ($f, $t1, $t2) = @$sp; my $q1 = $t1/192 + $o1; my $q2 = $t2/192 + $o2; my $n = $q2 - $q1; next if $n <= 0;
        for my $i ($q1..$q2-1) { my $t = $q{$f}[$i]; next unless defined $t; my $k = int(10*($i-$q1)/$n); $k = 9 if $k > 9; $S[$k] += $t; $C[$k]++;
            my $km = int(10*($i-$q1+0.5)/$n); $km = 9 if $km > 9; $Smid[$km] += $t; $Cmid[$km]++; } }
    printf "quarter grid cells [q1%+d, q2%+d), tenth by cell start: %s | by cell midpoint: %s\n", $o1, $o2, join(' ', map { sprintf "%.2f", $C[$_] ? $S[$_]/$C[$_] : 0 } 0..9), join(' ', map { sprintf "%.2f", $Cmid[$_] ? $Smid[$_]/$Cmid[$_] : 0 } 0..9);
}
# Finding 13: lines
my @printed = (7.98, 9.41, 9.95, 10.16, 10.63, 10.41, 11.09, 11.40, 12.20, 11.96);
for my $set (['printed row', \@printed], ['recomputed pooled row', \@base]) {
    my ($name, $r) = @$set;
    my $slopeEnd = ($r->[9]-$r->[0])/0.9; my $intEnd = $r->[0] - 0.05*$slopeEnd;
    my ($sx,$sy,$sxx,$sxy,$n)=(0,0,0,0,10); for my $k (0..9) { my $p = ($k+0.5)/10; $sx+=$p; $sy+=$r->[$k]; $sxx+=$p*$p; $sxy+=$p*$r->[$k]; }
    my $b = ($n*$sxy-$sx*$sy)/($n*$sxx-$sx*$sx); my $a = ($sy-$b*$sx)/$n;
    my ($sx2,$sxx2,$sxy2)=(0,0,0); for my $k (0..9) { my $p = $k/10; $sx2+=$p; $sxx2+=$p*$p; $sxy2+=$p*$r->[$k]; }
    my $b2 = ($n*$sxy2-$sx2*$sy)/($n*$sxx2-$sx2*$sx2); my $a2 = ($sy-$b2*$sx2)/$n;
    printf "Finding 13 (%s): endpoint line through (0.05,%.2f),(0.95,%.2f): %.2f + %.2f p; line through (0,first),(1,last): %.2f + %.2f p; OLS at tenth midpoints: %.2f + %.2f p; OLS at p=k/10: %.2f + %.2f p\n",
        $name, $r->[0], $r->[9], $intEnd, $slopeEnd, $r->[0], $r->[9]-$r->[0], $a, $b, $a2, $b2;
    print "   curve minus endpoint line at tenths 1..3: ", join(' ', map { sprintf "%+.2f", $r->[$_] - ($intEnd + $slopeEnd*(($_+0.5)/10)) } 0..2), "; curve minus OLS line at tenths 1..3: ", join(' ', map { sprintf "%+.2f", $r->[$_] - ($a + $b*(($_+0.5)/10)) } 0..2), "\n";
}
