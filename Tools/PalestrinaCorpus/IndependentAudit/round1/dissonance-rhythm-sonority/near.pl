#!/usr/bin/perl
# near.pl -- probe the 17.1% cadence-proximity baseline of section 14.5: share of several populations
# (slices, triad slices, triad runs; by count and by time) lying within a window of a cadence arrival,
# for four arrival sets and three window sizes.  Also prints the dissonant-slice duration histogram.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }
sub split_csv { my ($line) = @_; my @f; my $cur = ''; my $q = 0;
    for my $ch (split //, $line) { if ($q) { if ($ch eq '"') { $q = 0 } else { $cur .= $ch } } else { if ($ch eq '"') { $q = 1 } elsif ($ch eq ',') { push @f, $cur; $cur = '' } else { $cur .= $ch } } }
    push @f, $cur; return @f; }
my %arr;  # set -> file -> sorted ticks
open my $C, '<', "$R/cadences.csv" or die; my $ch = <$C>; $ch =~ s/^\xEF\xBB\xBF//; $ch =~ s/\r?\n$//; my @chh = split_csv($ch); my %ci; $ci{$chh[$_]} = $_ for 0..$#chh;
while (my $l = <$C>) { $l =~ s/\r?\n$//; my @f = split_csv($l); my ($file, $tick, $susp, $ev) = @f[ $ci{File}, $ci{Tick}, $ci{Susp}, $ci{Evaded} ];
    my $isS = $susp ne 'None'; my $res = $ev eq 'False';
    push @{$arr{all}{$file}}, $tick; push @{$arr{resolved}{$file}}, $tick if $res; push @{$arr{susp}{$file}}, $tick if $isS; push @{$arr{suspResolved}{$file}}, $tick if $isS && $res; }
close $C;
for my $s (keys %arr) { for my $f (keys %{$arr{$s}}) { my %u; $u{$_}++ for @{$arr{$s}{$f}}; $arr{$s}{$f} = [ sort { $a <=> $b } keys %u ]; } }
sub overlap { my ($a, $s, $e, $w) = @_; return 0 unless $a; my ($lo, $hi) = (0, $#$a); # first arrival with t + w >= s
    while ($lo < $hi) { my $mid = int(($lo + $hi) / 2); if ($a->[$mid] + $w < $s) { $lo = $mid + 1 } else { $hi = $mid } }
    return ($a->[$lo] + $w >= $s && $a->[$lo] - $w <= $e) ? 1 : 0; }
my @sets = qw(suspResolved susp resolved all); my @wins = (192, 384, 768);
my (%cnt, %tot, %durHist);
open my $S, '<', "$R/slices.csv" or die; my %si = header($S); my ($cur, @rows);
sub process { my ($file, $rows) = @_;
    my @r = sort { $a->[0] <=> $b->[0] } @$rows;
    for my $i (0..$#r) { my ($s, $d, $cls, $qual, $root, $inv) = @{$r[$i]}; my $e = $s + $d;
        $tot{slices}++; $tot{ticks} += $d; if ($cls eq 'T') { $tot{Tslices}++; $tot{Tticks} += $d; }
        $durHist{$d}++ if $cls eq 'X' || $cls eq 'D-dissonant';
        $tot{"dimSlices_$inv"}++ if $cls eq 'T' && $qual eq 'dim';
        my $prev = $i > 0 ? $r[$i-1] : undef; my $next = $i < $#r ? $r[$i+1] : undef;
        my $runStart = $cls eq 'T' && !($prev && $prev->[0] + $prev->[1] == $s && $prev->[2] eq 'T' && $prev->[4] eq $root && $prev->[3] eq $qual && $prev->[5] eq $inv);
        my $runEnd = $cls eq 'T' && !($next && $next->[0] == $e && $next->[2] eq 'T' && $next->[4] eq $root && $next->[3] eq $qual && $next->[5] eq $inv);
        our $rs; $rs = $s if $runStart; $tot{Truns}++ if $runEnd;
        for my $set (@sets) { my $a = $arr{$set}{$file}; for my $w (@wins) {
            if (overlap($a, $s, $e, $w)) { $cnt{$set}{$w}{slicesOverlap}++; $cnt{$set}{$w}{ticksOverlap} += $d; if ($cls eq 'T') { $cnt{$set}{$w}{TslicesOverlap}++; $cnt{$set}{$w}{TticksOverlap} += $d } }
            if (overlap($a, $s, $s, $w)) { $cnt{$set}{$w}{slicesStart}++; $cnt{$set}{$w}{ticksStart} += $d; if ($cls eq 'T') { $cnt{$set}{$w}{TslicesStart}++; $cnt{$set}{$w}{TticksStart} += $d } }
            if ($runEnd && overlap($a, $rs, $e, $w)) { $cnt{$set}{$w}{TrunsOverlap}++ } } } } }
while (my $l = <$S>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $file = $f[$si{File}];
    if (defined $cur && $file ne $cur) { process($cur, \@rows); @rows = (); } $cur = $file;
    push @rows, [ @f[ $si{StartTick}, $si{DurTicks}, $si{Class}, $si{Quality}, $si{Root}, $si{Inversion} ] ]; }
process($cur, \@rows) if @rows; close $S;
printf "populations: slices %d, ticks %d, T slices %d, T ticks %d, T runs %d\n", $tot{slices}, $tot{ticks}, $tot{Tslices}, $tot{Tticks}, $tot{Truns};
print "diminished-triad SLICES by inversion: ", join(', ', map { "$_ " . ($tot{"dimSlices_$_"} // 0) } qw(first root second)), "\n";
my %den = (slicesOverlap => 'slices', ticksOverlap => 'ticks', TslicesOverlap => 'Tslices', TticksOverlap => 'Tticks', slicesStart => 'slices', ticksStart => 'ticks', TslicesStart => 'Tslices', TticksStart => 'Tticks', TrunsOverlap => 'Truns');
for my $set (@sets) { for my $w (@wins) { my $h = $cnt{$set}{$w}; printf "%-13s +-%4d: ", $set, $w;
    print join('  ', map { my $p = 100 * ($h->{$_} // 0) / $tot{$den{$_}}; sprintf("%s %.2f%%%s", $_, $p, (abs($p - 17.1) < 0.2 ? ' <==17.1' : abs($p - 10.0) < 0.2 ? ' <==10.0' : '')) } sort keys %den), "\n"; } }
my $dn = 0; $dn += $_ for values %durHist; print "\ndissonant (X + D-dissonant) slice duration histogram (ticks: count, cumulative share):\n"; my $cum = 0;
for (sort { $a <=> $b } keys %durHist) { $cum += $durHist{$_}; printf "  %5d (%.3f q): %6d  cum %.2f%%\n", $_, $_/192, $durHist{$_}, 100*$cum/$dn; }
