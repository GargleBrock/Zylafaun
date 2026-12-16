#!/usr/bin/perl
# recompute.pl -- independent re-derivation of every §16 (and §5 fusa) figure from notes.csv + cadences.csv.
# Definitions used (stated for the report):
#   voice key      = File + Voice + Rank (notes.csv is grouped by voice and tick-ordered; verified by explore.pl)
#   phrase         = the PhraseIndex column; a within-phrase interval joins consecutive notes with equal PhraseIndex
#   contiguous     = the next note's OnTick equals this note's OnTick + DurTicks
#   value class    = fusa  d<192 | semiminim 192<=d<384 | minim 384<=d<768 | semibreve 768<=d<1536 | breve+ d>=1536  (ticks)
#   interval family= 0 repeat | 1-2 step | 3-4 3rd | 5 4th | 6 TT | 7 5th | 8 m6 | 9 M6 | 10-11 7th | 12 8ve | >12 >8ve
#   leap           = |semis| >= 5
#   arrival        = cadences.csv row with Susp != None and Evaded == False (distinct ticks per file)
#   station(t)     = after-last-arrival if no arrival strictly after t; opening if t precedes the first arrival;
#                    else by quarters to the next arrival strictly after t: <2 arrival, <4 suspension, <8 approach, else body
#   metric class   = quarter-in-bar q = Beat-1: strong q in {0,4}; weak q in {2,6}; else off (rule A); rule B treats q=4 in 3/2 bars as weak
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my @CN = ('fusa','semiminim','minim','semibreve','breve+');
sub cls { my $d = shift; return $d < 192 ? 0 : $d < 384 ? 1 : $d < 768 ? 2 : $d < 1536 ? 3 : 4; }
sub fam { my $s = abs(shift); return $s == 0 ? 'repeat' : $s <= 2 ? 'step' : $s <= 4 ? '3rd' : $s == 5 ? '4th' : $s == 6 ? 'TT' : $s == 7 ? '5th' : $s == 8 ? 'm6' : $s == 9 ? 'M6' : $s <= 11 ? '7th' : $s == 12 ? '8ve' : '>8ve'; }
sub pct { my ($a,$b) = @_; return $b ? sprintf("%.2f", 100*$a/$b) : 'n/a'; }
sub min { my $m = shift; for (@_) { $m = $_ if $_ < $m } $m }
sub max { my $m = shift; for (@_) { $m = $_ if $_ > $m } $m }
sub fmtq { my $t = shift; my $q = $t/192; return $q == int($q) ? sprintf("%d",$q) : do { my $s = sprintf("%.3f",$q); $s =~ s/0+$//; $s }; }

# ---------- arrivals ----------
my %arrSet;
{ open my $fh, '<', "$dir/cadences.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c;
  while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1; $arrSet{$f[$ix{File}]}{$f[$ix{Tick}]} = 1 if $f[$ix{Susp}] ne 'None' && $f[$ix{Evaded}] eq 'False'; } close $fh; }
my %ARR; for my $f (keys %arrSet) { $ARR{$f} = [ sort { $a <=> $b } keys %{$arrSet{$f}} ]; }
sub nextIdx { my ($A,$t) = @_; my ($lo,$hi) = (0, scalar(@$A)); while ($lo < $hi) { my $mid = int(($lo+$hi)/2); if ($A->[$mid] > $t) { $hi = $mid } else { $lo = $mid+1 } } return $lo; }
sub station { my ($A,$t) = @_; return 'after-last-arrival' unless @$A; my $i = nextIdx($A,$t); return 'after-last-arrival' if $i >= @$A; return 'opening' if $i == 0;
  my $d = ($A->[$i]-$t)/192; return $d < 2 ? 'arrival' : $d < 4 ? 'suspension' : $d < 8 ? 'approach' : 'body'; }
sub splitTime { my ($A,$s,$e,$acc) = @_; my $cur = $s;
  while ($cur < $e) { my $i = nextIdx($A,$cur); if ($i >= @$A) { $acc->{'after-last-arrival'} += $e-$cur; last; }
    my $a = $A->[$i]; my $segEnd = $e < $a ? $e : $a;
    if ($i == 0) { $acc->{opening} += $segEnd-$cur; }
    else { my @th = ($a-1536,$a-768,$a-384,$a); my @nm = ('body','approach','suspension','arrival'); my $c = $cur;
      for my $k (0..3) { my $end = $segEnd < $th[$k] ? $segEnd : $th[$k]; if ($end > $c) { $acc->{$nm[$k]} += $end-$c; $c = $end; } } }
    $cur = $segEnd; } }

# ---------- tallies ----------
my ($N, $badRows, $overlaps, $phrases, $intervals) = (0,0,0,0,0);
my (%durN, %durT, %metA, %metB, %barLen);
my (%iv, %ivPos, %flank, $fusaUp, $fusaNonRep);
my (%abs1, %abs2);
my (%lr, %lrSize);
my (%triples, %succ, %outl, $succTot);
my (%runs, @longFusa, %fusaRunByFile);
my (%fusa);
my (%rep, %repLen, $repRuns, $repNotes, %repSt, %repLongest);
my (%osc);
my (%span, %spanSt, %spanCount);
my (%timeSt, $timeTot);
my @timeStations = ('opening','body','approach','suspension','arrival','after-last-arrival');

sub processFile {
  my ($file, $rows) = @_;
  my $A = $ARR{$file} || [];
  my $E = 0; my %byVoice; my @order;
  my $bl;
  for my $r (@$rows) { my $k = "$r->[1]\t$r->[2]"; push @order, $k unless $byVoice{$k}; push @{$byVoice{$k}}, $r; my $e = $r->[4]+$r->[5]; $E = $e if $e > $E;
    if (!defined $bl && $r->[8] >= 2) { $bl = sprintf("%.0f", ($r->[4]-($r->[9]-1)*192)/($r->[8]-1)); } }
  $bl ||= 1536; $barLen{$bl}++;
  for my $vk (@order) {
    my @v = @{$byVoice{$vk}}; my $n = scalar @v; my $pos = $v[0][3];
    my (@on,@d,@p,@ph,@bt,@nm,@end,@cont);
    for my $i (0..$n-1) { my $r = $v[$i]; ($on[$i],$d[$i],$p[$i],$nm[$i],$bt[$i],$ph[$i]) = ($r->[4],$r->[5],$r->[6],$r->[7],$r->[9],$r->[10]); $end[$i] = $on[$i]+$d[$i]; }
    for my $i (0..$n-2) { $cont[$i] = ($on[$i+1] == $end[$i]) ? 1 : 0; $overlaps++ if $on[$i+1] < $end[$i]; }
    # phrases
    $phrases++; for my $i (1..$n-1) { $phrases++ if $ph[$i] ne $ph[$i-1]; }
    # §5 tallies, time by station
    for my $i (0..$n-1) { $N++; $durN{$d[$i]}++; $durT{$d[$i]} += $d[$i]; $timeTot += $d[$i];
      my $q = $bt[$i]-1; my $mA = ($q == 0 || $q == 4) ? 'strong' : ($q == 2 || $q == 6) ? 'weak' : 'off';
      my $mB = ($q == 0) ? 'strong' : ($bl == 1152 && ($q == 2 || $q == 4)) ? 'weak' : ($q == 4) ? 'strong' : ($q == 2 || $q == 6) ? 'weak' : 'off';
      my $g = $d[$i] == 96 ? 'fusa' : $d[$i] == 192 ? 'semiminim' : $d[$i] == 384 ? 'minim' : $d[$i] >= 576 ? '3q+' : 'other';
      $metA{$g}{$mA}++; $metB{$g}{$mB}++;
      splitTime($A, $on[$i], $end[$i], \%timeSt); }
    # intervals
    for my $i (0..$n-2) { next unless $ph[$i] eq $ph[$i+1]; $intervals++;
      my $s = $p[$i+1]-$p[$i]; my ($c1,$c2) = (cls($d[$i]), cls($d[$i+1])); my $cs = $c1 < $c2 ? $c1 : $c2; my $f = fam($s);
      $iv{shorter}{$cs}{$f}++; $iv{first}{$c1}{$f}++; $ivPos{$cs}{$pos}{$f}++;
      if ($cs == 0 && $s != 0) { $fusaNonRep++; $fusaUp++ if $s > 0; }
      for my $k ($i, $i+1) { if (cls($d[$k]) == 1) { $flank{n}++; $flank{plain}++ if $d[$k] == 192; } }
      if (abs($s) >= 5 && ($c1 == 0 || $c2 == 0)) { $abs1{n}++; $abs1{size}{$f}++; $abs1{riseLong}++ if $s > 0 && $d[$i+1] >= 384; $abs1{sicut}++ if $file =~ /Sicut/;
        $abs1{shape}{"$nm[$i](".fmtq($d[$i])."q) -> $nm[$i+1](".fmtq($d[$i+1])."q)"}++; $abs1{files}{$file}++; }
      if (abs($s) >= 7 && ($c1 <= 1 || $c2 <= 1)) { $abs2{n}++; $abs2{size}{$f}++; $abs2{sicut}++ if $file =~ /Sicut/;
        if ($s < 0 && $c1 > $c2) { $abs2{fallCls}++ } elsif ($s > 0 && $c1 < $c2) { $abs2{riseCls}++ } else { $abs2{mixedCls}++ }
        if ($s < 0 && $d[$i] > $d[$i+1]) { $abs2{fallDur}++ } elsif ($s > 0 && $d[$i] < $d[$i+1]) { $abs2{riseDur}++ } else { $abs2{mixedDur}++ } }
    }
    # triples: leap recovery, successive leaps
    for my $i (0..$n-3) { next unless $ph[$i] eq $ph[$i+1] && $ph[$i+1] eq $ph[$i+2];
      my $s1 = $p[$i+1]-$p[$i]; my $s2 = $p[$i+2]-$p[$i+1];
      my $tc = cls(min($d[$i],$d[$i+1],$d[$i+2])); $triples{$tc}++;
      if (abs($s1) >= 5) { my $c = cls(min($d[$i],$d[$i+1])); my $opp = ($s1 > 0 && $s2 < 0) || ($s1 < 0 && $s2 > 0); my $st = (abs($s2) == 1 || abs($s2) == 2);
        for my $key ($c, 'all') { $lr{$key}{n}++; $lr{$key}{opp}++ if $opp; $lr{$key}{step}++ if $st; $lr{$key}{oppstep}++ if $opp && $st; }
        my $sz = fam($s1); for my $key ($c,'all') { $lrSize{$key}{$sz}{n}++; $lrSize{$key}{$sz}{oppstep}++ if $opp && $st; }
        if (abs($s2) >= 5 && (($s1 > 0) == ($s2 > 0))) { $succ{$tc}++; $succTot++; $outl{$tc}{"$s1,$s2"}++; } } }
    # runs at or below a ceiling
    for my $ceil (['fusa',96],['semiminim',192],['semiminim-class',383]) { my ($name,$C) = @$ceil; my $i = 0;
      while ($i < $n) { if ($d[$i] <= $C) { my $j = $i; while ($j+1 < $n && $d[$j+1] <= $C && $cont[$j]) { $j++ } my $L = $j-$i+1; $runs{$name}{$pos}{$L}++;
          if ($name eq 'fusa') { for my $k ($i..$j) { $fusa{runLen}{$k+0 . "\t$vk"} = $L } if ($L >= 3) { push @longFusa, "$file | $vk | tick $on[$i] (m.$v[$i][8]) | length $L"; $fusaRunByFile{$file}++; } }
          $i = $j+1; } else { $i++ } } }
    # fusa dossier
    for my $i (0..$n-1) { next unless $d[$i] == 96; $fusa{n}++;
      my $q = $bt[$i]-1; $fusa{met}{ ($q == 0 || $q == 4) ? 'strong' : ($q == 2 || $q == 6) ? 'weak' : 'off' }++;
      my $st = station($A,$on[$i]); $fusa{st}{$st}++;
      my $ai = nextIdx($A,$on[$i]); push @{$fusa{qta}}, ($A->[$ai]-$on[$i])/192 if $ai < @$A;
      my ($hasA,$hasD,$a,$dp) = (0,0,0,0);
      if ($i > 0 && $ph[$i-1] eq $ph[$i]) { $hasA = 1; $a = $p[$i]-$p[$i-1]; }
      if ($i < $n-1 && $ph[$i+1] eq $ph[$i]) { $hasD = 1; $dp = $p[$i+1]-$p[$i]; }
      my $aStep = $hasA && (abs($a) == 1 || abs($a) == 2); my $dStep = $hasD && (abs($dp) == 1 || abs($dp) == 2);
      $fusa{hasA}++ if $hasA; $fusa{aStep}++ if $aStep; $fusa{hasD}++ if $hasD; $fusa{dStep}++ if $dStep;
      if ($hasA && $hasD) { $fusa{both}++; if ($aStep && $dStep) { $fusa{through}++; if (($a > 0) == ($dp > 0)) { $fusa{pass}++ } else { $fusa{turn}++ } } }
      my $L = $fusa{runLen}{"$i\t$vk"} || 0; $fusa{runL}{$L}++; $fusa{sicut}++ if $file =~ /Sicut/; }
    # repetition runs
    { my $i = 0; while ($i < $n-1) { if ($cont[$i] && $p[$i+1] == $p[$i]) { my $j = $i+1; while ($j+1 < $n && $cont[$j] && $p[$j+1] == $p[$i]) { $j++ } my $L = $j-$i+1;
          my $c = cls(min(@d[$i..$j])); $repRuns++; $repNotes += $L; $rep{$c}++; $repLen{$c}{$L >= 5 ? '5+' : $L}++; $repLongest{$c} = $L if !$repLongest{$c} || $L > $repLongest{$c};
          my %acc; splitTime($A,$on[$i],$end[$j],\%acc); my ($best) = sort { $acc{$b} <=> $acc{$a} } keys %acc; $repSt{$best}++;
          $i = $j+1; } else { $i++ } } }
    # oscillation chains: two pitches a step apart, 4+ notes, contiguous; variant A restarts at the chain's last note, variant B after it
    for my $variant ('A','B') { my $i = 0;
      while ($i < $n-1) { my $st = abs($p[$i+1]-$p[$i]);
        if ($cont[$i] && ($st == 1 || $st == 2)) { my $j = $i+2; while ($j < $n && $cont[$j-1] && $p[$j] == $p[$j-2]) { $j++ } my $L = $j-$i;
          if ($L >= 4) { $osc{$variant}{n}++; $osc{$variant}{len}{$L}++; $osc{$variant}{cls}{cls(min(@d[$i..$j-1]))}++; $osc{$variant}{maxLen} = $L if !$osc{$variant}{maxLen} || $L > $osc{$variant}{maxLen};
            $i = $variant eq 'A' ? $j-1 : $j; next; } }
        $i++; } }
    # span census
    for my $L (384, 768) {
      $spanCount{'b:voice-end'}{$L} += int(($end[$n-1]+$L-1)/$L);
      for my $variant ('a','c') {
        my ($s0, $E1) = $variant eq 'a' ? (0, $E) : (int($on[0]/$L)*$L, $end[$n-1]);
        my $ptr = 0;
        for (my $s = $s0; $s < $E1; $s += $L) { my $se = $s+$L; while ($ptr < $n && $end[$ptr] <= $s) { $ptr++ }
          my $pat = ''; my $cur = $s; my $j = $ptr;
          while ($j < $n && $on[$j] < $se) { my $e = $end[$j] < $se ? $end[$j] : $se;
            if ($on[$j] < $s) { if ($cur == $s && $pat eq '') { $pat .= 'H'.fmtq($e-$s); $cur = $e; } }
            else { if ($on[$j] > $cur) { $pat .= 'R'.fmtq($on[$j]-$cur); } $pat .= 'A'.fmtq($e-$on[$j]); $cur = $e if $e > $cur; }
            $j++; }
          $pat .= 'R'.fmtq($se-$cur) if $cur < $se;
          $span{$variant}{$L}{$pat}++; $spanCount{$variant}{$L}++; $spanSt{$variant}{$L}{station($A,$s)}{$pat}++ if $variant eq 'a'; } } }
  }
}

# ---------- stream notes.csv ----------
open my $fh, '<', "$dir/notes.csv" or die; my $hdr = <$fh>;
my ($curFile, @buf) = ('');
while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1; if (@f != 12) { $badRows++; next; }
  if ($f[0] ne $curFile) { processFile($curFile, \@buf) if @buf; @buf = (); $curFile = $f[0]; } push @buf, \@f; }
