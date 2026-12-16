#!/usr/bin/perl
# Audit sonority-sequence / §18.2 : the class census, recomputed from skeleton_entries.csv
# and compared with sonority_class_census.csv.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";

open my $E, '<', "$R/skeleton_entries.csv" or die $!;
my $h = <$E>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%ticks, %count, %basis, $tot, $totEnt, %qmark, %unnamed, %kticks, %kcount);
while (<$E>) {
  chomp; s/\r$//; my @f = split /,/;
  $ticks{$f[2]} += $f[6]; $count{$f[2]}++; $basis{$f[2]}{$f[4]}++; $tot += $f[6]; $totEnt++;
  $kticks{"$f[2]|$f[4]"} += $f[6]; $kcount{"$f[2]|$f[4]"}++;
  $qmark{$f[2]}{n}++, $qmark{$f[2]}{t} += $f[6] if $f[2] =~ /\?/;
  $unnamed{$f[2]}{n}++, $unnamed{$f[2]}{t} += $f[6] if $f[2] =~ /unnamed|Annonamous/;
}
close $E;
printf "skeleton sounding time = %d ticks (%.1f breves) over %d entries, %d class names, %d class|basis keys\n", $tot, $tot/1536, $totEnt, scalar keys %ticks, scalar keys %kticks;
my ($qn, $qt) = (0, 0); $qn += $qmark{$_}{n}, $qt += $qmark{$_}{t} for keys %qmark;
printf "classes whose name contains '?': %d classes, %d entries, %d ticks (%.3f%% of time)\n", scalar(keys %qmark), $qn, $qt, 100*$qt/$tot;
printf "  %-30s entries %d\n", $_, $qmark{$_}{n} for sort keys %qmark;
my ($un, $ut) = (0, 0); $un += $unnamed{$_}{n}, $ut += $unnamed{$_}{t} for keys %unnamed;
printf "classes named 'unnamed {...}' or 'Annonamous': %d classes, %d entries, %d ticks (%.3f%% of time)\n", scalar(keys %unnamed), $un, $ut, 100*$ut/$tot;
printf "  %-40s entries %d\n", $_, $unnamed{$_}{n} for (sort { $unnamed{$b}{n} <=> $unnamed{$a}{n} } keys %unnamed)[0..9];
my @multi = grep { keys %{$basis{$_}} > 1 } keys %basis;
print "class names carrying more than one RootBasis tag: ", scalar(@multi), " : ", join('; ', map { "$_ => " . join('/', map { "$_ ($basis{$multi[0]}{$_} entries)" } keys %{$basis{$_}}) } @multi), "\n";

# compare with the file (keyed by Class|RootBasis)
open my $C, '<', "$R/sonority_class_census.csv" or die $!;
$h = <$C>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%fticks, %fcount, $frows);
while (<$C>) { chomp; s/\r$//; my @f = split /,/; $frows++; $fticks{"$f[0]|$f[1]"} = $f[2]; $fcount{"$f[0]|$f[1]"} = $f[3]; }
close $C;
my $bad = 0;
for my $c (keys %kticks) {
  if (!exists $fticks{$c}) { print "  class|basis missing from file: $c\n"; $bad++; next; }
  if ($fticks{$c} != $kticks{$c} || $fcount{$c} != $kcount{$c}) { printf "  MISMATCH %s: mine %d/%d file %d/%d\n", $c, $kticks{$c}, $kcount{$c}, $fticks{$c}, $fcount{$c}; $bad++; }
}
for my $c (keys %fticks) { if (!exists $kticks{$c}) { print "  class|basis in file but not in entries: $c\n"; $bad++; } }
printf "file rows = %d ; mismatching rows = %d\n", $frows, $bad;

# ranking by time
my @rank = sort { $ticks{$b} <=> $ticks{$a} } keys %ticks;
print "top 15 classes by skeleton sounding time:\n";
for my $i (0..14) { my $c = $rank[$i]; printf "  %2d. %-28s %10d ticks  %6.2f%%  entries %6d  %s\n", $i+1, $c, $ticks{$c}, 100*$ticks{$c}/$tot, $count{$c}, (keys %{$basis{$c}})[0]; }
my @eight = ('C Major Triad','G Major Triad','D Minor Triad','F Major Triad','A Minor Triad','G Minor Triad','D Major Triad','Bb Major Triad');
my $sum8 = 0; for my $c (@eight) { my $t = $ticks{$c} // $ticks{'B♭ Major Triad'} // 0; $sum8 += $t; printf "  %-16s %6.2f%%\n", $c, 100*$t/$tot; }
printf "eight named triads jointly = %.2f%% of skeleton time\n", 100*$sum8/$tot;
my @triadsTop9 = grep { /Major Triad|Minor Triad/ } @rank[0..8];
printf "triads among the top nine = %d ; first non-triad class in ranking = %s (rank %d)\n", scalar(@triadsTop9),
  (grep { $rank[$_] !~ /Triad/ } 0..$#rank)[0] >= 0 ? $rank[(grep { $rank[$_] !~ /Triad/ } 0..$#rank)[0]] : '-', (grep { $rank[$_] !~ /Triad/ } 0..$#rank)[0] + 1;
# triad share overall and by basis
my (%byBasis); for my $c (keys %ticks) { my ($b) = keys %{$basis{$c}}; $byBasis{$b} += $ticks{$c}; }
printf "  time by root basis: %-24s %6.2f%%\n", $_, 100*$byBasis{$_}/$tot for sort { $byBasis{$b} <=> $byBasis{$a} } keys %byBasis;
# spelling of B-flat in the data
print "classes with 'B' flat spelling: ", join(' | ', grep { /^B[b♭]/ } keys %ticks), "\n";
