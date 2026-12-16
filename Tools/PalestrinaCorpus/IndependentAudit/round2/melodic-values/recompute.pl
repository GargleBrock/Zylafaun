#!/usr/bin/perl
# round-2 verifier `melodic-values`: independent recomputation of §16 figures from notes.csv + cadences.csv
# usage: perl recompute.pl [current|nomotet|half]
#   current = the CSVs as they stand; nomotet = Sicut cervus removed;
#   half    = the motet's OnTick/DurTicks (and its cadence ticks) halved = the pre-2026-10-24 reading
use strict; use warnings;
my $frame = shift // 'current';
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $Q = 192;
my @CN = qw(fusa semiminim minim semibreve breve+);
# value class: plain value plus prolongations that do not reach the next plain value
sub cls { my $d = shift; return $d <= 96 ? 0 : $d <= 288 ? 1 : $d <= 576 ? 2 : $d <= 1152 ? 3 : 4; }
sub is_motet { return $_[0] !~ /\.krn$/ }
sub fam { my $a = abs(shift); return $a == 0 ? 'repeat' : $a <= 2 ? 'step' : $a <= 4 ? '3rd' : $a == 5 ? '4th' : $a == 7 ? '5th' : $a == 12 ? '8ve' : 'other'; }
sub lsize { my $a = abs(shift); return $a == 5 ? '4th' : $a == 6 ? 'TT' : $a == 7 ? '5th' : $a == 8 ? 'm6' : $a == 9 ? 'M6' : ($a == 10 || $a == 11) ? '7th' : $a == 12 ? '8ve' : 'beyond'; }
sub fmtq { my $q = $_[0] / $Q; return int($q) if $q == int($q); my $s = sprintf('%.3f', $q); $s =~ s/0+$//; return $s; }

# ---- arrivals: unevaded suspension cadences ----
my %arr;
open my $cf, '<', "$R/cadences.csv" or die $!;
{ my $h = <$cf>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @hc = split /,/, $h; my %ci; $ci{$hc[$_]} = $_ for 0..$#hc;
  while (<$cf>) { chomp; my @r = split /,/;
    my ($file,$tick,$ev,$susp) = @r[$ci{File},$ci{Tick},$ci{Evaded},$ci{Susp}];
    next unless $susp ne 'None' && $ev eq 'False';
    my $m = is_motet($file);
    next if $m && $frame eq 'nomotet';
    $tick /= 2 if $m && $frame eq 'half';
    $arr{$file}{$tick} = 1; } }
close $cf;
my %ARR; $ARR{$_} = [ sort { $a <=> $b } keys %{$arr{$_}} ] for keys %arr;
my $narr = 0; $narr += scalar @{$ARR{$_}} for keys %ARR;
print "frame=$frame arrivals=$narr files-with-arrival=".scalar(keys %ARR)."\n";

# stations: 0 arrival, 1 suspension, 2 approach, 3 body, 4 opening, 5 after-last-arrival (index = farness)
my @ST = qw(arrival suspension approach body opening after-last-arrival);
sub next_arr_idx { my ($A,$t) = @_; my ($lo,$hi) = (0, scalar @$A);
  while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] > $t) { $hi = $m } else { $lo = $m+1 } } return $lo; }
sub station_at { my ($f,$t) = @_; my $A = $ARR{$f}; return 5 unless $A && @$A;
  return 4 if $t < $A->[0]; my $i = next_arr_idx($A,$t); return 5 if $i >= @$A;
  my $d = ($A->[$i] - $t)/$Q; return $d < 2 ? 0 : $d < 4 ? 1 : $d < 8 ? 2 : 3; }
# ticks of [s,e) in each station (the open interval after a boundary tick belongs to the nearer regime)
sub station_segments { my ($f,$s,$e) = @_; my @acc = (0) x 6; my $A = $ARR{$f}; my $t = $s;
  if (!$A || !@$A) { $acc[5] = $e - $s; return @acc; }
  while ($t < $e) { my ($st,$end);
    if ($t < $A->[0]) { $st = 4; $end = $A->[0]; }
    else { my $i = next_arr_idx($A,$t);
      if ($i >= @$A) { $st = 5; $end = $e; }
      else { my $a = $A->[$i]; my $d = ($a - $t)/$Q;
        if ($d > 8) { $st = 3; $end = $a - 8*$Q } elsif ($d > 4) { $st = 2; $end = $a - 4*$Q }
        elsif ($d > 2) { $st = 1; $end = $a - 2*$Q } else { $st = 0; $end = $a } } }
    $end = $e if $end > $e; $acc[$st] += $end - $t; $t = $end; }
  return @acc; }
