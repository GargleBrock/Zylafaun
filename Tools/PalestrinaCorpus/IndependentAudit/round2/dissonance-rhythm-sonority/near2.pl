#!/usr/bin/perl
# near2.pl -- more probes for findings 19 and 20: (i) what definition the NearCadence flag of triad_runs.csv
# follows (so that "blocks ending at a cadence 7.7%" and the 20.7% are understood); (ii) baselines averaged
# per movement instead of pooled; (iii) further populations at W = 192 and 384.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub hdr { my $fh = shift; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h; return \%ix }
my %sets;   # arrival sets: name -> file -> sorted ticks
open my $cf, '<', "$R/cadences.csv" or die $!; my $cix = hdr($cf);
while (my $l = <$cf>) { chomp $l; my @f = split /,/, $l, -1; my $file = $f[$cix->{File}]; my $t = $f[$cix->{Tick}];
    my $ev = $f[$cix->{Evaded}] eq 'True'; my $susp = $f[$cix->{Susp}] ne 'None';
    push @{$sets{'susp, not evaded (9,806)'}{$file}}, $t if $susp && !$ev;
    push @{$sets{'susp, evaded or not (26,533)'}{$file}}, $t if $susp;
    push @{$sets{'all not evaded (54,524)'}{$file}}, $t unless $ev;
    push @{$sets{'all rows (71,251)'}{$file}}, $t;
    push @{$sets{'not evaded and FullStop'}{$file}}, $t if !$ev && $f[$cix->{FullStop}] eq 'True';
    push @{$sets{'not evaded and PhraseFinal'}{$file}}, $t if !$ev && $f[$cix->{PhraseFinal}] eq 'True';
    push @{$sets{'not evaded, KernelCount>=2'}{$file}}, $t if !$ev && $f[$cix->{KernelCount}] >= 2;
    push @{$sets{'susp not evaded, or not evaded FullStop'}{$file}}, $t if !$ev && ($susp || $f[$cix->{FullStop}] eq 'True');
}
close $cf;
for my $s (values %sets) { for (keys %$s) { my %u; $u{$_} = 1 for @{$s->{$_}}; $s->{$_} = [ sort { $a <=> $b } keys %u ] } }
sub near_span { my ($arr, $s, $e, $W) = @_; return 0 unless $arr; my ($lo, $hi) = (0, scalar(@$arr) - 1); my $lim = $s - $W;
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($arr->[$m] < $lim) { $lo = $m + 1 } else { $hi = $m - 1 } }
    return ($lo < @$arr && $arr->[$lo] <= $e + $W) ? 1 : 0 }
sub near_half { my ($arr, $s, $e, $W) = @_; return 0 unless $arr; my ($lo, $hi) = (0, scalar(@$arr) - 1); my $lim = $s - $W;   # [s-W, e+W)
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($arr->[$m] < $lim) { $lo = $m + 1 } else { $hi = $m - 1 } }
    return ($lo < @$arr && $arr->[$lo] < $e + $W) ? 1 : 0 }

# triad runs: try to reproduce the NearCadence flag
my @tr; open my $tf, '<', "$R/triad_runs.csv" or die $!; my $tix = hdr($tf);
while (my $l = <$tf>) { chomp $l; my @f = split /,/, $l, -1; push @tr, [ $f[$tix->{File}], $f[$tix->{StartTick}], $f[$tix->{EndTick}], $f[$tix->{NearCadence}] eq 'True' ? 1 : 0, $f[$tix->{IsBlock}] eq 'True' ? 1 : 0 ] }
close $tf;
my $flag = 0; $flag += $_->[3] for @tr; printf "triad runs %d ; NearCadence True %d = %.2f%%\n", scalar @tr, $flag, 100*$flag/@tr;
my @tests = (
    ['overlap, closed, W',      sub { my ($A, $s, $e, $W) = @_; near_span($A, $s, $e, $W) }],
    ['overlap, half-open, W',   sub { my ($A, $s, $e, $W) = @_; near_half($A, $s, $e, $W) }],
    ['start within W',          sub { my ($A, $s, $e, $W) = @_; near_span($A, $s, $s, $W) }],
    ['end within W',            sub { my ($A, $s, $e, $W) = @_; near_span($A, $e, $e, $W) }],
    ['end within [e-W, e]',     sub { my ($A, $s, $e, $W) = @_; near_span($A, $e - $W, $e, 0) }],
    ['end within [e, e+W]',     sub { my ($A, $s, $e, $W) = @_; near_span($A, $e, $e + $W, 0) }],
    ['start within [s-W, s]',   sub { my ($A, $s, $e, $W) = @_; near_span($A, $s - $W, $s, 0) }],
    ['start within [s, s+W]',   sub { my ($A, $s, $e, $W) = @_; near_span($A, $s, $s + $W, 0) }],
    ['arrival inside [s, e]',   sub { my ($A, $s, $e, $W) = @_; near_span($A, $s, $e, 0) }],
    ['arrival inside [s, e)',   sub { my ($A, $s, $e, $W) = @_; near_half($A, $s, $e, 0) }],
    ['arrival inside [s+W, e-W]', sub { my ($A, $s, $e, $W) = @_; $e - $W >= $s + $W ? near_span($A, $s + $W, $e - $W, 0) : 0 }],
    ['[s-W, e+W] contains arrival AND e-W <= arrival (ends at/after it)', sub { my ($A, $s, $e, $W) = @_; near_span($A, $e - $W, $e + $W, 0) }],
);
print "best reproductions of the triad-run flag (agreement >= 95%):\n";
my @best;
for my $sn (sort keys %sets) { for my $W (0, 96, 192, 384, 576, 768, 1536) { for my $t (@tests) { my ($nm, $fn) = @$t; my ($agree, $hits) = (0, 0);
    for my $r (@tr) { my $h = $fn->($sets{$sn}{$r->[0]}, $r->[1], $r->[2], $W); $hits += $h; $agree++ if $h == $r->[3] }
    push @best, [ $agree/@tr, sprintf('%-32s %-40s W=%-5d near %.2f%%  agreement %.2f%%', $sn, $nm, $W, 100*$hits/@tr, 100*$agree/@tr) ] } } }
