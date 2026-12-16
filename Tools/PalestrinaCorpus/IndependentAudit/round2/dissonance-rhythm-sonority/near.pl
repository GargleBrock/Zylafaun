#!/usr/bin/perl
# near.pl -- Findings 19 and 20: cadence proximity. Arrivals = cadences.csv rows with Susp != None and
# Evaded = False (9,806). A span [s,e] is "within +/-W" of an arrival a when s <= a+W and e >= a-W
# (closed overlap); a start is "within" when |s-a| <= W. Baselines are computed for several populations.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub hdr { my $fh = shift; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h; return \%ix }

# arrivals
my (%arrS, %arrN);
open my $cf, '<', "$R/cadences.csv" or die $!; my $cix = hdr($cf);
while (my $l = <$cf>) { chomp $l; my @f = split /,/, $l, -1; next if $f[$cix->{Evaded}] eq 'True';
    push @{$arrN{$f[$cix->{File}]}}, $f[$cix->{Tick}]; push @{$arrS{$f[$cix->{File}]}}, $f[$cix->{Tick}] if $f[$cix->{Susp}] ne 'None' }
close $cf;
for my $h (\%arrS, \%arrN) { for (keys %$h) { my %u; $u{$_} = 1 for @{$h->{$_}}; $h->{$_} = [ sort { $a <=> $b } keys %u ] } }
my $nS = 0; $nS += @{$arrS{$_}} for keys %arrS; print "distinct suspension-cadence arrival ticks: $nS\n";

sub near_span { my ($arr, $s, $e, $W) = @_; return 0 unless $arr; my ($lo, $hi) = (0, scalar(@$arr) - 1); my $lim = $s - $W;
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($arr->[$m] < $lim) { $lo = $m + 1 } else { $hi = $m - 1 } }
    return ($lo < @$arr && $arr->[$lo] <= $e + $W) ? 1 : 0 }
sub near_open { my ($arr, $s, $e, $W) = @_; return 0 unless $arr; my ($lo, $hi) = (0, scalar(@$arr) - 1); my $lim = $s - $W;
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($arr->[$m] <= $lim) { $lo = $m + 1 } else { $hi = $m - 1 } }
    return ($lo < @$arr && $arr->[$lo] < $e + $W) ? 1 : 0 }
sub windows_time { my ($arr, $W, $spans) = @_; return 0 unless $arr;  # exact sounding time inside the union of [a-W,a+W]
    my @win; for my $a (@$arr) { if (@win && $a - $W <= $win[-1][1]) { $win[-1][1] = $a + $W } else { push @win, [$a - $W, $a + $W] } }
    my $t = 0; my $j = 0;
    for my $sp (@$spans) { my ($s, $e) = @$sp; while ($j < @win && $win[$j][1] <= $s) { $j++ } my $k = $j;
        while ($k < @win && $win[$k][0] < $e) { my $lo = $win[$k][0] > $s ? $win[$k][0] : $s; my $hi = $win[$k][1] < $e ? $win[$k][1] : $e; $t += $hi - $lo if $hi > $lo; $k++ } }
    return $t }

# diminished runs and triad runs, per file
my (%dim, %tr);
open my $df, '<', "$R/diminished_triads.csv" or die $!; my $dix = hdr($df);
while (my $l = <$df>) { chomp $l; my @f = split /,/, $l, -1; push @{$dim{$f[$dix->{File}]}}, [ $f[$dix->{StartTick}], $f[$dix->{EndTick}], $f[$dix->{NearCadence}] eq 'True' ? 1 : 0 ] }
close $df;
open my $tf, '<', "$R/triad_runs.csv" or die $!; my $tix = hdr($tf);
while (my $l = <$tf>) { chomp $l; my @f = split /,/, $l, -1; push @{$tr{$f[$tix->{File}]}}, [ $f[$tix->{StartTick}], $f[$tix->{EndTick}], $f[$tix->{NearCadence}] eq 'True' ? 1 : 0, $f[$tix->{IsBlock}] eq 'True' ? 1 : 0, $f[$tix->{DurQuarters}] ] }
close $tf;