processFile($curFile, \@buf) if @buf; close $fh;

# ---------- report ----------
print "notes=$N badRows=$badRows overlapping-notes-within-voice=$overlaps phrases=$phrases within-phrase-intervals=$intervals\n";
print "bar lengths: ", join(", ", map { "$_=$barLen{$_}" } sort keys %barLen), "\n";
print "\n=== §5 duration table ===\n";
for my $d (sort { $durN{$b} <=> $durN{$a} } keys %durN) { printf "  %-6s notes %7d (%s%%)  time %s%%\n", fmtq($d)."q", $durN{$d}, pct($durN{$d},$N), pct($durT{$d},$timeTot); }
printf "  16q+12q together: %s%% of notes, %s%% of time\n", pct(($durN{3072}||0)+($durN{2304}||0),$N), pct(($durT{3072}||0)+($durT{2304}||0),$timeTot);
for my $g ('fusa','semiminim','minim','3q+') { my $t = 0; $t += $_ for values %{$metA{$g}}; printf "  metric %-9s n=%6d  rule A strong %s%% weak %s%% off %s%% | rule B strong %s%% weak %s%% off %s%%\n", $g, $t,
  (map { pct($metA{$g}{$_}||0,$t) } 'strong','weak','off'), (map { pct($metB{$g}{$_}||0,$t) } 'strong','weak','off'); }
{ my $t = 0; $t += $_ for values %{$metA{minim}}; my $on = ($metA{minim}{strong}||0)+($metA{minim}{weak}||0); printf "  minims on a tactus position: %s%%; of those strong %s%% (rule A) / %s%% (rule B)\n", pct($on,$t), pct($metA{minim}{strong},$on), pct($metB{minim}{strong},($metB{minim}{strong}||0)+($metB{minim}{weak}||0)); }
{ my $t = 0; $t += $_ for values %{$metA{'3q+'}}; my $on = ($metA{'3q+'}{strong}||0)+($metA{'3q+'}{weak}||0); printf "  3q+ on a tactus position: %s%%; strong share of all 3q+: %s%% (A) / %s%% (B)\n", pct($on,$t), pct($metA{'3q+'}{strong},$t), pct($metB{'3q+'}{strong},$t); }