sub majority { my ($tie_far, @acc) = @_; my ($best,$bv) = (-1,-1);
  my @order = $tie_far ? (5,4,3,2,1,0) : (0,1,2,3,4,5);   # first in order wins ties
  for my $i (@order) { if ($acc[$i] > $bv) { $bv = $acc[$i]; $best = $i } } return $best; }

# ---- the fusa dossier's own station labels, for a check of my station function (current frame only) ----
my %DOSS;
if ($frame eq 'current') { open my $df, '<', "$R/fusa_dossier.csv" or die $!; my $h = <$df>;
  while (<$df>) { chomp; my @r = split /,/; $DOSS{"$r[0]|$r[1]|$r[3]"} = $r[12]; } close $df; }

# ---- tallies ----
my (%runlen, %fusaRunsPos);                 # ceiling -> pos -> len -> count
my (%span, %spanSt, %spanTot);               # L|pos|pat ; L|rule|st|pat ; L|variant -> count
my (%fusa);                                  # dossier tallies
my (%ivl, %flank);                           # conditioning|class|family ; flank appearances
my (%lr);                                    # leap recovery: class|size -> [n, opp, step, oppstep]
my (%sl, %sltrip, %slout);                   # successive leaps
my (%abs);                                   # absence inventory
my (%rep, %repSt, $repNotes);                # repetition runs
my (%osc, %oscSt);                           # oscillation chains
my (%timeSt, %voiceTimeSt);                  # sounding time by station
my (%fileFirst, %fileEnd);
my ($nNotes, $nPhrases, $nIvl, $dossMatch, $dossMis) = (0,0,0,0,0);
my %posIvl;                                  # position|conditioning|class|family

