#!/usr/bin/perl
# agg_csvs.pl -- fold the pre-aggregated melodic-value CSVs into the tables the document prints
# (check 1 of the brief: is the file quoted correctly?). No analyzer code is read.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub rows { my ($name) = @_; open my $fh, '<', "$dir/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @c = split /,/, $h;
  my @out; while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; next unless length $l; my @f = split /,/, $l, -1; my %r; @r{@c} = @f; push @out, \%r; }
  close $fh; return @out; }
my @classes = ('fusa','semiminim','minim','semibreve','breve+');
sub pct { my ($a,$b) = @_; return $b ? sprintf("%.1f", 100*$a/$b) : 'n/a'; }

# ---------- interval_by_value.csv ----------
print "=== interval_by_value.csv ===\n";
my @iv = rows('interval_by_value.csv');
my %fam; $fam{$_->{IntervalFamily}} += $_->{Count} for @iv; print "families: ", join(" | ", map { "$_=$fam{$_}" } sort keys %fam), "\n";
my %cond; $cond{$_->{Conditioning}}++ for @iv; print "conditionings: ", join(", ", sort keys %cond), "\n";
my %stn; $stn{$_->{Station}}++ for @iv; print "stations: ", join(", ", sort keys %stn), "\n";
sub famgroup { my $f = shift; return 'repeat' if $f eq 'repeat'; return 'step' if $f =~ /^step/; return '3rd' if $f =~ /^3rd/; return '4th' if $f =~ /^4th/;
  return '5th' if $f =~ /^5th/; return '8ve' if $f =~ /^8ve/ || $f =~ /octave/i; return 'other'; }
for my $cd ('shorter','first') {
  print "-- conditioning=$cd (pooled over positions and stations) --\n";
  my (%n, %g);
  for my $r (@iv) { next unless $r->{Conditioning} eq $cd; $n{$r->{ValueClass}} += $r->{Count}; $g{$r->{ValueClass}}{famgroup($r->{IntervalFamily})} += $r->{Count}; }
  my $tot = 0; $tot += $n{$_} for keys %n;
  printf "%-10s %8s %6s %6s %6s %6s %6s %6s %6s  leap%%\n", 'class','n','repeat','step','3rd','4th','5th','8ve','other';
  for my $c (@classes) { my $N = $n{$c} || 0; my $leap = ($g{$c}{'4th'}||0)+($g{$c}{'5th'}||0)+($g{$c}{'8ve'}||0)+($g{$c}{'other'}||0);
    printf "%-10s %8d %6s %6s %6s %6s %6s %6s %6s  %s\n", $c, $N, (map { pct($g{$c}{$_}||0,$N) } 'repeat','step','3rd','4th','5th','8ve','other'), pct($leap,$N); }
  print "total intervals = $tot\n";
  # unlisted classes?
  for my $c (keys %n) { print "  (class not in table: $c = $n{$c})\n" unless grep { $_ eq $c } @classes; }
}
# per position, shorter conditioning: fusa step share, semiminim leap share
print "-- shorter conditioning, by position --\n";
{ my (%n,%step,%leap);
  for my $r (@iv) { next unless $r->{Conditioning} eq 'shorter'; my $k = "$r->{ValueClass}\t$r->{Position}"; $n{$k} += $r->{Count};
    my $g = famgroup($r->{IntervalFamily}); $step{$k} += $r->{Count} if $g eq 'step'; $leap{$k} += $r->{Count} if $g =~ /^(4th|5th|8ve|other)$/; }
  for my $c ('fusa','semiminim') { for my $p ('outer-top','internal','outer-bottom') { my $k = "$c\t$p"; printf "  %-10s %-13s n=%7d step=%s%% leap=%s%%\n", $c, $p, $n{$k}||0, pct($step{$k}||0,$n{$k}), pct($leap{$k}||0,$n{$k}); } } }
# direction of fusa-class non-repeat intervals (shorter conditioning): share moving up
{ my ($up,$all) = (0,0);
  for my $r (@iv) { next unless $r->{Conditioning} eq 'shorter' && $r->{ValueClass} eq 'fusa'; next if $r->{IntervalFamily} eq 'repeat'; $all += $r->{Count}; $up += $r->{Count} if $r->{IntervalFamily} =~ /up/; }
  print "fusa-class non-repeat intervals: $all, up = $up (", pct($up,$all), "%)\n"; }

