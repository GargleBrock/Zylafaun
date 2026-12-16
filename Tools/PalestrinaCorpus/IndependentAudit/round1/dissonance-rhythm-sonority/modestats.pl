#!/usr/bin/perl
# modestats.pl -- section 6.2: per-mode major share of triad time, triad share of time and 5th-class root
# motion, with movement and work counts and several candidate clustering-corrected standard errors;
# the one-way ANOVA intraclass correlation over works and the design effects; the per-work distribution.
use strict; use warnings;
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";
my (%mode, %mass);
open my $M, '<', "$OUT/modes_map2.tsv" or die; <$M>; while (<$M>) { chomp; my ($f, $mo, $fin, $ma) = split /\t/; $mode{$f} = $mo; $mass{$f} = $ma; } close $M;
my %v;  # file -> {maj, triad, fifth}
my (%wMaj, %wT);
open my $P, '<', "$OUT/perfile.tsv" or die; <$P>;
while (<$P>) { chomp; my ($f, $all, $T, $maj, $rm, $fi) = split /\t/;
    $v{$f}{triad} = $T / $all if $all; $v{$f}{maj} = $maj / $T if $T; $v{$f}{fifth} = $fi / $rm if $rm;
    $wMaj{$mass{$f}} += $maj; $wT{$mass{$f}} += $T; } close $P;
printf "movements %d; works %d\n", scalar keys %v, scalar keys %wT;
my %cls = map { $_ => 1 } qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian);
sub mean { my $s = 0; $s += $_ for @_; return @_ ? $s / @_ : undef }
sub sd { my $m = mean(@_); my $s = 0; $s += ($_ - $m)**2 for @_; return @_ > 1 ? sqrt($s / (@_ - 1)) : 0 }

