#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`. Finding 3: "dissonance struck on a strong
# minim 9,473 of 9,806 = 96.6%".
# Reconstruction: resolution onset = Tick - 96 * (sum of Ornament units);
#                 strike           = resolution onset - 192 * SuspLenQ.
# The 96-tick unit is checked against notes.csv: does the cantizans voice really
# have a note onset at the reconstructed resolution onset?
# Bar position of the strike is read against a per-movement table of bar starts
# built from notes.csv (Measure, Beat, OnTick). Three readings of "strong minim":
#   A: strike at quarter 0 or 4 of its bar (whatever the bar length);
#   B: 4/2 bars quarter 0 or 4; 3/2 bars any minim (quarter 0, 2 or 4); 2/2 bar quarter 0 or 2;
#   C: 4/2 bars quarter 0 or 4; 3/2 bars quarter 0 only.
# A fourth reading D ignores the ornament: strike = Tick - 384 - 192*SuspLenQ.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub rd { my $f = shift; open my $in, '<', "$R/$f" or die; my $h = <$in>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %c; $c{$h[$_]} = $_ for 0..$#h; return ($in, \%c) }

# 1. cadence rows (completed suspension cadences)
my ($in, $c) = rd('cadences.csv');
my @cad; my %need;   # %need{file}{voice} = 1 : which voices' onsets to collect
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  next unless $r[$c->{Evaded}] eq 'False' && $r[$c->{Susp}] ne 'None';
  my $units = 0; $units += (split /:/)[1] for split / /, $r[$c->{Ornament}];
  push @cad, { file => $r[$c->{File}], tick => $r[$c->{Tick}], meas => $r[$c->{Measure}], beat => $r[$c->{Beat}], slen => $r[$c->{SuspLenQ}], units => $units, cv => $r[$c->{CantizansVoice}], orn => $r[$c->{Ornament}] };
  $need{$r[$c->{File}]}{$r[$c->{CantizansVoice}]} = 1;
}
close $in;
printf "completed suspension cadences: %d\n", scalar @cad;

# 2. notes.csv: bar starts per (file, measure) and onset sets for the cantizans voices
my ($nin, $nc) = rd('notes.csv');
my %bars;      # $bars{file}{measure}{barstart} = count (integer-beat notes only)
my %onset;     # $onset{file}{voice}{tick} = 1
while (my $l = <$nin>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1;
  my ($file,$voice,$on,$meas,$beat) = @r[$nc->{File},$nc->{Voice},$nc->{OnTick},$nc->{Measure},$nc->{Beat}];
  if ($beat =~ /^\d+$/) { $bars{$file}{$meas}{ $on - ($beat-1)*192 }++ }
  $onset{$file}{$voice}{$on} = 1 if $need{$file} && $need{$file}{$voice};
}
close $nin;
# collapse to one bar start per measure (the commonest), sorted list per file
my %barlist;
for my $f (keys %bars) {
  my @ms = sort { $a <=> $b } keys %{$bars{$f}};
  for my $m (@ms) { my ($bs) = sort { $bars{$f}{$m}{$b} <=> $bars{$f}{$m}{$a} || $a <=> $b } keys %{$bars{$f}{$m}}; push @{$barlist{$f}}, [$m, $bs] }
  @{$barlist{$f}} = sort { $a->[1] <=> $b->[1] } @{$barlist{$f}};
}
# bar containing a tick -> (barstart, barlen)
sub bar_of {
  my ($f, $t) = @_; my $L = $barlist{$f}; my $i = 0;
  for (my $j = 0; $j < @$L; $j++) { if ($L->[$j][1] <= $t) { $i = $j } else { last } }
  my $bs = $L->[$i][1];
  my $len = $i+1 < @$L ? $L->[$i+1][1] - $bs : ($L->[$i][1] - ($i ? $L->[$i-1][1] : 1536));
  return ($bs, $len);
}

