#!/usr/bin/perl
# bsearch.pl - hypothesis: the analyzer finds "the span containing tick t" with a binary search over
# CLOSED intervals [start, end]; for a boundary tick (end of span i = start of span i+1) it returns
# whichever of the two the search path visits first. Simulate several search variants and compare
# with the per-arrival choice observed in positional_entries.csv (A = next span, B = ending span).
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my (%spans, %endIdx, %lastEnd);
{ my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $i, $s, $e) = @f[$ix->{File}, $ix->{Index}, $ix->{StartTick}, $ix->{EndTick}]; $spans{$file}[$i] = [$s, $e]; $endIdx{$file}{$e} = $i; $lastEnd{$file} = $e if !defined $lastEnd{$file} || $e > $lastEnd{$file} } }
my %obs; { my ($fh, $ix) = openhdr("$res/positional_entries.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $t, $bk) = @f[$ix->{File}, $ix->{Tick}, $ix->{Bucket}]; next unless exists $endIdx{$file}{$t}; next if $t == $lastEnd{$file}; my $c = $bk eq '0-2' ? 'B' : $bk eq '8+' ? 'A' : next; $obs{"$file|$t"} = $c } }
my %variants = (
  'closed, mid=(lo+hi)>>1, lo<=hi'      => sub { my ($S, $t) = @_; my ($lo, $hi) = (0, $#$S); while ($lo <= $hi) { my $m = ($lo + $hi) >> 1; return $m if $t >= $S->[$m][0] && $t <= $S->[$m][1]; if ($t < $S->[$m][0]) { $hi = $m - 1 } else { $lo = $m + 1 } } -1 },
  'closed, mid=(lo+hi+1)>>1, lo<=hi'    => sub { my ($S, $t) = @_; my ($lo, $hi) = (0, $#$S); while ($lo <= $hi) { my $m = ($lo + $hi + 1) >> 1; return $m if $t >= $S->[$m][0] && $t <= $S->[$m][1]; if ($t < $S->[$m][0]) { $hi = $m - 1 } else { $lo = $m + 1 } } -1 },
  'closed, mid=lo+(hi-lo)/2, lo<hi then check' => sub { my ($S, $t) = @_; my ($lo, $hi) = (0, $#$S); while ($lo < $hi) { my $m = $lo + int(($hi - $lo) / 2); return $m if $t >= $S->[$m][0] && $t <= $S->[$m][1]; if ($t < $S->[$m][0]) { $hi = $m - 1 } else { $lo = $m + 1 } } ($lo >= 0 && $lo <= $#$S && $t >= $S->[$lo][0] && $t <= $S->[$lo][1]) ? $lo : -1 },
  'closed, hi=n (exclusive), mid=(lo+hi)>>1' => sub { my ($S, $t) = @_; my ($lo, $hi) = (0, scalar @$S); while ($lo < $hi) { my $m = ($lo + $hi) >> 1; return $m if $t >= $S->[$m][0] && $t <= $S->[$m][1]; if ($t < $S->[$m][0]) { $hi = $m } else { $lo = $m + 1 } } -1 },
  'linear scan first match (closed)' => sub { my ($S, $t) = @_; for my $i (0..$#$S) { return $i if $t >= $S->[$i][0] && $t <= $S->[$i][1] } -1 },
  'BinarySearch on starts (first >=), closed check' => sub { my ($S, $t) = @_; my ($lo, $hi) = (0, $#$S); while ($lo <= $hi) { my $m = ($lo + $hi) >> 1; if ($S->[$m][0] == $t) { return $m } if ($S->[$m][0] < $t) { $lo = $m + 1 } else { $hi = $m - 1 } } return $hi },
);
for my $name (sort keys %variants) { my $f = $variants{$name}; my ($agree, $n, %conf) = (0, 0);
  for my $k (keys %obs) { my ($file, $t) = split /\|/, $k; my $S = $spans{$file}; my $i = $endIdx{$file}{$t}; my $r = $f->($S, $t); my $pred = $r == $i ? 'B' : $r == $i + 1 ? 'A' : "?($r vs $i)"; $n++; $agree++ if $pred eq $obs{$k}; $conf{"obs=$obs{$k} pred=$pred"}++ }
  printf "%-48s agree %d of %d (%.1f%%)  %s\n", $name, $agree, $n, 100*$agree/$n, join(' ', map {"$_:$conf{$_}"} sort keys %conf) }
