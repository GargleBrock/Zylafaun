#!/usr/bin/perl
# 01_census.pl -- census of the categorical columns and basic sums in the four crossing CSVs.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %files = (
  'crossing_episodes.csv'      => [qw(PairKind PairClass EqualNamed Entry Exit ExitState Station NearLowerEntry NearUpperEntry)],
  'crossing_prevalence.csv'    => [qw(PairKind PairClass EqualNamed)],
  'crossing_pairs.csv'         => [qw(PairKind)],
  'crossing_rank_episodes.csv' => [qw(PairKind)],
);
for my $f (sort keys %files) {
  open my $fh, '<', "$dir/$f" or die "$f: $!";
  my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
  my @cols = split /,/, $hdr;
  my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
  my %tab; my $n = 0; my %filesSeen;
  while (my $l = <$fh>) {
    $l =~ s/\r?\n$//; next if $l eq '';
    my @v = split /,/, $l, -1;
    $n++;
    $filesSeen{$v[$ix{File}]}++;
    for my $c (@{$files{$f}}) { $tab{$c}{$v[$ix{$c}]}++; }
  }
  close $fh;
  print "== $f : $n data rows, ", scalar(keys %filesSeen), " distinct files\n";
  print "   columns: ", join(' ', @cols), "\n";
  for my $c (@{$files{$f}}) {
    print "   $c:\n";
    for my $k (sort { $tab{$c}{$b} <=> $tab{$c}{$a} } keys %{$tab{$c}}) { printf "      %-32s %8d\n", $k, $tab{$c}{$k}; }
  }
}
