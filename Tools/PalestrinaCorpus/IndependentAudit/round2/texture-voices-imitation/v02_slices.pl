#!/usr/bin/perl
# v02_slices.pl - from slices.csv (+ cadences.csv, triad_runs.csv):
#   Finding 2  tolerant blocks under several bridging rules
#   Finding 3  "full" windows = windows wholly covered by sounding slices
#   Finding 5  chord-change metre inside blocks under the document's rule (§4.0) and the brief's rule
#   Finding 6  decile shares, slice-by-start-tick versus exact split
#   Finding 7  triad share near suspension-cadence arrivals, many windows
#   Finding 8  D-open with <= 3 voices, slice count versus time
#   Finding 21 slice counts by class
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
sub med { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }

# ---------- cadences
my %cad; my %suspkind; my ($ncad, $nsusp_ne, $nsusp_all) = (0,0,0);
open my $C, '<', "$dir/cadences.csv" or die;
my $h = <$C>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h; my %cx; $cx{$H[$_]} = $_ for 0..$#H;
while (my $l = <$C>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l, -1;
    my ($f, $t, $ev, $susp, $slen) = ($c[0], $c[$cx{Tick}], $c[$cx{Evaded}], $c[$cx{Susp}], $c[$cx{SuspLenQ}]);
    $suspkind{$susp}++; $ncad++;
    my $is_susp = ($susp ne 'None' && $susp ne 'False' && $susp ne '');
    $nsusp_all++ if $is_susp; $nsusp_ne++ if $is_susp && $ev eq 'False';
    push @{$cad{$f}}, [$t, $is_susp ? 1 : 0, $ev eq 'True' ? 1 : 0, $slen];
}
close $C;
printf "cadences %d; Susp values: %s; suspension cadences %d, non-evaded %d (doc 9,806)\n", $ncad, join(', ', map {"$_=$suspkind{$_}"} sort keys %suspkind), $nsusp_all, $nsusp_ne;

# ---------- blocks from triad_runs.csv (for the window-fullness test)
my %blk;
open my $T, '<', "$dir/triad_runs.csv" or die;
$h = <$T>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; @H = split /,/, $h; my %tx; $tx{$H[$_]} = $_ for 0..$#H;
while (my $l = <$T>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l, -1;
    next unless $c[$tx{IsBlock}] eq 'True';
    push @{$blk{$c[0]}}, [ $c[$tx{StartTick}], $c[$tx{EndTick}], map { $c[$tx{$_}] } qw(PreAttackDensity PreMeanSimul PreSimul3Share PreMeanVoices DurAttackDensity DurMeanSimul DurSimul3Share DurMeanVoices PostAttackDensity PostMeanSimul PostSimul3Share PostMeanVoices) ];
}
close $T;

# ---------- accumulators
my (%classN, %classT, $nslices, $sound, $gapticks, $ngaps) = ((), (), 0, 0, 0, 0);
my ($strict_runs, $strict_runs_nogapbreak, $blocks, $blocks_ticks) = (0,0,0,0);
my %TOL; # rule -> {n, span, tri, durs=>[], motet}
my @rules = qw(R1_run<=192 R2_single<=192 R3_Xonly<=192 R4_run<=384 R5_single1attack<=192 R6_run<=192_sameRoot R7_run<=96 R8_run<=192_Tcontent>=1536 R9_run<192_strict R10_run<=192_min>=1536+bridge);
my %TOLM; # motet old-frame estimate: bridge<=384, min 3072
# cadence windows
my %CW; # name -> [T ticks, all ticks, cad count numerator, cad count denominator]
my @sweepA = (0, 96, 192, 384, 768); my %SW;
# deciles
my (@decT_start, @decA_start, @decT_exact, @decA_exact, @decT_start0, @decA_start0);
my (@decDo_start, @decDo_exact);
# D-open
my ($do_n, $do_n3, $do_t, $do_t3) = (0,0,0,0);
# chord changes in blocks
my (%chgA, %chgB, $nchg) = ((), (), 0); my %barlen_hist; my %beat_frac;
# window fullness
my %WF; # reading -> {n, sums[12]}
my (@beatcheck_bad) = (0);

my (@st, @du, @cl, @rt, @ql, @at, @vo, @bt, @ms); my $cur = '';

