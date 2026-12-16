#!/usr/bin/perl
# s3_notes.pl -- re-derive Section 3 (melodic line) from notes.csv alone, streamed once.
# Phrase = the analyzer's PhraseIndex within a voice stream (File|Rank). Intervals = consecutive notes within a phrase.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub pc { my ($a,$b) = @_; return $b ? sprintf("%.2f", 100*$a/$b) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; return 'n/a' unless @s; return (@s % 2) ? $s[$#s/2] : ($s[@s/2-1]+$s[@s/2])/2; }
sub cls { my $d = abs(shift); return $d==0?'repeat':$d<=2?'step':$d<=4?'third':$d==5?'fourth':$d==6?'tritone':$d==7?'fifth':$d==8?'m6':$d==9?'M6':$d<=11?'seventh':$d==12?'octave':'beyond8ve'; }

my (%cnt, %cntPos, %dir, %leapRec, %leapRecDir, %consec, %consecPairs, %consecPairs4);
my @forbidden;
my (%fin, %finAll);                     # final approach by position: phrases >=4 notes / all phrases >=2 notes
my (%bat);                              # battery by position
my (%batPos);                           # time/index positions lists by position
my (%voice);                            # per voice stream summary
my (%file);                             # per file: first onset, last onset, end
my $disagree = 0; my $disagreeR3 = 0; my $nq = 0;

# current phrase buffer
my ($ck, $cfile, $crank, $cpos) = ('', '', '', '');
my (@P, @O, @D);                        # pitches, onsets, durations of the current phrase
my $vk = '';                            # current voice key

