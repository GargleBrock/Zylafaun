#!/usr/bin/perl
# 08_compare.pl -- my notes.csv-derived crossing (vc_pairs.csv, vc_episodes.csv, vc_station.csv from 06_sweep.pl)
# against the analyzer's crossing_prevalence / crossing_episodes / crossing_pairs / crossing_rank_episodes,
# and every section 17 / 8.1 headline recomputed from my own data.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $out = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/voice-crossing';
sub openCsv { my ($path) = @_; open my $fh, '<', $path or die "$path: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
sub row { my ($l, $ix) = @_; $l =~ s/\r?\n$//; return undef if $l eq ''; my @v = split /,/, $l, -1; my %r; $r{$_} = $v[$ix->{$_}] for keys %$ix; return \%r; }
sub pct { my ($x, $y) = @_; return $y ? sprintf('%.2f%%', 100*$x/$y) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1]+$s[$n/2])/2; }
sub p90 { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; return $s[int(0.9*$n + 0.999999) - 1]; }
sub norm { my $s = lc shift; $s =~ s/\s+//g; $s =~ s/\d+$//; return $s; }

# ================= PAIRS =================
my %AP;   # analyzer prevalence by File|U|L
{ my ($fh, $ix) = openCsv("$res/crossing_prevalence.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; $AP{"$r->{File}|$r->{UpperScoreIndex}|$r->{LowerScoreIndex}"} = $r; } close $fh; }
my (%MP, %agg, %filesCrossed, %cmp, %rk);
{ my ($fh, $ix) = openCsv("$out/vc_pairs.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next;
    my $key = "$r->{File}|$r->{UpperSI}|$r->{LowerSI}"; $MP{$key} = $r;
    my $n = $r->{NVoices};
    my $cls = sub { my $si = shift; $si == 0 ? 'outer-top' : $si == $n-1 ? 'outer-bottom' : 'internal' };
    $r->{class} = $cls->($r->{UpperSI}) . '/' . $cls->($r->{LowerSI});
    $r->{kind} = ($r->{LowerSI} - $r->{UpperSI} == 1) ? 'adjacent' : 'non-adjacent';
    $r->{eq} = norm($r->{UpperName}) eq norm($r->{LowerName}) ? 'True' : 'False';
    my $eqk = $r->{eq} eq 'True' ? 'equal' : 'diff';
    for my $k ("$r->{kind}|all|all", "$r->{kind}|$eqk|all", "$r->{kind}|all|$r->{class}", "$r->{kind}|$eqk|$r->{class}") {
      $agg{$k}{both} += $r->{BothTicks}; $agg{$k}{cr} += $r->{CrossedTicks}; $agg{$k}{un} += $r->{UnisonTicks}; $agg{$k}{ep} += $r->{CrossedEpisodes}; $agg{$k}{rows}++; }
    $filesCrossed{$r->{File}}++ if $r->{kind} eq 'adjacent' && $r->{CrossedTicks} > 0;
    # rank frame
    my $inv = $r->{UpperRank} > $r->{LowerRank} ? 1 : 0;
    my ($rkU, $rkL) = $inv ? ($r->{LowerName}, $r->{UpperName}) : ($r->{UpperName}, $r->{LowerName});
    my $rkind = $r->{eq} eq 'True' ? 'equal-named' : abs($r->{UpperRank} - $r->{LowerRank}) == 1 ? 'adjacent' : 'non-adjacent';
    my $invTicks = $inv ? $r->{WrittenTicks} : $r->{CrossedTicks};
    my $invEp = $inv ? $r->{WrittenEpisodes} : $r->{CrossedEpisodes};
    $r->{rkind} = $rkind; $r->{rkU} = $rkU; $r->{rkL} = $rkL; $r->{inv} = $inv;
    for my $k ($rkind, 'ALL', "$rkind|" . norm($rkU) . '/' . norm($rkL)) { $rk{$k}{both} += $r->{BothTicks}; $rk{$k}{inv} += $invTicks; $rk{$k}{un} += $r->{UnisonTicks}; $rk{$k}{ep} += $invEp; $rk{$k}{rows}++; }
    # compare with analyzer
    my $a = $AP{$key};
    if (!$a) { $cmp{pairMissing}++; next; }
    $cmp{pairs}++;
    $cmp{both}++    if $a->{BothSoundingTicks} == $r->{BothTicks};
    $cmp{crossed}++ if $a->{CrossedTicks} == $r->{CrossedTicks};
    $cmp{unison}++  if $a->{UnisonTicks} == $r->{UnisonTicks};
    $cmp{episodes}++ if $a->{Episodes} == $r->{CrossedEpisodes};
    $cmp{class}++   if $a->{PairClass} eq $r->{class};
    $cmp{kind}++    if $a->{PairKind} eq $r->{kind};
    $cmp{eq}++      if $a->{EqualNamed} eq $r->{eq};
    push @{$cmp{ex}}, "$key: both $a->{BothSoundingTicks}/$r->{BothTicks} crossed $a->{CrossedTicks}/$r->{CrossedTicks} unison $a->{UnisonTicks}/$r->{UnisonTicks} ep $a->{Episodes}/$r->{CrossedEpisodes} class $a->{PairClass}/$r->{class} eq $a->{EqualNamed}/$r->{eq}"
      if @{$cmp{ex}||[]} < 8 && ($a->{BothSoundingTicks} != $r->{BothTicks} || $a->{CrossedTicks} != $r->{CrossedTicks} || $a->{UnisonTicks} != $r->{UnisonTicks} || $a->{Episodes} != $r->{CrossedEpisodes} || $a->{PairClass} ne $r->{class} || $a->{EqualNamed} ne $r->{eq});
  } close $fh; }
print "=== PAIRS: my pairs matched to analyzer rows: $cmp{pairs} (missing ", $cmp{pairMissing}||0, "); analyzer rows: ", scalar(keys %AP), "\n";
printf "    exact agreement: BothSounding %d, Crossed %d, Unison %d, Episodes %d, PairClass %d, PairKind %d, EqualNamed %d\n", map { $cmp{$_}||0 } qw(both crossed unison episodes class kind eq);
print "    e.g. $_\n" for @{$cmp{ex}||[]};
print "\n--- SCORE FRAME aggregates from my sweep (analyzer file in 03 for comparison):\n";
for my $k (sort keys %agg) { my $x = $agg{$k};
  printf "%-45s rows %5d both %12d crossed %s unison %s written %s episodes %d\n", $k, $x->{rows}, $x->{both}, pct($x->{cr},$x->{both}), pct($x->{un},$x->{both}), pct($x->{both}-$x->{cr}-$x->{un},$x->{both}), $x->{ep}; }
printf "movements with adjacent crossing: %d (doc 1,300)\n", scalar(keys %filesCrossed);
printf "pooled adjacent crossed %.3f%% unison %.3f%% written %.3f%%\n", map { 100*$_/$agg{'adjacent|all|all'}{both} } $agg{'adjacent|all|all'}{cr}, $agg{'adjacent|all|all'}{un}, $agg{'adjacent|all|all'}{both}-$agg{'adjacent|all|all'}{cr}-$agg{'adjacent|all|all'}{un};
printf "diff internal/internal exact %.3f%%; outer-top/internal %.3f%%; internal/outer-bottom %.3f%%\n", map { 100*$agg{"adjacent|diff|$_"}{cr}/$agg{"adjacent|diff|$_"}{both} } 'internal/internal', 'outer-top/internal', 'internal/outer-bottom';

print "\n--- RANK FRAME aggregates from my sweep (doc 8.1 table: equal-named 36.0/9.5/11,937; adjacent 5.8/5.5/11,824; non-adjacent 1.3/2.1/5,761):\n";
for my $k (sort grep { !/\// } keys %rk) { my $x = $rk{$k}; printf "%-14s rows %5d both %12d inverted %s unison %s episodes %d\n", $k, $x->{rows}, $x->{both}, pct($x->{inv},$x->{both}), pct($x->{un},$x->{both}), $x->{ep}; }
for my $k ('equal-named|calto/calto','equal-named|tenor/tenor','equal-named|cant/cant','equal-named|bass/bass','adjacent|tenor/calto','adjacent|calto/cant','adjacent|tenor/barit','non-adjacent|cant/bass','adjacent|cant/bass') {
  my $x = $rk{$k}; if ($x) { printf "   %-30s rows %4d both %11d inverted %.4f%% unison %s episodes %d\n", $k, $x->{rows}, $x->{both}, 100*$x->{inv}/$x->{both}, pct($x->{un},$x->{both}), $x->{ep}; } else { print "   $k: none\n"; } }

# ================= EPISODES =================
my %AE;   # analyzer episodes by File|U|L|StartTick
{ my ($fh, $ix) = openCsv("$res/crossing_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; my $k = "$r->{File}|$r->{UpperScoreIndex}|$r->{LowerScoreIndex}|$r->{StartTick}"; $AE{$k} = $r; } close $fh; }
my %RE;   # analyzer rank episodes by File|U|L|StartTick|DurTicks -> list
{ my ($fh, $ix) = openCsv("$res/crossing_rank_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; push @{$RE{"$r->{File}|$r->{UpperVoice}|$r->{LowerVoice}|$r->{StartTick}|$r->{DurTicks}"}}, $r; } close $fh; }
my (%E, %ec, @adjDur, @diffDur, @nonDur, $maxRow, %entry, %exit, %exitState, %ee, %near, %rke, %rkDec, %posFit, %stConf);
{ my ($fh, $ix) = openCsv("$out/vc_episodes.csv");
  while (my $l = <$fh>) { my $r = row($l, $ix) or next;
    my $pk = "$r->{File}|$r->{UpperSI}|$r->{LowerSI}"; my $p = $MP{$pk} or die "no pair $pk";
    # ---- rank frame episode? ----
    my $isRank = ($r->{State} eq 'crossed' && !$p->{inv}) || ($r->{State} eq 'written' && $p->{inv});
    if ($isRank) { my $kind = $p->{rkind}; my $dq = $r->{DurTicks}/192;
      for my $k ($kind, 'ALL') { push @{$rke{$k}{dq}}, $dq; push @{$rke{$k}{dep}}, $r->{MaxDepth}; $rke{$k}{n}++; }
      my ($pU, $pL) = $p->{inv} ? (['PosBTime','PosBIdx','PosBIdx2'], ['PosATime','PosAIdx','PosAIdx2']) : (['PosATime','PosAIdx','PosAIdx2'], ['PosBTime','PosBIdx','PosBIdx2']);
      for my $c (0..2) { for my $side (['U',$pU->[$c]], ['L',$pL->[$c]]) { my $pos = $r->{$side->[1]}; my $d = int($pos*10); $d = 9 if $d > 9; $rkDec{$kind}{$side->[0]}{$c}[$d]++; $rkDec{'ALL'}{$side->[0]}{$c}[$d]++; } }
      my $rkey = "$r->{File}|$p->{rkU}|$p->{rkL}|$r->{StartTick}|$r->{DurTicks}";
      if (my $cands = $RE{$rkey}) { my $ar = shift @$cands; $posFit{matched}++;
        $posFit{depth}++ if $ar->{MaxDepthSemis} == $r->{MaxDepth};
        $posFit{kind}++ if $ar->{PairKind} eq $kind;
        for my $c (0..2) { my $dU = abs($ar->{PosInUpperPhrase} - $r->{$pU->[$c]}); my $dL = abs($ar->{PosInLowerPhrase} - $r->{$pL->[$c]});
          $posFit{"U$c"}{sum} += $dU; $posFit{"U$c"}{hit}++ if $dU < 0.0015; $posFit{"L$c"}{sum} += $dL; $posFit{"L$c"}{hit}++ if $dL < 0.0015; } }
      else { $posFit{unmatched}++; push @{$posFit{ex}}, $rkey if @{$posFit{ex}||[]} < 5; } }
    next unless $r->{State} eq 'crossed';
    my $adjacent = $p->{kind} eq 'adjacent';
    # ---- my classification ----
    my ($aA,$bA,$aR,$bR) = @{$r}{qw(AAttack BAttack AFromRest BFromRest)};
    my $en1 = ($aA && $bA) ? 'both-move' : $aA ? ($aR ? 're-entry' : 'upper-moves') : ($bR ? 're-entry' : 'lower-moves');
    my $en2 = (($aA && $aR) || ($bA && $bR)) ? 're-entry' : ($aA && $bA) ? 'both-move' : $aA ? 'upper-moves' : 'lower-moves';
    my $ex = $r->{ExitRest} ? 'rest' : ($r->{ExitAAttack} && $r->{ExitBAttack}) ? 'both-yield' : $r->{ExitAAttack} ? 'upper-yields' : $r->{ExitBAttack} ? 'lower-yields' : 'NONE';
    my $exs = $r->{NextState} eq 'none' ? 'rest' : $r->{NextState};
    my %nl = (le=>($r->{SinceBEntry} <= 768), lt=>($r->{SinceBEntry} < 768), leNotFirst=>($r->{SinceBEntry} <= 768 && !$r->{BEntryFirst}));
    my %nu = (le=>($r->{SinceAEntry} <= 768), lt=>($r->{SinceAEntry} < 768), leNotFirst=>($r->{SinceAEntry} <= 768 && !$r->{AEntryFirst}));
    # ---- join with analyzer ----
    my $k = "$pk|$r->{StartTick}"; my $ar = $AE{$k};
    if ($ar) { $ec{matched}++; $ec{dur}++ if $ar->{DurTicks} == $r->{DurTicks}; $ec{depth}++ if $ar->{MaxDepthSemis} == $r->{MaxDepth};
      $ec{entry1}++ if $ar->{Entry} eq $en1; $ec{entry2}++ if $ar->{Entry} eq $en2; $ec{exit}++ if $ar->{Exit} eq $ex; $ec{exitState}++ if $ar->{ExitState} eq $exs;
      $ec{conf}{"$ar->{Entry} -> $en1"}++ if $ar->{Entry} ne $en1;
      $ec{confX}{"$ar->{Exit} -> $ex"}++ if $ar->{Exit} ne $ex;
      for my $v (keys %nl) { $ec{"nearLower:$v"}++ if ($ar->{NearLowerEntry} eq 'True') == !!$nl{$v}; $ec{"nearUpper:$v"}++ if ($ar->{NearUpperEntry} eq 'True') == !!$nu{$v}; }
      $ec{stationV1}++ if $ar->{Station} eq $r->{StationV1}; $ec{stationV2}++ if $ar->{Station} eq $r->{StationV2};
      $stConf{"$ar->{Station} -> $r->{StationV1}"}++ if $ar->{Station} ne $r->{StationV1};
      push @{$ec{ex}}, "$k dur $ar->{DurTicks}/$r->{DurTicks}" if $ar->{DurTicks} != $r->{DurTicks} && @{$ec{ex}||[]} < 5; }
    else { $ec{unmatched}++; push @{$ec{exu}}, $k if @{$ec{exu}||[]} < 5; }
    # ---- my own section 17 stats ----
    if ($adjacent) { push @adjDur, $r->{DurTicks}; push @diffDur, $r->{DurTicks} if $p->{eq} eq 'False';
      $maxRow = { %$r, names => "$p->{UpperName}/$p->{LowerName}", eq => $p->{eq} } if !$maxRow || $r->{DurTicks} > $maxRow->{DurTicks};
      $entry{$en1}++; $exit{$ex}++; $exitState{$exs}++; $ee{"$en1|$ex"}++;
      for my $v (keys %nl) { $near{"lower:$v"}++ if $nl{$v}; $near{"upper:$v"}++ if $nu{$v}; $near{"either:$v"}++ if $nl{$v} || $nu{$v}; } }
    else { push @nonDur, $r->{DurTicks}; }
  } close $fh; }
print "\n=== EPISODES (score frame): my crossed episodes matched to analyzer rows on File+pair+StartTick: $ec{matched}; unmatched ", $ec{unmatched}||0, "; analyzer rows ", scalar(keys %AE), "\n";
print "    unmatched e.g. $_\n" for @{$ec{exu}||[]};
printf "    exact agreement: DurTicks %d, MaxDepth %d, Entry(H1 both-attack=both-move first) %d, Entry(H2 from-rest first) %d, Exit %d, ExitState %d, Station(opening wins, start tick, <=) %d, Station(proximity wins) %d\n", map { $ec{$_}||0 } qw(dur depth entry1 entry2 exit exitState stationV1 stationV2);
printf "    near-lower agreement: <=768 %d, <768 %d, <=768 excluding first-note entries %d; near-upper: %d, %d, %d\n", map { $ec{$_}||0 } 'nearLower:le','nearLower:lt','nearLower:leNotFirst','nearUpper:le','nearUpper:lt','nearUpper:leNotFirst';
print "    duration mismatches e.g. $_\n" for @{$ec{ex}||[]};
print "    Entry disagreements (analyzer -> mine H1): ", join('; ', map { "$_=$ec{conf}{$_}" } sort keys %{$ec{conf}||{}}), "\n";
print "    Exit disagreements (analyzer -> mine): ", join('; ', map { "$_=$ec{confX}{$_}" } sort keys %{$ec{confX}||{}}), "\n";
print "    Station disagreements (analyzer -> mine V1): ", join('; ', map { "$_=$stConf{$_}" } sort { $stConf{$b} <=> $stConf{$a} } keys %stConf), "\n";

sub durReport { my ($label, @d) = @_; my $n = @d; my @q = map { $_/192 } @d;
  my @b = (0,0,0,0); for (@d) { $b[$_ <= 384 ? 0 : $_ <= 768 ? 1 : $_ <= 1536 ? 2 : 3]++; }
  my $lt4 = grep { $_ < 768 } @d; my $lt8 = grep { $_ < 1536 } @d;
  printf "--- %s: n=%d median %sq p90 %sq max %sq | up to minim %s, minim-semibreve %s, semibreve-breve %s, longer than breve %s (%d) | shorter than 4q %s, shorter than 8q %s\n",
    $label, $n, median(@q), p90(@q), (sort { $b <=> $a } @q)[0], pct($b[0],$n), pct($b[1],$n), pct($b[2],$n), pct($b[3],$n), $b[3], pct($lt4,$n), pct($lt8,$n); }
print "\n--- section 17.2 from my sweep:\n";
durReport('adjacent', @adjDur); durReport('adjacent differently-named', @diffDur); durReport('non-adjacent', @nonDur);
printf "longest adjacent: %s si %d/%d (%s, equal-named %s) start %d, %d ticks = %sq = %.2f bars\n", $maxRow->{File}, $maxRow->{UpperSI}, $maxRow->{LowerSI}, $maxRow->{names}, $maxRow->{eq}, $maxRow->{StartTick}, $maxRow->{DurTicks}, $maxRow->{DurTicks}/192, $maxRow->{DurTicks}/1536;
my $na = @adjDur;
print "\n--- section 17.4 from my sweep (adjacent), entry H1: ", join(', ', map { "$_ $entry{$_}" } sort { $entry{$b} <=> $entry{$a} } keys %entry), "\n";
print "    exit: ", join(', ', map { "$_ $exit{$_}" } sort { $exit{$b} <=> $exit{$a} } keys %exit), "\n";
print "    exit state: ", join(', ', map { sprintf('%s %d (%s)', $_, $exitState{$_}, pct($exitState{$_}, $na)) } sort keys %exitState), "\n";
{ my ($same,$other,$both,$tot) = (0,0,0,0);
  for my $k (keys %ee) { my ($en,$ex) = split /\|/, $k; next if $ex eq 'rest'; next unless $en eq 'upper-moves' || $en eq 'lower-moves'; my $c = $ee{$k}; $tot += $c;
    if ($ex eq 'both-yield') { $both += $c } elsif (($en eq 'upper-moves' && $ex eq 'upper-yields') || ($en eq 'lower-moves' && $ex eq 'lower-yields')) { $same += $c } else { $other += $c } }
  printf "    single-mover entries not ended by rest: n=%d same returns %s, other yields %s, both %s (doc 23.9 / 19.4 / 56.7)\n", $tot, pct($same,$tot), pct($other,$tot), pct($both,$tot); }
print "\n--- section 17.6 from my sweep (adjacent; share of episodes beginning within one semibreve after an entry from rest):\n";
for my $v (qw(le lt leNotFirst)) { printf "    %-12s lower %s, upper %s, either %s (doc 30.7 / 23.0 / 48.7)\n", $v, pct($near{"lower:$v"}||0,$na), pct($near{"upper:$v"}||0,$na), pct($near{"either:$v"}||0,$na); }

print "\n--- section 17.5 from my sweep: crossed share of adjacent both-sounding time within each regime (time-weighted at the instant; arrivals = section 13 spans):\n";
{ my ($fh, $ix) = openCsv("$out/vc_station.csv"); my %S;
  while (my $l = <$fh>) { my $r = row($l, $ix) or next; $S{$r->{Variant}}{$r->{Regime}} = $r; } close $fh;
  for my $v (sort keys %S) { print "    variant $v (", $v eq 'v1' ? 'opening wins over cadence proximity' : 'cadence proximity wins inside the opening span', "):\n";
    for my $rg (qw(opening body approach suspension arrival after-last-arrival no-arrivals)) { my $r = $S{$v}{$rg} or next;
      printf "       %-20s both %12d crossed %s unison %s | episodes starting here %d (<= thresholds) %d (< thresholds) -> %.2f episodes per 1000 both-sounding quarters\n", $rg, $r->{BothTicks}, pct($r->{CrossedTicks},$r->{BothTicks}), pct($r->{UnisonTicks},$r->{BothTicks}), $r->{EpisodesStartingLE}, $r->{EpisodesStartingLT}, 1000*$r->{EpisodesStartingLE}/($r->{BothTicks}/192); } } }
print "    (doc: opening 12.7, body 13.7, approach 12.7, suspension 13.1, arrival 12.8, after-last-arrival 13.4)\n";

print "\n=== RANK FRAME episodes from my sweep (doc 8.1: equal-named 11,937 / 6q / 5; adjacent 11,824 / 4q / 4; non-adjacent 5,761 / 4q / 4):\n";
for my $k (sort keys %rke) { printf "    %-14s n %6d median length %sq median depth %s\n", $k, $rke{$k}{n}, median(@{$rke{$k}{dq}}), median(@{$rke{$k}{dep}}); }
printf "    matched to crossing_rank_episodes.csv rows on File+names+StartTick+DurTicks: %d (unmatched %d); depth agrees %d; kind agrees %d\n", $posFit{matched}||0, $posFit{unmatched}||0, $posFit{depth}||0, $posFit{kind}||0;
print "    unmatched e.g. $_\n" for @{$posFit{ex}||[]};
for my $c (0..2) { my $nm = ('time fraction (tick-start)/(end-start)', 'note index/(count-1)', 'note index/count')[$c];
  printf "    position candidate %-40s upper: exact %6d mean|diff| %.4f | lower: exact %6d mean|diff| %.4f\n", $nm, $posFit{"U$c"}{hit}||0, ($posFit{"U$c"}{sum}||0)/($posFit{matched}||1), $posFit{"L$c"}{hit}||0, ($posFit{"L$c"}{sum}||0)/($posFit{matched}||1); }
print "    decile shares by my candidate positions (last decile first, then deciles 0..9):\n";
for my $k (sort keys %rkDec) { for my $side (qw(U L)) { for my $c (0..2) { my $arr = $rkDec{$k}{$side}{$c}; my $n = 0; $n += ($_||0) for @$arr;
  printf "       %-12s %s cand%d: %s\n", $k, $side eq 'U' ? 'upper' : 'lower', $c, join(' ', map { sprintf('%4.1f', 100*($arr->[$_]||0)/$n) } 0..9); } } }
