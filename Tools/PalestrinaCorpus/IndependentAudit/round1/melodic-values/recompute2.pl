#!/usr/bin/perl
# recompute2.pl -- second pass over notes.csv for the items recompute.pl left definition-open:
#   (1) successive same-direction leaps with leap = 3 semitones or more (the §3.2 / §16.7 outline list implies thirds count), beside >= 5
#   (2) span-census station by MAJORITY overlap of the §13 regimes (several tie-break orders), on the variant that matched the CSV
#       (spans from the voice's first grid-aligned span to the voice's last note end)
#   (3) repetition-run station by majority overlap, same tie-break orders
#   (4) sounding time by station: per-voice summed, and one movement timeline (first onset to movement end)
#   (5) pooled leap count (|semis| >= 5) for the "10.3%" and "20-fold" remarks; flank appearances with 0.667q as semiminim
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my @CN = ('fusa','semiminim','minim','semibreve','breve+');
sub cls { my $d = shift; return $d < 192 ? 0 : $d < 384 ? 1 : $d < 768 ? 2 : $d < 1536 ? 3 : 4; }
sub pct { my ($a,$b) = @_; return $b ? sprintf("%.2f", 100*$a/$b) : 'n/a'; }
sub min { my $m = shift; for (@_) { $m = $_ if $_ < $m } $m }
sub fmtq { my $t = shift; my $q = $t/192; return $q == int($q) ? sprintf("%d",$q) : do { my $s = sprintf("%.3f",$q); $s =~ s/0+$//; $s }; }
my %arrSet;
{ open my $fh, '<', "$dir/cadences.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c;
  while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1; $arrSet{$f[$ix{File}]}{$f[$ix{Tick}]} = 1 if $f[$ix{Susp}] ne 'None' && $f[$ix{Evaded}] eq 'False'; } close $fh; }
my %ARR; for my $f (keys %arrSet) { $ARR{$f} = [ sort { $a <=> $b } keys %{$arrSet{$f}} ]; }
sub nextIdx { my ($A,$t) = @_; my ($lo,$hi) = (0, scalar(@$A)); while ($lo < $hi) { my $mid = int(($lo+$hi)/2); if ($A->[$mid] > $t) { $hi = $mid } else { $lo = $mid+1 } } return $lo; }
sub splitTime { my ($A,$s,$e,$acc) = @_; my $cur = $s;
  while ($cur < $e) { my $i = nextIdx($A,$cur); if ($i >= @$A) { $acc->{'after-last-arrival'} += $e-$cur; last; }
    my $a = $A->[$i]; my $segEnd = $e < $a ? $e : $a;
    if ($i == 0) { $acc->{opening} += $segEnd-$cur; }
    else { my @th = ($a-1536,$a-768,$a-384,$a); my @nm = ('body','approach','suspension','arrival'); my $c = $cur;
      for my $k (0..3) { my $end = $segEnd < $th[$k] ? $segEnd : $th[$k]; if ($end > $c) { $acc->{$nm[$k]} += $end-$c; $c = $end; } } }
    $cur = $segEnd; } }
my %ORDERS = (
  'farther-first' => ['opening','body','approach','suspension','arrival','after-last-arrival'],
  'nearer-first'  => ['after-last-arrival','arrival','suspension','approach','body','opening'],
  'regimes-then-edges' => ['body','approach','suspension','arrival','opening','after-last-arrival'],
);
sub majority { my ($acc,$order) = @_; my ($best,$bv) = (undef,-1); for my $k (@$order) { my $v = $acc->{$k} || 0; if ($v > $bv) { $bv = $v; $best = $k; } } return $best; }

my ($N,$intervals,$leaps5,$flankB,$flankBplain) = (0,0,0,0,0);
my (%triples,%succ3,%outl3,$succ3Tot,%succ5,$succ5Tot);
my (%spanSt,%spanTot,%runSt); my $runTot = 0;
my (%timeV,$timeVTot,%timeM,$timeMTot);
sub processFile { my ($file,$rows) = @_; my $A = $ARR{$file} || [];
  my $E = 0; my $first; my %byVoice; my @order;
  for my $r (@$rows) { my $k = "$r->[1]\t$r->[2]"; push @order, $k unless $byVoice{$k}; push @{$byVoice{$k}}, $r; my $e = $r->[4]+$r->[5]; $E = $e if $e > $E; $first = $r->[4] if !defined $first || $r->[4] < $first; }
  { my %acc; splitTime($A,$first,$E,\%acc); $timeM{$_} += $acc{$_} for keys %acc; $timeMTot += $E-$first; }
  for my $vk (@order) { my @v = @{$byVoice{$vk}}; my $n = scalar @v; my (@on,@d,@p,@ph,@end,@cont);
    for my $i (0..$n-1) { my $r = $v[$i]; ($on[$i],$d[$i],$p[$i],$ph[$i]) = ($r->[4],$r->[5],$r->[6],$r->[10]); $end[$i] = $on[$i]+$d[$i]; }
    for my $i (0..$n-2) { $cont[$i] = ($on[$i+1] == $end[$i]) ? 1 : 0; }
    for my $i (0..$n-1) { $N++; my %acc; splitTime($A,$on[$i],$end[$i],\%acc); $timeV{$_} += $acc{$_} for keys %acc; $timeVTot += $d[$i]; }
    for my $i (0..$n-2) { next unless $ph[$i] eq $ph[$i+1]; $intervals++; my $s = abs($p[$i+1]-$p[$i]); $leaps5++ if $s >= 5;
      for my $k ($i,$i+1) { if ($d[$k] > 96 && $d[$k] < 384) { $flankB++; $flankBplain++ if $d[$k] == 192; } } }
    for my $i (0..$n-3) { next unless $ph[$i] eq $ph[$i+1] && $ph[$i+1] eq $ph[$i+2]; my $s1 = $p[$i+1]-$p[$i]; my $s2 = $p[$i+2]-$p[$i+1];
      my $tc = cls(min($d[$i],$d[$i+1],$d[$i+2])); $triples{$tc}++; next unless ($s1 > 0) == ($s2 > 0) && $s1 != 0 && $s2 != 0;
      if (abs($s1) >= 3 && abs($s2) >= 3) { $succ3{$tc}++; $succ3Tot++; $outl3{$tc}{"$s1,$s2"}++; }
      if (abs($s1) >= 5 && abs($s2) >= 5) { $succ5{$tc}++; $succ5Tot++; } }
    { my $i = 0; while ($i < $n-1) { if ($cont[$i] && $p[$i+1] == $p[$i]) { my $j = $i+1; while ($j+1 < $n && $cont[$j] && $p[$j+1] == $p[$i]) { $j++ }
          my %acc; splitTime($A,$on[$i],$end[$j],\%acc); for my $o (keys %ORDERS) { $runSt{$o}{majority(\%acc,$ORDERS{$o})}++; } $runTot++; $i = $j+1; } else { $i++ } } }
    for my $L (384,768) { my $s0 = int($on[0]/$L)*$L; my $E1 = $end[$n-1]; my $ptr = 0;
      for (my $s = $s0; $s < $E1; $s += $L) { my $se = $s+$L; while ($ptr < $n && $end[$ptr] <= $s) { $ptr++ }
        my $pat = ''; my $cur = $s; my $j = $ptr;
        while ($j < $n && $on[$j] < $se) { my $e = $end[$j] < $se ? $end[$j] : $se;
          if ($on[$j] < $s) { if ($cur == $s && $pat eq '') { $pat .= 'H'.fmtq($e-$s); $cur = $e; } }
          else { if ($on[$j] > $cur) { $pat .= 'R'.fmtq($on[$j]-$cur); } $pat .= 'A'.fmtq($e-$on[$j]); $cur = $e if $e > $cur; } $j++; }
        $pat .= 'R'.fmtq($se-$cur) if $cur < $se;
        my %acc; splitTime($A,$s,$se,\%acc); $spanTot{$L}++;
        for my $o (keys %ORDERS) { my $st = majority(\%acc,$ORDERS{$o}); $spanSt{$o}{$L}{$st}{$pat}++; } } } } }
open my $fh, '<', "$dir/notes.csv" or die; my $hdr = <$fh>; my ($curFile,@buf) = ('');
while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1; if ($f[0] ne $curFile) { processFile($curFile,\@buf) if @buf; @buf = (); $curFile = $f[0]; } push @buf, \@f; }
processFile($curFile,\@buf) if @buf; close $fh;

