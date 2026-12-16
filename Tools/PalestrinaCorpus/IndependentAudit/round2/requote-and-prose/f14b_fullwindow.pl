#!/usr/bin/perl
# Finding 14, second pass: restrict to blocks with a full two-semibreve (1,536-tick) window on both
# sides inside the movement. Movement bounds come from slices.csv (first slice start, last slice end).
use strict; use warnings;
my ($slices, $runsf) = @ARGV;
die "usage: f14b_fullwindow.pl slices.csv triad_runs.csv\n" unless $slices && $runsf;
my (%start, %end);
open my $in, '<', $slices or die "$slices: $!";
my $hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1;
    my ($f, $st, $du) = ($v[$ix{File}], $v[$ix{StartTick}], $v[$ix{DurTicks}]);
    $start{$f} = $st if !defined $start{$f} || $st < $start{$f};
    $end{$f} = $st + $du if !defined $end{$f} || $st + $du > $end{$f};
}
close $in;
open $in, '<', $runsf or die "$runsf: $!";
$hdr = <$in>; $hdr =~ s/^\xEF\xBB\xBF//; $hdr =~ s/\r?\n$//;
@h = split /,/, $hdr; %ix = (); $ix{$h[$_]} = $_ for 0..$#h;
my @cols = qw(PreAttackDensity PreMeanSimul PreSimul3Share PreMeanVoices DurAttackDensity DurMeanSimul DurSimul3Share DurMeanVoices PostAttackDensity PostMeanSimul PostSimul3Share PostMeanVoices);
my $W = 1536;
my ($blocks, $full) = (0, 0); my (%sum, @dAD_in, @dAD_out, @dMS_in, @dMS_out);
while (<$in>) {
    s/\r?\n$//; next unless length; my @v = split /,/, $_, -1;
    next unless $v[$ix{IsBlock}] eq 'True'; $blocks++;
    my ($f, $st, $en) = ($v[$ix{File}], $v[$ix{StartTick}], $v[$ix{EndTick}]);
    next unless $st - $start{$f} >= $W && $end{$f} - $en >= $W;
    $full++;
    my %r = map { $_ => $v[$ix{$_}] } @cols;
    $sum{$_} += $r{$_} for @cols;
    push @dAD_in, $r{DurAttackDensity} - $r{PreAttackDensity}; push @dAD_out, $r{PostAttackDensity} - $r{DurAttackDensity};
    push @dMS_in, $r{DurMeanSimul} - $r{PreMeanSimul};         push @dMS_out, $r{PostMeanSimul} - $r{DurMeanSimul};
}
printf "blocks %d; with a full %d-tick window on both sides %d\n", $blocks, $W, $full;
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
