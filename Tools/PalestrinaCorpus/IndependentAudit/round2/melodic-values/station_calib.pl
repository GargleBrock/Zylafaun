#!/usr/bin/perl
# round-2 verifier `melodic-values`: which station rule reproduces the Station labels of
# repetition_runs.csv and oscillation_runs.csv? (finding 22 / 25) — joins my runs to the CSV rows
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $Q = 192;
my @CN = qw(fusa semiminim minim semibreve breve+);
sub cls { my $d = shift; return $d <= 96 ? 0 : $d <= 288 ? 1 : $d <= 576 ? 2 : $d <= 1152 ? 3 : 4; }
my %arr;
open my $cf, '<', "$R/cadences.csv" or die $!;
{ my $h = <$cf>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; my @hc = split /,/, $h; my %ci; $ci{$hc[$_]} = $_ for 0..$#hc;
  while (<$cf>) { chomp; my @r = split /,/; my ($file,$tick,$ev,$susp) = @r[$ci{File},$ci{Tick},$ci{Evaded},$ci{Susp}];
    next unless $susp ne 'None' && $ev eq 'False'; $arr{$file}{$tick} = 1; } }
close $cf;
my %ARR; $ARR{$_} = [ sort { $a <=> $b } keys %{$arr{$_}} ] for keys %arr;
my @ST = qw(arrival suspension approach body opening after-last-arrival);
my %STI; $STI{$ST[$_]} = $_ for 0..5;
sub next_arr_idx { my ($A,$t) = @_; my ($lo,$hi) = (0, scalar @$A);
  while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] > $t) { $hi = $m } else { $lo = $m+1 } } return $lo; }
sub station_at { my ($f,$t) = @_; my $A = $ARR{$f}; return 5 unless $A && @$A;
  return 4 if $t < $A->[0]; my $i = next_arr_idx($A,$t); return 5 if $i >= @$A;
  my $d = ($A->[$i] - $t)/$Q; return $d < 2 ? 0 : $d < 4 ? 1 : $d < 8 ? 2 : 3; }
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
sub maj_order { my ($order, @acc) = @_; my ($best,$bv) = (-1,-1); for my $i (@$order) { if ($acc[$i] > $bv) { $bv = $acc[$i]; $best = $i } } return $best; }
# order of first occurrence of each regime inside [s,e)
sub first_order { my ($f,$s,$e) = @_; my $A = $ARR{$f}; my @ord; my %seen; my $t = $s;
  if (!$A || !@$A) { return (5) }
  while ($t < $e) { my ($st,$end); if ($t < $A->[0]) { $st = 4; $end = $A->[0]; }
    else { my $i = next_arr_idx($A,$t); if ($i >= @$A) { $st = 5; $end = $e; } else { my $a = $A->[$i]; my $d = ($a - $t)/$Q;
        if ($d > 8) { $st = 3; $end = $a - 8*$Q } elsif ($d > 4) { $st = 2; $end = $a - 4*$Q } elsif ($d > 2) { $st = 1; $end = $a - 2*$Q } else { $st = 0; $end = $a } } }
    $end = $e if $end > $e; push @ord, $st unless $seen{$st}++; $t = $end; }
  return @ord; }