print "notes=$N intervals=$intervals leaps(>=5 semis)=$leaps5 (", pct($leaps5,$intervals), "%)\n";
print "semiminim-class flank appearances with 0.667q counted as semiminim: $flankB, plain $flankBplain\n";
print "\n=== §16.7 successive same-direction leaps ===\n";
printf "  leap>=3 semis: total %d (%s%% of intervals); leap>=5 semis: total %d\n", $succ3Tot, pct($succ3Tot,$intervals), $succ5Tot;
for my $c (0..4) { my $n = $succ3{$c}||0; my $t = $triples{$c}||0; my @o = sort { $outl3{$c}{$b} <=> $outl3{$c}{$a} } keys %{$outl3{$c}||{}};
  printf "  %-10s n=%5d triples=%7d per1000=%.2f  (>=5: %d)  top outlines: %s\n", $CN[$c], $n, $t, $t ? 1000*$n/$t : 0, $succ5{$c}||0, join("  ", map { "$_ x$outl3{$c}{$_}" } @o[0..($#o < 5 ? $#o : 5)]); }
{ my $tt = 0; $tt += $_ for values %triples; print "  triples total $tt\n"; }
print "\n=== §16.3 span stations by majority overlap (variant: voice's first grid span .. voice's last end) ===\n";
for my $o (sort keys %ORDERS) { print " tie-break $o:\n";
  for my $L (384,768) { my %tot; for my $st (keys %{$spanSt{$o}{$L}}) { $tot{$st} += $_ for values %{$spanSt{$o}{$L}{$st}}; }
    print "   span $L totals: ", join(", ", map { "$_=$tot{$_}" } sort keys %tot), "\n";
    for my $st (sort keys %tot) { my $h = $spanSt{$o}{$L}{$st}; my $t = $tot{$st};
      if ($L == 384) { printf "     %-18s A1A1 %s%%  H2 %s%%  A2 %s%%\n", $st, pct($h->{'A1A1'}||0,$t), pct($h->{'H2'}||0,$t), pct($h->{'A2'}||0,$t); }
      else { printf "     %-18s A4 %s%%  H2A2 %s%%  A2A2 %s%%\n", $st, pct($h->{'A4'}||0,$t), pct($h->{'H2A2'}||0,$t), pct($h->{'A2A2'}||0,$t); } } } }
print "\n=== §16.10 repetition-run stations by majority overlap (runs=$runTot) ===\n";
for my $o (sort keys %ORDERS) { print "  $o: ", join(", ", map { "$_=".($runSt{$o}{$_}||0)." (".pct($runSt{$o}{$_}||0,$runTot)."%)" } ('opening','body','approach','suspension','arrival','after-last-arrival')), "\n"; }
print "\n=== sounding time by station ===\n";
print "  per-voice summed:   ", join(", ", map { "$_=".pct($timeV{$_}||0,$timeVTot)."%" } ('opening','body','approach','suspension','arrival','after-last-arrival')), "\n";
print "  movement timeline:  ", join(", ", map { "$_=".pct($timeM{$_}||0,$timeMTot)."%" } ('opening','body','approach','suspension','arrival','after-last-arrival')), "\n";