sub process_voice {
  my ($file,$voice,$pos,$on,$dur,$pit,$ph) = @_;
  my $n = @$on; return unless $n;
  my $mot = is_motet($file);
  # contiguity flags: cont[i] = note i+1 attacks at note i's end
  my @cont; for my $i (0..$n-2) { $cont[$i] = ($on->[$i+1] == $on->[$i] + $dur->[$i]) ? 1 : 0; } $cont[$n-1] = 0;
  my @same; for my $i (0..$n-2) { $same[$i] = ($ph->[$i+1] == $ph->[$i]) ? 1 : 0; } $same[$n-1] = 0;
  # --- runs of fast values (ceiling fusa = <=96 ticks; ceiling semiminim = <=192 ticks; and class-based <=288) ---
  for my $ceil (96, 192, 288) {
    my $i = 0; while ($i < $n) {
      if ($dur->[$i] <= $ceil) { my $j = $i; while ($j < $n-1 && $cont[$j] && $dur->[$j+1] <= $ceil) { $j++ }
        $runlen{$ceil}{$pos}{$j-$i+1}++; $i = $j+1; } else { $i++ } } }
  # --- repetition runs: contiguous same-pitch chains, length>=2 ---
  { my $i = 0; while ($i < $n) { my $j = $i; while ($j < $n-1 && $cont[$j] && $pit->[$j+1] == $pit->[$i]) { $j++ }
      my $len = $j-$i+1;
      if ($len >= 2) { my $mind = $dur->[$i]; for my $k ($i..$j) { $mind = $dur->[$k] if $dur->[$k] < $mind }
        my $c = cls($mind); $rep{$c}{$len}++; $repNotes += $len;
        my $s = $on->[$i]; my $e = $on->[$j] + $dur->[$j];
        my @acc = station_segments($file,$s,$e);
        $repSt{start}{station_at($file,$s)}++; $repSt{majfar}{majority(1,@acc)}++; $repSt{majnear}{majority(0,@acc)}++;
        $repSt{end}{station_at($file,$e-1)}++; }
      $i = $j+1; } }
  # --- oscillation chains: contiguous alternation between two pitches a step apart, length>=4 ---
  for my $reading ('overlap','nooverlap') {
    my $i = 0; while ($i < $n-1) {
      my $d = abs($pit->[$i+1] - $pit->[$i]);
      if ($cont[$i] && $d >= 1 && $d <= 2) { my $j = $i+1;
        while ($j < $n-1 && $cont[$j] && $pit->[$j+1] == $pit->[$j-1]) { $j++ }
        my $len = $j-$i+1;
        if ($len >= 4) { my $mind = $dur->[$i]; for my $k ($i..$j) { $mind = $dur->[$k] if $dur->[$k] < $mind }
          my $c = cls($mind); $osc{$reading}{n}++; $osc{$reading}{len}{$len}++; $osc{$reading}{cls}{$c}++;
          if ($reading eq 'overlap') { my $s = $on->[$i]; my $e = $on->[$j]+$dur->[$j]; my @acc = station_segments($file,$s,$e);
            $oscSt{start}{station_at($file,$s)}++; $oscSt{majfar}{majority(1,@acc)}++; $oscSt{majnear}{majority(0,@acc)}++; }
          $i = ($reading eq 'overlap') ? $j : $j+1; }
        else { $i = $j; } }
      else { $i++ } } }
  # --- phrases and within-phrase intervals ---
  $nPhrases++; for my $i (0..$n-2) { $nPhrases++ unless $same[$i] }
  for my $i (0..$n-2) { next unless $same[$i];
    $nIvl++; my $d = $pit->[$i+1] - $pit->[$i]; my $f = fam($d);
    my ($c1,$c2) = (cls($dur->[$i]), cls($dur->[$i+1])); my $cs = $c1 < $c2 ? $c1 : $c2;
    $ivl{shorter}{$cs}{$f}++; $ivl{first}{$c1}{$f}++;
    $posIvl{$pos}{shorter}{$cs}{$f}++;
    $flank{cls}{$c1}++; $flank{cls}{$c2}++; $flank{dur}{$dur->[$i]}++; $flank{dur}{$dur->[$i+1]}++;
    $ivl{dir}{$cs}{ $d > 0 ? 'up' : $d < 0 ? 'down' : 'rep' }++;
    # leap recovery (leap = 4th or larger = 5+ semitones), class = shorter flank
    if (abs($d) >= 5 && $i+2 <= $n-1 && $same[$i+1]) { my $d2 = $pit->[$i+2] - $pit->[$i+1];
      my $opp = ($d2 != 0 && (($d > 0) != ($d2 > 0))) ? 1 : 0; my $stp = (abs($d2) >= 1 && abs($d2) <= 2) ? 1 : 0;
      for my $k ("$cs|".lsize($d), "$cs|all", "all|".lsize($d), "all|all") {
        $lr{$k}[0]++; $lr{$k}[1] += $opp; $lr{$k}[2] += $stp; $lr{$k}[3] += ($opp && $stp) ? 1 : 0; } }
    # successive same-direction leaps (triples within one phrase)
    if ($i+2 <= $n-1 && $same[$i+1]) { my $d2 = $pit->[$i+2] - $pit->[$i+1];
      my $mind = $dur->[$i]; $mind = $dur->[$i+1] if $dur->[$i+1] < $mind; $mind = $dur->[$i+2] if $dur->[$i+2] < $mind;
      my $ct = cls($mind); $sltrip{$ct}++;
      if ($d != 0 && $d2 != 0 && (($d > 0) == ($d2 > 0))) {
        if (abs($d) >= 3 && abs($d2) >= 3) { $sl{3}{$ct}++; $slout{$ct}{"$d,$d2"}++; }
        if (abs($d) >= 5 && abs($d2) >= 5) { $sl{5}{$ct}++; } } }
    # absence inventory
    if (abs($d) >= 5 && ($c1 == 0 || $c2 == 0)) { my $sz = lsize($d);
      $abs{F}{n}++; $abs{F}{size}{$sz}++; $abs{F}{motet}++ if $mot;
      $abs{F}{riseLong}++ if $d > 0 && $c2 >= 2; $abs{F}{riseLongFusaFirst}++ if $d > 0 && $c1 == 0 && $c2 >= 2;
      $abs{F}{shape}{ ($d > 0 ? 'up' : 'down') . ' ' . $CN[$c1] . '->' . $CN[$c2] }++; }
    if (abs($d) >= 7 && $cs <= 1) { my $sz = lsize($d);
      $abs{S}{n}++; $abs{S}{size}{$sz}++; $abs{S}{motet}++ if $mot;
      if ($d < 0 && $c1 > $c2) { $abs{S}{fallLonger}++ } elsif ($d > 0 && $c1 < $c2) { $abs{S}{riseFastLong}++ } else { $abs{S}{rest}++ } }
    # fusa dossier: a fusa (<=96 ticks) with both neighbours in the phrase
    if ($dur->[$i+1] <= 96 && $i+2 <= $n-1 && $same[$i+1]) { my $d2 = $pit->[$i+2] - $pit->[$i+1];
      $fusa{both}++; my $sin = (abs($d) >= 1 && abs($d) <= 2); my $sout = (abs($d2) >= 1 && abs($d2) <= 2);
      if ($sin && $sout) { $fusa{through}++; if (($d > 0) == ($d2 > 0)) { $fusa{pass}++ } else { $fusa{turn}++ } } } }
  for my $i (0..$n-1) { if ($dur->[$i] <= 96) { $fusa{n}++; $fusa{motet}++ if $mot;
      my $st = station_at($file,$on->[$i]); $fusa{st}{$st}++;
      if ($frame eq 'current') { my $lab = $DOSS{"$file|$voice|$on->[$i]"};
        if (defined $lab) { if ($lab eq $ST[$st]) { $dossMatch++ } else { $dossMis++; print "  dossier mismatch $file $voice $on->[$i]: mine $ST[$st] theirs $lab\n" if $dossMis <= 5 } } }
      my $pin = ($i > 0 && $same[$i-1]) ? 1 : 0; my $pout = ($i < $n-1 && $same[$i]) ? 1 : 0;
      $fusa{entStep}++ if $pin && abs($pit->[$i]-$pit->[$i-1]) >= 1 && abs($pit->[$i]-$pit->[$i-1]) <= 2;
      $fusa{leftStep}++ if $pout && abs($pit->[$i+1]-$pit->[$i]) >= 1 && abs($pit->[$i+1]-$pit->[$i]) <= 2; } }
  # --- span census: grid-aligned minim (384) and semibreve (768) spans ---
  my $first = $on->[0]; my $lastEnd = $on->[$n-1] + $dur->[$n-1];
  for my $L (384, 768) {
    my $S0floor = int($first/$L)*$L; my $S0ceil = ($first % $L) ? (int($first/$L)+1)*$L : $first;
    my $E = ($lastEnd % $L) ? (int($lastEnd/$L)+1)*$L : $lastEnd;
    my $i = 0;
    for (my $s = $S0floor; $s < $E; $s += $L) { my $e = $s + $L;
      while ($i < $n && $on->[$i] + $dur->[$i] <= $s) { $i++ }
      my $pat = ''; my $cur = $s; my $j = $i;
      while ($j < $n && $on->[$j] < $e) { my $nend = $on->[$j] + $dur->[$j]; $nend = $e if $nend > $e;
        if ($on->[$j] < $s) { $pat .= 'H'.fmtq($nend - $s); $cur = $nend; }
        else { $pat .= 'R'.fmtq($on->[$j] - $cur) if $on->[$j] > $cur; $pat .= 'A'.fmtq($nend - $on->[$j]); $cur = $nend if $nend > $cur; }
        $j++; }
      $pat .= 'R'.fmtq($e - $cur) if $cur < $e;
      my $variant = ($s >= $S0ceil) ? 'ceil' : 'floor-only';
      $spanTot{$L}{floor}++; $spanTot{$L}{ceil}++ if $s >= $S0ceil;
      if ($s >= $S0ceil) { $span{$L}{$pos}{$pat}++; $span{$L}{ALL}{$pat}++;
        my @acc = station_segments($file,$s,$e);
        $spanSt{$L}{start}{station_at($file,$s)}{$pat}++; $spanSt{$L}{majfar}{majority(1,@acc)}{$pat}++;
        $spanSt{$L}{majnear}{majority(0,@acc)}{$pat}++; $spanSt{$L}{end}{station_at($file,$e-1)}{$pat}++; }
      else { $span{"$L-floorextra"}{ALL}{$pat}++; } } }
  # --- per-voice sounding time by station ---
  for my $i (0..$n-1) { my @acc = station_segments($file,$on->[$i],$on->[$i]+$dur->[$i]); $voiceTimeSt{$_} += $acc[$_] for 0..5; }
  $fileFirst{$file} = $first if !defined $fileFirst{$file} || $first < $fileFirst{$file};
  $fileEnd{$file} = $lastEnd if !defined $fileEnd{$file} || $lastEnd > $fileEnd{$file};
}

