#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- findings 1, 2 (and the M2 totals for finding 7).
# Per-mode figures two ways (mean of per-movement rates vs pooled share), with several
# candidate error estimates for the fifth-class share. Reads skeleton_entries.csv,
# oscillation_chains.csv and root_motion_transitions.csv only.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

# ---------- skeleton entries: per file counts, restated counts, transitions ----------
my (%mode_of, %entries, %restated, %strong, %fifth, %sumstat);
my %chains4;
my ($prev_file, $prev_pc, $prev_basis) = ('', undef, undef);
my ($tot_trans, $tot_strong, $tot_fifth) = (0,0,0);
my %motion_tot;
my %strong_set = map { $_ => 1 } ('triad-or-larger','fifth-dyad','fourth-dyad');
open my $fh, '<', "$R/skeleton_entries.csv" or die $!;
my $hdr = <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$class,$rootpc,$basis,$start,$dur,$st,$pause) = split /,/, $line;
    $mode_of{$file} = $mode;
    $entries{$file}++;
    $restated{$file}++ if $st >= 2;
    $sumstat{$file} += $st;
    if ($file eq $prev_file && $pause ne 'True') {
        $tot_trans++;
        my $a_ok = $strong_set{$prev_basis} ? 1 : 0;
        my $b_ok = $strong_set{$basis} ? 1 : 0;
        if ($a_ok && $b_ok) {
            $tot_strong++; $strong{$file}++;
            my $d = ($rootpc - $prev_pc) % 12; $d += 12 if $d < 0;
            my $m = $d==0 ? 'same-root' : ($d<=2 ? 'up-2nd' : ($d<=4 ? 'up-3rd' : ($d==5 ? 'down-5th (up-4th)' : ($d==6 ? 'tritone' : ($d==7 ? 'up-5th (down-4th)' : ($d<=9 ? 'down-3rd' : 'down-2nd'))))));
            $motion_tot{$m}++;
            if ($d==5 || $d==7) { $tot_fifth++; $fifth{$file}++; }
        }
    }
    ($prev_file,$prev_pc,$prev_basis) = ($file,$rootpc,$basis);
}
close $fh;
printf "Transitions: %d  strong-both: %d (%.2f%%)  fifth-class among strong: %d (%.2f%%)\n",
    $tot_trans, $tot_strong, 100*$tot_strong/$tot_trans, $tot_fifth, 100*$tot_fifth/$tot_strong;
printf "  strong-rooted motion: %s\n", join('; ', map { sprintf "%s %.2f%%", $_, 100*$motion_tot{$_}/$tot_strong } sort keys %motion_tot);

# cross-check with root_motion_transitions.csv (pooled per mode, strong both ends)
my (%rm_strong, %rm_fifth, $rm_tot);
open $fh, '<', "$R/root_motion_transitions.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($mode,$ta,$tb,$motion,$n) = split /,/, $line;
    $rm_tot += $n;
    next unless $strong_set{$ta} && $strong_set{$tb};
    $rm_strong{$mode} += $n;
    $rm_fifth{$mode} += $n if $motion =~ /5th/;
}
close $fh;
print "root_motion_transitions.csv total $rm_tot\n";

# ---------- oscillation chains: plain, length >= 4, per file ----------
open $fh, '<', "$R/oscillation_chains.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$variant,$a,$b,$len,$rep,$start) = split /,/, $line;
    next unless $variant eq 'plain';
    $chains4{$file}++ if $len >= 4;
}
close $fh;

# ---------- per mode ----------
my %files_by_mode;
push @{$files_by_mode{$mode_of{$_}}}, $_ for keys %mode_of;

sub meansd { my @x = @_; my $n = @x; return (undef,undef,0) unless $n; my $m = 0; $m += $_ for @x; $m /= $n;
    my $v = 0; $v += ($_-$m)**2 for @x; $v = $n>1 ? $v/($n-1) : 0; return ($m, sqrt($v), $n); }