print "  $_->[1]\n" for grep { $_->[0] >= 0.95 } sort { $b->[0] <=> $a->[0] } @best;
print "  (top 5 anyway)\n"; print "  $_->[1]\n" for (sort { $b->[0] <=> $a->[0] } @best)[0..4];
# blocks: share flagged, and the share under the best reading
my @blocks = grep { $_->[4] } @tr; my $bf = 0; $bf += $_->[3] for @blocks; printf "blocks %d ; flagged %d = %.2f%%\n", scalar @blocks, $bf, 100*$bf/@blocks;

# per-movement averaged baselines and more populations (slices)
my $A9 = $sets{'susp, not evaded (9,806)'};
open my $sf, '<', "$R/slices.csv" or die $!; my $six = hdr($sf);
my (%pm, %pooled); my $cur = ''; my @rows;
sub add { my ($name, $file, $hit, $w) = @_; $w //= 1; $pm{$name}{$file}[0] += $w if $hit; $pm{$name}{$file}[1] += $w }
sub process { my ($file, $rows) = @_; return unless @$rows; my $A = $A9->{$file};
    my ($cs, $ce, $ckey); my @chords;
    for my $r (@$rows) { my ($s, $d, $cls, $att, $key) = @$r; my $e = $s + $d;
        for my $W (192, 384) { my $h = near_span($A, $s, $e, $W); add("slices overlap W=$W (count)", $file, $h); add("slices overlap W=$W (time)", $file, $h, $d);
            add("T slices overlap W=$W (count)", $file, $h) if $cls eq 'T'; add("T slices start within W=$W (time)", $file, near_span($A, $s, $s, $W), $d) if $cls eq 'T';
            add("struck slices start within W=$W", $file, near_span($A, $s, $s, $W)) if $att > 0; add("slices start within W=$W (count)", $file, near_span($A, $s, $s, $W)); }
        if ($cls eq 'T' && defined $cs && $s == $ce && $key eq $ckey) { $ce = $e } else { push @chords, [$cs, $ce] if defined $cs; if ($cls eq 'T') { ($cs, $ce, $ckey) = ($s, $e, $key) } else { undef $cs } } }
    push @chords, [$cs, $ce] if defined $cs;
    for my $c (@chords) { my ($s, $e) = @$c; for my $W (192, 384) { add("same-chord triad runs overlap W=$W", $file, near_span($A, $s, $e, $W)); add("same-chord triad runs overlap W=$W (time)", $file, near_span($A, $s, $e, $W), $e - $s); add("same-chord triad runs start within W=$W", $file, near_span($A, $s, $s, $W)) } }
}
while (my $l = <$sf>) { chomp $l; my @f = split /,/, $l, -1; my $file = $f[$six->{File}]; if ($file ne $cur) { process($cur, \@rows); @rows = (); $cur = $file }
    push @rows, [ $f[$six->{StartTick}], $f[$six->{DurTicks}], $f[$six->{Class}], $f[$six->{Attacks}], join('/', $f[$six->{Root}], $f[$six->{Quality}], $f[$six->{Inversion}]) ] }
process($cur, \@rows); close $sf;
for my $r (@tr) { for my $W (192, 384) { add("triad runs overlap W=$W", $r->[0], near_span($A9->{$r->[0]}, $r->[1], $r->[2], $W)); add("triad runs start within W=$W", $r->[0], near_span($A9->{$r->[0]}, $r->[1], $r->[1], $W)) } }
print "population: pooled share | mean of per-movement shares (movements with the population)\n";
for my $name (sort keys %pm) { my ($h, $t, $sum, $n) = (0, 0, 0, 0); for my $f (keys %{$pm{$name}}) { my ($a, $b) = @{$pm{$name}{$f}}; $a //= 0; next unless $b; $h += $a; $t += $b; $sum += $a/$b; $n++ }
    printf "  %-48s %6.2f%% | %6.2f%% (n=%d)\n", $name, 100*$h/$t, 100*$sum/$n, $n }
