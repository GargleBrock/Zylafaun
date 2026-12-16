#!/usr/bin/perl
# 04_rank_csv_check.pl -- does section 8.1 quote crossing_pairs.csv / crossing_rank_episodes.csv correctly?
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub openCsv { my ($name) = @_; open my $fh, '<', "$res/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
sub pct { my ($a, $b) = @_; return $b ? sprintf('%.2f%%', 100*$a/$b) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n;
  return $n % 2 ? $s[($n-1)/2] : sprintf('%s (middle values %s, %s)', ($s[$n/2-1]+$s[$n/2])/2, $s[$n/2-1], $s[$n/2]); }
sub norm { my $s = lc shift; $s =~ s/\s+//g; $s =~ s/[\.\-_]//g; $s =~ s/(?:\d+|iii|ii|iv|i|v)$//; return $s; }

my ($fh, $ix) = openCsv('crossing_pairs.csv');
my (%agg, %pair, %rawNames, $rows);
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $rows++;
  my ($file,$u,$lo,$kind,$both,$inv,$ipct,$un,$ep) = @v[$ix->{File},$ix->{UpperVoice},$ix->{LowerVoice},$ix->{PairKind},$ix->{BothSoundingTicks},$ix->{InvertedTicks},$ix->{InvertedPct},$ix->{UnisonTicks},$ix->{Episodes}];
  $rawNames{$u}++; $rawNames{$lo}++;
  for my $k ($kind, 'ALL') { $agg{$k}{both} += $both; $agg{$k}{inv} += $inv; $agg{$k}{un} += $un; $agg{$k}{ep} += $ep; $agg{$k}{rows}++; }
  my $pk = "$kind|" . norm($u) . '/' . norm($lo);
  $pair{$pk}{both} += $both; $pair{$pk}{inv} += $inv; $pair{$pk}{un} += $un; $pair{$pk}{ep} += $ep; $pair{$pk}{rows}++;
  $agg{$kind}{eqNameMismatch}++ if $kind eq 'equal-named' && norm($u) ne norm($lo);
  $agg{$kind}{eqNameButNotKind}++ if $kind ne 'equal-named' && norm($u) eq norm($lo);
}
close $fh;
print "=== crossing_pairs.csv: $rows rows\n";
for my $k (sort keys %agg) { my $a = $agg{$k};
  printf "%-14s rows %5d both %12d inverted %s unison %s episodes %d  [equal-named rows whose names differ under my normalization: %d; non-equal rows whose names are equal under it: %d]\n",
    $k, $a->{rows}, $a->{both}, pct($a->{inv},$a->{both}), pct($a->{un},$a->{both}), $a->{ep}, $a->{eqNameMismatch}||0, $a->{eqNameButNotKind}||0; }
print "--- raw voice names in crossing_pairs.csv (name: pair-rows mentioning it):\n";
printf "   %-20s %6d\n", $_, $rawNames{$_} for sort { $rawNames{$b} <=> $rawNames{$a} } keys %rawNames;
print "--- per normalized pair, sorted by shared time (top 40):\n";
my $i = 0;
for my $pk (sort { $pair{$b}{both} <=> $pair{$a}{both} } keys %pair) { last if $i++ >= 40; my $p = $pair{$pk};
  printf "   %-40s rows %4d both %11d inverted %s unison %s episodes %d\n", $pk, $p->{rows}, $p->{both}, pct($p->{inv},$p->{both}), pct($p->{un},$p->{both}), $p->{ep}; }
print "--- the pairs the document names:\n";
for my $pk ('equal-named|calto/calto','equal-named|tenor/tenor','equal-named|cant/cant','equal-named|bass/bass','adjacent|tenor/calto','adjacent|calto/cant','adjacent|tenor/barit','non-adjacent|cant/bass','adjacent|cant/bass','non-adjacent|tenor/calto','non-adjacent|calto/cant') {
  my $p = $pair{$pk}; if ($p) { printf "   %-30s rows %4d both %11d inverted %s (%.4f%%) unison %s episodes %d\n", $pk, $p->{rows}, $p->{both}, pct($p->{inv},$p->{both}), 100*$p->{inv}/($p->{both}||1), pct($p->{un},$p->{both}), $p->{ep}; } else { print "   $pk: no rows\n"; } }

# ---------- rank episodes ----------
($fh, $ix) = openCsv('crossing_rank_episodes.csv');
my (%ep, %dec, %oob); $rows = 0;
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $rows++;
  my ($kind,$dq,$dep,$pu,$pl) = @v[$ix->{PairKind},$ix->{DurQuarters},$ix->{MaxDepthSemis},$ix->{PosInUpperPhrase},$ix->{PosInLowerPhrase}];
  for my $k ($kind, 'ALL') { push @{$ep{$k}{dq}}, $dq; push @{$ep{$k}{dep}}, $dep; $ep{$k}{n}++;
    for my $side (['U',$pu],['L',$pl]) { my ($s,$p) = @$side;
      if ($p eq '' ) { $oob{$k}{$s}{blank}++; next; }
      if ($p < 0 || $p > 1) { $oob{$k}{$s}{outside}++; next; }
      my $d = int($p*10); $d = 9 if $d > 9; $dec{$k}{$s}[$d]++; $dec{$k}{$s . 'n'}++;
      $oob{$k}{$s}{exactly1}++ if $p == 1; } } }
close $fh;
print "\n=== crossing_rank_episodes.csv: $rows rows\n";
for my $k (sort keys %ep) { printf "%-14s n %6d (pairs file says %s) median length q %s; median depth semis %s\n", $k, $ep{$k}{n}, $agg{$k}{ep}, median(@{$ep{$k}{dq}}), median(@{$ep{$k}{dep}}); }
print "--- phrase-position deciles (decile = floor(10*pos), pos==1 counted in the last); share of the kind's episodes\n";
for my $k (sort keys %dec) { for my $s (qw(U L)) { my $n = $dec{$k}{$s.'n'};
  printf "%-14s %s n=%6d (blank %d, outside 0..1 %d, exactly 1.0 %d): %s\n", $k, $s eq 'U' ? 'upper phrase' : 'lower phrase', $n, $oob{$k}{$s}{blank}||0, $oob{$k}{$s}{outside}||0, $oob{$k}{$s}{exactly1}||0,
    join(' ', map { sprintf('%4.1f', 100*($dec{$k}{$s}[$_]||0)/$n) } 0..9); } }
