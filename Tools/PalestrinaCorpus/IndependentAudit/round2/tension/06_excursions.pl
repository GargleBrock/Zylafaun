#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 12 (28.4 vs 28.3 per 100 minims) and Finding 5 (gap p90 12.5 vs 13).
# An excursion = maximal run of contiguous slices (same file, Start == previous Start + DurTicks) with Tension > 11.5.
# Also the cardinality-aware variant (Tension > Ceiling). Gaps = ticks from an excursion's end to the next's start in the same file.
# Percentile rules tried: nearest-rank (cumulative share >= p), linear interpolation (R type 7), Excel exclusive (R type 6),
# midpoint-of-jump rule, and a sub-quarter resolution histogram around 12–13 quarters.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/tension_slices.csv';
open(my $fh, '<', $f) or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
my ($ticks, $silenceGaps) = (0, 0);
my ($pf, $pe) = ('', -1);
my (@lenF, @lenC, @gapF, @gapC);
my ($inF, $inC, $startF, $startC, $endF, $endC) = (0,0,0,0,0,0);
my ($lastEndF, $lastEndC) = (undef, undef);
sub closeF { if ($inF) { push @lenF, $endF - $startF; $lastEndF = $endF; $inF = 0; } }
sub closeC { if ($inC) { push @lenC, $endC - $startC; $lastEndC = $endC; $inC = 0; } }
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next unless length $l;
    my @a = split /,/, $l, -1;
    my ($file, $s, $d, $t, $c) = @a[$ix{File}, $ix{Start}, $ix{DurTicks}, $ix{Tension}, $ix{Ceiling}];
    $ticks += $d;
    my $contig = ($file eq $pf && $s == $pe);
    if ($file ne $pf) { closeF(); closeC(); $lastEndF = undef; $lastEndC = undef; }
    elsif (!$contig) { $silenceGaps++; closeF(); closeC(); }
    my $cnum = ($c =~ /inf/i) ? 9e9 : $c;
    my $aF = $t > 11.5 + 1e-9; my $aC = $t > $cnum + 1e-9;
    if ($aF) { if (!$inF) { $inF = 1; $startF = $s; push @gapF, $s - $lastEndF if defined $lastEndF; } $endF = $s + $d; } else { closeF(); }
    if ($aC) { if (!$inC) { $inC = 1; $startC = $s; push @gapC, $s - $lastEndC if defined $lastEndC; } $endC = $s + $d; } else { closeC(); }
    $pf = $file; $pe = $s + $d;
}
closeF(); closeC(); close $fh;
printf "sounding ticks %d = %.1f quarters = %.1f minims; slice-boundary gaps (silence) inside files: %d\n", $ticks, $ticks/192, $ticks/384, $silenceGaps;
sub pct_nearest { my ($p, @v) = @_; @v = sort { $a <=> $b } @v; my $k = int($p * @v + 0.999999999); $k = 1 if $k < 1; return $v[$k-1]; }
sub pct_lin7 { my ($p, @v) = @_; @v = sort { $a <=> $b } @v; my $h = ($#v) * $p; my $lo = int($h); my $fr = $h - $lo; return $lo >= $#v ? $v[-1] : $v[$lo] + $fr * ($v[$lo+1] - $v[$lo]); }
sub pct_excl6 { my ($p, @v) = @_; @v = sort { $a <=> $b } @v; my $h = (@v + 1) * $p - 1; my $lo = int($h); my $fr = $h - $lo; return $lo < 0 ? $v[0] : $lo >= $#v ? $v[-1] : $v[$lo] + $fr * ($v[$lo+1] - $v[$lo]); }
sub pct_midjump { # value where cumulative share first reaches p; if the share just before the step is below p and at the step above p, and p is not inside a flat, average the step value with the previous distinct value
    my ($p, @v) = @_; @v = sort { $a <=> $b } @v; my $n = @v; my %cnt; $cnt{$_}++ for @v; my @d = sort { $a <=> $b } keys %cnt; my $c = 0; my $prev;
    for my $x (@d) { my $before = $c / $n; $c += $cnt{$x}; my $after = $c / $n; if ($after >= $p) { return defined $prev && $before < $p ? ($prev + $x) / 2 : $x; } $prev = $x; } return $d[-1];
}
for my $set (['flat 11.5', \@lenF, \@gapF], ['cardinality-aware', \@lenC, \@gapC]) {
    my ($name, $L, $G) = @$set;
    my @lq = map { $_ / 192 } @$L; my @gq = map { $_ / 192 } @$G;
    my $n = @lq; my $le2 = grep { $_ <= 2 + 1e-9 } @lq;
    printf "\n[%s] excursions %d; per 100 quarters %.3f; per 100 minims %.3f (2 x %.3f = %.3f); median %.2f q; p90 %.2f q; max %.2f q; <= one minim %.2f%%; > one minim %.2f%%\n",
        $name, $n, 100*$n/($ticks/192), 100*$n/($ticks/384), 100*$n/($ticks/192), 2*100*$n/($ticks/192), pct_nearest(0.5, @lq), pct_nearest(0.9, @lq), (sort { $b <=> $a } @lq)[0], 100*$le2/$n, 100*($n-$le2)/$n;
    my $ng = @gq;
    printf "  gaps %d: median nearest %.2f lin7 %.2f excl6 %.2f midjump %.2f | p10 nearest %.2f lin7 %.2f excl6 %.2f midjump %.2f | p90 nearest %.2f lin7 %.2f excl6 %.2f midjump %.2f\n", $ng,
        pct_nearest(0.5,@gq), pct_lin7(0.5,@gq), pct_excl6(0.5,@gq), pct_midjump(0.5,@gq),
        pct_nearest(0.1,@gq), pct_lin7(0.1,@gq), pct_excl6(0.1,@gq), pct_midjump(0.1,@gq),
        pct_nearest(0.9,@gq), pct_lin7(0.9,@gq), pct_excl6(0.9,@gq), pct_midjump(0.9,@gq);
    my @sg = sort { $a <=> $b } @gq; my %cum; my $c = 0; my %cnt; $cnt{$_}++ for @sg;
    print "  gap cumulative share at sub-quarter steps 11.5..13.5: ";
    for my $x (sort { $a <=> $b } keys %cnt) { $c += $cnt{$x}; $cum{$x} = $c / $ng; }
    my @keys = sort { $a <=> $b } keys %cnt;
    for my $x (grep { $_ >= 11.5 && $_ <= 13.5 } @keys) { printf "%.3fq:%.4f(n=%d) ", $x, $cum{$x}, $cnt{$x}; }
    print "\n";
    my $nonint = grep { abs($_ - int($_ + 0.5)) > 1e-9 } @gq; printf "  gaps not a whole number of quarters: %d of %d\n", $nonint, $ng;
    my $nonintL = grep { abs($_ - int($_ + 0.5)) > 1e-9 } @lq; printf "  excursion lengths not a whole number of quarters: %d of %d\n", $nonintL, $n;
}