sub rules { my ($f,$s,$e,$onsets) = @_; my @acc = station_segments($f,$s,$e); my %r;
  { my @fo = first_order($f,$s,$e); my @o = (@fo, grep { my $x = $_; !grep { $_ == $x } @fo } (5,4,3,2,1,0)); $r{majearliest} = maj_order(\@o,@acc); }
  $r{start} = station_at($f,$s); $r{startopen} = station_at($f,$s+1); $r{end} = station_at($f,$e-1); $r{mid} = station_at($f,int(($s+$e)/2));
  $r{majfar} = maj_order([5,4,3,2,1,0],@acc); $r{majnear} = maj_order([0,1,2,3,4,5],@acc);
  # tie -> the regime at the run's start (open interval) / at its end
  my $so = $r{startopen}; my $eo = $r{end};
  { my @o = ($so, grep { $_ != $so } (5,4,3,2,1,0)); $r{majstart} = maj_order(\@o,@acc); }
  { my @o = ($eo, grep { $_ != $eo } (5,4,3,2,1,0)); $r{majend} = maj_order(\@o,@acc); }
  # majority of note onsets (point rule), tie -> first / last note
  my %oc; $oc{station_at($f,$_)}++ for @$onsets; my @ocv = map { $oc{$_}//0 } 0..5;
  my $fo = station_at($f,$onsets->[0]); my $lo = station_at($f,$onsets->[-1]);
  { my @o = ($fo, grep { $_ != $fo } (5,4,3,2,1,0)); $r{onsetfirst} = maj_order(\@o,@ocv); }
  { my @o = ($lo, grep { $_ != $lo } (5,4,3,2,1,0)); $r{onsetlast} = maj_order(\@o,@ocv); }
  # majority of onsets with the open-interval station of each onset
  my %oc2; $oc2{station_at($f,$_+1)}++ for @$onsets; my @ocv2 = map { $oc2{$_}//0 } 0..5;
  { my @o = ($so, grep { $_ != $so } (5,4,3,2,1,0)); $r{onsetopenfirst} = maj_order(\@o,@ocv2); }
  return (\%r, \@acc); }

# CSV labels
my (%REP,%OSC,%repCls);
open my $rf, '<', "$R/repetition_runs.csv" or die $!; { my $h = <$rf>; while (<$rf>) { s/\r?\n$//; my @r = split /,/; $REP{"$r[0]|$r[1]|$r[2]|$r[4]"} = [$r[10],$r[8],$r[9]]; $repCls{$r[9]}{$r[8]}++; } } close $rf;
open my $of, '<', "$R/oscillation_runs.csv" or die $!; { my $h = <$of>; while (<$of>) { s/\r?\n$//; my @r = split /,/; $OSC{"$r[0]|$r[1]|$r[2]|$r[4]"} = [$r[10],$r[8],$r[9]]; } } close $of;
print "CSV repetition runs: ".scalar(keys %REP)."  oscillation chains: ".scalar(keys %OSC)."\n";

my @RULES = qw(start startopen end mid majfar majnear majstart majearliest majend onsetfirst onsetlast onsetopenfirst);
my (%okR,%okO,%confR,%confO,$nR,$nO,$missR,$missO,%lenMis,%clsMis); my @examples;
sub process_voice { my ($file,$voice,$rank,$on,$dur,$pit) = @_; my $n = @$on; return unless $n; my $vk = "$file|$voice|$rank";
  my @cont; for my $i (0..$n-2) { $cont[$i] = ($on->[$i+1] == $on->[$i] + $dur->[$i]) ? 1 : 0; } $cont[$n-1] = 0;
  { my $i = 0; while ($i < $n) { my $j = $i; while ($j < $n-1 && $cont[$j] && $pit->[$j+1] == $pit->[$i]) { $j++ }
      if ($j > $i) { my $s = $on->[$i]; my $e = $on->[$j]+$dur->[$j]; my @ons = @{$on}[$i..$j];
        my $mind = $dur->[$i]; for my $k ($i..$j) { $mind = $dur->[$k] if $dur->[$k] < $mind }
        my $row = $REP{"$vk|$s"}; $nR++;
        if (!$row) { $missR++ } else { my ($lab,$len,$vc) = @$row; $lenMis{rep}++ if $len != $j-$i+1; $clsMis{rep}++ if $vc ne $CN[cls($mind)];
          my ($r,$acc) = rules($file,$s,$e,\@ons);
          for my $k (@RULES) { if ($ST[$r->{$k}] eq $lab) { $okR{$k}++ } else { $confR{$k}{"$ST[$r->{$k}]->$lab"}++;
              push @examples, "$file $voice s=$s e=$e len=".($j-$i+1)." split=".join('/',@$acc)." mine($k)=$ST[$r->{$k}] csv=$lab" if $k eq 'majearliest' && @examples < 12; } } } }
      $i = $j+1; } }
  { my $i = 0; while ($i < $n-1) { my $d = abs($pit->[$i+1]-$pit->[$i]);
      if ($cont[$i] && $d >= 1 && $d <= 2) { my $j = $i+1; while ($j < $n-1 && $cont[$j] && $pit->[$j+1] == $pit->[$j-1]) { $j++ }
        if ($j-$i+1 >= 4) { my $s = $on->[$i]; my $e = $on->[$j]+$dur->[$j]; my @ons = @{$on}[$i..$j]; my $row = $OSC{"$vk|$s"}; $nO++;
          if (!$row) { $missO++ } else { my ($lab,$len,$vc) = @$row; $lenMis{osc}++ if $len != $j-$i+1;
            my ($r,$acc) = rules($file,$s,$e,\@ons); for my $k (@RULES) { if ($ST[$r->{$k}] eq $lab) { $okO{$k}++ } else { $confO{$k}{"$ST[$r->{$k}]->$lab"}++ } } }
          $i = $j; } else { $i = $j } } else { $i++ } } } }

open my $nf, '<', "$R/notes.csv" or die $!; { my $h = <$nf>; }
my ($ck,$cfile,$cvoice,$crank) = ('','','',''); my (@on,@dur,@pit);
while (<$nf>) { s/\r?\n$//; my @r = split /,/; my ($file,$voice,$rank,$pos,$on,$dur,$pitch) = @r; my $si = $r[11]; my $k = "$file|$voice|$rank";
  if ($k ne $ck) { process_voice($cfile,$cvoice,$crank,\@on,\@dur,\@pit) if @on; @on=(); @dur=(); @pit=(); $ck=$k; $cfile=$file; $cvoice=$voice; $crank=$si; }
  push @on,$on; push @dur,$dur; push @pit,$pitch; }
process_voice($cfile,$cvoice,$crank,\@on,\@dur,\@pit) if @on; close $nf;
print "my repetition runs=$nR (not in CSV: ".($missR//0)."; length mismatches ".($lenMis{rep}//0)."; class mismatches ".($clsMis{rep}//0).")\n";
print "my oscillation chains=$nO (not in CSV: ".($missO//0)."; length mismatches ".($lenMis{osc}//0).")\n";
print "\nREPETITION RUNS: rule -> rows whose label I reproduce (of ".($nR-($missR//0)).")\n";
for my $k (@RULES) { my $c = $confR{$k}||{}; my @top = (sort { $c->{$b} <=> $c->{$a} } keys %$c)[0..3]; printf "  %-15s %6d   top mismatches: %s\n", $k, $okR{$k}//0, join(' ', map { "$_=$c->{$_}" } grep { defined } @top); }
print "\nOSCILLATION CHAINS: rule -> rows whose label I reproduce (of ".($nO-($missO//0)).")\n";
for my $k (@RULES) { my $c = $confO{$k}||{}; my @top = (sort { $c->{$b} <=> $c->{$a} } keys %$c)[0..3]; printf "  %-15s %6d   top mismatches: %s\n", $k, $okO{$k}//0, join(' ', map { "$_=$c->{$_}" } grep { defined } @top); }
print "\nexamples of majstart disagreements (split = ticks in arrival/suspension/approach/body/opening/after-last):\n"; print "  $_\n" for @examples;
print "\nCSV repetition runs by class x length:\n"; for my $c (@CN) { my $h = $repCls{$c} or next; my $t = 0; $t += $_ for values %$h; print "  $c runs=$t ".join(' ', map {"$_:$h->{$_}"} sort {$a<=>$b} keys %$h)."\n"; }
