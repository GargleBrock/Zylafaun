#!/usr/bin/perl
# round-2 verifier `melodic-values`: fold value_span_divisions.csv as the document quotes it
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my (%tot,%pat,%st,%stpat);
open my $f, '<', "$R/value_span_divisions.csv" or die $!; my $h = <$f>;
while (<$f>) { chomp; my ($sv,$pos,$station,$p,$c) = split /,/; $tot{$sv} += $c; $pat{$sv}{$p} += $c; $st{$sv}{$station} += $c; $stpat{$sv}{$station}{$p} += $c; }
close $f;
for my $sv ('minim','semibreve') { print "$sv spans total=$tot{$sv} distinct patterns=".scalar(keys %{$pat{$sv}})."\n";
  my $hp = $pat{$sv}; my $i = 0; for my $p (sort { $hp->{$b} <=> $hp->{$a} } keys %$hp) { printf "  %-22s %9d %6.2f%%\n", $p, $hp->{$p}, 100*$hp->{$p}/$tot{$sv}; last if ++$i >= 16; }
  print "  by station: ".join(' ', map { "$_=$st{$sv}{$_}" } sort keys %{$st{$sv}})."\n";
  for my $s (sort keys %{$stpat{$sv}}) { my $hh = $stpat{$sv}{$s}; my $n = $st{$sv}{$s}; my @top = (sort { $hh->{$b} <=> $hh->{$a} } keys %$hh)[0..3];
    print "    $s n=$n: ".join(' ', map { sprintf('%s=%d(%.2f)', $_, $hh->{$_}, 100*$hh->{$_}/$n) } grep { defined } @top)."\n"; } }
my $m = $pat{minim}; my $other = $tot{minim}; $other -= $m->{$_}//0 for qw(A2 H2 R2 A1A1 H1A1 H1A0.5A0.5);
printf "minim 'all other' = %d (%.2f%%) over %d patterns\n", $other, 100*$other/$tot{minim}, scalar(keys %$m)-6;
my $s3 = 0; $s3 += $pat{semibreve}{$_}//0 for qw(H1A1A2 A1A1A2 H2A1A1 A2A1A1); printf "semibreve three-attack patterns = %d (%.2f%%)\n", $s3, 100*$s3/$tot{semibreve};
printf "arrival-cell minim H2 share = %.2f%%; arrival-cell semibreve H2A2 share = %.2f%% (n=%d)\n", 100*$stpat{minim}{arrival}{H2}/$st{minim}{arrival}, 100*$stpat{semibreve}{arrival}{H2A2}/$st{semibreve}{arrival}, $st{semibreve}{arrival};
printf "suspension-cell minim A1A1 = %.2f%%, body A1A1 = %.2f%%, suspension semibreve A4 = %.2f%%\n", 100*$stpat{minim}{suspension}{A1A1}/$st{minim}{suspension}, 100*$stpat{minim}{body}{A1A1}/$st{minim}{body}, 100*$stpat{semibreve}{suspension}{A4}/$st{semibreve}{suspension};
