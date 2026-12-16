#!/usr/bin/perl
# round-2 verifier `melodic-values`: station shares of repetition runs and oscillation chains under the
# rule that reproduces the CSV labels (majority of ticks, ties -> the tied regime entered first), per frame
use strict; use warnings;
my $frame = shift // 'current';
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $Q = 192;
sub is_motet { return $_[0] !~ /\.krn$/ }
my %arr;
open my $cf, '<', "$R/cadences.csv" or die $!;
{ my $h = <$cf>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @hc = split /,/, $h; my %ci; $ci{$hc[$_]} = $_ for 0..$#hc;
  while (<$cf>) { s/\r?\n$//; my @r = split /,/; my ($file,$tick,$ev,$susp) = @r[$ci{File},$ci{Tick},$ci{Evaded},$ci{Susp}];
    next unless $susp ne 'None' && $ev eq 'False'; my $m = is_motet($file); next if $m && $frame eq 'nomotet'; $tick /= 2 if $m && $frame eq 'half'; $arr{$file}{$tick} = 1; } }
close $cf;
my %ARR; $ARR{$_} = [ sort { $a <=> $b } keys %{$arr{$_}} ] for keys %arr;
my @ST = qw(arrival suspension approach body opening after-last-arrival);
sub next_arr_idx { my ($A,$t) = @_; my ($lo,$hi) = (0, scalar @$A); while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] > $t) { $hi = $m } else { $lo = $m+1 } } return $lo; }
sub label { my ($f,$s,$e) = @_; my $A = $ARR{$f}; return 5 unless $A && @$A; my @acc = (0) x 6; my @ord; my %seen; my $t = $s;
  while ($t < $e) { my ($st,$end); if ($t < $A->[0]) { $st = 4; $end = $A->[0]; }
    else { my $i = next_arr_idx($A,$t); if ($i >= @$A) { $st = 5; $end = $e; } else { my $a = $A->[$i]; my $d = ($a - $t)/$Q;
        if ($d > 8) { $st = 3; $end = $a - 8*$Q } elsif ($d > 4) { $st = 2; $end = $a - 4*$Q } elsif ($d > 2) { $st = 1; $end = $a - 2*$Q } else { $st = 0; $end = $a } } }
    $end = $e if $end > $e; $acc[$st] += $end - $t; push @ord, $st unless $seen{$st}++; $t = $end; }
  my ($best,$bv) = (-1,-1); for my $i (@ord) { if ($acc[$i] > $bv) { $bv = $acc[$i]; $best = $i } } return $best; }
my (%rep,%osc,$nR,$nO);
sub process_voice { my ($file,$on,$dur,$pit) = @_; my $n = @$on; return unless $n;
  my @cont; for my $i (0..$n-2) { $cont[$i] = ($on->[$i+1] == $on->[$i] + $dur->[$i]) ? 1 : 0; } $cont[$n-1] = 0;
  { my $i = 0; while ($i < $n) { my $j = $i; while ($j < $n-1 && $cont[$j] && $pit->[$j+1] == $pit->[$i]) { $j++ }
      if ($j > $i) { $rep{label($file,$on->[$i],$on->[$j]+$dur->[$j])}++; $nR++; } $i = $j+1; } }
  { my $i = 0; while ($i < $n-1) { my $d = abs($pit->[$i+1]-$pit->[$i]);
      if ($cont[$i] && $d >= 1 && $d <= 2) { my $j = $i+1; while ($j < $n-1 && $cont[$j] && $pit->[$j+1] == $pit->[$j-1]) { $j++ }
        if ($j-$i+1 >= 4) { $osc{label($file,$on->[$i],$on->[$j]+$dur->[$j])}++; $nO++; $i = $j; } else { $i = $j } } else { $i++ } } } }
open my $nf, '<', "$R/notes.csv" or die $!; { my $h = <$nf>; }
my $ck = ''; my $cfile = ''; my (@on,@dur,@pit);
while (<$nf>) { s/\r?\n$//; my @r = split /,/; my ($file,$voice,$rank,$pos,$on,$dur,$pitch) = @r; my $m = is_motet($file); next if $m && $frame eq 'nomotet'; if ($m && $frame eq 'half') { $on /= 2; $dur /= 2; }
  my $k = "$file|$voice|$rank"; if ($k ne $ck) { process_voice($cfile,\@on,\@dur,\@pit) if @on; @on=(); @dur=(); @pit=(); $ck=$k; $cfile=$file; } push @on,$on; push @dur,$dur; push @pit,$pitch; }
process_voice($cfile,\@on,\@dur,\@pit) if @on; close $nf;
print "frame=$frame\nrepetition runs n=$nR: ".join(' ', map { sprintf('%s=%d(%.2f)', $ST[$_], $rep{$_}//0, 100*($rep{$_}//0)/$nR) } 0..5)."\n";
print "oscillation chains n=$nO: ".join(' ', map { sprintf('%s=%d(%.2f)', $ST[$_], $osc{$_}//0, 100*($osc{$_}//0)/$nO) } 0..5)."\n";
