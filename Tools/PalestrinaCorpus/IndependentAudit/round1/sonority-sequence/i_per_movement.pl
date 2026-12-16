#!/usr/bin/perl
# Audit sonority-sequence : per-mode ranges that the pooled figures do not reproduce — test the per-movement-mean reading.
#  M1  : length>=4 chains per 100 entries (plain), per mode : pooled vs mean of per-movement rates
#  M1  : C Major <> G Major chain counts under several sub-definitions (the document's "282 chains")
#  M2  : share of entries restated at all (plain), per mode : pooled vs mean of per-movement shares
#  §18.7: fifth-class share among strong-rooted transitions, per mode : pooled vs mean of per-movement shares, with SE of the mean
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub rd { my $l = shift; chomp $l; $l =~ s/\r$//; return split /,/, $l; }
my %strong = map { $_ => 1 } ('triad-or-larger', 'fifth-dyad', 'fourth-dyad');
sub meanse { my @v = @_; my $n = @v; return (0, 0, 0) unless $n; my $m = 0; $m += $_ for @v; $m /= $n; my $ss = 0; $ss += ($_ - $m)**2 for @v; my $sd = $n > 1 ? sqrt($ss/($n-1)) : 0; return ($m, $sd/sqrt($n), $n); }

# chains per file (plain), from oscillation_chains.csv
open my $C, '<', "$R/oscillation_chains.csv" or die $!; <$C>;
my (%ge4File, %cg);
while (<$C>) { my @f = rd($_); next unless $f[2] eq 'plain'; $ge4File{$f[0]}++ if $f[5] >= 4;
  my $pair = join(' <> ', sort ($f[3], $f[4]));
  if ($pair eq 'C Major Triad <> G Major Triad') { $cg{all}++; $cg{'len>=4'}++ if $f[5] >= 4; $cg{'len>=5'}++ if $f[5] >= 5; $cg{'ordered C->G'}++ if $f[3] eq 'C Major Triad'; $cg{'ordered G->C'}++ if $f[3] eq 'G Major Triad'; $cg{"len==$f[5]"}++; $cg{'files'}{$f[0]}++; } }
close $C;
$cg{files} = scalar keys %{$cg{files}};
print "C Major <> G Major plain chains: ", join(', ', map { "$_=$cg{$_}" } sort keys %cg), "\n";
open $C, '<', "$R/oscillation_chains.csv" or die $!; <$C>; my %cg2;
while (<$C>) { my @f = rd($_); next unless $f[2] eq 'short-absorbed'; my $pair = join(' <> ', sort ($f[3], $f[4])); next unless $pair eq 'C Major Triad <> G Major Triad';
  $cg2{all}++; $cg2{'len>=4'}++ if $f[5] >= 4; $cg2{'len>=5'}++ if $f[5] >= 5; $cg2{'ordered C->G'}++ if $f[3] eq 'C Major Triad'; $cg2{'ordered G->C'}++ if $f[3] eq 'G Major Triad'; }
close $C;
print "C Major <> G Major short-absorbed chains: ", join(', ', map { "$_=$cg2{$_}" } sort keys %cg2), "\n";
# other pairs' len>=4 counts (plain and short-absorbed) for the ranking claim
open $C, '<', "$R/oscillation_chains.csv" or die $!; <$C>; my %p4;
while (<$C>) { my @f = rd($_); next unless $f[5] >= 4; $p4{$f[2]}{join(' <> ', sort ($f[3], $f[4]))}++; } close $C;
for my $v (sort keys %p4) { print "top 8 pairs by chains of length>=4, $v:\n"; my @p = sort { $p4{$v}{$b} <=> $p4{$v}{$a} } keys %{$p4{$v}}; printf "   %4d  %s\n", $p4{$v}{$_}, $_ for @p[0..7]; }

# skeleton per file
open my $E, '<', "$R/skeleton_entries.csv" or die $!; <$E>;
my (%nFile, %reFile, %modeOf, %sbFile, %fiFile, $prevFile, $prev);
while (<$E>) { my @f = rd($_); $nFile{$f[0]}++; $reFile{$f[0]}++ if $f[7] >= 2; $modeOf{$f[0]} = $f[1];
  if (defined $prevFile && $f[0] eq $prevFile && $f[8] ne 'True' && $strong{$f[4]} && $strong{$prev->[4]}) { $sbFile{$f[0]}++; my $d = ($f[3] - $prev->[3]) % 12; $fiFile{$f[0]}++ if $d == 5 || $d == 7; }
  $prevFile = $f[0]; $prev = [@f]; }
close $E;
my (%m1, %m2, %m7, %m1p, %m2p, %m7p);
for my $f (keys %nFile) { my $m = $modeOf{$f};
  push @{$m1{$m}}, 100*($ge4File{$f}||0)/$nFile{$f}; $m1p{$m}{c} += $ge4File{$f}||0; $m1p{$m}{n} += $nFile{$f};
  push @{$m2{$m}}, 100*($reFile{$f}||0)/$nFile{$f}; $m2p{$m}{c} += $reFile{$f}||0; $m2p{$m}{n} += $nFile{$f};
  if ($sbFile{$f}) { push @{$m7{$m}}, 100*($fiFile{$f}||0)/$sbFile{$f}; $m7p{$m}{c} += $fiFile{$f}||0; $m7p{$m}{n} += $sbFile{$f}; } }
print "M1 length>=4 chains per 100 entries (plain) per mode: pooled | mean of per-movement rates (SE, movements)\n";
for my $m (sort keys %m1) { my ($mean, $se, $n) = meanse(@{$m1{$m}}); printf "  %-12s %.2f | %.2f (%.2f, %d)\n", $m, 100*$m1p{$m}{c}/$m1p{$m}{n}, $mean, $se, $n; }
print "M2 share restated at all (plain) per mode: pooled | mean of per-movement shares (SE)\n";
for my $m (sort keys %m2) { my ($mean, $se, $n) = meanse(@{$m2{$m}}); printf "  %-12s %.2f%% | %.2f%% (%.2f)\n", $m, 100*$m2p{$m}{c}/$m2p{$m}{n}, $mean, $se; }
print "18.7 fifth-class share among strong-rooted transitions per mode: pooled | mean of per-movement shares (SE, movements)\n";
for my $m (sort keys %m7) { my ($mean, $se, $n) = meanse(@{$m7{$m}}); printf "  %-12s %.2f%% | %.2f%% (%.2f, %d)\n", $m, 100*$m7p{$m}{c}/$m7p{$m}{n}, $mean, $se, $n; }