# ---- stream notes.csv ----
open my $nf, '<', "$R/notes.csv" or die $!;
{ my $h = <$nf>; }
my ($ck, $cfile, $cvoice, $cpos) = ('', '', '', ''); my (@on,@dur,@pit,@ph); my %seen;
while (<$nf>) { chomp; my @r = split /,/;
  my ($file,$voice,$rank,$pos,$on,$dur,$pitch,$name,$meas,$beat,$phr,$si) = @r;
  my $m = is_motet($file);
  next if $m && $frame eq 'nomotet';
  if ($m && $frame eq 'half') { $on /= 2; $dur /= 2; }
  my $k = "$file|$voice|$rank";
  if ($k ne $ck) { process_voice($cfile,$cvoice,$cpos,\@on,\@dur,\@pit,\@ph) if @on;
    die "voice key $k recurs" if $seen{$k}++; @on=(); @dur=(); @pit=(); @ph=(); $ck = $k; $cfile = $file; $cvoice = $voice; $cpos = $pos; }
  push @on,$on; push @dur,$dur; push @pit,$pitch; push @ph,$phr; $nNotes++; }
process_voice($cfile,$cvoice,$cpos,\@on,\@dur,\@pit,\@ph) if @on;
close $nf;
for my $f (keys %fileFirst) { my @acc = station_segments($f,$fileFirst{$f},$fileEnd{$f}); $timeSt{$_} += $acc[$_] for 0..5; }

