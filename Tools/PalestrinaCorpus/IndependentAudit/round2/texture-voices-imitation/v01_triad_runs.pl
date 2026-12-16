#!/usr/bin/perl
# v01_triad_runs.pl - Findings 1 (stale counts), 3 (full windows), 4 (switch deltas) from triad_runs.csv
# Movement ends are taken from slices.csv (max StartTick+DurTicks per File).
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';

# --- movement ends from slices.csv
my (%mend, %mstart, %sound);
open my $S, '<', "$dir/slices.csv" or die;
my $h = <$S>;
while (my $l = <$S>) {
    $l =~ s/\r?\n$//;
    my @c = split /,/, $l, -1;
    my ($f, $st, $du) = @c[0,1,2];
    my $e = $st + $du;
    $mend{$f} = $e if !defined $mend{$f} || $e > $mend{$f};
    $mstart{$f} = $st if !defined $mstart{$f} || $st < $mstart{$f};
    $sound{$f} += $du;
}
close $S;
my $total_sound = 0; $total_sound += $_ for values %sound;
printf "movements in slices.csv: %d; total sounding ticks %d\n", scalar(keys %sound), $total_sound;

# --- triad_runs.csv
open my $T, '<', "$dir/triad_runs.csv" or die;
$h = <$T>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//;
my @H = split /,/, $h; my %ix; $ix{$H[$_]} = $_ for 0..$#H;
my ($runs, $run_ticks, $blocks, $blk_ticks, $blk_dq8, $near, $semi, $semi_ticks) = (0)x8;
my ($runs_motet, $blocks_motet, $semi_motet, $near_motet) = (0)x4;
my @blkdur; my @chg;
# windows
my %W; # reading -> {n, sums}
my @readings = qw(nonempty_attacks inside_movement both all_blocks);
my @cols = qw(PreAttackDensity PreMeanSimul PreSimul3Share PreMeanVoices DurAttackDensity DurMeanSimul DurSimul3Share DurMeanVoices PostAttackDensity PostMeanSimul PostSimul3Share PostMeanVoices);
my %empty_shape;
my ($dsum_in, $dsum_out, $asum_in, $asum_out, $nd) = (0)x5;
my ($semi_nonempty) = 0; my %WS;
while (my $l = <$T>) {
    $l =~ s/\r?\n$//;
    my @c = split /,/, $l, -1;
    my $f = $c[0];
    my $dq = $c[$ix{DurQuarters}];
    my $isblk = $c[$ix{IsBlock}];
    my $ticks = $c[$ix{EndTick}] - $c[$ix{StartTick}];
    $runs++; $run_ticks += $ticks; $runs_motet++ if $f eq $MOTET;
    die "DurQuarters mismatch $l" if abs($ticks/192 - $dq) > 0.006;
    $dq = $ticks/192;
    my $pre_empty = ($c[$ix{PreAttackDensity}] eq '' || $c[$ix{PreAttackDensity}] == 0);
    my $post_empty = ($c[$ix{PostAttackDensity}] eq '' || $c[$ix{PostAttackDensity}] == 0);
    $empty_shape{ ($c[$ix{PreAttackDensity}] eq '' ? 'blank' : 'num') . '/' . ($c[$ix{PostAttackDensity}] eq '' ? 'blank' : 'num') }++;
    my $inside = ($c[$ix{StartTick}] - 1536 >= $mstart{$f}) && ($c[$ix{EndTick}] + 1536 <= $mend{$f});
    if ($dq >= 4) {
        $semi++; $semi_ticks += $ticks; $semi_motet++ if $f eq $MOTET;
        if (!$pre_empty && !$post_empty) {
            $semi_nonempty++;
            $WS{$_} += $c[$ix{$_}] for @cols;
        }
    }
    if ($isblk eq 'True') {
        die "IsBlock but dq<8: $l" if $dq < 8;
        $blocks++; $blk_ticks += $ticks; $blocks_motet++ if $f eq $MOTET;
        push @blkdur, $dq; push @chg, $c[$ix{ChordChanges}];
        if ($c[$ix{NearCadence}] eq 'True') { $near++; $near_motet++ if $f eq $MOTET; }
        my %take = (all_blocks => 1, nonempty_attacks => (!$pre_empty && !$post_empty), inside_movement => $inside, both => ($inside && !$pre_empty && !$post_empty));
        for my $r (@readings) {
            next unless $take{$r};
            $W{$r}{n}++;
            $W{$r}{$_} += ($c[$ix{$_}] eq '' ? 0 : $c[$ix{$_}]) for @cols;
            if ($r eq 'nonempty_attacks') {
                $dsum_in += $c[$ix{DurMeanSimul}] - $c[$ix{PreMeanSimul}];
                $dsum_out += $c[$ix{PostMeanSimul}] - $c[$ix{DurMeanSimul}];
                $asum_in += $c[$ix{DurAttackDensity}] - $c[$ix{PreAttackDensity}];
                $asum_out += $c[$ix{PostAttackDensity}] - $c[$ix{DurAttackDensity}];
                $nd++;
            }
        }
    } else { die "not block but dq>=8: $l" if $dq >= 8; }
}
close $T;
$blk_dq8 = $blocks;
sub med { my @s = sort { $a <=> $b } @_; my $n = @s; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
printf "\n== Finding 1 (stale counts) ==\n";
printf "runs %d (doc 72,479); motet runs %d\n", $runs, $runs_motet;
printf "run time share %.2f%% (doc 58.2)\n", 100*$run_ticks/$total_sound;
printf "blocks (IsBlock True, = DurQuarters>=8) %d (doc 9,015); motet blocks %d\n", $blocks, $blocks_motet;
printf "block time share %.2f%% (doc 25.4); median block dur %s q; median chord changes %s\n", 100*$blk_ticks/$total_sound, med(@blkdur), med(@chg);
printf "blocks NearCadence %d of %d = %.2f%% (doc 695 of 9,015 = 7.7); motet near %d\n", $near, $blocks, 100*$near/$blocks, $near_motet;
printf "semibreve-bound runs (>=4q) %d (doc 24,499) share %.2f%% (doc 41.7); motet %d\n", $semi, 100*$semi_ticks/$total_sound, $semi_motet;
printf "semibreve-bound runs with non-empty windows %d (doc 23,159)\n", $semi_nonempty;
printf "\nwindow emptiness shapes (pre/post): %s\n", join(', ', map { "$_=$empty_shape{$_}" } sort keys %empty_shape);
printf "\n== Finding 3 (which block set gives the 7.2 table) ==\n";
for my $r (@readings) {
    my $n = $W{$r}{n};
    printf "%-17s n=%5d (doc 7,751) | attack/semibreve %.3f %.3f %.3f | simul %.3f %.3f %.3f | >=3 share %.2f%% %.2f%% %.2f%% | voices %.3f %.3f %.3f\n", $r, $n,
        (map { $W{$r}{$_}/$n } qw(PreAttackDensity DurAttackDensity PostAttackDensity)),
        (map { $W{$r}{$_}/$n } qw(PreMeanSimul DurMeanSimul PostMeanSimul)),
        (map { 100*$W{$r}{$_}/$n } qw(PreSimul3Share DurSimul3Share PostSimul3Share)),
        (map { $W{$r}{$_}/$n } qw(PreMeanVoices DurMeanVoices PostMeanVoices));
}
printf "semibreve set, non-empty windows n=%d: >=3 share %.2f%% / %.2f%% / %.2f%% (doc 56.0 vs 39.3)\n", $semi_nonempty, map { 100*$WS{$_}/$semi_nonempty } qw(PreSimul3Share DurSimul3Share PostSimul3Share);
printf "\n== Finding 4 (switch deltas) ==\n";
printf "table arithmetic: simul 2.85-2.31 = %+.2f, 2.30-2.85 = %+.2f; attack 2.01-2.59 = %+.2f, 2.79-2.01 = %+.2f\n", 2.85-2.31, 2.30-2.85, 2.01-2.59, 2.79-2.01;
printf "per-block mean deltas (nonempty set, n=%d): simul in %+.3f out %+.3f; attack in %+.3f out %+.3f\n", $nd, $dsum_in/$nd, $dsum_out/$nd, $asum_in/$nd, $asum_out/$nd;
# could -0.50 be a ratio or the semibreve set?
my $n = $semi_nonempty;
printf "semibreve set per-block means: attack %.3f %.3f %.3f (in %+.3f out %+.3f); simul %.3f %.3f %.3f (in %+.3f out %+.3f)\n",
  (map { $WS{$_}/$n } qw(PreAttackDensity DurAttackDensity PostAttackDensity)), ($WS{DurAttackDensity}-$WS{PreAttackDensity})/$n, ($WS{PostAttackDensity}-$WS{DurAttackDensity})/$n,
  (map { $WS{$_}/$n } qw(PreMeanSimul DurMeanSimul PostMeanSimul)), ($WS{DurMeanSimul}-$WS{PreMeanSimul})/$n, ($WS{PostMeanSimul}-$WS{DurMeanSimul})/$n;
