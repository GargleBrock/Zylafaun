#!/usr/bin/perl
# §9, §9.1, §9.2 from imitation_entries.csv, subject_census.csv, subject_head_shapes.csv, phrases.csv
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub pctl { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; my $n = @s; my $nr = $s[int($p*$n + 0.999999) - 1]; my $x = $p*($n-1); my $lo = int($x); my $hi = $lo < $n-1 ? $lo+1 : $lo; my $li = $s[$lo] + ($x-$lo)*($s[$hi]-$s[$lo]); return $nr == $li ? "$nr" : "$nr (nearest-rank) / $li (interp)"; }
sub mean { my $s = 0; $s += $_ for @_; return @_ ? $s/@_ : 'NA'; }
sub p { sprintf('%.2f%%', 100*shift) }
sub maxv { (sort { $b <=> $a } @_)[0] }

# ---- phrases
my ($nph, $nph5) = (0,0); open my $PH, '<', "$res/phrases.csv" or die; my $h = <$PH>; while (<$PH>) { chomp; tr/\r//d; next unless length; my @c = split /,/; $nph++; $nph5++ if $c[6] >= 5; } close $PH;
print "phrases: $nph; with >= 5 notes: $nph5\n";

# ---- imitation entries
my (%cl, $ne); open my $I, '<', "$res/imitation_entries.csv" or die; $h = <$I>;
while (<$I>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$voice,$rank,$tick,$pitch,$name,$head,$durs,$cluster) = @c; $ne++; push @{$cl{"$f\t$cluster"}}, [$tick,$rank,$pitch,$head,$durs,$ne]; }
close $I; print "entries: $ne; (file,cluster) keys: ", scalar(keys %cl), "\n";
# tie-break sensitivity: entries at the same tick ordered by rank ascending (main run), rank descending, or file row order; order and intervals
my (%ord2, %iv2);
for my $tb ('rank asc', 'rank desc', 'file order', 'file order reversed') {
  for my $k (keys %cl) { my @e = @{$cl{$k}}; next if @e < 2;
    @e = $tb eq 'rank asc' ? sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @e : $tb eq 'rank desc' ? sort { $a->[0] <=> $b->[0] || $b->[1] <=> $a->[1] } @e : $tb eq 'file order' ? sort { $a->[0] <=> $b->[0] || $a->[5] <=> $b->[5] } @e : sort { $a->[0] <=> $b->[0] || $b->[5] <=> $a->[5] } @e;
    my ($asc,$desc) = (1,1); for my $i (1..$#e) { $desc = 0 unless $e[$i][1] > $e[$i-1][1]; $asc = 0 unless $e[$i][1] < $e[$i-1][1]; my $d = ($e[$i][2]-$e[$i-1][2]) % 12; $iv2{$tb}{ $d == 0 ? 'unison/8ve' : $d == 5 ? '4th' : $d == 7 ? '5th' : 'other' }++; }
    $ord2{$tb}{ $desc ? 'descending' : ($asc ? 'ascending' : 'mixed') }++; } }
for my $tb (sort keys %ord2) { my $tot = 0; $tot += $_ for values %{$iv2{$tb}}; printf "tie-break %-20s order: %s | intervals: %s\n", $tb, join(', ', map { "$_=$ord2{$tb}{$_}" } sort keys %{$ord2{$tb}}), join(', ', map { sprintf('%s %.2f%%', $_, 100*$iv2{$tb}{$_}/$tot) } sort keys %{$iv2{$tb}}); }
# order by nominal voice register (part name) instead of rank: cant/Treble 0, calto/Countertenor 1, tenor/Tenor 2, barit 3, bass/Bass 4; strict and loose; ties in tick by file order
my %reg = (cant=>0, treble=>0, calto=>1, countertenor=>1, tenor=>2, barit=>3, bass=>4);
my %vname; open $I, '<', "$res/imitation_entries.csv" or die; $h = <$I>; my $row = 0; while (<$I>) { chomp; tr/\r//d; next unless length; my @c = split /,/; $row++; my $n = lc $c[1]; $n =~ s/[\d\s]//g; $vname{$row} = $reg{$n}; die "name $c[1]" unless defined $vname{$row}; } close $I;
my %ord3; for my $k (keys %cl) { my @e = sort { $a->[0] <=> $b->[0] || $a->[5] <=> $b->[5] } @{$cl{$k}}; next if @e < 2;
  my %m = map { $_ => 1 } qw(ds as dl al rl rd); for my $i (1..$#e) { my ($p,$q) = ($vname{$e[$i-1][5]}, $vname{$e[$i][5]}); delete $m{ds} unless $q > $p; delete $m{as} unless $q < $p; delete $m{dl} unless $q >= $p; delete $m{al} unless $q <= $p; my ($rp,$rq) = ($e[$i-1][1], $e[$i][1]); delete $m{rl} unless $rq >= $rp; delete $m{rd} unless $rq <= $rp; }
  $ord3{'name strict'}{ $m{ds} ? 'descending' : $m{as} ? 'ascending' : 'mixed' }++; $ord3{'name loose'}{ $m{dl} && $m{al} ? 'all same' : $m{dl} ? 'descending' : $m{al} ? 'ascending' : 'mixed' }++; $ord3{'rank loose, file-order ties'}{ $m{rl} && $m{rd} ? 'all same' : $m{rl} ? 'descending' : $m{rd} ? 'ascending' : 'mixed' }++; }
for my $k (sort keys %ord3) { printf "order by %-28s %s\n", $k, join(', ', map { "$_=$ord3{$k}{$_}" } sort keys %{$ord3{$k}}); }
my ($points, $partic, @sizes, @lags, @lags1, %lagH, %ivO, %ivU, %ivO1, $pairs, %rh, %order, $diffHeads, %filesWithPoint) = (0,0);
for my $k (keys %cl) { my @e = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @{$cl{$k}}; my ($f) = split /\t/, $k; next if @e < 2; $points++; $partic += @e; push @sizes, scalar @e; $filesWithPoint{$f} = 1;
  my %heads; $heads{$_->[3]}++ for @e; $diffHeads++ if keys %heads > 1;
  my %mono = map { $_ => 1 } qw(rank-desc-strict rank-asc-strict rank-desc-loose rank-asc-loose pitch-desc-strict pitch-asc-strict pitch-desc-loose pitch-asc-loose);
  for my $i (1..$#e) { my ($a,$b) = ($e[$i-1],$e[$i]); my $lag = ($b->[0]-$a->[0])/192; push @lags, $lag; $lagH{$lag}++; push @lags1, ($b->[0]-$e[0][0])/192;
    my $d = $b->[2]-$a->[2]; $ivO{$d % 12}++; $ivU{abs($d) % 12}++; my $d1 = $b->[2]-$e[0][2]; $ivO1{$d1 % 12}++; $pairs++;
    my @da = split / /, $a->[4]; my @db = split / /, $b->[4]; my @d0 = split / /, $e[0][4];
    $rh{'successive, all durations'}++ if $a->[4] eq $b->[4];
    $rh{'vs first entry, all durations'}++ if $e[0][4] eq $b->[4];
    $rh{'successive, first 3'}++ if join(' ', @da[0..2]) eq join(' ', @db[0..2]);
    $rh{'successive, first 2'}++ if join(' ', @da[0..1]) eq join(' ', @db[0..1]);
    $rh{'successive, durations 2..4 (first tone ignored)'}++ if join(' ', @da[1..$#da]) eq join(' ', @db[1..$#db]);
    $rh{'successive, first 4 within 1 quarter each'}++ if !grep { abs(($da[$_]||0) - ($db[$_]||0)) > 1 } 0..3;
    my $ok = 1; for my $x (0..3) { my ($u,$w) = ($da[$x]||0, $db[$x]||0); $ok = 0 unless $u == $w || ($x == 0 && $u >= 2 && $w >= 2) } $rh{'successive, equal except first tone both >= minim'}++ if $ok;
    $rh{'successive, same ratio pattern'}++ if $da[0] && $db[0] && join(' ', map { sprintf('%.3f', $_/$da[0]) } @da) eq join(' ', map { sprintf('%.3f', $_/$db[0]) } @db);
    $rh{'successive, same count of durations'}++ if @da == @db;
    delete $mono{'rank-desc-strict'} unless $b->[1] > $a->[1]; delete $mono{'rank-asc-strict'} unless $b->[1] < $a->[1];
    delete $mono{'rank-desc-loose'} unless $b->[1] >= $a->[1]; delete $mono{'rank-asc-loose'} unless $b->[1] <= $a->[1];
    delete $mono{'pitch-desc-strict'} unless $b->[2] < $a->[2]; delete $mono{'pitch-asc-strict'} unless $b->[2] > $a->[2];
    delete $mono{'pitch-desc-loose'} unless $b->[2] <= $a->[2]; delete $mono{'pitch-asc-loose'} unless $b->[2] >= $a->[2]; }
  for my $basis ('rank', 'pitch') { for my $mode ('strict', 'loose') { my $d = $mono{"$basis-desc-$mode"}; my $a = $mono{"$basis-asc-$mode"};
    $order{"$basis $mode"}{ $d && $a ? 'both (all equal)' : $d ? 'descending register' : $a ? 'ascending register' : 'mixed' }++; } } }
printf "\npoints (clusters >= 2 entries): %d; participating entries %d of %d = %s; entries per point median %s, max %d; movements with a point %d\n", $points, $partic, $ne, p($partic/$ne), median(@sizes), maxv(@sizes), scalar(keys %filesWithPoint);
printf "clusters with differing heads: %d of %d\n", $diffHeads, $points;
printf "lags (successive entries within a point): n %d, median %s q; lag vs first entry median %s q; commonest: %s\n", scalar(@lags), median(@lags), median(@lags1), join(', ', (map { "$_ x$lagH{$_}" } sort { $lagH{$b} <=> $lagH{$a} } keys %lagH)[0..11]);
print "lags at 4/8/12/16/20/24: ", join(', ', map { "$_=".($lagH{$_}||0) } (4,8,12,16,20,24)), "\n";
sub ivclass { my ($h, $lab) = @_; my $u = $h->{0}||0; my $f4 = $h->{5}||0; my $f5 = $h->{7}||0; my $o = $pairs - $u - $f4 - $f5; printf "entry intervals (%s): unison/8ve %s, 4th-class %s, 5th-class %s, other %s\n", $lab, p($u/$pairs), p($f4/$pairs), p($f5/$pairs), p($o/$pairs); }
ivclass(\%ivO, 'successive, ordered pc interval (p2-p1) mod 12'); ivclass(\%ivU, 'successive, |p2-p1| mod 12'); ivclass(\%ivO1, 'vs first entry, ordered pc interval mod 12');
print "rhythm preserved between paired entries (n $pairs pairs):\n"; printf "  %-50s %s\n", $_, p($rh{$_}/$pairs) for sort keys %rh;
print "entry order within a point:\n"; for my $k (sort keys %order) { printf "  %-14s %s\n", $k, join(', ', map { "$_=$order{$k}{$_}" } sort keys %{$order{$k}}); }

# ---- subject_census.csv
my (@pts, @ds, @zero); my ($sumP, $sumD, $ret, $rows) = (0,0,0,0); my @terc = (0) x 6;
open my $C, '<', "$res/subject_census.csv" or die; $h = <$C>;
while (<$C>) { chomp; tr/\r//d; next unless length; s/"//g; my @c = split /,/; my ($f,$P,$D,$bp,$bn,$mp,$mn,$ep,$en,$r) = @c; $rows++; push @pts, $P; push @ds, $D; $sumP += $P; $sumD += $D; push @zero, "$f (Points $P, Distinct $D)" if $P < 1;
  $terc[0]+=$bp; $terc[1]+=$bn; $terc[2]+=$mp; $terc[3]+=$mn; $terc[4]+=$ep; $terc[5]+=$en; $ret++ if $r eq 'True'; }
close $C;
printf "\nSUBJECT CENSUS: rows %d; points per movement median %s (min %d, max %d); distinct subjects median %s (min %d, max %d); rows with Points < 1: %s\n", $rows, median(@pts), (sort { $a <=> $b } @pts)[0], maxv(@pts), median(@ds), (sort { $a <=> $b } @ds)[0], maxv(@ds), join('; ', @zero) || 'none';
my $ge1 = grep { $_ >= 1 } @pts; printf "rows with Points >= 1: %d\n", $ge1;
printf "sum points %d, sum distinct %d, repeats %d = %s\n", $sumP, $sumD, $sumP-$sumD, p(($sumP-$sumD)/$sumP);
printf "terciles: begin %d/%d repeats %d (%s); middle %d/%d repeats %d (%s); end %d/%d repeats %d (%s); new-subject counts %d -> %d -> %d\n", $terc[0],$terc[1],$terc[0]-$terc[1],p(($terc[0]-$terc[1])/$terc[0]), $terc[2],$terc[3],$terc[2]-$terc[3],p(($terc[2]-$terc[3])/$terc[2]), $terc[4],$terc[5],$terc[4]-$terc[5],p(($terc[4]-$terc[5])/$terc[4]), $terc[1],$terc[3],$terc[5];
printf "opening subject returns in end tercile: %d of %d = %s\n", $ret, $rows, p($ret/$rows);

# ---- subject_head_shapes.csv
my ($hrows, %iv, %dirUp, %dirDn, %first, %firstUp, @span, %dc, %fm, @fd, @fd24, $longFirst, $longFirstCalc, $ivTotal) = (0);
my (%spanH);
open my $HS, '<', "$res/subject_head_shapes.csv" or die; $h = <$HS>;
while (<$HS>) { chomp; tr/\r//d; next unless length; s/"//g; my @c = split /,/; my ($f,$cluster,$head,$durs,$span,$dchg,$fi,$fdq,$lf) = @c; $hrows++;
  my @iv = split / /, $head; for my $x (@iv) { $ivTotal++; my $a = abs($x); $iv{$a}++; if ($x > 0) { $dirUp{$a}++ } elsif ($x < 0) { $dirDn{$a}++ } }
  my $a0 = abs($fi); $first{$a0}++; $firstUp{$a0}++ if $fi > 0; $fm{ $fi > 0 ? 'up' : ($fi < 0 ? 'down' : 'repeat') }++;
  push @span, $span; $spanH{$span}++; $dc{ $dchg >= 2 ? '2+' : $dchg }++; push @fd, $fdq; my @d = split / /, $durs; push @fd24, @d[1..($#d < 3 ? $#d : 3)];
  $longFirst++ if $lf eq 'True'; $longFirstCalc++ if @d >= 2 && $d[0] >= 2 && $d[0] > $d[1]; }
close $HS;
printf "\nHEAD SHAPES: rows %d; intervals %d\n", $hrows, $ivTotal;
my %nm = (0=>'repeat',1=>'half',2=>'whole',3=>'m3',4=>'M3',5=>'P4',6=>'tritone',7=>'P5',8=>'m6',9=>'M6',10=>'m7',11=>'M7',12=>'8ve');
for my $a (sort { $a <=> $b } keys %iv) { printf "  |%2d| %-8s %6d  %s   up %d / down %d\n", $a, $nm{$a}||'', $iv{$a}, p($iv{$a}/$ivTotal), $dirUp{$a}||0, $dirDn{$a}||0; }
printf "  steps (1+2) %s; tritones %d; sevenths %d\n", p((($iv{1}||0)+($iv{2}||0))/$ivTotal), $iv{6}||0, ($iv{10}||0)+($iv{11}||0);
print "first interval of head:\n"; for my $a (sort { $a <=> $b } keys %first) { printf "  |%2d| %-8s %5d  %s  up %d (%s)\n", $a, $nm{$a}||'', $first{$a}, p($first{$a}/$hrows), $firstUp{$a}||0, p(($firstUp{$a}||0)/$first{$a}); }
printf "ambitus: median %s, p10 %s, p90 %s, max %d; exactly 5: %s; exactly 7: %s; 5 or 7: %s; <=4: %s; =12: %s; 8 or 9 (a sixth): %d = %s (8: %d, 9: %d); =6 (tritone span): %d; 10 or 11: %d\n", median(@span), pctl(0.1,@span), pctl(0.9,@span), maxv(@span),
  p(($spanH{5}||0)/$hrows), p(($spanH{7}||0)/$hrows), p((($spanH{5}||0)+($spanH{7}||0))/$hrows), p((grep { $_ <= 4 } @span)/$hrows), p(($spanH{12}||0)/$hrows), ($spanH{8}||0)+($spanH{9}||0), p((($spanH{8}||0)+($spanH{9}||0))/$hrows), $spanH{8}||0, $spanH{9}||0, $spanH{6}||0, ($spanH{10}||0)+($spanH{11}||0);
print "span histogram: ", join(', ', map { "$_ x$spanH{$_}" } sort { $a <=> $b } keys %spanH), "\n";
print "direction changes: ", join(', ', map { "$_=$dc{$_} (".p($dc{$_}/$hrows).")" } sort keys %dc), "\n";
print "first move: ", join(', ', map { "$_=$fm{$_} (".p($fm{$_}/$hrows).")" } sort keys %fm), "\n";
printf "first tone duration: median %s q, mean %.3f; tones 2-4 mean %.3f (n %d); LongFirstOpening True %d = %s; recomputed (first >= 2q and > second) %d = %s\n", median(@fd), mean(@fd), mean(@fd24), scalar(@fd24), $longFirst, p($longFirst/$hrows), $longFirstCalc, p($longFirstCalc/$hrows);