# ---- ICC by one-way ANOVA over works
my %icc; my %deff; my %mbar;
for my $q (qw(maj triad fifth)) {
    for my $pop ('classified', 'all') {
        my %g; for my $f (keys %v) { next unless defined $v{$f}{$q}; next if $pop eq 'classified' && !$cls{$mode{$f}}; push @{$g{$mass{$f}}}, $v{$f}{$q}; }
        my @all = map { @$_ } values %g; my $N = @all; my $k = keys %g; my $gm = mean(@all);
        my ($ssb, $ssw, $sumn2) = (0,0,0);
        for my $w (keys %g) { my @y = @{$g{$w}}; my $m = mean(@y); $ssb += @y * ($m - $gm)**2; $ssw += ($_ - $m)**2 for @y; $sumn2 += @y**2; }
        my $msb = $ssb / ($k - 1); my $msw = $ssw / ($N - $k); my $n0 = ($N - $sumn2 / $N) / ($k - 1);
        my $r = ($msb - $msw) / ($msb + ($n0 - 1) * $msw); my $mb = $N / $k;
        printf "ICC %-5s [%s] N=%d works=%d n0=%.2f mean/work=%.2f: rho=%.3f; DEFF 1+(mean-1)rho=%.2f; 1+(12.9-1)rho=%.2f; 1+(n0-1)rho=%.2f; effective n=%.1f\n", $q, $pop, $N, $k, $n0, $mb, $r, 1 + ($mb - 1) * $r, 1 + 11.9 * $r, 1 + ($n0 - 1) * $r, $N / (1 + ($mb - 1) * $r);
        if ($pop eq 'classified') { $icc{$q} = $r; $deff{$q} = 1 + ($mb - 1) * $r; $mbar{$q} = $mb; }
    }
}
# ---- per-mode table
sub report {
    my ($label, $files) = @_;
    my %works; $works{$mass{$_}}++ for @$files;
    printf "%-12s movements %4d works %3d\n", $label, scalar @$files, scalar keys %works;
    for my $q (qw(maj triad fifth)) {
        my @f = grep { defined $v{$_}{$q} } @$files; my @y = map { $v{$_}{$q} } @f; my $n = @y; next unless $n;
        my %w; $w{$mass{$_}}++ for @f; my $G = keys %w; my $m = mean(@y); my $s = sd(@y);
        # cluster-robust variance of the mean
        my %gs; for my $f (@f) { $gs{$mass{$f}} += $v{$f}{$q} - $m; } my $cr = 0; $cr += $_**2 for values %gs; my $seCR = sqrt($cr) / $n; my $seCRc = $G > 1 ? $seCR * sqrt($G / ($G - 1)) : $seCR;
        my $seNaive = $s / sqrt($n); my $seDeff = $seNaive * sqrt($deff{$q}); my $deffMode = 1 + ($n / $G - 1) * $icc{$q}; my $seDeffMode = $seNaive * sqrt($deffMode);
        # pooled share
        my ($num, $den) = (0, 0);
        printf "   %-6s n=%4d works=%3d  mean %.2f%%  sd %.2f  SE naive %.2f  x sqrt(DEFF global) %.2f  x sqrt(DEFF mode m=%.1f) %.2f  cluster-robust %.2f (G/(G-1) corrected %.2f)\n", $q, $n, $G, 100*$m, 100*$s, 100*$seNaive, 100*$seDeff, $n/$G, 100*$seDeffMode, 100*$seCR, 100*$seCRc;
    }
}
my %byMode; push @{$byMode{$mode{$_}}}, $_ for keys %v;
report($_, $byMode{$_}) for qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian);
my @major = map { @{$byMode{$_}} } qw(Lydian Mixolydian Ionian); my @minor = map { @{$byMode{$_}} } qw(Dorian Phrygian Aeolian);
report('MAJOR-family', \@major); report('MINOR-family', \@minor);
my @classified = map { @{$byMode{$_}} } keys %cls; report('all classified', \@classified);
# SE under a pooled within-mode SD (one residual SD per quantity across the six modes) x sqrt(DEFF)
print "\nSE = sqrt(DEFF) x pooled within-mode SD / sqrt(n):\n";
for my $q (qw(maj triad fifth)) {
    my ($ss, $df, %mv) = (0, 0);
    for my $m (keys %cls) { my @y = map { $v{$_}{$q} } grep { defined $v{$_}{$q} } @{$byMode{$m}}; $mv{$m} = \@y; my $mu = mean(@y); $ss += ($_ - $mu)**2 for @y; $df += @y - 1; }
    my $sp = sqrt($ss / $df); my $k = sqrt($deff{$q}) * $sp * 100;
    printf "  %-5s pooled sd %.2f: ", $q, 100 * $sp;
    printf "%s %.2f  ", $_, $k / sqrt(scalar @{$mv{$_}}) for qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian);
    my $nMaj = 0; $nMaj += @{$mv{$_}} for qw(Lydian Mixolydian Ionian); my $nMin = 0; $nMin += @{$mv{$_}} for qw(Dorian Phrygian Aeolian);
    printf "| MAJOR(n=%d) %.2f  MINOR(n=%d) %.2f\n", $nMaj, $k / sqrt($nMaj), $nMin, $k / sqrt($nMin);
}
# pooled (tick-weighted) per mode for comparison
print "\npooled tick-weighted shares per mode:\n";
open $P, '<', "$OUT/perfile.tsv" or die; <$P>; my %pool;
while (<$P>) { chomp; my ($f, $all, $T, $maj, $rm, $fi) = split /\t/; my $m = $mode{$f}; $pool{$m}{all} += $all; $pool{$m}{T} += $T; $pool{$m}{maj} += $maj; $pool{$m}{rm} += $rm; $pool{$m}{fi} += $fi; } close $P;
for my $m (qw(Dorian Mixolydian Aeolian Lydian Phrygian Ionian)) { my $p = $pool{$m}; printf "   %-12s major %.2f%%  triad %.2f%%  fifth-class %.2f%%\n", $m, 100*$p->{maj}/$p->{T}, 100*$p->{T}/$p->{all}, 100*$p->{fi}/$p->{rm}; }
# movements without triad time or without root motion
my @noT = grep { !defined $v{$_}{maj} } keys %v; print "\nmovements with no triad time: ", scalar @noT, " -> ", join('; ', map { "$_ ($mode{$_}, $mass{$_})" } @noT), "\n";
my @noRM = grep { !defined $v{$_}{fifth} } keys %v; print "movements with no root motion: ", scalar @noRM, " -> ", join('; ', map { "$_ ($mode{$_}, $mass{$_})" } @noRM), "\n";
# works spanning more than one classified mode
my %wm; for my $f (keys %v) { $wm{$mass{$f}}{$mode{$f}}++ if $cls{$mode{$f}} } my $span = grep { keys %{$wm{$_}} > 1 } keys %wm; printf "works spanning more than one classified mode: %d of %d\n", $span, scalar keys %wm;
# per-work major share distribution
my @w = sort { $wMaj{$a}/$wT{$a} <=> $wMaj{$b}/$wT{$b} } grep { $wT{$_} } keys %wT; my @vals = map { 100 * $wMaj{$_} / $wT{$_} } @w;
printf "\nper-work major share: works %d, min %.1f (%s), p10 %.1f, median %.1f, p90 %.1f, max %.1f (%s), spread %.1f\n", scalar @vals, $vals[0], $w[0], $vals[int(0.1*@vals)], $vals[int(0.5*@vals)], $vals[int(0.9*@vals)], $vals[-1], $w[-1], $vals[-1] - $vals[0];
for my $w (grep { /Papae|Nigra/ } @w) { my $rank = 0; for (@w) { last if $_ eq $w; $rank++ } printf "   %-30s %.1f%% (rank %d of %d from the bottom)\n", $w, 100*$wMaj{$w}/$wT{$w}, $rank + 1, scalar @w; }