sub flush_phrase {
  return unless @P;
  my $n = scalar @P;
  my $pos = $cpos; my $vkey = "$cfile|$crank";
  # intervals
  my @iv = map { $P[$_] - $P[$_-1] } 1..$#P;
  for my $i (0..$#iv) {
    my $d = $iv[$i]; my $c = cls($d);
    $cnt{$c}++; $cntPos{$pos}{$c}++; $cnt{total}++; $cntPos{$pos}{total}++;
    if ($c eq 'tritone' || $c eq 'seventh' || $c eq 'beyond8ve') { push @forbidden, "$cfile rank $crank tick $O[$i]->$O[$i+1] $P[$i]->$P[$i+1] ($d)"; }
    if (abs($d) >= 1 && abs($d) <= 2) { $dir{step}{$d>0?'up':'down'}++; }
    if (abs($d) >= 3) { $dir{leap3}{$d>0?'up':'down'}++; }
    if (abs($d) >= 5) { $dir{leap5}{$d>0?'up':'down'}++; }
    $dir{"$c"}{$d>0?'up':'down'}++ if $c =~ /^(octave|m6|M6|beyond8ve|tritone|seventh)$/;
    # leap recovery: leap >= 4th (5+ semitones) with a following interval in the phrase
    if (abs($d) >= 5 && $i < $#iv) {
      my $nx = $iv[$i+1]; my $opp = ($nx * $d < 0) ? 1 : 0; my $st = (abs($nx) >= 1 && abs($nx) <= 2) ? 1 : 0;
      for my $key ('all', $c) { $leapRec{$key}{n}++; $leapRec{$key}{opp} += $opp; $leapRec{$key}{step} += $st; $leapRec{$key}{oppstep} += ($opp && $st) ? 1 : 0; }
      my $dk = $d > 0 ? 'asc' : 'desc'; $leapRecDir{$dk}{n}++; $leapRecDir{$dk}{oppstep} += ($opp && $st) ? 1 : 0; $leapRecDir{$dk}{opp} += $opp; $leapRecDir{$dk}{step} += $st;
    }
    # consecutive same-direction leaps (both >= 3 semitones)
    if ($i < $#iv) { my $nx = $iv[$i+1]; if (abs($d) >= 3 && abs($nx) >= 3 && $d*$nx > 0) { $consec{leap3}++; $consecPairs{"$d,$nx"}++; } if (abs($d) >= 5 && abs($nx) >= 5 && $d*$nx > 0) { $consec{leap5}++; $consecPairs4{"$d,$nx"}++; } }
  }
  # final approach
  if ($n >= 2) {
    my $d = $iv[-1]; my $c = abs($d)==0?'repeat':abs($d)<=2?'step':'leap'; my $down = ($d == -1 || $d == -2) ? 1 : 0;
    $finAll{$pos}{$c}++; $finAll{$pos}{down} += $down; $finAll{$pos}{n}++;
    if ($n >= 4) { $fin{$pos}{$c}++; $fin{$pos}{down} += $down; $fin{$pos}{n}++; }
  }
  # battery for phrases >= 4 notes
  my ($mx, $mn) = ($P[0], $P[0]); for (@P) { $mx = $_ if $_ > $mx; $mn = $_ if $_ < $mn; }
  my @imax = grep { $P[$_] == $mx } 0..$#P; my @imin = grep { $P[$_] == $mn } 0..$#P;
  $voice{$vkey} //= { file=>$cfile, pos=>$pos, rank=>$crank, phrases=>0, q=>0 };
  if ($n >= 4) {
    $nq++;
    my $b = ($bat{$pos} //= {}); $b->{n}++;
    $b->{maxOnce}++ if @imax == 1; $b->{maxLe2}++ if @imax <= 2; $b->{max3plus}++ if @imax >= 3; $b->{maxTwice}++ if @imax == 2;
    $b->{minOnce}++ if @imin == 1;
    my $span = $O[-1] - $O[0];
    my $tpos = $span > 0 ? ($O[$imax[0]] - $O[0]) / $span : 0;
    my $ipos = ($imax[0]) / ($n - 1);
    my $tposLast = $span > 0 ? ($O[$imax[-1]] - $O[0]) / $span : 0;
    my $mtpos = $span > 0 ? ($O[$imin[0]] - $O[0]) / $span : 0;
    my $mtposLast = $span > 0 ? ($O[$imin[-1]] - $O[0]) / $span : 0;
    my $mipos = ($imin[0]) / ($n - 1);
    push @{$batPos{$pos}{tpos}}, $tpos; push @{$batPos{$pos}{ipos}}, $ipos; push @{$batPos{$pos}{mtpos}}, $mtpos; push @{$batPos{$pos}{mtposLast}}, $mtposLast; push @{$batPos{$pos}{mipos}}, $mipos; push @{$batPos{$pos}{tposLast}}, $tposLast;
    $disagree++ if $tpos != $ipos; $disagreeR3++ if sprintf("%.3f",$tpos) ne sprintf("%.3f",$ipos);
    $b->{maxFirstTenth}++ if $tpos < 0.1; $b->{maxFirstTenthLE}++ if $tpos <= 0.1;
    $b->{minFirstDecile}++ if $mtpos < 0.1; $b->{minLastDecile}++ if $mtpos >= 0.9; $b->{minLastDecileLast}++ if $mtposLast >= 0.9; $b->{minLastDecileGT}++ if $mtpos > 0.9;
    # min at edge / at final
    $b->{minAtEdge}++ if ($imin[0] == 0 || $imin[-1] == $#P); $b->{minAtFinal}++ if $imin[-1] == $#P; $b->{minAtFirst}++ if $imin[0] == 0; $b->{minAtFinalFirstTouch}++ if $imin[0] == $#P;
    # peak departure / approach (first touch of the max)
    my $f = $imax[0]; my $lt = $imax[-1];
    if ($f < $#P) { my $d = $P[$f+1]-$P[$f]; $b->{maxDepStep}++ if abs($d)>=1 && abs($d)<=2; $b->{maxDepRepeat}++ if $d==0; $b->{maxDepLeap}++ if abs($d)>=3; } else { $b->{maxDepFinal}++; }
    if ($lt < $#P) { my $d = $P[$lt+1]-$P[$lt]; $b->{maxDepStepL}++ if abs($d)>=1 && abs($d)<=2; $b->{maxDepLeapL}++ if abs($d)>=3; } else { $b->{maxDepFinalL}++; }
    if ($f > 0) { my $d = $P[$f]-$P[$f-1]; $b->{maxAppStep}++ if abs($d)>=1 && abs($d)<=2; $b->{maxAppLeap}++ if abs($d)>=3; $b->{maxAppRepeat}++ if $d==0; } else { $b->{maxAppInitial}++; }
    if ($lt > 0) { my $d = $P[$lt]-$P[$lt-1]; $b->{maxAppStepL}++ if abs($d)>=1 && abs($d)<=2; $b->{maxAppLeapL}++ if abs($d)>=3; $b->{maxAppRepeatL}++ if $d==0; } else { $b->{maxAppInitialL}++; }
    # min departure (first touch) / min is last note
    my $g = $imin[0];
    if ($g < $#P) { my $d = $P[$g+1]-$P[$g]; $b->{minDepStep}++ if abs($d)>=1 && abs($d)<=2; $b->{minDepLeap}++ if abs($d)>=3; $b->{minDepRepeat}++ if $d==0; } else { $b->{minDepFinal}++; }
    my $gl = $imin[-1];
    if ($gl < $#P) { my $d = $P[$gl+1]-$P[$gl]; $b->{minDepStepL}++ if abs($d)>=1 && abs($d)<=2; } else { $b->{minDepFinalL}++; }
    # final approach classes for battery
    my $d = $iv[-1]; $b->{finRepeat}++ if $d==0; $b->{finStep}++ if abs($d)>=1 && abs($d)<=2; $b->{finDown}++ if ($d==-1||$d==-2); $b->{finLeap}++ if abs($d)>=3;
    # record for successive-maxima (qualifying phrases only) and per voice
    push @{$voice{$vkey}{qmax}}, $mx;
  }
  # per voice: all phrases' maxima, touches of the voice's max, etc.
  my $v = ($voice{$vkey} //= { file=>$cfile, pos=>$pos, rank=>$crank, phrases=>0, q=>0 });
  $v->{phrases}++; $v->{q}++ if $n >= 4;
  push @{$v->{allmax}}, $mx;
  push @{$v->{phraseMaxList}}, [$mx, $n];      # for 'highest phrase is its first'
  for my $i (0..$#P) {
    my ($p,$o,$dd) = ($P[$i],$O[$i],$D[$i]);
    if (!defined $v->{max} || $p > $v->{max}) { $v->{max} = $p; $v->{maxTouches} = 1; $v->{maxFirstOn} = $o; $v->{maxPhrases} = { $ck => 1 }; }
    elsif ($p == $v->{max}) { $v->{maxTouches}++; $v->{maxPhrases}{$ck} = 1; }
    if (!defined $v->{min} || $p < $v->{min}) { $v->{min} = $p; $v->{minTouches} = 1; $v->{minFirstOn} = $o; $v->{minPhrases} = { $ck => 1 }; }
    elsif ($p == $v->{min}) { $v->{minTouches}++; $v->{minPhrases}{$ck} = 1; }
    $v->{firstOn} = $o if !defined $v->{firstOn} || $o < $v->{firstOn};
    $v->{lastOn} = $o if !defined $v->{lastOn} || $o > $v->{lastOn};
    $v->{end} = $o+$dd if !defined $v->{end} || $o+$dd > $v->{end};
    $v->{hist}{$p} += $dd; $v->{ticks} += $dd; $v->{notes}++;
  }
  @P = (); @O = (); @D = ();
}

open(my $fh, '<', "$R/notes.csv") or die $!; <$fh>;
while (my $l = <$fh>) {
  chomp $l; my ($f,$voicename,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat,$pi,$si) = split /,/, $l;
  my $k = "$f|$rank|$pi";
  if ($k ne $ck) { flush_phrase(); ($ck,$cfile,$crank,$cpos) = ($k,$f,$rank,$position); }
  push @P, $pitch; push @O, $on; push @D, $dur;
  my $fe = ($file{$f} //= {}); $fe->{firstOn} = $on if !defined $fe->{firstOn} || $on < $fe->{firstOn}; $fe->{lastOn} = $on if !defined $fe->{lastOn} || $on > $fe->{lastOn}; $fe->{end} = $on+$dur if !defined $fe->{end} || $on+$dur > $fe->{end};
}
flush_phrase(); close $fh;

print "### 3.1 interval grammar (within phrases)\n";
my $T = $cnt{total}; print "total within-phrase intervals = $T\n";
my @order = qw(repeat step third fourth fifth m6 M6 octave tritone seventh beyond8ve);
print "corpus-wide: ", join("; ", map {"$_: " . ($cnt{$_}//0) . " (" . pc($cnt{$_}//0,$T) . "%)"} @order), "\n";
printf "6ths together (m6+M6) = %d (%.3f%%); 7th+tritone = %d (%.4f%%); forbidden incl. beyond-octave = %d (%.4f%%)\n", ($cnt{m6}//0)+($cnt{M6}//0), 100*(($cnt{m6}//0)+($cnt{M6}//0))/$T, ($cnt{seventh}//0)+($cnt{tritone}//0), 100*(($cnt{seventh}//0)+($cnt{tritone}//0))/$T, ($cnt{seventh}//0)+($cnt{tritone}//0)+($cnt{beyond8ve}//0), 100*(($cnt{seventh}//0)+($cnt{tritone}//0)+($cnt{beyond8ve}//0))/$T;
for my $pos ('outer-top','internal','outer-bottom') { my $h = $cntPos{$pos}; my $t = $h->{total}; print "$pos n=$t: ", join("; ", map {"$_: " . pc($h->{$_}//0,$t)} @order), "; 4th+5th = ", pc(($h->{fourth}//0)+($h->{fifth}//0),$t), "\n"; }
print "forbidden leaps (", scalar(@forbidden), "):\n"; print "  $_\n" for @forbidden;
for my $c (qw(octave m6 M6 tritone seventh beyond8ve)) { my $u = $dir{$c}{up}//0; my $d = $dir{$c}{down}//0; printf "%s: up %d, down %d, ratio %.2f, up share %.1f%%\n", $c, $u, $d, $d ? $u/$d : 0, 100*$u/(($u+$d)||1); }
for my $c (qw(step leap3 leap5)) { my $u = $dir{$c}{up}; my $d = $dir{$c}{down}; printf "%s: up %d (%.1f%%) / down %d (%.1f%%)\n", $c, $u, 100*$u/($u+$d), $d, 100*$d/($u+$d); }

print "\n### 3.2 leap recovery (leaps >= 4th with a following note in the phrase)\n";
for my $k ('all','fourth','fifth','m6','M6','octave','tritone','seventh','beyond8ve') { my $h = $leapRec{$k} or next; printf "%s: n=%d opposite %.1f%% by step %.1f%% opposite step %.1f%%\n", $k, $h->{n}, 100*$h->{opp}/$h->{n}, 100*$h->{step}/$h->{n}, 100*$h->{oppstep}/$h->{n}; }
for my $k ('asc','desc') { my $h = $leapRecDir{$k}; printf "%s leaps: n=%d opposite step %.1f%% (opposite %.1f%%, step %.1f%%)\n", $k, $h->{n}, 100*$h->{oppstep}/$h->{n}, 100*$h->{opp}/$h->{n}, 100*$h->{step}/$h->{n}; }
printf "consecutive same-direction leaps (both >= 3rd): %d (%.2f%% of intervals); (both >= 4th): %d (%.2f%%)\n", $consec{leap3}, 100*$consec{leap3}/$T, $consec{leap5}//0, 100*($consec{leap5}//0)/$T;
print "top pairs (>=3rd): ", join("; ", map {"$_ x$consecPairs{$_}"} (sort { $consecPairs{$b} <=> $consecPairs{$a} } keys %consecPairs)[0..9]), "\n";

print "\n### 3.3 / 3.4 battery (phrases >= 4 notes), by position\n";
print "phrases >= 4 notes total = $nq; positions where time-position != note-index position: exact $disagree, at 3 decimals $disagreeR3\n";
for my $pos ('outer-top','internal','outer-bottom') {
  my $b = $bat{$pos}; my $n = $b->{n}; my $L = $batPos{$pos};
  printf "%s: phrases %d\n", $pos, $n;
  printf "  max once %.1f%%, twice %.1f%%, 3+ %.1f%%, <=2 %.1f%%; min once %.1f%%\n", 100*$b->{maxOnce}/$n, 100*$b->{maxTwice}/$n, 100*$b->{max3plus}/$n, 100*$b->{maxLe2}/$n, 100*$b->{minOnce}/$n;
  printf "  peak time median %.3f (first touch) / %.3f (last touch); peak note-index median %.3f; max in first tenth (<0.1) %.1f%% (<=0.1 %.1f%%)\n", median(@{$L->{tpos}}), median(@{$L->{tposLast}}), median(@{$L->{ipos}}), 100*$b->{maxFirstTenth}/$n, 100*$b->{maxFirstTenthLE}/$n;
  printf "  min time median %.3f (first touch) / %.3f (last touch); min note-index median %.3f; min first decile %.1f%%, last decile (>=0.9, first touch) %.1f%%, (>=0.9, last touch) %.1f%%, (>0.9 first touch) %.1f%%\n", median(@{$L->{mtpos}}), median(@{$L->{mtposLast}}), median(@{$L->{mipos}}), 100*$b->{minFirstDecile}/$n, 100*$b->{minLastDecile}/$n, 100*$b->{minLastDecileLast}/$n, 100*$b->{minLastDecileGT}/$n;
  printf "  min at edge %.1f%% (first %.1f%%, final(last touch) %.1f%%, final(first touch) %.1f%%)\n", 100*$b->{minAtEdge}/$n, 100*$b->{minAtFirst}/$n, 100*$b->{minAtFinal}/$n, 100*$b->{minAtFinalFirstTouch}/$n;
  printf "  peak departure (first touch): step %.1f%%, repeat %.1f%%, leap %.1f%%, peak is last note %.1f%%; (last touch): step %.1f%%, leap %.1f%%, last note %.1f%%\n", 100*($b->{maxDepStep}//0)/$n, 100*($b->{maxDepRepeat}//0)/$n, 100*($b->{maxDepLeap}//0)/$n, 100*($b->{maxDepFinal}//0)/$n, 100*($b->{maxDepStepL}//0)/$n, 100*($b->{maxDepLeapL}//0)/$n, 100*($b->{maxDepFinalL}//0)/$n;
  printf "  peak approach (first touch): step %.1f%%, leap %.1f%%, phrase-initial %.1f%%, repeat %.1f%%; (last touch): step %.1f%%, leap %.1f%%, initial %.1f%%, repeat %.1f%%\n", 100*($b->{maxAppStep}//0)/$n, 100*($b->{maxAppLeap}//0)/$n, 100*($b->{maxAppInitial}//0)/$n, 100*($b->{maxAppRepeat}//0)/$n, 100*($b->{maxAppStepL}//0)/$n, 100*($b->{maxAppLeapL}//0)/$n, 100*($b->{maxAppInitialL}//0)/$n, 100*($b->{maxAppRepeatL}//0)/$n;
  printf "  min departure (first touch): step %.1f%%, leap %.1f%%, repeat %.1f%%, min is last note %.1f%%; (last touch) step %.1f%%, last note %.1f%%\n", 100*($b->{minDepStep}//0)/$n, 100*($b->{minDepLeap}//0)/$n, 100*($b->{minDepRepeat}//0)/$n, 100*($b->{minDepFinal}//0)/$n, 100*($b->{minDepStepL}//0)/$n, 100*($b->{minDepFinalL}//0)/$n;
  printf "  final approach: repeat %.1f%%, step %.1f%%, step down %.1f%%, leap %.1f%%\n", 100*($b->{finRepeat}//0)/$n, 100*($b->{finStep}//0)/$n, 100*($b->{finDown}//0)/$n, 100*($b->{finLeap}//0)/$n;
}
# all voices final approach
my (%fa, %fb); for my $pos (keys %fin) { for my $k (keys %{$fin{$pos}}) { $fa{$k} += $fin{$pos}{$k}; } } for my $pos (keys %finAll) { for my $k (keys %{$finAll{$pos}}) { $fb{$k} += $finAll{$pos}{$k}; } }
printf "all voices, phrases >= 4 notes (n=%d): step %.1f%%, step down %.1f%%, repeat %.1f%%, leap %.1f%%\n", $fa{n}, 100*$fa{step}/$fa{n}, 100*$fa{down}/$fa{n}, 100*$fa{repeat}/$fa{n}, 100*$fa{leap}/$fa{n};
printf "all voices, all phrases >= 2 notes (n=%d): step %.1f%%, step down %.1f%%, repeat %.1f%%, leap %.1f%%\n", $fb{n}, 100*$fb{step}/$fb{n}, 100*$fb{down}/$fb{n}, 100*$fb{repeat}/$fb{n}, 100*$fb{leap}/$fb{n};

print "\n### 3.3 successive phrase maxima and movement ceilings (top voice)\n";
my (%sm, @moves, @movesNZ, %smAll, @movesAll);
my ($firstIsHighest, $firstIsHighestAll, @hpPos, @hpPosAll, @hpTime, @ceilT, $once, $onePhrase, @ceilPos, @ceilPosMov, $nTop, @spanTop, @minCeil);
for my $vk (keys %voice) {
  my $v = $voice{$vk}; next unless $v->{pos} eq 'outer-top'; $nTop++;
  my $q = $v->{qmax} // []; for my $i (1..$#$q) { my $d = $q->[$i]-$q->[$i-1]; $sm{$d>0?'higher':$d==0?'same':'lower'}++; push @moves, abs($d); push @movesNZ, abs($d) if $d != 0; }
  my $a = $v->{allmax}; for my $i (1..$#$a) { my $d = $a->[$i]-$a->[$i-1]; $smAll{$d>0?'higher':$d==0?'same':'lower'}++; push @movesAll, abs($d); }
  # highest phrase is its first: among qualifying phrases (>=4) and among all phrases
  my @qm = @{$q}; if (@qm) { my $mx = $qm[0]; $mx = $_ > $mx ? $_ : $mx for @qm; $firstIsHighest++ if $qm[0] == $mx; my ($fi) = grep { $qm[$_] == $mx } 0..$#qm; push @hpPos, (@qm > 1 ? $fi/(@qm-1) : 0); }
  my @am = @{$a}; { my $mx = $am[0]; $mx = $_ > $mx ? $_ : $mx for @am; $firstIsHighestAll++ if $am[0] == $mx; my ($fi) = grep { $am[$_] == $mx } 0..$#am; push @hpPosAll, (@am > 1 ? $fi/(@am-1) : 0); }
  push @ceilT, $v->{maxTouches}; $once++ if $v->{maxTouches} == 1; $onePhrase++ if scalar(keys %{$v->{maxPhrases}}) == 1;
  my $vs = $v->{lastOn} - $v->{firstOn}; push @ceilPos, $vs ? ($v->{maxFirstOn}-$v->{firstOn})/$vs : 0;
  my $fe = $file{$v->{file}}; my $ms = $fe->{lastOn} - $fe->{firstOn}; push @ceilPosMov, $ms ? ($v->{maxFirstOn}-$fe->{firstOn})/$ms : 0;
  push @hpTime, $ceilPos[-1];
}
my $np = $sm{higher}+$sm{same}+$sm{lower};
printf "successive maxima (qualifying phrases, n=%d): higher %.1f%% / same %.1f%% / lower %.1f%%; median |move| %s (nonzero only: %s)\n", $np, 100*$sm{higher}/$np, 100*$sm{same}/$np, 100*$sm{lower}/$np, median(@moves), median(@movesNZ);
my $npa = $smAll{higher}+$smAll{same}+$smAll{lower};
printf "successive maxima (all phrases, n=%d): higher %.1f%% / same %.1f%% / lower %.1f%%; median |move| %s\n", $npa, 100*$smAll{higher}/$npa, 100*$smAll{same}/$npa, 100*$smAll{lower}/$npa, median(@movesAll);
printf "top voices = %d; highest phrase is the first: %d (%.1f%%) among qualifying phrases, %d (%.1f%%) among all phrases; median position of the first highest phrase: %.3f (index among qualifying), %.3f (index among all), %.3f (time of first ceiling touch within the voice's span)\n", $nTop, $firstIsHighest, 100*$firstIsHighest/$nTop, $firstIsHighestAll, 100*$firstIsHighestAll/$nTop, median(@hpPos), median(@hpPosAll), median(@hpTime);
printf "ceiling touches median %s; once only %d/%d; reached within a single phrase %d/%d; median time position of first touch %.3f (voice span) / %.3f (movement span)\n", median(@ceilT), $once, $nTop, $onePhrase, $nTop, median(@ceilPos), median(@ceilPosMov);

print "\n### 3.5 ambitus by position (from notes.csv)\n";
my (%amb);
for my $vk (keys %voice) {
  my $v = $voice{$vk}; my $pos = $v->{pos}; my $span = $v->{max}-$v->{min};
  my $am = ($amb{$pos} //= {}); $am->{n}++; push @{$am->{span}}, $span; $am->{lo} = $v->{min} if !defined $am->{lo} || $v->{min} < $am->{lo}; $am->{hi} = $v->{max} if !defined $am->{hi} || $v->{max} > $am->{hi};
  # time-weighted percentiles of pitch
  my $h = $v->{hist}; my $tot = $v->{ticks}; my ($p05,$p10,$p90,$p95); my $cum = 0;
  for my $p (sort { $a <=> $b } keys %$h) { $cum += $h->{$p}; $p05 = $p if !defined $p05 && $cum >= 0.05*$tot; $p10 = $p if !defined $p10 && $cum >= 0.10*$tot; $p90 = $p if !defined $p90 && $cum >= 0.90*$tot; $p95 = $p if !defined $p95 && $cum >= 0.95*$tot; }
  push @{$am->{t1090}}, $p90-$p10; push @{$am->{t0595}}, $p95-$p05;
  push @{$am->{byrank}{$v->{rank}}}, $span;
  $amb{ALL}{byrank}{$v->{rank}} //= []; push @{$amb{ALL}{byrank}{$v->{rank}}}, $span;
}
sub pn { my $p = shift; my @n = split / /, 'C C# D Eb E F F# G Ab A Bb B'; return $n[$p % 12] . (int($p/12)-1); }
for my $pos ('outer-top','internal','outer-bottom') { my $am = $amb{$pos}; my @s = sort { $a <=> $b } @{$am->{span}}; printf "%s: voices %d; span median %s [%d..%d]; corpus range %s..%s (%d..%d); tessitura p10-p90 median %s; p05-p95 median %s\n", $pos, $am->{n}, median(@s), $s[0], $s[-1], pn($am->{lo}), pn($am->{hi}), $am->{lo}, $am->{hi}, median(@{$am->{t1090}}), median(@{$am->{t0595}}); }
print "span median by rank (all positions): ", join("; ", map {"rank $_: " . median(@{$amb{ALL}{byrank}{$_}}) . " (n=" . scalar(@{$amb{ALL}{byrank}{$_}}) . ")"} sort { $a <=> $b } keys %{$amb{ALL}{byrank}}), "\n";
my $allSpan = 0; my @allS; push @allS, @{$amb{$_}{span}} for ('outer-top','internal','outer-bottom'); print "span median all voices = ", median(@allS), "\n";
# voices per position and phrases >= 4 per position
my %vp; $vp{$voice{$_}{pos}}++ for keys %voice; print "voices by position: ", join("; ", map {"$_: $vp{$_}"} sort keys %vp), "\n";
