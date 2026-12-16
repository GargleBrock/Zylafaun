#!/usr/bin/perl
# §9 line 936-937: does every point obey the stated detector rule — first four intervals matching in direction and within one semitone,
# and entries clustered within an 8-bar (12,288-tick) window? Checked against the previous entry and against the first entry of the point.
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %cl; open my $I, '<', "$res/imitation_entries.csv" or die; my $h = <$I>; my $row = 0;
while (<$I>) { chomp; tr/\r//d; next unless length; my @c = split /,/; $row++; push @{$cl{"$c[0]\t$c[8]"}}, [$c[3], $c[6], $row]; } close $I;
my $RELAX = $ARGV[0] || '';   # 'relax' = a repeated note (0) matches either direction; 'nosign' = within one semitone only
sub match4 { my ($x, $y) = @_; my @a = split / /, $x; my @b = split / /, $y; for my $i (0..3) { return 0 unless defined $a[$i] && defined $b[$i];
  if ($RELAX eq 'nosign') { } elsif ($RELAX eq 'relax') { return 0 if $a[$i] != 0 && $b[$i] != 0 && ($a[$i] <=> 0) != ($b[$i] <=> 0) } else { return 0 if ($a[$i] <=> 0) != ($b[$i] <=> 0) }
  return 0 if abs($a[$i]-$b[$i]) > 1; } return 1; }
my ($points, $badPrev, $badFirst, $badAny, $spanOver, $lagOver, @spans, @maxlags) = (0,0,0,0,0,0);
for my $k (keys %cl) { my @e = sort { $a->[0] <=> $b->[0] || $a->[2] <=> $b->[2] } @{$cl{$k}}; next if @e < 2; $points++;
  my ($bp, $bf, $ba) = (0,0,0); my $maxlag = 0;
  for my $i (1..$#e) { $bp++ unless match4($e[$i-1][1], $e[$i][1]); $bf++ unless match4($e[0][1], $e[$i][1]); my $any = grep { match4($e[$_][1], $e[$i][1]) } 0..$i-1; $ba++ unless $any; my $lag = $e[$i][0]-$e[$i-1][0]; $maxlag = $lag if $lag > $maxlag; }
  $badPrev++ if $bp; $badFirst++ if $bf; $badAny++ if $ba; my $span = $e[-1][0]-$e[0][0]; push @spans, $span; push @maxlags, $maxlag; $spanOver++ if $span > 12288; $lagOver++ if $maxlag > 12288; }
printf "points %d; points with an entry whose first four intervals fail the rule against the PREVIOUS entry: %d; against the FIRST entry: %d; against EVERY earlier entry: %d\n", $points, $badPrev, $badFirst, $badAny;
printf "points spanning more than 8 bars (12,288 ticks) first to last entry: %d (max span %d quarters); points with a successive lag over 8 bars: %d (max lag %d quarters)\n", $spanOver, (sort { $b <=> $a } @spans)[0]/192, $lagOver, (sort { $b <=> $a } @maxlags)[0]/192;
