#!/usr/bin/perl
# Audit sonority-sequence / §18.7 : root motion tagged by root basis.
#  - aggregates from root_motion_transitions.csv
#  - transitions recomputed from skeleton_entries.csv (adjacent entries, same file, not across a pause)
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub rd { my $l = shift; chomp $l; $l =~ s/\r$//; return split /,/, $l; }
my %strong = map { $_ => 1 } ('triad-or-larger', 'fifth-dyad', 'fourth-dyad');
my @motions = ('same-root', 'down-5th (up-4th)', 'up-5th (down-4th)', 'up-2nd', 'down-2nd', 'down-3rd', 'up-3rd', 'tritone', 'no-root');

sub summarize { my ($name, $cells) = @_;  # cells: {"Mode,TagA,TagB,Motion" => count}
  my ($tot, $sb, $tt, $t36, $t36r, %mSb, %mAll, %mAllRooted, %modeSb, %modeFifth) = (0, 0, 0, 0, 0);
  for my $k (keys %$cells) { my ($mode, $a, $b, $m) = split /,/, $k; my $c = $cells->{$k}; $tot += $c;
    $mAll{$m} += $c; $mAllRooted{$m} += $c unless $m eq 'no-root';
    if ($strong{$a} && $strong{$b}) { $sb += $c; $mSb{$m} += $c; $modeSb{$mode} += $c; $modeFifth{$mode} += $c if $m =~ /5th/; }
    $tt += $c if $a eq 'triad-or-larger' && $b eq 'triad-or-larger';
    $t36 += $c if $a eq 'triad-or-larger' && $b eq 'third-or-sixth-dyad'; $t36r += $c if $a eq 'third-or-sixth-dyad' && $b eq 'triad-or-larger'; }
  print "$name : transitions = $tot\n";
  printf "  strong-rooted both ends = %d (%.2f%%) ; triad<->triad = %d (%.2f%%) ; triad->3rd/6th dyad = %d (%.2f%%) ; 3rd/6th dyad->triad = %d (%.2f%%)\n", $sb, 100*$sb/$tot, $tt, 100*$tt/$tot, $t36, 100*$t36/$tot, $t36r, 100*$t36r/$tot;
  print "  strong-rooted motion distribution:\n";
  printf "    %-18s %6d  %.2f%%\n", $_, $mSb{$_}||0, 100*($mSb{$_}||0)/$sb for @motions;
  printf "    fifth-class = %.2f%% ; 2nd-class = %.2f%% ; 3rd-class = %.2f%%\n", 100*(($mSb{'down-5th (up-4th)'}||0)+($mSb{'up-5th (down-4th)'}||0))/$sb, 100*(($mSb{'up-2nd'}||0)+($mSb{'down-2nd'}||0))/$sb, 100*(($mSb{'up-3rd'}||0)+($mSb{'down-3rd'}||0))/$sb;
  print "  all-endpoint motion distribution (denominator all transitions | rooted transitions only):\n";
  my $rooted = 0; $rooted += $mAllRooted{$_}||0 for keys %mAllRooted;
  printf "    %-18s %6d  %.2f%% | %.2f%%\n", $_, $mAll{$_}||0, 100*($mAll{$_}||0)/$tot, 100*($mAll{$_}||0)/$rooted for @motions;
  print "  per mode fifth-class share among strong-rooted transitions (with binomial standard error):\n";
  for my $m (sort keys %modeSb) { my $p = ($modeFifth{$m}||0)/$modeSb{$m}; printf "    %-12s n %6d  %.2f%%  se %.2f  (95%% half-width %.2f)\n", $m, $modeSb{$m}, 100*$p, 100*sqrt($p*(1-$p)/$modeSb{$m}), 196*sqrt($p*(1-$p)/$modeSb{$m}); }
  # alternative denominators per mode
  my (%mAllN, %mAllF, %mRootN, %mRootF, %mTTN, %mTTF, %mNoSameN, %mNoSameF);
  for my $k (keys %$cells) { my ($mode, $a, $b, $m) = split /,/, $k; my $c = $cells->{$k}; my $isF = $m =~ /5th/ ? 1 : 0;
    $mAllN{$mode} += $c; $mAllF{$mode} += $c if $isF;
    unless ($m eq 'no-root') { $mRootN{$mode} += $c; $mRootF{$mode} += $c if $isF; }
    if ($a eq 'triad-or-larger' && $b eq 'triad-or-larger') { $mTTN{$mode} += $c; $mTTF{$mode} += $c if $isF; }
    if ($strong{$a} && $strong{$b} && $m ne 'same-root') { $mNoSameN{$mode} += $c; $mNoSameF{$mode} += $c if $isF; } }
  print "  per mode fifth-class share under other denominators: all | rooted | triad<->triad | strong excluding same-root\n";
  for my $m (sort keys %mAllN) { printf "    %-12s %.2f%% | %.2f%% | %.2f%% | %.2f%%\n", $m, 100*($mAllF{$m}||0)/$mAllN{$m}, 100*($mRootF{$m}||0)/$mRootN{$m}, 100*($mTTF{$m}||0)/$mTTN{$m}, 100*($mNoSameF{$m}||0)/$mNoSameN{$m}; }
}

# ---- the file ----
open my $T, '<', "$R/root_motion_transitions.csv" or die $!; <$T>;
my %fc; while (<$T>) { my @f = rd($_); $fc{"$f[0],$f[1],$f[2],$f[3]"} += $f[4]; } close $T;
summarize('FILE root_motion_transitions.csv', \%fc);

# ---- recompute ----
sub motion { my ($a, $b) = @_; my $d = ($b - $a) % 12;
  return 'same-root' if $d == 0; return 'up-2nd' if $d <= 2; return 'up-3rd' if $d <= 4; return 'down-5th (up-4th)' if $d == 5; return 'tritone' if $d == 6;
  return 'up-5th (down-4th)' if $d == 7; return 'down-3rd' if $d <= 9; return 'down-2nd'; }
open my $E, '<', "$R/skeleton_entries.csv" or die $!; <$E>;
my (%mc, $prevFile, $prev, %pauseSame, $pauses, $nTrans, %rootOfTritone);
while (<$E>) { my @f = rd($_);
  if (defined $prevFile && $f[0] eq $prevFile) {
    if ($f[8] eq 'True') { $pauses++; $pauseSame{same}++ if $f[2] eq $prev->[2]; }
    else { my $m = ($f[4] eq 'tritone-dyad' || $prev->[4] eq 'tritone-dyad') ? 'no-root' : motion($prev->[3], $f[3]);
      $mc{"$f[1],$prev->[4],$f[4],$m"}++; $nTrans++; } }
  $rootOfTritone{$f[3]}++ if $f[4] eq 'tritone-dyad';
  $prevFile = $f[0]; $prev = [@f]; }
close $E;
printf "pauses (not first of file) = %d ; same class on both sides of a pause = %d ; transitions = %d\n", $pauses, $pauseSame{same}||0, $nTrans;
my ($cellDiff, $absDiff) = (0, 0);
for my $k (sort keys %{{ %mc, %fc }}) { my $d = ($mc{$k}||0) - ($fc{$k}||0); if ($d) { $cellDiff++; $absDiff += abs $d; printf "  cell %-70s mine %6d file %6d\n", $k, $mc{$k}||0, $fc{$k}||0 if $cellDiff <= 15; } }
print "cells differing from file = $cellDiff ; sum |diff| = $absDiff\n";
summarize('RECOMPUTED from skeleton_entries.csv', \%mc);
