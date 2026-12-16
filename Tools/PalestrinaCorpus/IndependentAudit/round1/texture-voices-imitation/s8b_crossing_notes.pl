#!/usr/bin/perl
# §8.1 crossing re-derived from notes.csv. Pair kind: equal-named = same part name (lower-cased, digits/spaces stripped);
# else adjacent = consecutive in the movement's sorted rank list; else non-adjacent. Inverted = written-upper (lower Rank) sounds strictly below.
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub p { sprintf('%.2f%%', 100*shift) }
sub norm { my $n = lc shift; $n =~ s/[\d\s]//g; return $n; }
my (%both, %inv, %uni, %ep, %eplen, %epdep, %nb, %ni, %ne, %topbass);
my ($curf, %v, %name);
sub flush { my $f = shift; return unless $f; my @ranks = sort { $a <=> $b } keys %v; @{$v{$_}} = sort { $a->[0] <=> $b->[0] } @{$v{$_}} for @ranks;
  for my $i (0..$#ranks) { for my $j ($i+1..$#ranks) { my ($r1,$r2) = ($ranks[$i], $ranks[$j]); my ($n1,$n2) = ($name{$r1}, $name{$r2});
    my $kind = norm($n1) eq norm($n2) ? 'equal-named' : ($j == $i+1 ? 'adjacent' : 'non-adjacent');
    my ($A,$B) = ($v{$r1}, $v{$r2}); my ($a,$b) = (0,0); my ($bs,$it,$ut,$e) = (0,0,0,0); my $lastInvEnd = -1; my ($curDepth, $curStart);
    while ($a < @$A && $b < @$B) { my $s = $A->[$a][0] > $B->[$b][0] ? $A->[$a][0] : $B->[$b][0]; my $en = $A->[$a][1] < $B->[$b][1] ? $A->[$a][1] : $B->[$b][1];
      if ($en > $s) { $bs += $en-$s; my ($p1,$p2) = ($A->[$a][2], $B->[$b][2]);
        if ($p1 < $p2) { $it += $en-$s; if ($s != $lastInvEnd) { if (defined $curStart) { push @{$eplen{$kind}}, ($lastInvEnd-$curStart)/192; push @{$epdep{$kind}}, $curDepth; } $e++; $curStart = $s; $curDepth = $p2-$p1; } else { $curDepth = $p2-$p1 if $p2-$p1 > $curDepth; } $lastInvEnd = $en; }
        elsif ($p1 == $p2) { $ut += $en-$s; } }
      if ($A->[$a][1] < $B->[$b][1]) { $a++ } else { $b++ } }
    if (defined $curStart) { push @{$eplen{$kind}}, ($lastInvEnd-$curStart)/192; push @{$epdep{$kind}}, $curDepth; }
    $both{$kind} += $bs; $inv{$kind} += $it; $uni{$kind} += $ut; $ep{$kind} += $e;
    my $key = "$kind: ".norm($n1)." over ".norm($n2); $nb{$key} += $bs; $ni{$key} += $it; $ne{$key} += $e; } }
  %v = (); %name = (); }
open my $N, '<', "$res/notes.csv" or die; my $h = <$N>; my $nn = 0;
while (<$N>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$voice,$rank,$on,$du,$pitch) = @c[0,1,2,4,5,6]; $nn++;
  if (defined $curf && $f ne $curf) { flush($curf) } $curf = $f; push @{$v{$rank}}, [$on, $on+$du, $pitch]; $name{$rank} = $voice; }
flush($curf); close $N; print "notes read: $nn\n";
# notes are in time order per voice? sort to be safe was not done: verify ordering assumption below
for my $k (sort keys %both) { printf "%-12s inverted %s  unison %s  episodes %d  median episode length %s q  median max depth %s semis\n", $k, p($inv{$k}/$both{$k}), p($uni{$k}/$both{$k}), $ep{$k}, median(@{$eplen{$k}||[]}), median(@{$epdep{$k}||[]}); }
print "\nnamed pairs:\n"; for my $key (sort { $nb{$b} <=> $nb{$a} } keys %nb) { next unless $nb{$key} > 2_000_000 || $key =~ /cant over bass|barit/; printf "  %-40s inverted %s  (shared %d, episodes %d)\n", $key, p($ni{$key}/$nb{$key}), $nb{$key}, $ne{$key}; }