my %acc;   # name -> [hits, total]
sub tally { my ($name, $hit, $w) = @_; $w //= 1; $acc{$name}[0] += $w if $hit; $acc{$name}[1] += $w }
my %dimlen; my %chordlen_hit; my %chordlen_n;   # for the length-matched baselines

# slices per file
open my $sf, '<', "$R/slices.csv" or die $!; my $six = hdr($sf);
my $cur = ''; my @rows;
sub process_file {
    my ($file, $rows) = @_; return unless @$rows;
    my $A = $arrS{$file}; my $AN = $arrN{$file};
    my $end = $rows->[-1][0] + $rows->[-1][1];
    my @spans = map { [ $_->[0], $_->[0] + $_->[1] ] } @$rows;
    # slices
    for my $r (@$rows) { my ($s, $d, $cls, $att) = @$r; my $e = $s + $d; my $h = near_span($A, $s, $e, 384); my $hs = (near_span($A, $s, $s, 384));
        tally('slices overlap (count)', $h); tally('slices overlap (time)', $h, $d); tally('slices start within (count)', $hs); tally('slices start within (time)', $hs, $d);
        if ($cls eq 'T') { tally('T slices overlap (count)', $h); tally('T slices overlap (time)', $h, $d); tally('T slices start within (count)', $hs) }
        if ($att > 0) { tally('struck slices overlap (count)', $h); tally('struck slices start within (count)', $hs); tally('struck T slices overlap (count)', $h) if $cls eq 'T' }
        tally('slices overlap +/-192 (count)', near_span($A, $s, $e, 192)); tally('slices overlap +/-192 (time)', near_span($A, $s, $e, 192), $d);
        tally('slices overlap +/-768 (count)', near_span($A, $s, $e, 768));
    }
    # same-chord triad runs (contiguous T slices with the same Root, Quality, Inversion)
    my ($cs, $ce, $ckey); my @chords;
    for my $r (@$rows) { my ($s, $d, $cls, $att, $key) = @$r; my $e = $s + $d;
        if ($cls eq 'T' && defined $cs && $s == $ce && $key eq $ckey) { $ce = $e }
        else { push @chords, [$cs, $ce] if defined $cs; if ($cls eq 'T') { ($cs, $ce, $ckey) = ($s, $e, $key) } else { undef $cs } } }
    push @chords, [$cs, $ce] if defined $cs;
    for my $c (@chords) { my ($s, $e) = @$c; my $h = near_span($A, $s, $e, 384); tally('same-chord triad runs overlap', $h); tally('same-chord triad runs start within', near_span($A, $s, $s, 384)); tally('same-chord triad runs overlap (time)', $h, $e - $s);
        my $lq = ($e - $s) / 192; $chordlen_n{$lq}++; $chordlen_hit{$lq}++ if $h; tally('same-chord runs overlap, all non-evaded arrivals', near_span($AN, $s, $e, 384)) }
    # quarter positions and span time
    for (my $t = 0; $t < $end; $t += 192) { tally('quarter positions within +/-384 (closed)', near_span($A, $t, $t, 384)); tally('quarter positions within +/-384 (open)', near_open($A, $t, $t, 384)); tally('quarter positions within +/-192 (closed)', near_span($A, $t, $t, 192)) }
    my $sound = 0; $sound += $_->[1] for @$rows;
    tally('sounding time inside +/-384 windows', 1, windows_time($A, 384, \@spans)); $acc{'sounding time inside +/-384 windows'}[1] += $sound - windows_time($A, 384, \@spans);
    tally('sounding time inside +/-192 windows', 1, windows_time($A, 192, \@spans)); $acc{'sounding time inside +/-192 windows'}[1] += $sound - windows_time($A, 192, \@spans);
    my $span_in = windows_time($A, 384, [[0, $end]]); tally('span time (0..end) inside +/-384 windows', 1, $span_in); $acc{'span time (0..end) inside +/-384 windows'}[1] += $end - $span_in;
    # diminished runs: reproduce 34.3, test open/closed, and the length-matched placement baseline
    for my $d (@{$dim{$file} || []}) { my ($s, $e, $flag) = @$d; my $h = near_span($A, $s, $e, 384); tally('dim runs overlap (closed)', $h); tally('dim runs overlap (open)', near_open($A, $s, $e, 384));
        tally('dim runs: my closed test agrees with NearCadence flag', $h == $flag); tally('dim runs start within', near_span($A, $s, $s, 384)); tally('dim runs overlap, all non-evaded arrivals', near_span($AN, $s, $e, 384));
        my $len = $e - $s; $dimlen{$len/192}++; my ($hits, $tot) = (0, 0);
        for (my $t = 0; $t + $len <= $end; $t += 192) { $tot++; $hits++ if near_span($A, $t, $t + $len, 384) }
        tally('length-matched random placement of each dim run (mean share)', 1, $tot ? $hits/$tot : 0); $acc{'length-matched random placement of each dim run (mean share)'}[1] += $tot ? 1 - $hits/$tot : 0; }
    # triad runs
    for my $t (@{$tr{$file} || []}) { my ($s, $e, $flag, $blk, $dq) = @$t; my $h = near_span($A, $s, $e, 384); tally('triad runs overlap', $h); tally('triad runs start within', near_span($A, $s, $s, 384)); tally('triad runs overlap (time)', $h, $e - $s);
        tally('triad runs: my closed test agrees with NearCadence flag', $h == $flag); tally('triad runs NearCadence flag', $flag); tally('triad runs end within +/-384', near_span($A, $e, $e, 384));
        tally('triad runs overlap, all non-evaded arrivals', near_span($AN, $s, $e, 384)); tally('triad runs overlap +/-192', near_span($A, $s, $e, 192)); tally('triad runs overlap +/-768', near_span($A, $s, $e, 768));
        if ($blk) { tally('blocks (IsBlock) overlap', $h); tally('blocks end within +/-384', near_span($A, $e, $e, 384)); tally('blocks NearCadence flag', $flag) }
        if ($dq >= 4) { tally('runs >= 4 q overlap', $h); tally('runs >= 4 q end within', near_span($A, $e, $e, 384)) } }
}
while (my $l = <$sf>) { chomp $l; my @f = split /,/, $l, -1; my $file = $f[$six->{File}];
    if ($file ne $cur) { process_file($cur, \@rows); @rows = (); $cur = $file }
    push @rows, [ $f[$six->{StartTick}], $f[$six->{DurTicks}], $f[$six->{Class}], $f[$six->{Attacks}], join('/', $f[$six->{Root}], $f[$six->{Quality}], $f[$six->{Inversion}]) ] }
process_file($cur, \@rows); close $sf;
for my $k (sort keys %acc) { my ($h, $t) = @{$acc{$k}}; printf "%-62s %12.1f / %12.1f = %.2f%%\n", $k, $h, $t, 100*$h/$t }
# length-matched same-chord baseline: weight the same-chord run near-share of each length by the dim-run length distribution
my ($num, $den) = (0, 0); for my $lq (keys %dimlen) { next unless $chordlen_n{$lq}; $num += $dimlen{$lq} * $chordlen_hit{$lq}/$chordlen_n{$lq}; $den += $dimlen{$lq} }
printf "same-chord triad runs, near-share re-weighted to the dim-run length mix: %.2f%% (lengths covered %d of %d runs)\n", 100*$num/$den, $den, 6417;
print "same-chord run near-share by length (q): ", join('  ', map { sprintf('%s:%.1f%%(n=%d)', $_, 100*$chordlen_hit{$_}/$chordlen_n{$_}, $chordlen_n{$_}) } grep { $chordlen_n{$_} >= 200 } sort { $a <=> $b } keys %chordlen_n), "\n";
print "dim-run length mix (q): ", join('  ', map { "$_:$dimlen{$_}" } sort { $a <=> $b } keys %dimlen), "\n";