print "\n=== Finding 1: per-mode figures both ways ===\n";
printf "%-13s %5s | %-27s | %-27s | %-27s\n", 'mode','mov','M1 chains>=4 per 100 (mean|pool)','M2 restated %% (mean|pool)','fifth-class %% (mean|pool|file)';
for my $mode (sort keys %files_by_mode) {
    my @f = @{$files_by_mode{$mode}};
    my (@r1,@r2,@r3); my ($E,$C,$Rs,$S,$F)=(0,0,0,0,0);
    for my $file (@f) {
        my $e = $entries{$file}; my $c = $chains4{$file}||0; my $r = $restated{$file}||0;
        my $s = $strong{$file}||0; my $fi = $fifth{$file}||0;
        push @r1, 100*$c/$e; push @r2, 100*$r/$e; push @r3, 100*$fi/$s if $s>0;
        $E+=$e; $C+=$c; $Rs+=$r; $S+=$s; $F+=$fi;
    }
    my ($m1) = meansd(@r1); my ($m2) = meansd(@r2); my ($m3) = meansd(@r3);
    printf "%-13s %5d | %6.2f | %6.2f (%6d/%6d) | %6.2f | %6.2f | %6.2f | %6.2f | %6.2f (n=%d)\n",
        $mode, scalar @f, $m1, 100*$C/$E, $C, $E, $m2, 100*$Rs/$E, $m3, 100*$F/$S,
        ($rm_strong{$mode} ? 100*$rm_fifth{$mode}/$rm_strong{$mode} : -1), $S;
}

print "\n=== Finding 2: candidate errors on the per-mode fifth-class share ===\n";
print "mode | n_mov | pooled p | binomSE | 1.96*binomSE | mean | SD | SE(mean) | 1.96*SE | sqrt(p(1-p)/n_mov) | clusterSE(ratio, movement) | 1.96*cluster\n";
for my $mode (sort keys %files_by_mode) {
    my @f = @{$files_by_mode{$mode}};
    my (@sh, @w); my ($S,$F)=(0,0);
    for my $file (@f) { my $s=$strong{$file}||0; my $fi=$fifth{$file}||0; next unless $s>0; push @sh, 100*$fi/$s; push @w, [$fi,$s]; $S+=$s; $F+=$fi; }
    my $p = $F/$S;
    my $bse = 100*sqrt($p*(1-$p)/$S);
    my ($m,$sd,$n) = meansd(@sh);
    my $se = $sd/sqrt($n);
    my $pmov = 100*sqrt($p*(1-$p)/$n);
    my $acc = 0; $acc += ($_->[0] - $p*$_->[1])**2 for @w; my $cse = 100*sqrt($acc)/$S;
    printf "%-13s | %4d | %6.2f | %5.2f | %5.2f | %6.2f | %5.2f | %5.2f | %5.2f | %5.2f | %5.2f | %5.2f\n",
        $mode, $n, 100*$p, $bse, 1.96*$bse, $m, $sd, $se, 1.96*$se, $pmov, $cse, 1.96*$cse;
}

# also error candidates for the M1 and M2 per-mode figures (SE of mean, cluster SE)
print "\n--- M1 (chains>=4 per 100 entries) and M2 (restated share) error candidates ---\n";
print "mode | M1 SE(mean) | M1 clusterSE | M2 SE(mean) | M2 clusterSE | M2 binomSE\n";
for my $mode (sort keys %files_by_mode) {
    my @f = @{$files_by_mode{$mode}};
    my (@r1,@r2); my ($E,$C,$Rs)=(0,0,0); my @w;
    for my $file (@f) { my $e=$entries{$file}; my $c=$chains4{$file}||0; my $r=$restated{$file}||0; push @r1,100*$c/$e; push @r2,100*$r/$e; $E+=$e;$C+=$c;$Rs+=$r; push @w,[$c,$r,$e]; }
    my ($m1,$sd1,$n) = meansd(@r1); my ($m2,$sd2) = meansd(@r2);
    my $p1 = $C/$E; my $p2 = $Rs/$E; my ($a1,$a2)=(0,0);
    for (@w) { $a1 += ($_->[0]-$p1*$_->[2])**2; $a2 += ($_->[1]-$p2*$_->[2])**2; }
    printf "%-13s | %5.2f | %5.2f | %5.2f | %5.2f | %5.2f\n", $mode, $sd1/sqrt($n), 100*sqrt($a1)/$E, $sd2/sqrt($n), 100*sqrt($a2)/$E, 100*sqrt($p2*(1-$p2)/$E);
}

# ---------- totals for finding 7 ----------
my ($TE,$TS,$TR)=(0,0,0); $TE += $entries{$_} for keys %entries; $TS += $sumstat{$_} for keys %sumstat; $TR += $restated{$_}||0 for keys %entries;
printf "\nTotals: entries %d, statements (sum of Statements) %d, restated-at-all %d (%.2f%%)\n", $TE, $TS, $TR, 100*$TR/$TE;
