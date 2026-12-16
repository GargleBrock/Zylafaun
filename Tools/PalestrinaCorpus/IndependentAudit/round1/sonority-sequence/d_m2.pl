#!/usr/bin/perl
# Audit sonority-sequence / §18.4 : M2 period-1 restatement (statement histogram), from
# skeleton_entries.csv (plain) and absorbed_entries.csv (short-absorbed, script a), against statement_histogram.csv.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-sequence";

my %fileHist; open my $SH, '<', "$R/statement_histogram.csv" or die $!; <$SH>;
while (<$SH>) { chomp; s/\r$//; my @f = split /,/; $fileHist{$f[0]}{$f[1]} = $f[2]; } close $SH;

for my $pair (['plain', "$R/skeleton_entries.csv"], ['short-absorbed', "$OUT/absorbed_entries.csv"]) {
  my ($v, $path) = @$pair;
  open my $F, '<', $path or die $!; my $h = <$F>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
  my (%hist, %modeTot, %modeRe, $tot, $zero);
  while (<$F>) { chomp; s/\r$//; my @f = split /,/; $hist{$f[7]}++; $tot++; $modeTot{$f[1]}++; $modeRe{$f[1]}++ if $f[7] >= 2; $zero++ if $f[7] == 0; }
  close $F;
  print "VARIANT $v : entries = $tot ; statements==0 entries = ", $zero||0, "\n";
  my $ge5 = 0; my $diffs = 0;
  for my $s (sort { $a <=> $b } keys %{{ %hist, %{$fileHist{$v}} }}) {
    printf "  %2d statements : %6d  (%.2f%%)   file %6d\n", $s, $hist{$s}||0, 100*($hist{$s}||0)/$tot, $fileHist{$v}{$s}||0;
    $ge5 += $hist{$s}||0 if $s >= 5; $diffs++ if ($hist{$s}||0) != ($fileHist{$v}{$s}||0);
  }
  printf "  once %.2f%% ; twice %.2f%% ; three %.2f%% ; four %.2f%% ; >=5 %d (%.2f%%) ; restated at all %.2f%% ; rows differing from file = %d\n",
    100*($hist{1}||0)/$tot, 100*($hist{2}||0)/$tot, 100*($hist{3}||0)/$tot, 100*($hist{4}||0)/$tot, $ge5, 100*$ge5/$tot, 100*($tot-($hist{1}||0)-($hist{0}||0))/$tot, $diffs;
  printf "  >=4 statements = %d (%.3f%% = one in %.0f)\n", $ge5+($hist{4}||0), 100*($ge5+($hist{4}||0))/$tot, $tot/($ge5+($hist{4}||0));
  print "  per mode share restated at all (statements >= 2):\n";
  printf "    %-12s %6d / %6d = %.2f%%\n", $_, $modeRe{$_}||0, $modeTot{$_}, 100*($modeRe{$_}||0)/$modeTot{$_} for sort keys %modeTot;
}
