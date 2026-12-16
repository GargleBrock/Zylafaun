#!/usr/bin/perl
# 07b_duration_subsets.pl -- which subset of crossing_episodes.csv gives "median 3q, p90 12q, longer than a breve 18.6%"?
# Also: the rows where DurQuarters*192 != DurTicks, and the >breve count under tick vs quarter thresholds.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
open my $fh, '<', "$res/crossing_episodes.csv" or die; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//;
my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c;
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub p90 { my @s = sort { $a <=> $b } @_; my $n = @s; return $s[int(0.9*$n + 0.999999) - 1]; }
my (%sub, %dq, $gtTick, $gtQ, @bad, %dqVals);
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1;
  my ($kind,$eq,$class,$dt,$dq) = @v[$ix{PairKind},$ix{EqualNamed},$ix{PairClass},$ix{DurTicks},$ix{DurQuarters}];
  push @bad, "$v[$ix{File}] m.$v[$ix{Measure}] tick $v[$ix{StartTick}] DurTicks $dt DurQuarters $dq" if abs($dq*192 - $dt) > 0.5;
  $dqVals{$dq}++ if $dq != int($dq);
  if ($kind eq 'adjacent') { $gtTick++ if $dt > 1536; $gtQ++ if $dq > 8; }
  my @keys = ("$kind", "$kind|eq=$eq", "all", "all|eq=$eq", "$kind|$class", "$kind|eq=$eq|$class");
  push @{$sub{$_}}, $dt for @keys; }
close $fh;
print "rows with DurQuarters*192 != DurTicks:\n"; print "   $_\n" for @bad;
print "non-integer DurQuarters values seen: ", join(' ', map { "$_(x$dqVals{$_})" } sort { $a <=> $b } keys %dqVals), "\n";
print "adjacent episodes longer than a breve: by DurTicks>1536: $gtTick; by DurQuarters>8: $gtQ (doc: 5,669)\n\n";
printf "%-50s %6s %7s %6s %8s %8s\n", 'subset', 'n', 'median', 'p90', '>breve%', 'max q';
for my $k (sort keys %sub) { my @d = @{$sub{$k}}; my $n = @d; my $gt = grep { $_ > 1536 } @d; my $mx = (sort { $b <=> $a } @d)[0];
  printf "%-50s %6d %7.2f %6.2f %8.2f %8.2f\n", $k, $n, median(@d)/192, p90(@d)/192, 100*$gt/$n, $mx/192; }