print "\n=== §16.1 checksums ===\n";
printf "  intervals=%d  fusas=%d (%s%% of notes)  semiminim-class flank appearances=%d, plain semiminims among them=%d\n", $intervals, $fusa{n}, pct($fusa{n},$N), $flank{n}, $flank{plain};

print "\n=== §16.2 runs ===\n";
for my $name ('fusa','semiminim','semiminim-class') { my (%byLen,%byPos,$tot,$notes);
  for my $pos (keys %{$runs{$name}}) { for my $L (keys %{$runs{$name}{$pos}}) { my $r = $runs{$name}{$pos}{$L}; $byLen{$L} += $r; $byPos{$pos} += $r; $tot += $r; $notes += $r*$L; } }
  print "  ceiling $name: runs=$tot notes-in-runs=$notes by position: ", join(", ", map { "$_=$byPos{$_}" } sort keys %byPos), "\n";
  print "    by length: ", join(", ", map { "$_=$byLen{$_}" } sort { $a <=> $b } keys %byLen), "\n";
  if ($name eq 'fusa') { my $fn = $notes; printf "    shares of fusas: alone %s%%, in a pair %s%%, in 3+ %s%%; runs of 3+: %d\n", pct($byLen{1}||0,$fn), pct(2*($byLen{2}||0),$fn), pct($fn-($byLen{1}||0)-2*($byLen{2}||0),$fn), eval { my $c=0; $c += $byLen{$_} for grep { $_ >= 3 } keys %byLen; $c }; }
  else { printf "    len1 share %s%%; len3 vs len4 per position: %s; len5 vs len6 pooled %d vs %d; len7 vs len8 %d vs %d; longest %d\n", pct($byLen{1},$tot),
      join("; ", map { "$_ ".($runs{$name}{$_}{3}||0)." vs ".($runs{$name}{$_}{4}||0) } sort keys %byPos), $byLen{5}||0, $byLen{6}||0, $byLen{7}||0, $byLen{8}||0, max(keys %byLen); } }
