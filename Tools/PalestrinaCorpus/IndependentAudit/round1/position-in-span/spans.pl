#!/usr/bin/perl
# spans.pl - section 13.1 Result paragraph and the decile floor, from positional_spans.csv
# plus file_summary.csv (movement end ticks, ticks per bar) made by scan_notes.pl.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my %fs; { my ($fh, $ix) = openhdr("$me/file_summary.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; $fs{$f[0]} = { first => $f[3], end => $f[4], tpb => $f[5], notes => $f[1] } } }
my ($fh, $ix) = openhdr("$res/positional_spans.csv");
my (@dq, %files, %lastEnd, $below365, $declSpans, %declFiles, $belowBar, $below4q, $below8q, %belowByTpb, %declOpening);
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
  my ($file, $s, $e, $dq, $open, $decl, $below) = @f[$ix->{File}, $ix->{StartTick}, $ix->{EndTick}, $ix->{DurQuarters}, $ix->{Opening}, $ix->{Declamatory}, $ix->{BelowDecileFloor}];
  push @dq, $dq; $files{$file}++; $lastEnd{$file} = $e if !defined $lastEnd{$file} || $e > $lastEnd{$file};
  $below365++ if $below eq 'True';
  if ($decl eq 'True') { $declSpans++; $declFiles{$file}++; $declOpening{$open}++ }
  my $tpb = $fs{$file}{tpb}; my $bar_q = $tpb / 192;
  $belowBar++ if $dq < $bar_q;            # floor = one bar of the movement's metre
  $below8q++ if $dq < 8;                  # floor = 8 quarters regardless of metre
  $below4q++ if $dq < 4;                  # the old 4-quarter floor
  $belowByTpb{$tpb}{ $dq < $bar_q ? 'below' : 'at-or-above' }++;
  $belowByTpb{$tpb}{flagged}++ if $below eq 'True';
}
@dq = sort { $a <=> $b } @dq; my $n = @dq;
sub pct { my ($p) = @_; my $i = int($p * $n); $i = $n - 1 if $i >= $n; $dq[$i] }
my $median = $n % 2 ? $dq[($n-1)/2] : ($dq[$n/2-1] + $dq[$n/2]) / 2;
printf "spans %d over %d movements = %.2f per movement; median %s; p10 %s; p90 %s; max %s; min %s\n", $n, scalar(keys %files), $n/scalar(keys %files), $median, pct(0.10), pct(0.90), $dq[-1], $dq[0];
# alternative percentile conventions
printf "  p10/p90 by nearest-rank: %s / %s; by (n-1)p interpolation: %s / %s\n", $dq[int(0.1*$n+0.5)-1], $dq[int(0.9*$n+0.5)-1], $dq[int(0.1*($n-1))], $dq[int(0.9*($n-1))];
my $movements_no_boundary = 1319 - scalar(keys %files);
print "movements with no boundary: $movements_no_boundary (of 1319)\n";
print "below-floor flagged in file: $below365; my recount with floor = one bar of the movement's metre: $belowBar; floor = 8 quarters: $below8q; floor = 4 quarters: $below4q\n";
printf "  share below (file flag) %.2f%%; (one-bar floor) %.2f%%; (8q) %.2f%%; (4q) %.2f%%\n", 100*$below365/$n, 100*$belowBar/$n, 100*$below8q/$n, 100*$below4q/$n;
for my $tpb (sort keys %belowByTpb) { print "  ticks/bar $tpb: ", join(' ', map {"$_=$belowByTpb{$tpb}{$_}"} sort keys %{$belowByTpb{$tpb}}), "\n" }
print "declamatory: $declSpans spans in ", scalar(keys %declFiles), " movements; by Opening flag: ", join(' ', map {"$_=$declOpening{$_}"} sort keys %declOpening), "\n";
# time after the last arrival
my ($tailA, $totalA, $tailB, $totalB, $tailC, $totalC) = (0,0,0,0,0,0);
for my $file (keys %fs) { my $len = $fs{$file}{end} - $fs{$file}{first}; my $lenZero = $fs{$file}{end};
  if (exists $lastEnd{$file}) { my $tail = $fs{$file}{end} - $lastEnd{$file}; $tailA += $tail; $totalA += $len; $tailB += $tail; $totalB += $len; $tailC += $tail; $totalC += $lenZero }
  else { $tailB += $len; $totalB += $len; $tailC += $lenZero; $totalC += $lenZero }
}
printf "time after last arrival: %.2f%% of the 1,276 movements' time (first onset to end); %.2f%% if the 43 boundary-less movements count as wholly excluded; %.2f%% measured from tick 0 incl. those 43\n", 100*$tailA/$totalA, 100*$tailB/$totalB, 100*$tailC/$totalC;
# share in notes rather than time
