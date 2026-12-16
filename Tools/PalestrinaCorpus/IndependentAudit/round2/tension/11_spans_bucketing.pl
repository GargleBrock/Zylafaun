#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 11 — tenths of between-cadence spans with slice-level bucketing
# (each slice assigned wholly to the tenth holding its start / midpoint, as the §2.6 deciles were),
# plus a quarter-grid exact partition; Finding 3/9 — the motet's blocks under the old (halved) frame;
# Finding 14 substance — tension values per triad quality and inversion in the corpus.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my $MOTET = 'Sicut_cervus';
my (%sl, %end, %triadVals);
{
    open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1;
        my $f = $a[$ix{File}]; my $e = $a[$ix{Start}]+$a[$ix{DurTicks}];
        push @{$sl{$f}}, [$a[$ix{Start}], $e, $a[$ix{Tension}]]; $end{$f} = $e if !defined $end{$f} || $e > $end{$f};
        $triadVals{"$a[$ix{Quality}]/$a[$ix{Inversion}]"}{$a[$ix{Tension}]} += $a[$ix{DurTicks}] if $a[$ix{Class}] eq 'T'; }
    close $fh;
}
for my $f (keys %sl) { @{$sl{$f}} = sort { $a->[0] <=> $b->[0] } @{$sl{$f}}; }
print "Finding 14 substance — tension values carried by complete-triad slices, by quality/inversion (ticks):\n";
for my $k (sort keys %triadVals) { print "  $k: ", join(', ', map { "$_ ($triadVals{$k}{$_})" } sort { $a <=> $b } keys %{$triadVals{$k}}), "\n"; }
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
my @spans;
for my $f (sort keys %arr) { my %s; my @t = grep { !$s{$_}++ } sort { $a <=> $b } @{$arr{$f}};
    for my $i (1..$#t) { my $g = ($t[$i]-$t[$i-1])/192; push @spans, [$f, $t[$i-1], $t[$i]] if $g >= 4 && $g <= 64; } }
print "printed row:                                    7.98 9.41 9.95 10.16 10.63 10.41 11.09 11.40 12.20 11.96\n";
sub firstIdx { my ($s, $a) = @_; my ($lo, $hi) = (0, scalar(@$s)); while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($s->[$m][1] <= $a) { $lo = $m+1 } else { $hi = $m } } return $lo; }
for my $mode ('start-full', 'start-clipped', 'start-inside-only', 'mid-full', 'mid-clipped', 'end-clipped') {
    my (@T, @TT);
    for my $sp (@spans) { my ($f, $t1, $t2) = @$sp; my $s = $sl{$f}; my $L = $t2 - $t1;
        for (my $i = firstIdx($s, $t1); $i < @$s && $s->[$i][0] < $t2; $i++) {
            my ($a, $b, $t) = @{$s->[$i]};
            my $pos; my $w;
            if ($mode =~ /^start/) { next if $a < $t1; $pos = $a; }
            elsif ($mode =~ /^mid/) { my $x = $a > $t1 ? $a : $t1; my $y = $b < $t2 ? $b : $t2; $pos = ($x+$y)/2; }
            else { my $y = $b < $t2 ? $b : $t2; $pos = $y - 1e-6; }
            if ($mode =~ /clipped/) { my $x = $a > $t1 ? $a : $t1; my $y = $b < $t2 ? $b : $t2; $w = $y - $x; }
            elsif ($mode =~ /inside-only/) { next if $b > $t2; $w = $b - $a; }
            else { $w = $b - $a; }
            next if $w <= 0;
            my $k = int(10*($pos-$t1)/$L); $k = 9 if $k > 9; $k = 0 if $k < 0;
            $T[$k] += $w; $TT[$k] += $w*$t; } }
    printf "slices bucketed by %-18s weight: %s\n", $mode, join(' ', map { sprintf "%.2f", $TT[$_]/$T[$_] } 0..9);
}
# quarter grid exact partition
{
    my (@T, @TT);
    for my $sp (@spans) { my ($f, $t1, $t2) = @$sp; my $q1 = $t1/192; my $q2 = $t2/192;
        for my $k (0..9) { my $a = $q1 + ($q2-$q1)*$k/10; my $b = $q1 + ($q2-$q1)*($k+1)/10;
            for my $i (int($a)..int($b-1e-9)) { my $t = $q{$f}[$i]; next unless defined $t; my $x = $i > $a ? $i : $a; my $y = ($i+1) < $b ? $i+1 : $b; next unless $y > $x; $T[$k] += $y-$x; $TT[$k] += ($y-$x)*$t; } } }
    printf "quarter grid, exact partition of each span:    %s\n", join(' ', map { sprintf "%.2f", $TT[$_]/$T[$_] } 0..9);
}
# motet blocks under both frames
{
    open(my $fh, '<', $dir.'triad_runs.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my ($runs, $blk, $blkWin, $old16, $old16Win, $oldWin4) = (0,0,0,0,0,0); my $L;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1; next unless $a[$ix{File}] =~ /$MOTET/;
        $runs++; my ($s, $e, $dq) = @a[$ix{StartTick}, $ix{EndTick}, $ix{DurQuarters}]; $L = $end{$a[$ix{File}]};
        if ($a[$ix{IsBlock}] eq 'True') { $blk++; $blkWin++ if $s >= 1536 && $e + 1536 <= $L; }
        if ($dq >= 16) { $old16++; $old16Win++ if $s >= 3072 && $e + 3072 <= $L; } }
    close $fh;
    print "motet: triad runs $runs; blocks (>= 8 q) $blk, with 2-semibreve windows $blkWin; in the old halved frame (>= 16 q today) $old16, with windows (3072 ticks today) $old16Win\n";
    print "  corpus-wide block count with the motet in the old frame: ", 9026 - $blk + $old16, "; with windows: ", 7710 - $blkWin + $old16Win, "\n";
}