# ---- report ----
sub pct { my ($a,$b) = @_; return $b ? sprintf('%.2f', 100*$a/$b) : 'n/a'; }
print "notes=$nNotes phrases=$nPhrases within-phrase intervals=$nIvl\n";
print "dossier station check: match=$dossMatch mismatch=$dossMis\n" if $frame eq 'current';
print "\n== RUNS (ceiling: max ticks of a note in the chain) ==\n";
for my $ceil (96,192,288) { print "ceiling $ceil:\n";
  my $tot = 0; for my $pos (sort keys %{$runlen{$ceil}}) { my $h = $runlen{$ceil}{$pos}; my $t = 0; $t += $_ for values %$h; $tot += $t;
    print "  $pos runs=$t  ".join(' ', map {"$_:$h->{$_}"} sort {$a<=>$b} keys %$h)."\n"; }
  print "  total runs=$tot\n"; }
{ my $h = $runlen{96}; my (%byLen,$nf,$tot); for my $pos (keys %$h) { for my $l (keys %{$h->{$pos}}) { $byLen{$l} += $h->{$pos}{$l}; $nf += $l*$h->{$pos}{$l}; $tot += $h->{$pos}{$l}; } }
  print "fusa runs pooled: ".join(' ', map {"len$_=$byLen{$_}"} sort {$a<=>$b} keys %byLen)."  fusas in runs=$nf\n";
  my $f1 = $byLen{1}//0; my $f2 = 2*($byLen{2}//0); my $f3 = $nf - $f1 - $f2; my $r3 = $tot - ($byLen{1}//0) - ($byLen{2}//0);
  print "  share alone=".pct($f1,$nf)." pair=".pct($f2,$nf)." 3+=".pct($f3,$nf)." runs of 3+=$r3\n"; }
{ my $h = $runlen{192}; my %byLen; for my $pos (keys %$h) { for my $l (keys %{$h->{$pos}}) { $byLen{$l} += $h->{$pos}{$l}; } }
  print "semiminim-ceiling runs pooled: ".join(' ', map {"len$_=$byLen{$_}"} sort {$a<=>$b} keys %byLen)."\n"; }

print "\n== SPAN CENSUS ==\n";
for my $L (384,768) { print "L=$L spans: from first note's own span (floor)=$spanTot{$L}{floor}; from first span at/after first onset (ceil)=$spanTot{$L}{ceil}\n";
  my $h = $span{$L}{ALL}; my $tot = 0; $tot += $_ for values %$h;
  print "  patterns (ceil variant), total $tot, ".scalar(keys %$h)." distinct:\n";
  for my $p (sort { $h->{$b} <=> $h->{$a} } keys %$h) { printf "    %-22s %9d  %6.2f%%\n", $p, $h->{$p}, 100*$h->{$p}/$tot; }
  my $hx = $span{"$L-floorextra"}{ALL}; if ($hx) { my $tx = 0; $tx += $_ for values %$hx; print "  extra spans if the floor variant is used: $tx; patterns: ".join(' ', map {"$_=$hx->{$_}"} sort { $hx->{$b} <=> $hx->{$a} } keys %$hx)."\n"; } }
