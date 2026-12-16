#!/usr/bin/perl
# Minor pass, ledger row SS-2: try the §6.2 error recipe on §18.7's per-mode fifth-class share.
# Per-movement fifth-class share of strong-rooted transitions (skeleton_entries.csv), per mode:
# SE of the movement mean (own SD), and the same times sqrt(2.42) (§6.2's root-motion design
# effect), and §6.2's recipe (pooled within-mode SD x sqrt(deff) / sqrt(n)).
# Usage: perl ss2_errors.pl <Results folder>
use strict; use warnings;
my $R = shift or die "Results folder?\n";
my %strong_set = map { $_ => 1 } ('triad-or-larger','fifth-dyad','fourth-dyad');
my (%mode_of, %strong, %fifth);
my ($pf, $ppc, $pb) = ('', undef, undef);
open my $fh, '<', "$R/skeleton_entries.csv" or die $!; <$fh>;
while (my $l = <$fh>) {
    $l =~ s/\r?\n$//;
    my ($file,$mode,$class,$pc,$basis,$start,$dur,$st,$pause) = split /,/, $l;
    $mode_of{$file} = $mode;
    if ($file eq $pf && $pause ne 'True' && $strong_set{$pb} && $strong_set{$basis}) {
        $strong{$file}++;
        my $d = ($pc - $ppc) % 12;
        $fifth{$file}++ if $d == 5 || $d == 7;
    }
    ($pf, $ppc, $pb) = ($file, $pc, $basis);
}
close $fh;
my %by;
for my $f (keys %mode_of) {
    next unless $strong{$f};
    push @{$by{$mode_of{$f}}}, 100 * ($fifth{$f} || 0) / $strong{$f};
}
my ($ss, $df) = (0, 0);
my %st;
for my $m (keys %by) {
    my @x = @{$by{$m}}; my $n = @x; my $mu = 0; $mu += $_ for @x; $mu /= $n;
    my $v = 0; $v += ($_ - $mu) ** 2 for @x;
    next if $n < 2;
    $st{$m} = [$n, $mu, sqrt($v / ($n - 1))];
    next if $m eq 'unknown' || $m eq 'unclassified';
    $ss += $v; $df += $n - 1;
}
my $psd = sqrt($ss / $df);
my $k = sqrt(2.42);
printf "pooled within-mode SD (six named modes) %.3f\n", $psd;
printf "%-13s %5s %7s %6s %8s %10s %12s\n", 'mode', 'n', 'mean', 'SD', 'SE', 'SE*rt2.42', 'pooledSD*rt/rtn';
for my $m (sort keys %st) {
    my ($n, $mu, $sd) = @{$st{$m}};
    printf "%-13s %5d %7.2f %6.2f %8.3f %10.3f %12.3f\n", $m, $n, $mu, $sd, $sd / sqrt($n), $k * $sd / sqrt($n), $k * $psd / sqrt($n);
}