print "  fusa runs of 3+ (", scalar(@longFusa), "):\n"; print "    $_\n" for @longFusa;
print "  four-fusa runs per file: ", join("; ", map { "$_=$fusaRunByFile{$_}" } sort { $fusaRunByFile{$b} <=> $fusaRunByFile{$a} } keys %fusaRunByFile), "\n";

print "\n=== §16.3 span census ===\n";
for my $L (384,768) { print "  span $L ticks: counts a(0..movement end)=$spanCount{a}{$L}  b(0..voice end)=$spanCount{'b:voice-end'}{$L}  c(voice first span..voice end)=$spanCount{c}{$L}\n"; }
for my $variant ('a','c') { for my $L (384,768) { my $tot = $spanCount{$variant}{$L}; my %pat = %{$span{$variant}{$L}};
    print "  -- variant $variant, span $L: n=$tot distinct patterns=", scalar(keys %pat), " --\n";
    my @ord = sort { $pat{$b} <=> $pat{$a} } keys %pat; my $shown = 0;
    for my $p (@ord) { last if $shown++ >= 24; printf "     %-22s %8d %s%%\n", $p, $pat{$p}, pct($pat{$p},$tot); }
    my %att; for my $p (keys %pat) { my $a = () = $p =~ /A/g; $att{$a} += $pat{$p}; } print "     attacks: ", join(", ", map { "$_=$att{$_} (".pct($att{$_},$tot)."%)" } sort { $a <=> $b } keys %att), "\n";
    if ($L == 384) { my $oth = 0; my $oc = 0; for my $p (keys %pat) { next if grep { $_ eq $p } ('A2','H2','R2','A1A1','H1A1','H1A0.5A0.5'); $oth += $pat{$p}; $oc++ } print "     all other: $oth (", pct($oth,$tot), "%) over $oc patterns; A0.5x4=", $pat{'A0.5A0.5A0.5A0.5'}||0, " A1.5A0.5=", $pat{'A1.5A0.5'}||0, " A1A0.5A0.5=", $pat{'A1A0.5A0.5'}||0, "\n"; }
    else { my $three = 0; $three += $pat{$_}||0 for ('H1A1A2','A1A1A2','H2A1A1','A2A1A1'); print "     named three-attack patterns together: $three (", pct($three,$tot), "%)\n"; } } }