for my $L (384,768) { for my $rule (qw(start majfar majnear end)) { print "L=$L station rule=$rule:\n";
    for my $st (0..5) { my $h = $spanSt{$L}{$rule}{$st} or next; my $tot = 0; $tot += $_ for values %$h;
      my @top = (sort { $h->{$b} <=> $h->{$a} } keys %$h)[0..4];
      print "  $ST[$st] n=$tot: ".join(' ', map { "$_=".$h->{$_}."(".pct($h->{$_},$tot).")" } grep { defined } @top)."\n"; } } }

print "\n== FUSA DOSSIER ==\n";
print "fusas (<=96 ticks)=$fusa{n} in motet=".($fusa{motet}//0)." entered by step=".pct($fusa{entStep},$fusa{n})." left by step=".pct($fusa{leftStep},$fusa{n})."\n";
print "both neighbours in phrase=$fusa{both} stepwise through=$fusa{through} (".pct($fusa{through},$fusa{n})." of fusas; ".pct($fusa{through},$fusa{both})." of both-flanked)\n";
print "pass=$fusa{pass} (".pct($fusa{pass},$fusa{through}).")  turn=$fusa{turn} (".pct($fusa{turn},$fusa{through}).")\n";
print "fusa onsets by station: ".join(' ', map { "$ST[$_]=".($fusa{st}{$_}//0)."(".pct($fusa{st}{$_}//0,$fusa{n}).")" } 0..5)."\n";
my $ttot = 0; $ttot += $_ for values %timeSt; my $vtot = 0; $vtot += $_ for values %voiceTimeSt;
print "movement-timeline time by station: ".join(' ', map { "$ST[$_]=".pct($timeSt{$_}//0,$ttot) } 0..5)."\n";
print "per-voice summed sounding time by station: ".join(' ', map { "$ST[$_]=".pct($voiceTimeSt{$_}//0,$vtot) } 0..5)."\n";

print "\n== INTERVAL BY VALUE ==\n";
my @FAM = ('repeat','step','3rd','4th','5th','8ve','other');
for my $cond (qw(shorter first)) { print "conditioning=$cond:\n";
  for my $c (0..4) { my $h = $ivl{$cond}{$c} or next; my $tot = 0; $tot += $_ for values %$h; my $leap = 0; $leap += ($h->{$_}//0) for ('4th','5th','8ve','other');
    printf "  %-10s n=%7d  %s  leap=%s\n", $CN[$c], $tot, join(' ', map { "$_=".pct($h->{$_}//0,$tot) } @FAM), pct($leap,$tot); } }
{ my $sc = $flank{cls}{1}//0; my $s192 = $flank{dur}{192}//0; print "semiminim-class flank appearances=$sc of which exactly 192 ticks=$s192 (288=".($flank{dur}{288}//0).", 256=".($flank{dur}{256}//0).", 128=".($flank{dur}{128}//0).")\n"; }
{ my $h = $ivl{dir}{0}; my $nr = ($h->{up}//0)+($h->{down}//0); print "fusa-class non-repeat intervals up=".pct($h->{up}//0,$nr)." ($h->{up} of $nr)\n"; }
print "per position (shorter-flank conditioning), fusa step share and semiminim leap share:\n";
for my $pos (sort keys %posIvl) { my $hf = $posIvl{$pos}{shorter}{0}; my $tf = 0; $tf += $_ for values %$hf; my $hs = $posIvl{$pos}{shorter}{1}; my $ts = 0; $ts += $_ for values %$hs; my $leap = 0; $leap += ($hs->{$_}//0) for ('4th','5th','8ve','other');
  print "  $pos: fusa n=$tf step=".pct($hf->{step}//0,$tf)."  semiminim n=$ts leap=".pct($leap,$ts)."\n"; }

print "\n== LEAP RECOVERY (leap = 5+ semitones; class = shorter flank) ==\n";
for my $c (0..4,'all') { for my $sz (qw(4th TT 5th m6 M6 7th 8ve beyond all)) { my $k = "$c|$sz"; my $v = $lr{$k} or next;
    printf "  %-10s %-6s n=%6d opp=%s step=%s oppstep=%s\n", ($c eq 'all' ? 'all' : $CN[$c]), $sz, $v->[0], pct($v->[1],$v->[0]), pct($v->[2],$v->[0]), pct($v->[3],$v->[0]); } }

print "\n== SUCCESSIVE SAME-DIRECTION LEAPS (class = shortest of the triple) ==\n";
for my $def (3,5) { print "leap defined as >= $def semitones:\n"; my $tot = 0;
  for my $c (0..4) { my $v = $sl{$def}{$c}//0; $tot += $v; printf "  %-10s n=%5d triples=%7d per1000=%.2f\n", $CN[$c], $v, $sltrip{$c}//0, $sltrip{$c} ? 1000*$v/$sltrip{$c} : 0; } print "  total=$tot\n"; }
print "outline leaders per class (>=3 definition):\n";
for my $c (0..4) { my $h = $slout{$c} or next; my @k = sort { $h->{$b} <=> $h->{$a} } keys %$h; print "  $CN[$c]: ".join(' ', map { "($_)=$h->{$_}" } @k[0..($#k < 7 ? $#k : 7)])."\n"; }

print "\n== ABSENCE INVENTORY ==\n";
{ my $F = $abs{F}; print "4th+ against a fusa: n=".($F->{n}//0)." sizes: ".join(' ', map {"$_=$F->{size}{$_}"} sort keys %{$F->{size}})." in motet=".($F->{motet}//0)."\n";
  print "  rising into a minim or longer=".($F->{riseLong}//0)." (fusa first=".($F->{riseLongFusaFirst}//0).")\n";
  print "  shapes: ".join('; ', map {"$_=$F->{shape}{$_}"} sort { $F->{shape}{$b} <=> $F->{shape}{$a} } keys %{$F->{shape}})."\n";
  my $S = $abs{S}; print "5th+ against a semiminim-class note: n=".($S->{n}//0)." (".pct($S->{n}//0,$nIvl)."%) sizes: ".join(' ', map {"$_=$S->{size}{$_}"} sort keys %{$S->{size}})." in motet=".($S->{motet}//0)."\n";
  print "  longer note falling onto the short=".($S->{fallLonger}//0)." rising fast-into-long=".($S->{riseFastLong}//0)." remainder=".($S->{rest}//0)."\n"; }

print "\n== REPETITION RUNS ==\n";
{ my $tot = 0; for my $c (0..4) { my $h = $rep{$c} or next; my $t = 0; $t += $_ for values %$h; $tot += $t; my $max = (sort {$b<=>$a} keys %$h)[0]; my $l5 = 0; $l5 += $h->{$_} for grep { $_ >= 5 } keys %$h;
    printf "  %-10s runs=%6d len2=%s len3=%s len4=%s len5+=%s longest=%d\n", $CN[$c], $t, pct($h->{2}//0,$t), pct($h->{3}//0,$t), pct($h->{4}//0,$t), pct($l5,$t), $max; }
  print "  total runs=$tot notes inside runs=$repNotes (".pct($repNotes,$nNotes)." of notes)\n";
  my $hm = $rep{2}; my $tm = 0; $tm += $_ for values %$hm; my $m3 = 0; $m3 += $hm->{$_} for grep { $_ >= 3 } keys %$hm; print "  minim-class runs of 3+ = ".pct($m3,$tm)."\n";
  for my $rule (qw(start majfar majnear end)) { print "  station rule=$rule: ".join(' ', map { "$ST[$_]=".($repSt{$rule}{$_}//0)."(".pct($repSt{$rule}{$_}//0,$tot).")" } 0..5)."\n"; } }

print "\n== OSCILLATION CHAINS ==\n";
for my $reading ('overlap','nooverlap') { my $o = $osc{$reading}; print "reading=$reading: n=".($o->{n}//0)." per100k=".sprintf('%.1f',100000*($o->{n}//0)/$nNotes)."\n";
  print "  lengths: ".join(' ', map {"$_=$o->{len}{$_}"} sort {$a<=>$b} keys %{$o->{len}})."\n";
  print "  classes: ".join(' ', map {"$CN[$_]=".($o->{cls}{$_}//0)} 0..4)."\n"; }
{ my $tot = $osc{overlap}{n}; for my $rule (qw(start majfar majnear)) { print "  station rule=$rule: ".join(' ', map { "$ST[$_]=".($oscSt{$rule}{$_}//0)."(".pct($oscSt{$rule}{$_}//0,$tot).")" } 0..5)."\n"; } }
