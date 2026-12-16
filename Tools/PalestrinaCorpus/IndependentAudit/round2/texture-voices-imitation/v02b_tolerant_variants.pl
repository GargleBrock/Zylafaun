#!/usr/bin/perl
# v02b_tolerant_variants.pl - Finding 2, further bridging readings, and the motet's strict runs at the old-frame minimum
#   R11 each non-T slice <= 192 (a run of several short slices may total more)
#   R12 run <= 192 and a general pause (gap between slices) does not break the chain
#   R13 run <= 192 where the run may also sit at the edge (block may begin or end with bridged slices) - sanity
#   R14 run <= 192, span >= 1536 measured on T content plus bridges but bridges must be strictly inside (same as R1) - control
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
sub med { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
my (@st, @du, @cl); my $cur = ''; my $sound = 0; my %TOL; my %motet_strict;
my @rules = qw(R1_run<=192 R11_each_slice<=192 R12_run<=192_gap_passes R15_run<=192_count_only_T_slices>=2);
sub flush {
    my $f = $cur; return unless @st; my $n = @st;
    for my $rule (@rules) {
        my $i = 0;
        while ($i < $n) {
            if ($cl[$i] ne 'T') { $i++; next; }
            my $j = $i; my $bridged = 0; my $tslices = 0;
            while (1) {
                while ($j+1 < $n && $cl[$j+1] eq 'T' && ($st[$j+1] == $st[$j]+$du[$j] || $rule =~ /gap_passes/)) { $j++; }
                my $k = $j+1; my @r;
                while ($k < $n && $cl[$k] ne 'T' && ($st[$k] == $st[$k-1]+$du[$k-1] || $rule =~ /gap_passes/)) { push @r, $k; $k++; }
                last unless @r && $k < $n && $cl[$k] eq 'T' && ($st[$k] == $st[$k-1]+$du[$k-1] || $rule =~ /gap_passes/);
                my $ok;
                if ($rule =~ /each_slice/) { $ok = 1; for (@r) { $ok = 0 if $du[$_] > 192; } }
                else { my $t = 0; $t += $du[$_] for @r; $ok = ($t <= 192); }
                last unless $ok;
                $bridged += $du[$_] for @r; $j = $k;
            }
            my $span = $st[$j]+$du[$j]-$st[$i];
            if ($span >= 1536) { $TOL{$rule}{n}++; $TOL{$rule}{span} += $span; $TOL{$rule}{tri} += $span-$bridged; push @{$TOL{$rule}{durs}}, $span/192; $TOL{$rule}{motet}++ if $f eq $MOTET; }
            $i = $j+1;
        }
    }
    if ($f eq $MOTET) {
        my $i = 0;
        while ($i < $n) {
            if ($cl[$i] eq 'T') { my $j = $i; while ($j+1 < $n && $cl[$j+1] eq 'T' && $st[$j+1] == $st[$j]+$du[$j]) { $j++; }
                my $ticks = $st[$j]+$du[$j]-$st[$i]; $motet_strict{runs}++; $motet_strict{ge1536}++ if $ticks >= 1536; $motet_strict{ge3072}++ if $ticks >= 3072; $motet_strict{ge768}++ if $ticks >= 768; $i = $j+1; } else { $i++; }
        }
    }
    @st = @du = @cl = ();
}
open my $S, '<', "$dir/slices.csv" or die; my $h = <$S>;
while (my $l = <$S>) { $l =~ s/\r?\n$//; my @c = split /,/, $l, -1; if ($c[0] ne $cur) { flush(); $cur = $c[0]; } push @st, $c[1]; push @du, $c[2]; push @cl, $c[9]; $sound += $c[2]; }
flush(); close $S;
printf "sounding ticks %d\n", $sound;
for my $r (@rules) { my $x = $TOL{$r}; printf "  %-40s n=%6d  span %.2f%%  net triad %.2f%%  median %s q  motet %d\n", $r, $x->{n}, 100*$x->{span}/$sound, 100*$x->{tri}/$sound, med(@{$x->{durs}}), $x->{motet}||0; }
printf "motet strict T runs: %s\n", join(', ', map {"$_=$motet_strict{$_}"} sort keys %motet_strict);
printf "motet-explanation arithmetic: blocks 9,026 - %d + %d = %d (doc 9,015); semibreve runs 24,532 - %d + %d = %d (doc 24,499); tolerant 13,644 - %d + 13 = %d (doc 13,635)\n",
  $motet_strict{ge1536}, $motet_strict{ge3072}, 9026 - $motet_strict{ge1536} + $motet_strict{ge3072}, $motet_strict{ge768}, $motet_strict{ge1536}, 24532 - $motet_strict{ge768} + $motet_strict{ge1536}, $TOL{'R1_run<=192'}{motet}, 13644 - $TOL{'R1_run<=192'}{motet} + 13;
