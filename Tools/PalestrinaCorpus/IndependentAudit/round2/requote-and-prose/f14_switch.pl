#!/usr/bin/perl
# Finding 14: the block switch deltas from triad_runs.csv. Blocks = IsBlock True; the full-window set =
# blocks whose Pre*/Dur*/Post* fields are all present. Reports the unweighted block means (the table's
# before / during / after) and the mean and median of the per-block deltas (the prose's wording).
use strict; use warnings;
my $f = shift or die "usage: f14_switch.pl triad_runs.csv\n";
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my @cols = qw(PreAttackDensity PreMeanSimul PreSimul3Share PreMeanVoices DurAttackDensity DurMeanSimul DurSimul3Share DurMeanVoices PostAttackDensity PostMeanSimul PostSimul3Share PostMeanVoices);
my ($runs, $blocks, $full, $partial) = (0, 0, 0, 0);
my (%sum, @dAD_in, @dAD_out, @dMS_in, @dMS_out);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1; $runs++;
    next unless $v[$ix{IsBlock}] eq 'True'; $blocks++;
    my %r = map { $_ => $v[$ix{$_}] } @cols;
    if (grep { !defined $r{$_} || $r{$_} eq '' } @cols) { $partial++; next }
    $full++;
    $sum{$_} += $r{$_} for @cols;
    push @dAD_in, $r{DurAttackDensity} - $r{PreAttackDensity}; push @dAD_out, $r{PostAttackDensity} - $r{DurAttackDensity};
    push @dMS_in, $r{DurMeanSimul} - $r{PreMeanSimul};         push @dMS_out, $r{PostMeanSimul} - $r{DurMeanSimul};
}
printf "runs %d; blocks %d; blocks with all window fields present %d; blocks lacking some %d\n", $runs, $blocks, $full, $partial;
my $m = sub { $sum{$_[0]} / $full };
printf "block means  before / during / after:\n";
printf "  attack events per semibreve   %.2f / %.2f / %.2f\n", map { $m->($_) } qw(PreAttackDensity DurAttackDensity PostAttackDensity);
printf "  voices attacking together     %.2f / %.2f / %.2f\n", map { $m->($_) } qw(PreMeanSimul DurMeanSimul PostMeanSimul);
printf "  events with >= 3 together     %.1f%% / %.1f%% / %.1f%%\n", map { 100 * $m->($_) } qw(PreSimul3Share DurSimul3Share PostSimul3Share);
printf "  voices sounding               %.2f / %.2f / %.2f\n", map { $m->($_) } qw(PreMeanVoices DurMeanVoices PostMeanVoices);
sub stats { my @s = sort { $a <=> $b } @_; my $n = @s; my $t = 0; $t += $_ for @s;
    my $med = $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; return sprintf "mean %+.3f, median %+.3f", $t/$n, $med }
print "per-block deltas, simultaneity:   in ", stats(@dMS_in), ";  out ", stats(@dMS_out), "\n";
print "per-block deltas, attack density: in ", stats(@dAD_in), ";  out ", stats(@dAD_out), "\n";
printf "differences of the block means:   simultaneity in %+.2f out %+.2f; attack density in %+.2f out %+.2f\n",
    $m->('DurMeanSimul') - $m->('PreMeanSimul'), $m->('PostMeanSimul') - $m->('DurMeanSimul'),
    $m->('DurAttackDensity') - $m->('PreAttackDensity'), $m->('PostAttackDensity') - $m->('DurAttackDensity');
