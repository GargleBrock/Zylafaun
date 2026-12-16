# spans_check.pl — findings 3 and 10: the decile floor (366 vs 365) and the declamatory movements (420 vs 315).
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my $meta = load_meta(); my $spans = load_spans();
my ($n, $below_flag, $below8, $below_bar, $below4, $motet_8_16, $motet_below, $decl_sp, $open_decl, $opening) = (0) x 10; my (%decl_mov, %bar_below);
for my $f (keys %$spans) { my $barq = $meta->{$f}{bar} / 192; my $ismot = $f =~ /$MOTET/;
    for my $s (@{$spans->{$f}}) { $n++; $below_flag++ if $s->[5]; $below8++ if $s->[2] < 8; $below4++ if $s->[2] < 4; if ($s->[2] < $barq) { $below_bar++; $bar_below{$barq}++ }
        if ($ismot) { $motet_8_16++ if $s->[2] >= 8 && $s->[2] < 16; $motet_below++ if $s->[2] < 8 }
        $decl_sp++ if $s->[4]; $decl_mov{$f} = 1 if $s->[4]; $opening++ if $s->[3]; $open_decl++ if $s->[3] && $s->[4] } }
printf "spans %d; flagged below floor %d; DurQuarters < 8: %d; < one bar of own metre: %d (%s); < 4: %d\n", $n, $below_flag, $below8, $below_bar, join(' ', map { "bar ${_}q: $bar_below{$_}" } sort keys %bar_below), $below4;
printf "motet: spans with 8 <= DurQuarters < 16 (would fall below an 8-quarter floor at half scale): %d; below 8 today: %d\n", $motet_8_16, $motet_below;
printf "shares: %.2f%% (flag), %.2f%% (own metre)\n", 100 * $below_flag / $n, 100 * $below_bar / $n;
printf "declamatory: flagged spans %d; movements with a flagged span %d; opening spans %d, opening+declamatory %d\n", $decl_sp, scalar(keys %decl_mov), $opening, $open_decl;
# 3/2 movements: spans of 6 or 7 quarters flagged (8 quarter floor) — how many?
my ($s32_flag, $s32_short) = (0, 0); for my $f (keys %$spans) { next unless $meta->{$f}{bar} == 1152; for (@{$spans->{$f}}) { $s32_flag++ if $_->[5]; $s32_short++ if $_->[2] < 6 } } print "3/2 movements: flagged $s32_flag, shorter than their 6-quarter bar $s32_short\n";
# time after the last arrival
my ($tot, $excl) = (0, 0); for my $f (keys %$meta) { my $len = $meta->{$f}{last} - $meta->{$f}{first}; $tot += $len; if ($spans->{$f}) { $excl += $meta->{$f}{last} - $spans->{$f}[-1][1] } else { $excl += $len } }
printf "time after the last arrival (plus the 43 boundary-less movements): %.2f%% of movement time\n", 100 * $excl / $tot;
