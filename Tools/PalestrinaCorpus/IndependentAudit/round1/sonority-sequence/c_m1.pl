#!/usr/bin/perl
# Audit sonority-sequence / §18.3 : M1 period-2 oscillation.
#  - oscillation_chains.csv aggregates (both variants)
#  - plain chains recomputed from skeleton_entries.csv ; short-absorbed chains from absorbed_entries.csv (script a)
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-sequence";

# ---- the file ----
open my $C, '<', "$R/oscillation_chains.csv" or die $!;
my $h = <$C>; $h =~ s/^\x{EF}\x{BB}\x{BF}//;
my (%n, %len, %pairU, %pairO, %modeGe4, %repcheck, @long, %key);
while (<$C>) {
  chomp; s/\r$//; my @f = split /,/;   # File,Mode,Variant,ClassA,ClassB,Length,Repetitions,StartTick
  my $v = $f[2]; $n{$v}++; $len{$v}{$f[5]}++;
  my $u = join(' <> ', sort ($f[3], $f[4])); $pairU{$v}{$u}++; $pairO{$v}{"$f[3] -> $f[4]"}++;
  $modeGe4{$v}{$f[1]}++ if $f[5] >= 4;
  $repcheck{$v}{ $f[6] == int($f[5]/2) ? 'floor(L/2)' : ($f[6] == int(($f[5]-1)/2) ? 'floor((L-1)/2)' : 'other') }++;
  push @long, "$v $f[0] L=$f[5] R=$f[6] $f[3] <> $f[4] @ $f[7]" if $f[5] >= 11;
  $key{$v}{"$f[0]|$f[7]|$f[5]"}++;
}
close $C;
for my $v ('plain', 'short-absorbed') {
  print "VARIANT $v : chains = $n{$v}\n";
  my ($ge4, $ge6, $max) = (0, 0, 0);
  for my $L (sort { $a <=> $b } keys %{$len{$v}}) { printf "  length %2d : %6d  (%.1f%%)\n", $L, $len{$v}{$L}, 100*$len{$v}{$L}/$n{$v}; $ge4 += $len{$v}{$L} if $L >= 4; $ge6 += $len{$v}{$L} if $L >= 6; $max = $L if $L > $max; }
  printf "  length>=4 = %d ; length>=6 = %d ; max = %d (count %d) ; length 3 share = %.1f%%\n", $ge4, $ge6, $max, $len{$v}{$max}, 100*($len{$v}{3}||0)/$n{$v};
  print "  Repetitions relation: ", join(', ', map { "$_=$repcheck{$v}{$_}" } keys %{$repcheck{$v}}), "\n";
  print "  top 12 unordered pairs:\n";
  my @p = sort { $pairU{$v}{$b} <=> $pairU{$v}{$a} } keys %{$pairU{$v}};
  printf "    %5d  %s\n", $pairU{$v}{$_}, $_ for @p[0..11];
  print "  top 6 ordered pairs:\n";
  my @o = sort { $pairO{$v}{$b} <=> $pairO{$v}{$a} } keys %{$pairO{$v}};
  printf "    %5d  %s\n", $pairO{$v}{$_}, $_ for @o[0..5];
}
print "chains of length >= 11:\n  ", join("\n  ", @long), "\n";

# ---- entries per mode (plain) and (short-absorbed) for the per-100-entries rate ----
sub load { my ($path) = @_; open my $F, '<', $path or die "$path: $!"; my $hh = <$F>; $hh =~ s/^\x{EF}\x{BB}\x{BF}//; my @e; while (<$F>) { chomp; s/\r$//; push @e, [split /,/]; } close $F; return \@e; }
my $plain = load("$R/skeleton_entries.csv");
my $absorbed = load("$OUT/absorbed_entries.csv");
for my $pair (['plain', $plain], ['short-absorbed', $absorbed]) {
  my ($v, $e) = @$pair; my %em; $em{$_->[1]}++ for @$e;
  print "VARIANT $v : length>=4 chains per 100 entries by mode\n";
  for my $m (sort keys %em) { printf "  %-12s entries %6d  chains>=4 %5d  rate %.2f per 100\n", $m, $em{$m}, $modeGe4{$v}{$m}||0, 100*($modeGe4{$v}{$m}||0)/$em{$m}; }
}

# ---- recompute chains ----
sub chains {
  my ($e, $v) = @_;
  my (%hist, %pairs, $tot, %mykey, $miss);
  # runs split by file and pause
  my @runs; { my @cur; my $pf = '';
    for my $x (@$e) { if ($x->[0] ne $pf || $x->[8] eq 'True') { push @runs, [@cur] if @cur; @cur = (); } push @cur, $x; $pf = $x->[0]; }
    push @runs, [@cur] if @cur; }
  for my $run (@runs) {
    my $i = 0; my $N = @$run;
    while ($i < $N - 2) {
      my $j = $i + 1;
      while ($j + 1 < $N && $run->[$j+1][2] eq $run->[$j-1][2]) { $j++; }
      my $L = $j - $i + 1;
      if ($L >= 3) { $tot++; $hist{$L}++; $pairs{join(' <> ', sort ($run->[$i][2], $run->[$i+1][2]))}++; $mykey{"$run->[$i][0]|$run->[$i][5]|$L"}++; $i = $j; }
      else { $i++; }
    }
  }
  print "RECOMPUTED $v chains = $tot\n";
  printf "  length %2d : %6d (file %6d)\n", $_, $hist{$_}, $len{$v}{$_}||0 for sort { $a <=> $b } keys %hist;
  my $onlyMine = grep { !$key{$v}{$_} } keys %mykey; my $onlyFile = grep { !$mykey{$_} } keys %{$key{$v}};
  printf "  chain keys (file|start|length): only mine = %d ; only file = %d\n", $onlyMine, $onlyFile;
  my @p = sort { $pairs{$b} <=> $pairs{$a} } keys %pairs;
  printf "    %5d  %s\n", $pairs{$_}, $_ for @p[0..5];
}
chains($plain, 'plain');
chains($absorbed, 'short-absorbed');