# 3. classify
my (%cnt, %bylen, %offs);
my ($verified, $unverified, $noVoice, $snapped, $snapped0) = (0,0,0,0,0);
my %unver_orn;
for my $k (@cad) {
  my $res = $k->{tick} - 96 * $k->{units};
  # verify the resolution onset exists in the cantizans voice; for triplet figures
  # (units like 5.33) snap to an onset within 2 ticks; for figures ending in 0:N
  # (the final anticipated) also try the units before the trailing 0-notes
  my $O = $onset{$k->{file}}{$k->{cv}};
  if (!$O) { $noVoice++ }
  elsif ($O->{$res}) { $verified++ }
  else {
    my $ok = 0;
    for my $d (-2..2) { if ($O->{$res + $d}) { $res += $d; $ok = 1; last } }
    if (!$ok) {
      my @parts = split / /, $k->{orn}; pop @parts while @parts && $parts[-1] =~ /^0:/;
      my $u2 = 0; $u2 += (split /:/)[1] for @parts;
      my $r2 = $k->{tick} - 96 * $u2;
      for my $d (0,-2..2) { if ($O->{$r2 + $d}) { $res = $r2 + $d; $ok = 1; $snapped0++; last } }
    }
    if ($ok) { $verified++; $snapped++ } else { $unverified++; $unver_orn{$k->{orn}}++ }
  }
  my $strike = $res - 192 * $k->{slen};
  $strike = sprintf('%.0f', $strike);
  my ($bs, $len) = bar_of($k->{file}, $strike);
  my $off = $strike - $bs;            # ticks into the bar
  my $q = $off / 192;                 # quarters into the bar
  $bylen{$len}++;
  $offs{"$len|$q"}++;
  my $onMinim = ($off % 384 == 0);
  my $A = ($off == 0 || $off == 768) ? 1 : 0;
  my $B = $len == 1536 ? $A : ($len == 1152 ? ($onMinim ? 1 : 0) : ($len == 768 ? ($onMinim ? 1 : 0) : $A));
  my $C = $len == 1536 ? $A : ($len == 1152 ? ($off == 0 ? 1 : 0) : ($len == 768 ? ($onMinim ? 1 : 0) : $A));
  $cnt{A} += $A; $cnt{B} += $B; $cnt{C} += $C;
  # reading D: ignore the ornament, assume the resolution span is one minim
  my $sD = $k->{tick} - 384 - 192 * $k->{slen};
  my ($bsD, $lenD) = bar_of($k->{file}, $sD); my $oD = $sD - $bsD;
  $cnt{D} += ($oD == 0 || $oD == 768) ? 1 : 0;
  # reading E: strike measured from the ARRIVAL's own bar (Beat column), bar length from the table
  my $arrOff = ($k->{beat} - 1) * 192; my $back = $k->{tick} - $strike;
  my $oE = (($arrOff - $back) % $len + $len) % $len;
  $cnt{E} += ($oE == 0 || $oE == 768) ? 1 : 0;
  # reading F: allow 1 tick of triplet rounding on A
  my $oF = $off; $oF = 0 if abs($oF) <= 1 || abs($oF - $len) <= 1; $oF = 768 if abs($oF - 768) <= 1;
  $cnt{F} += ($oF == 0 || $oF == 768) ? 1 : 0;
}
my $N = scalar @cad;
print "ornament-unit check against notes.csv: resolution onset found in the cantizans voice $verified (of which $snapped after snapping: $snapped0 by dropping trailing 0:N units, the rest within 2 ticks), not found $unverified, voice absent $noVoice\n";
print "  ornament figures of the unverified rows: ", join('; ', map {"$_ x$unver_orn{$_}"} sort { $unver_orn{$b} <=> $unver_orn{$a} } keys %unver_orn), "\n" if $unverified;
print "strikes by bar length: ", join(', ', map {"$_: $bylen{$_}"} sort { $a <=> $b } keys %bylen), "\n";
print "strike position (bar length | quarter into bar) :\n";
printf "  %5d  %s\n", $offs{$_}, $_ for sort { my ($la,$qa)=split /\|/,$a; my ($lb,$qb)=split /\|/,$b; $la <=> $lb || $qa <=> $qb } keys %offs;
print "\ndocument: 9,473 of 9,806 = 96.6%\n";
printf "reading %s: %d of %d = %.2f%%  %s\n", $_, $cnt{$_}, $N, 100*$cnt{$_}/$N, {A=>'quarter 0 or 4 of its bar, any metre',B=>'4/2: q0/q4; 3/2: any minim; 2/2: any minim',C=>'4/2: q0/q4; 3/2: quarter 0 only',D=>'ornament ignored (resolution span = one minim), q0/q4',E=>'bar position from the arrival row Beat, q0/q4',F=>'as A with 1 tick of triplet rounding'}->{$_} for qw(A B C D E F);