sub flush {
    my $f = $cur; return unless @st;
    my $n = @st;
    my $end = $st[-1] + $du[-1];
    # --- bar length by mode of measure-start differences; bar start from Beat
    my (%mstart, %mode);
    for my $i (0..$n-1) { $mstart{$ms[$i]} = $st[$i] unless defined $mstart{$ms[$i]}; }
    my @m = sort { $a <=> $b } keys %mstart;
    for my $k (0..$#m-1) { $mode{ $mstart{$m[$k+1]} - $mstart{$m[$k]} }++ if $m[$k+1] == $m[$k]+1; }
    my ($barlen) = sort { $mode{$b} <=> $mode{$a} || $a <=> $b } keys %mode;
    $barlen //= 1536; $barlen_hist{$barlen}++;
    my $barq = $barlen/192;
    # --- contiguity and strict runs
    my ($in, $runstart, $runT) = (0, 0, 0);
    for my $i (0..$n-1) {
        $nslices++; $sound += $du[$i]; $classN{$cl[$i]}++; $classT{$cl[$i]} += $du[$i];
        if ($i > 0 && $st[$i] > $st[$i-1]+$du[$i-1]) { $ngaps++; $gapticks += $st[$i]-$st[$i-1]-$du[$i-1]; }
        if ($cl[$i] eq 'D-open') { $do_n++; $do_t += $du[$i]; if ($vo[$i] <= 3) { $do_n3++; $do_t3 += $du[$i]; } }
        my $frac = $bt[$i] - int($bt[$i]); $beat_frac{$frac > 0 ? 'frac' : 'int'}++;
    }
    # strict runs: consecutive T slices (gap breaks / gap does not break)
    my $i = 0;
    while ($i < $n) {
        if ($cl[$i] eq 'T') {
            my $j = $i; while ($j+1 < $n && $cl[$j+1] eq 'T' && $st[$j+1] == $st[$j]+$du[$j]) { $j++; }
            $strict_runs++;
            my $ticks = $st[$j]+$du[$j]-$st[$i];
            if ($ticks >= 1536) {
                $blocks++; $blocks_ticks += $ticks;
                # chord changes inside the block
                for my $k ($i+1..$j) {
                    next if $rt[$k] eq $rt[$k-1] && $ql[$k] eq $ql[$k-1];
                    $nchg++;
                    my $q = $bt[$k] - 1; # quarters into the bar (may be fractional)
                    my ($a, $b);
                    if ($q != int($q)) { $a = $b = 'off'; }
                    elsif ($barq == 8) { $a = $b = ($q == 0 || $q == 4) ? 'strong' : ($q == 2 || $q == 6) ? 'weak' : 'off'; }
                    elsif ($barq == 6) { $a = ($q == 0) ? 'strong' : ($q == 2 || $q == 4) ? 'weak' : 'off';
                                         $b = ($q == 0 || $q == 4) ? 'strong' : ($q == 2) ? 'weak' : 'off'; }
                    elsif ($barq == 4) { $a = $b = ($q == 0) ? 'strong' : ($q == 2) ? 'weak' : 'off'; }
                    else { $a = $b = "bar$barq"; }
                    $chgA{$a}++; $chgB{$b}++;
                }
            }
            $i = $j+1;
        } else { $i++; }
    }
    $i = 0;
    while ($i < $n) {
        if ($cl[$i] eq 'T') { my $j = $i; while ($j+1 < $n && $cl[$j+1] eq 'T') { $j++; } $strict_runs_nogapbreak++; $i = $j+1; } else { $i++; }
    }
    # --- tolerant blocks: generic engine. $ok->(\@idx of non-T run, $leftT, $rightT) decides bridging
    my %engine = (
        'R1_run<=192'   => sub { my ($r) = @_; my $t = 0; $t += $du[$_] for @$r; $t <= 192 },
        'R2_single<=192'=> sub { my ($r) = @_; @$r == 1 && $du[$r->[0]] <= 192 },
        'R3_Xonly<=192' => sub { my ($r) = @_; my $t = 0; for (@$r) { return 0 unless $cl[$_] eq 'X'; $t += $du[$_]; } $t <= 192 },
        'R4_run<=384'   => sub { my ($r) = @_; my $t = 0; $t += $du[$_] for @$r; $t <= 384 },
        'R5_single1attack<=192' => sub { my ($r) = @_; @$r == 1 && $du[$r->[0]] <= 192 && $at[$r->[0]] == 1 },
        'R6_run<=192_sameRoot' => sub { my ($r, $L, $R) = @_; my $t = 0; $t += $du[$_] for @$r; $t <= 192 && $rt[$L] eq $rt[$R] },
        'R7_run<=96'    => sub { my ($r) = @_; my $t = 0; $t += $du[$_] for @$r; $t <= 96 },
        'R8_run<=192_Tcontent>=1536' => sub { my ($r) = @_; my $t = 0; $t += $du[$_] for @$r; $t <= 192 },
        'R9_run<192_strict' => sub { my ($r) = @_; my $t = 0; $t += $du[$_] for @$r; $t < 192 },
        'R10_run<=192_min>=1536+bridge' => sub { my ($r) = @_; my $t = 0; $t += $du[$_] for @$r; $t <= 192 },
    );
    for my $rule (@rules) {
        my $ok = $engine{$rule};
        my $i = 0;
        while ($i < $n) {
            if ($cl[$i] ne 'T') { $i++; next; }
            # start a chain at T slice i
            my $j = $i; my $tri = 0; my $bridged = 0;
            while (1) {
                # extend through contiguous T
                while ($j+1 < $n && $cl[$j+1] eq 'T' && $st[$j+1] == $st[$j]+$du[$j]) { $j++; }
                # try to bridge a non-T run
                my $k = $j+1; my @r;
                while ($k < $n && $cl[$k] ne 'T' && $st[$k] == $st[$k-1]+$du[$k-1]) { push @r, $k; $k++; }
                last unless @r && $k < $n && $cl[$k] eq 'T' && $st[$k] == $st[$k-1]+$du[$k-1];
                last unless $ok->(\@r, $j, $k);
                $bridged += $du[$_] for @r;
                $j = $k;
            }
            my $span = $st[$j]+$du[$j]-$st[$i]; my $tcontent = $span - $bridged;
            my $pass = ($rule eq 'R8_run<=192_Tcontent>=1536') ? ($tcontent >= 1536) : ($rule eq 'R10_run<=192_min>=1536+bridge') ? ($span >= 1536 && $bridged > 0) : ($span >= 1536);
            if ($pass) { $TOL{$rule}{n}++; $TOL{$rule}{span} += $span; $TOL{$rule}{tri} += $tcontent; push @{$TOL{$rule}{durs}}, $span/192; $TOL{$rule}{motet}++ if $f eq $MOTET; }
            $i = $j+1;
        }
    }
    # motet old-frame estimate: bridge <= 384 (a transcription semiminim = 2 old quarters?) actually 192 old ticks = 384 new; min 1536 old = 3072 new
    if ($f eq $MOTET) {
        for my $cfg ([384, 3072, 'motet_oldframe_b384_m3072'], [192, 1536, 'motet_now_b192_m1536'], [96, 3072, 'motet_oldframe_b96_m3072']) {
            my ($B, $M, $name) = @$cfg; my $i = 0;
            while ($i < $n) {
                if ($cl[$i] ne 'T') { $i++; next; }
                my $j = $i; my $bridged = 0;
                while (1) {
                    while ($j+1 < $n && $cl[$j+1] eq 'T' && $st[$j+1] == $st[$j]+$du[$j]) { $j++; }
                    my $k = $j+1; my @r; while ($k < $n && $cl[$k] ne 'T' && $st[$k] == $st[$k-1]+$du[$k-1]) { push @r, $k; $k++; }
                    last unless @r && $k < $n && $cl[$k] eq 'T' && $st[$k] == $st[$k-1]+$du[$k-1];
                    my $t = 0; $t += $du[$_] for @r; last unless $t <= $B;
                    $bridged += $t; $j = $k;
                }
                my $span = $st[$j]+$du[$j]-$st[$i];
                $TOLM{$name}++ if $span >= $M;
                $i = $j+1;
            }
        }
    }
    # --- cadence windows (time-weighted, pooled). Slices sorted by start; windows small so scan with a moving pointer.
    my @cads = @{ $cad{$f} || [] };
    my %union; # for the union reading: mark ticks? too heavy; use interval merge per file
    for my $cd (@cads) {
        my ($t, $susp, $ev) = @$cd;
        my %pop = (all_nonevaded => !$ev, susp_all => $susp, susp_nonevaded => ($susp && !$ev), susp_nonevaded_len2 => ($susp && !$ev && $cd->[3] == 2));
        # arrival slice index by binary search on start ticks
        my ($lo_i, $hi_i) = (0, $n-1);
        while ($lo_i < $hi_i) { my $mid = int(($lo_i+$hi_i+1)/2); if ($st[$mid] <= $t) { $lo_i = $mid } else { $hi_i = $mid-1 } }
        my $ai = ($st[$lo_i] <= $t && $t < $st[$lo_i]+$du[$lo_i]) ? $lo_i : -1;
        # local index range covering (t-768, t+768)
        my $L = $lo_i; while ($L > 0 && $st[$L-1]+$du[$L-1] > $t-768) { $L--; }
        my $U = $lo_i; while ($U+1 < $n && $st[$U+1] < $t+768) { $U++; }
        my @loc = ($L..$U);
        for my $pop (grep { $pop{$_} } keys %pop) {
            # arrival slice alone
            if ($ai >= 0) {
                $CW{"$pop|arrival_slice_time"}[0] += $du[$ai] if $cl[$ai] eq 'T'; $CW{"$pop|arrival_slice_time"}[1] += $du[$ai];
                $CW{"$pop|arrival_slice_count"}[0]++ if $cl[$ai] eq 'T'; $CW{"$pop|arrival_slice_count"}[1]++;
                # arrival slice plus one each side
                for my $k (grep { $_ >= 0 && $_ < $n } $ai-1..$ai+1) { $CW{"$pop|arr+-1slice_time"}[0] += $du[$k] if $cl[$k] eq 'T'; $CW{"$pop|arr+-1slice_time"}[1] += $du[$k]; $CW{"$pop|arr+-1slice_count"}[0]++ if $cl[$k] eq 'T'; $CW{"$pop|arr+-1slice_count"}[1]++; }
                # any T in arrival +-1 slice
                my $any = 0; for my $k (grep { $_ >= 0 && $_ < $n } $ai-1..$ai+1) { $any = 1 if $cl[$k] eq 'T'; } $CW{"$pop|any_T_in_arr+-1slice"}[0] += $any; $CW{"$pop|any_T_in_arr+-1slice"}[1]++;
            } else { $CW{"$pop|arrival_in_gap"}[1]++; }
            # time windows [t-a, t+b)
            for my $a (@sweepA) { for my $b (@sweepA) {
                next if $a == 0 && $b == 0;
                my ($lo, $hi) = ($t-$a, $t+$b); my ($tt, $aa) = (0,0);
                for my $i (@loc) { next if $st[$i]+$du[$i] <= $lo; last if $st[$i] >= $hi; my $o = (($st[$i]+$du[$i] < $hi) ? $st[$i]+$du[$i] : $hi) - (($st[$i] > $lo) ? $st[$i] : $lo); $aa += $o; $tt += $o if $cl[$i] eq 'T'; }
                $SW{"$pop|[-$a,+$b)"}[0] += $tt; $SW{"$pop|[-$a,+$b)"}[1] += $aa;
                if ($a == 192 && $b == 192) { $SW{"$pop|[-192,+192)_percad_mean"}[0] += ($aa ? $tt/$aa : 0); $SW{"$pop|[-192,+192)_percad_mean"}[1]++ if $aa; }
            } }
            # slices starting within [t-192, t+192], whole
            for my $i (@loc) { next if $st[$i] < $t-192; last if $st[$i] > $t+192; $CW{"$pop|slices_starting_in+-192_time"}[0] += $du[$i] if $cl[$i] eq 'T'; $CW{"$pop|slices_starting_in+-192_time"}[1] += $du[$i]; $CW{"$pop|slices_starting_in+-192_count"}[0]++ if $cl[$i] eq 'T'; $CW{"$pop|slices_starting_in+-192_count"}[1]++; }
            # slices overlapping (t-192, t+192), whole
            for my $i (@loc) { next if $st[$i]+$du[$i] <= $t-192; last if $st[$i] >= $t+192; $CW{"$pop|slices_overlapping+-192_time"}[0] += $du[$i] if $cl[$i] eq 'T'; $CW{"$pop|slices_overlapping+-192_time"}[1] += $du[$i]; $CW{"$pop|slices_overlapping+-192_count"}[0]++ if $cl[$i] eq 'T'; $CW{"$pop|slices_overlapping+-192_count"}[1]++; }
        }
    }
    # union of +-192 windows for susp_nonevaded
    my @iv = sort { $a->[0] <=> $b->[0] } map { [$_->[0]-192, $_->[0]+192] } grep { $_->[1] && !$_->[2] } @cads;
    my @merged; for my $iv (@iv) { if (@merged && $iv->[0] <= $merged[-1][1]) { $merged[-1][1] = $iv->[1] if $iv->[1] > $merged[-1][1]; } else { push @merged, [@$iv]; } }
    for my $iv (@merged) { my ($lo,$hi) = @$iv; for my $i (0..$n-1) { next if $st[$i]+$du[$i] <= $lo; last if $st[$i] >= $hi; my $o = (($st[$i]+$du[$i] < $hi) ? $st[$i]+$du[$i] : $hi) - (($st[$i] > $lo) ? $st[$i] : $lo); $CW{"susp_nonevaded|union+-192_time"}[1] += $o; $CW{"susp_nonevaded|union+-192_time"}[0] += $o if $cl[$i] eq 'T'; } }
    # --- deciles
    my $span0 = $end; my $spanF = $end - $st[0];
    for my $i (0..$n-1) {
        my $d = int(10 * ($st[$i] - $st[0]) / $spanF); $d = 9 if $d > 9;
        $decA_start[$d] += $du[$i]; $decT_start[$d] += $du[$i] if $cl[$i] eq 'T'; $decDo_start[$d] += $du[$i] if $cl[$i] eq 'D-open';
        my $d0 = int(10 * $st[$i] / $span0); $d0 = 9 if $d0 > 9;
        $decA_start0[$d0] += $du[$i]; $decT_start0[$d0] += $du[$i] if $cl[$i] eq 'T';
        # exact split
        my ($a, $b) = ($st[$i], $st[$i]+$du[$i]);
        for my $k (0..9) { my $lo = $st[0] + $spanF*$k/10; my $hi = $st[0] + $spanF*($k+1)/10; my $o = (($b < $hi) ? $b : $hi) - (($a > $lo) ? $a : $lo); next if $o <= 0; $decA_exact[$k] += $o; $decT_exact[$k] += $o if $cl[$i] eq 'T'; $decDo_exact[$k] += $o if $cl[$i] eq 'D-open'; }
    }
    # --- window fullness for the 7.2 table
    for my $b (@{ $blk{$f} || [] }) {
        my ($bs, $be, @cols) = @$b;
        my $covered = sub { my ($lo, $hi) = @_; return 0 if $lo < $st[0] || $hi > $end; my $c = 0; for my $i (0..$n-1) { next if $st[$i]+$du[$i] <= $lo; last if $st[$i] >= $hi; $c += (($st[$i]+$du[$i] < $hi) ? $st[$i]+$du[$i] : $hi) - (($st[$i] > $lo) ? $st[$i] : $lo); } return $c == $hi-$lo; };
        my $full = $covered->($bs-1536, $bs) && $covered->($be, $be+1536);
        my $nonempty = $cols[0] > 0 && $cols[8] > 0;
        for my $r (($full ? ('covered') : ()), ($nonempty ? ('nonempty') : ()), (($full && $nonempty) ? ('covered_and_nonempty') : ()), ((!$full && $nonempty) ? ('nonempty_but_not_covered') : ())) {
            $WF{$r}{n}++; $WF{$r}{s}[$_] += $cols[$_] for 0..11;
        }
    }
    @st = @du = @cl = @rt = @ql = @at = @vo = @bt = @ms = ();
}

open my $S, '<', "$dir/slices.csv" or die;
$h = <$S>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; @H = split /,/, $h; my %sx; $sx{$H[$_]} = $_ for 0..$#H;
my %seen; my $order_bad = 0;
while (my $l = <$S>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l, -1;
    if ($c[0] ne $cur) { flush(); die "file $c[0] not contiguous" if $seen{$c[0]}++; $cur = $c[0]; }
    $order_bad++ if @st && $c[1] < $st[-1];
    push @st, $c[$sx{StartTick}]; push @du, $c[$sx{DurTicks}]; push @cl, $c[$sx{Class}]; push @rt, $c[$sx{Root}]; push @ql, $c[$sx{Quality}];
    push @at, $c[$sx{Attacks}]; push @vo, $c[$sx{Voices}]; push @bt, $c[$sx{Beat}]; push @ms, $c[$sx{Measure}];
}
flush(); close $S;

print "\n== Finding 21: slice counts ==\n";
printf "slices %d (doc §1 297,565); order violations %d; general pauses %d gaps, %d ticks; sounding %d\n", $nslices, $order_bad, $ngaps, $gapticks, $sound;
printf "  %-12s %7d slices  %.2f%% of sounding time\n", $_, $classN{$_}, 100*$classT{$_}/$sound for sort keys %classN;
printf "Beat column: %s\n", join(', ', map {"$_=$beat_frac{$_}"} sort keys %beat_frac);
printf "bar lengths (ticks) by movement: %s\n", join(', ', map {"$_=$barlen_hist{$_}"} sort { $a <=> $b } keys %barlen_hist);

print "\n== Finding 1/2: strict runs and blocks from slices ==\n";
printf "strict T runs (gap breaks) %d; (gap does not break) %d; file 72,476; doc 72,479\n", $strict_runs, $strict_runs_nogapbreak;
printf "blocks >=1536 ticks %d, %.2f%% of sounding time (file 9,026; doc 9,015 / 25.4)\n", $blocks, 100*$blocks_ticks/$sound;
print "\n== Finding 2: tolerant blocks (doc 13,635 / 46.6% / 41.4% / median 14q) ==\n";
for my $r (@rules) { my $x = $TOL{$r}; printf "  %-32s n=%6d  span %.2f%%  net triad %.2f%%  median %s q  motet %d\n", $r, $x->{n}, 100*$x->{span}/$sound, 100*$x->{tri}/$sound, med(@{$x->{durs}}), $x->{motet}||0; }
printf "motet estimates: %s\n", join(', ', map {"$_=$TOLM{$_}"} sort keys %TOLM);

print "\n== Finding 5: chord changes inside blocks (doc 61.5 / 33.7 / 4.8; 30,532 changes) ==\n";
printf "changes %d\n", $nchg;
printf "  rule A (document §4.0: triple bar only first minim strong): %s\n", join(', ', map { sprintf "%s %.2f%%", $_, 100*$chgA{$_}/$nchg } sort keys %chgA);
printf "  rule B (brief: beats 1 and 5 strong in every bar):          %s\n", join(', ', map { sprintf "%s %.2f%%", $_, 100*$chgB{$_}/$nchg } sort keys %chgB);

print "\n== Finding 6: triad share by decile (doc 39.5 first; 63.4 / 68.6 last two) ==\n";
printf "  by start tick (span from first slice): %s\n", join(' ', map { sprintf "%.2f", 100*$decT_start[$_]/$decA_start[$_] } 0..9);
printf "  by start tick (span from tick 0):      %s\n", join(' ', map { sprintf "%.2f", 100*$decT_start0[$_]/$decA_start0[$_] } 0..9);
printf "  exact split:                           %s\n", join(' ', map { sprintf "%.2f", 100*$decT_exact[$_]/$decA_exact[$_] } 0..9);
printf "  D-open by start tick: %s\n", join(' ', map { sprintf "%.2f", 100*($decDo_start[$_]||0)/$decA_start[$_] } 0..9);
printf "  D-open exact split:   %s\n", join(' ', map { sprintf "%.2f", 100*($decDo_exact[$_]||0)/$decA_exact[$_] } 0..9);

print "\n== Finding 8: D-open with <= 3 voices (doc 70% of D-open time) ==\n";
printf "  slices %d of %d = %.2f%%; time %d of %d = %.2f%%\n", $do_n3, $do_n, 100*$do_n3/$do_n, $do_t3, $do_t, 100*$do_t3/$do_t;

print "\n== Finding 7: triad share near suspension-cadence arrivals (doc 72.8% within a quarter) ==\n";
for my $k (sort keys %CW) { my $x = $CW{$k}; next unless $x->[1]; printf "  %-50s %.2f%%  (n=%d)\n", $k, 100*($x->[0]||0)/$x->[1], $x->[1]; }
print "  --- time windows [t-a, t+b) pooled, time-weighted\n";
for my $k (sort keys %SW) { my $x = $SW{$k}; next unless $x->[1]; printf "  %-50s %.2f%%  (ticks or n=%d)\n", $k, 100*$x->[0]/$x->[1], $x->[1]; }

print "\n== Finding 3: 7.2 table by window reading (doc n 7,751; 2.59/2.01/2.79; 2.31/2.85/2.30; 41.5/60.7/41.4; 3.96/4.20/4.08) ==\n";
for my $r (sort keys %WF) { my $x = $WF{$r}; my $n = $x->{n}; my @s = map { $_/$n } @{$x->{s}}; printf "  %-26s n=%5d | attack %.3f %.3f %.3f | simul %.3f %.3f %.3f | >=3 %.2f%% %.2f%% %.2f%% | voices %.3f %.3f %.3f\n", $r, $n, @s[0,4,8], @s[1,5,9], (map { 100*$_ } @s[2,6,10]), @s[3,7,11]; }