for my $L (384,768) { print "  -- variant a by station, span $L --\n"; for my $st (@timeStations) { my $h = $spanSt{a}{$L}{$st} or next; my $t = 0; $t += $_ for values %$h;
    my @top = (sort { $h->{$b} <=> $h->{$a} } keys %$h)[0..4]; printf "     %-18s n=%7d  %s\n", $st, $t, join(", ", map { "$_=".pct($h->{$_},$t)."%" } @top);
    if ($L == 384) { printf "        A1A1 %s%%  H2 %s%%\n", pct($h->{'A1A1'}||0,$t), pct($h->{'H2'}||0,$t); } else { printf "        A4 %s%%  H2A2 %s%%\n", pct($h->{'A4'}||0,$t), pct($h->{'H2A2'}||0,$t); } } }
print "  sounding time by station: ", join(", ", map { "$_=".pct($timeSt{$_}||0,$timeTot)."%" } @timeStations), " (total ticks $timeTot)\n";

print "\n=== §16.4 fusa dossier ===\n";
printf "  fusas=%d (%s%% of notes); metric: %s; in Sicut cervus: %d\n", $fusa{n}, pct($fusa{n},$N), join(", ", map { "$_=".($fusa{met}{$_}||0)." (".pct($fusa{met}{$_}||0,$fusa{n})."%)" } 'strong','weak','off'), $fusa{sicut}||0;
printf "  entered by step: %d of %d with a predecessor (%s%%) [of all fusas %s%%]; left by step: %d of %d with a successor (%s%%) [of all %s%%]\n", $fusa{aStep}, $fusa{hasA}, pct($fusa{aStep},$fusa{hasA}), pct($fusa{aStep},$fusa{n}), $fusa{dStep}, $fusa{hasD}, pct($fusa{dStep},$fusa{hasD}), pct($fusa{dStep},$fusa{n});
printf "  both neighbours: %d; stepwise through %d (%s%%); of those pass %d (%s%%) turn %d (%s%%)\n", $fusa{both}, $fusa{through}, pct($fusa{through},$fusa{both}), $fusa{pass}, pct($fusa{pass},$fusa{through}), $fusa{turn}, pct($fusa{turn},$fusa{through});
printf "  fusa-class non-repeat intervals %d, moving up %d (%s%%)\n", $fusaNonRep, $fusaUp, pct($fusaUp,$fusaNonRep);
print  "  by station (onsets): ", join(", ", map { "$_=".($fusa{st}{$_}||0)." (".pct($fusa{st}{$_}||0,$fusa{n})."%)" } @timeStations), "\n";
{ my @q = sort { $a <=> $b } @{$fusa{qta}}; my $m = @q % 2 ? $q[$#q/2] : ($q[@q/2-1]+$q[@q/2])/2; printf "  quarters to next arrival: n=%d median=%s\n", scalar(@q), $m; }
print  "  run standing of fusas: ", join(", ", map { "len$_=$fusa{runL}{$_}" } sort { $a <=> $b } keys %{$fusa{runL}}), "\n";
print  "  semifusae (<96 ticks): ", eval { my $c=0; for (keys %durN) { $c += $durN{$_} if $_ < 96 } $c }, "\n";

print "\n=== §16.5 cross table ===\n";
for my $cd ('shorter','first') { print "  -- $cd --\n"; printf "  %-10s %8s %6s %6s %6s %6s %6s %6s %6s %6s\n", 'class','n','repeat','step','3rd','4th','5th','8ve','other','leap';
  for my $c (0..4) { my $h = $iv{$cd}{$c} || {}; my $n = 0; $n += $_ for values %$h; my $other = 0; $other += $h->{$_}||0 for ('TT','m6','M6','7th','>8ve'); my $leap = $other + ($h->{'4th'}||0)+($h->{'5th'}||0)+($h->{'8ve'}||0);
    printf "  %-10s %8d %6s %6s %6s %6s %6s %6s %6s %6s\n", $CN[$c], $n, (map { pct($h->{$_}||0,$n) } 'repeat','step','3rd','4th','5th','8ve'), pct($other,$n), pct($leap,$n); } }
print "  -- shorter, by position --\n";
for my $c (0,1) { for my $pos ('outer-top','internal','outer-bottom') { my $h = $ivPos{$c}{$pos} || {}; my $n = 0; $n += $_ for values %$h; my $leap = 0; $leap += $h->{$_}||0 for ('4th','5th','8ve','TT','m6','M6','7th','>8ve');
    printf "  %-10s %-13s n=%7d step %s%% leap %s%%\n", $CN[$c], $pos, $n, pct($h->{step}||0,$n), pct($leap,$n); } }

print "\n=== §16.6 leap recovery ===\n";
for my $c (0..4,'all') { my $h = $lr{$c} || {}; printf "  %-10s n=%6d opposite %s%% by-step %s%% opposite-step %s%%\n", ($c eq 'all' ? 'all' : $CN[$c]), $h->{n}||0, pct($h->{opp}||0,$h->{n}), pct($h->{step}||0,$h->{n}), pct($h->{oppstep}||0,$h->{n});
  print "      by size: ", join(", ", map { "$_ n=$lrSize{$c}{$_}{n} oppstep=".pct($lrSize{$c}{$_}{oppstep}||0,$lrSize{$c}{$_}{n})."%" } sort keys %{$lrSize{$c}||{}}), "\n"; }

print "\n=== §16.7 successive same-direction leaps ===\n";
printf "  total %d (%s%% of intervals)\n", $succTot, pct($succTot,$intervals);
for my $c (0..4) { my $n = $succ{$c}||0; my $t = $triples{$c}||0; printf "  %-10s n=%5d triples=%7d per1000=%.2f  top outlines: %s\n", $CN[$c], $n, $t, $t ? 1000*$n/$t : 0,
  join("  ", map { "$_ x$outl{$c}{$_}" } (sort { $outl{$c}{$b} <=> $outl{$c}{$a} } keys %{$outl{$c}||{}})[0..3]); }

print "\n=== §16.8 absence inventory ===\n";
printf "  rule 1 (4th+ against a fusa-class flank): n=%d (%s%% of intervals); by size: %s; rise into >=minim: %d; in Sicut cervus: %d; files: %d\n", $abs1{n}, sprintf("%.3f",100*$abs1{n}/$intervals), join(", ", map { "$_=$abs1{size}{$_}" } sort keys %{$abs1{size}}), $abs1{riseLong}||0, $abs1{sicut}||0, scalar(keys %{$abs1{files}});
{ my @s = sort { $abs1{shape}{$b} <=> $abs1{shape}{$a} } keys %{$abs1{shape}}; print "     top shapes: ", join("; ", map { "$_ x$abs1{shape}{$_}" } @s[0..($#s<7?$#s:7)]), "\n"; }
printf "  rule 2 (5th+ against a semiminim-class-or-shorter flank): n=%d (%s%%); by size: %s; falling-onto (class) %d / rising (class) %d / mixed %d; by raw duration: falling %d / rising %d / mixed %d; Sicut: %d\n", $abs2{n}, pct($abs2{n},$intervals), join(", ", map { "$_=$abs2{size}{$_}" } sort keys %{$abs2{size}}), $abs2{fallCls}||0, $abs2{riseCls}||0, $abs2{mixedCls}||0, $abs2{fallDur}||0, $abs2{riseDur}||0, $abs2{mixedDur}||0, $abs2{sicut}||0;

print "\n=== §16.10 repetition runs ===\n";
printf "  runs=%d notes-in-runs=%d (%s%% of notes)\n", $repRuns, $repNotes, pct($repNotes,$N);
for my $c (0..4) { my $r = $rep{$c}||0; printf "  %-10s runs=%6d (%s%% of runs) len2 %s%% len3 %s%% len4 %s%% len5+ %s%% longest %d; len3+ share %s%%\n", $CN[$c], $r, pct($r,$repRuns), (map { pct($repLen{$c}{$_}||0,$r) } 2,3,4,'5+'), $repLongest{$c}||0, pct($r-($repLen{$c}{2}||0),$r); }
print "  station (majority of the run's span): ", join(", ", map { "$_=".($repSt{$_}||0)." (".pct($repSt{$_}||0,$repRuns)."%)" } @timeStations), "\n";

print "\n=== §16.10 oscillation ===\n";
for my $v ('A','B') { my $h = $osc{$v}; printf "  variant %s: chains=%d (%.0f per 100,000 notes) lengths: %s; classes: %s; max %d\n", $v, $h->{n}, 100000*$h->{n}/$N, join(", ", map { "$_=$h->{len}{$_}" } sort { $a <=> $b } keys %{$h->{len}}), join(", ", map { "$CN[$_]=".($h->{cls}{$_}||0) } 0..4), $h->{maxLen}; }