# ---------- value_span_divisions.csv ----------
print "\n=== value_span_divisions.csv ===\n";
my @sp = rows('value_span_divisions.csv');
for my $sv ('minim','semibreve') {
  my (%pat, $tot, %bySt, %stTot);
  for my $r (@sp) { next unless $r->{SpanValue} eq $sv; $pat{$r->{Pattern}} += $r->{Count}; $tot += $r->{Count}; $bySt{$r->{Station}}{$r->{Pattern}} += $r->{Count}; $stTot{$r->{Station}} += $r->{Count}; }
  print "-- $sv spans: n = $tot, distinct patterns = ", scalar(keys %pat), " --\n";
  my @ord = sort { $pat{$b} <=> $pat{$a} } keys %pat;
  for my $p (@ord) { printf "  %-22s %8d  %s%%\n", $p, $pat{$p}, pct($pat{$p},$tot); }
  # attack counts
  my %byAttacks; for my $p (keys %pat) { my $a = () = $p =~ /A/g; $byAttacks{$a} += $pat{$p}; }
  print "  attacks-in-span: ", join(", ", map { "$_ attacks=$byAttacks{$_} (".pct($byAttacks{$_},$tot)."%)" } sort { $a <=> $b } keys %byAttacks), "\n";
  print "  by station totals: ", join(", ", map { "$_=$stTot{$_}" } sort keys %stTot), "\n";
  for my $st (sort keys %bySt) { my @top = (sort { $bySt{$st}{$b} <=> $bySt{$st}{$a} } keys %{$bySt{$st}})[0..3];
    print "   $st: ", join(", ", map { "$_=".pct($bySt{$st}{$_},$stTot{$st})."%" } @top), "\n"; }
  if ($sv eq 'minim') { my @named = ('A2','H2','R2','A1A1','H1A1','H1A0.5A0.5'); my $other = 0; my $oc = 0; for my $p (keys %pat) { next if grep { $_ eq $p } @named; $other += $pat{$p}; $oc++; }
    print "  'all other' = $other (", pct($other,$tot), "%) over $oc patterns\n";
    for my $st ('suspension','body','arrival') { printf "  %s: A1A1 %s%%  H2 %s%%\n", $st, pct($bySt{$st}{'A1A1'}||0,$stTot{$st}), pct($bySt{$st}{'H2'}||0,$stTot{$st}); } }
  else { my $three = 0; $three += $pat{$_}||0 for ('H1A1A2','A1A1A2','H2A1A1','A2A1A1'); print "  named three-attack patterns together = $three (", pct($three,$tot), "%)\n";
    for my $st ('suspension','arrival') { printf "  %s: A4 %s%%  H2A2 %s%%\n", $st, pct($bySt{$st}{'A4'}||0,$stTot{$st}), pct($bySt{$st}{'H2A2'}||0,$stTot{$st}); } }
}

# ---------- successive_leaps_by_value.csv ----------
print "\n=== successive_leaps_by_value.csv ===\n";
my @sl = rows('successive_leaps_by_value.csv'); my (%slc, $slt, %outl);
for my $r (@sl) { $slc{$r->{ValueClass}} += $r->{Count}; $slt += $r->{Count}; $outl{$r->{ValueClass}}{"$r->{IntervalA},$r->{IntervalB}"} = $r->{Count}; }
print "per class: ", join(", ", map { "$_=".($slc{$_}||0) } @classes), "; total=$slt\n";
for my $c (@classes) { next unless $outl{$c}; my @o = sort { $outl{$c}{$b} <=> $outl{$c}{$a} } keys %{$outl{$c}}; print "  $c top outlines: ", join("  ", map { "$_ x$outl{$c}{$_}" } @o[0..($#o<3?$#o:3)]), "\n"; }

# ---------- value_run_lengths.csv ----------
print "\n=== value_run_lengths.csv ===\n";
my @rl = rows('value_run_lengths.csv'); my (%runs, %notes, %byPos, %byLen);
for my $r (@rl) { $runs{$r->{Ceiling}} += $r->{Runs}; $notes{$r->{Ceiling}} += $r->{Runs}*$r->{RunLength}; $byPos{$r->{Ceiling}}{$r->{Position}} += $r->{Runs}; $byLen{$r->{Ceiling}}{$r->{RunLength}} += $r->{Runs}; }
for my $c ('fusa','semiminim') { print "$c: runs=$runs{$c} notes-in-runs=$notes{$c} by position: ", join(", ", map { "$_=$byPos{$c}{$_}" } sort keys %{$byPos{$c}}), "\n";
  print "  by length: ", join(", ", map { "$_=$byLen{$c}{$_}" } sort { $a <=> $b } keys %{$byLen{$c}}), "\n"; }
my $fn = $notes{fusa}; printf "fusa shares of fusas: alone %s%%, pair %s%%, 3+ %s%%\n", pct($byLen{fusa}{1}||0,$fn), pct(2*($byLen{fusa}{2}||0),$fn), pct($fn-($byLen{fusa}{1}||0)-2*($byLen{fusa}{2}||0),$fn);
printf "semiminim: len1 share %s%%; len6 vs len5 = %d vs %d; len8 vs len7 = %d vs %d\n", pct($byLen{semiminim}{1},$runs{semiminim}), $byLen{semiminim}{6}, $byLen{semiminim}{5}, $byLen{semiminim}{8}, $byLen{semiminim}{7};
for my $r (@rl) { }
for my $p ('outer-top','internal','outer-bottom') { my ($l3,$l4) = (0,0); for my $r (@rl) { next unless $r->{Ceiling} eq 'semiminim' && $r->{Position} eq $p; $l3 = $r->{Runs} if $r->{RunLength} == 3; $l4 = $r->{Runs} if $r->{RunLength} == 4; } print "  semiminim $p: len3=$l3 len4=$l4\n"; }
