#!/usr/bin/perl
# tiecmp2.pl - section 13.1.1 discriminators, restricted to the 1,276 movements with spans
# (which is what tie_ambiguity_pairs.csv holds): pair counts, metre of the second note, cadence
# arrivals, cantizans, merged value written-or-not (two definitions), suspension.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my %hasSpans; { my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; $hasSpans{$f[$ix->{File}]} = 1 } }
my (%cadAll, %cant); { my ($fh, $ix) = openhdr("$res/cadences.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $tick, $cv) = @f[$ix->{File}, $ix->{Tick}, $ix->{CantizansVoice}]; $cadAll{$file}{$tick} = 1; $cant{$file}{$tick}{$cv} = 1 } }
# durations the corpus writes (notes.csv histogram, >= 10 occurrences), in quarters
my %written; my %durhist;
my ($fh, $ix) = openhdr("$res/notes.csv");
my (@prev, $pairs, $same, %beat, $atCad, $cantz, %mergedQ, $std6);
my %tpb = (); # ticks per bar from Beat: infer with measure starts later if needed; use SecondBeat from the file instead
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
  my ($file, $voice, $rank, $on, $dur, $pitch, $beat) = @f[$ix->{File}, $ix->{Voice}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{Pitch}, $ix->{Beat}];
  $durhist{$dur}++;
  if ($hasSpans{$file} && @prev && $prev[0] eq $file && $prev[1] == $rank) { $pairs++;
    if ($pitch == $prev[4] && $on == $prev[2] + $prev[3]) { $same++;
      my $b = $beat == int($beat) ? $beat : 'frac'; $beat{$b}++;
      if ($cadAll{$file}{$on}) { $atCad++; $cantz++ if $cant{$file}{$on}{$voice} }
      my $mq = ($prev[3] + $dur) / 192; $mergedQ{$mq}++;
    } }
  @prev = ($file, $rank, $on, $dur, $pitch);
}
$written{$_ / 192} = $durhist{$_} for grep { $durhist{$_} >= 10 } keys %durhist;
printf "movements with spans: adjacent pairs %d; same-pitch contiguous %d (%.2f%%)\n", $pairs, $same, 100*$same/$pairs;
print "second-note beat (1-based quarters within the bar): ", join(' ', map { sprintf "%s=%d(%.1f%%)", $_, $beat{$_}, 100*$beat{$_}/$same } sort { ($a =~ /^\d/ && $b =~ /^\d/) ? $a <=> $b : $a cmp $b } keys %beat), "\n";
my $b1 = $beat{1} // 0; my $b3 = $beat{3} // 0; my $b5 = $beat{5} // 0; my $b7 = $beat{7} // 0; my $b24 = ($beat{2} // 0) + ($beat{4} // 0);
printf "  document's reading (beat k = quarter k; 'off-grid' = beats 5-8 and fractions): beat1 %.1f%% beat3 %.1f%% beat2 %.1f%% beat4 %.1f%% rest %.1f%%\n", 100*$b1/$same, 100*$b3/$same, 100*($beat{2}//0)/$same, 100*($beat{4}//0)/$same, 100*($same-$b1-$b3-$b24)/$same;
printf "  tactus reading in 4/2: strong minims (quarters 1,5) %.1f%%, weak minims (3,7) %.1f%%, off the tactus (even quarters, fractions) %.1f%%; at the barline (quarter 1) %.1f%%\n", 100*($b1+$b5)/$same, 100*($b3+$b7)/$same, 100*($same-$b1-$b3-$b5-$b7)/$same, 100*$b1/$same;
printf "second note at a detected cadence tick (any cadence row): %d (%.2f%%); and it is that cadence's cantizans voice (by voice name): %d (%.2f%%)\n", $atCad, 100*$atCad/$same, $cantz, 100*$cantz/$same;
my ($nonstd6, $nonstdWritten) = (0, 0); my %std6 = map { $_ => 1 } (2, 3, 4, 6, 8, 16);
for my $q (keys %mergedQ) { $nonstd6 += $mergedQ{$q} unless $std6{$q}; $nonstdWritten += $mergedQ{$q} unless exists $written{$q} }
printf "merged value: not in {2,3,4,6,8,16} quarters (the file's flag): %d (%.2f%%); not a duration the corpus writes (notes.csv, >=10 occurrences: %s): %d (%.2f%%)\n", $nonstd6, 100*$nonstd6/$same, join(' ', sort { $a <=> $b } keys %written), $nonstdWritten, 100*$nonstdWritten/$same;
print "merged 12-quarter (dotted breve) pairs: ", $mergedQ{12} // 0, "; 24-quarter: ", $mergedQ{24} // 0, "; corpus writes 12q ", $durhist{2304} // 0, " times and 24q ", $durhist{4608} // 0, " times\n";
