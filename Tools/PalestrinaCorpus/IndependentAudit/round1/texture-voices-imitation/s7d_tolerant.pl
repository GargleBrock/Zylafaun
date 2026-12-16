#!/usr/bin/perl
# §7.1 tolerant blocks from slices.csv: runs of complete-triad (T) slices in which non-T interruptions are bridged when short.
# Readings: (a) a bridged interruption is a maximal run of consecutive non-T slices (silence between slices included) of total length <= 192 ticks (a semiminim);
#           (b) same with < 192; (c) each non-T slice individually <= 192 (several short ones in a row still bridge); (d) as (a) but <= 384 (a minim).
# A tolerant block = a bridged run whose span (first T start to last T end) >= 1536 ticks (a breve). Shares are of total sounding time (sum of slice durations).
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub p { sprintf('%.2f%%', 100*shift) }
my @RD = (['a: interruption run <= 192', 192, 'run'], ['b: interruption run < 192', 191, 'run'], ['c: each non-T slice <= 192', 192, 'each'], ['d: interruption run <= 384', 384, 'run'], ['e: interruption run <= 96 (a fusa)', 96, 'run'],
  ['f: run <= 192, never bridge silence', 192, 'run-nosil'], ['g: run <= 192, block if net triad >= breve', 192, 'run-net'], ['h: run <= 192, non-T slices only (silence not counted)', 192, 'run-nosilcount'],
  ['i: exactly one non-T slice <= 192 between T slices', 192, 'single'], ['m: run <= 192 of X-class slices only', 192, 'run-X']);
my (%R, $tot); my ($curf, @cur);
sub process { my ($f, $sl) = @_; return unless @$sl; @$sl = sort { $a->[0] <=> $b->[0] } @$sl;
  for my $rd (@RD) { my ($lab, $lim, $mode) = @$rd; my $R = $R{$lab} ||= {}; my @runs; my ($rs, $re, $bridged, $gap, $gapOK);
    my $close = sub { if (defined $rs) { push @runs, [$rs, $re, $bridged] } $rs = undef; };
    for my $s (@$sl) { my ($st,$du,$cls) = @$s; my $en = $st+$du;
      if ($cls eq 'T') { if (defined $rs) { if ($gapOK) { $bridged += $gap; $re = $en; } else { $close->(); $rs = $st; $re = $en; $bridged = 0; } } else { $rs = $st; $re = $en; $bridged = 0; } $gap = 0; $gapOK = 1; }
      else { next unless defined $rs; my $silence = $st - $re - $gap; $gap += $du + ($silence > 0 ? $silence : 0);
        if ($mode eq 'each') { $gapOK = 0 if $du > $lim || $silence > 0 }
        elsif ($mode eq 'single') { $gapOK = 0 if $du > $lim || $silence > 0 || $gap != $du }
        elsif ($mode eq 'run-X') { $gapOK = 0 if $gap > $lim || $cls ne 'X' }
        elsif ($mode eq 'run-nosil') { $gapOK = 0 if $gap > $lim || $silence > 0 }
        elsif ($mode eq 'run-nosilcount') { $gap -= ($silence > 0 ? $silence : 0); $gapOK = 0 if $gap > $lim }
        else { $gapOK = 0 if $gap > $lim } } }
    $close->();
    for my $r (@runs) { my ($a,$b,$br) = @$r; my $span = $b-$a; if ($mode eq 'run-net') { next if $span - $br < 1536 } else { next if $span < 1536 } $R->{n}++; $R->{span} += $span; $R->{net} += $span - $br; push @{$R->{dq}}, $span/192; } } }
open my $S, '<', "$res/slices.csv" or die; my $h = <$S>;
while (<$S>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$st,$du,$cls) = @c[0,1,2,9]; $tot += $du;
  if (defined $curf && $f ne $curf) { process($curf, \@cur); @cur = () } $curf = $f; push @cur, [$st,$du,$cls]; }
process($curf, \@cur); close $S;
printf "total sounding ticks %d\n", $tot;
for my $rd (@RD) { my $R = $R{$rd->[0]}; printf "%-36s tolerant blocks %d, span share %s, net triad share %s, median span %s q\n", $rd->[0], $R->{n}, p($R->{span}/$tot), p($R->{net}/$tot), median(@{$R->{dq}}); }
