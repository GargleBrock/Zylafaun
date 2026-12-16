#!/usr/bin/perl
# round-2 verifier `melodic-values`: station rules for the span census (finding 9), floor variant
# (= the CSV's census: the span holding the voice's first onset starts the count), both frames.
use strict; use warnings;
my $frame = shift // 'current';
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $Q = 192;
sub is_motet { return $_[0] !~ /\.krn$/ }
sub fmtq { my $q = $_[0] / $Q; return int($q) if $q == int($q); my $s = sprintf('%.3f', $q); $s =~ s/0+$//; return $s; }
my %arr;
open my $cf, '<', "$R/cadences.csv" or die $!;
{ my $h = <$cf>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @hc = split /,/, $h; my %ci; $ci{$hc[$_]} = $_ for 0..$#hc;
  while (<$cf>) { s/\r?\n$//; my @r = split /,/; my ($file,$tick,$ev,$susp) = @r[$ci{File},$ci{Tick},$ci{Evaded},$ci{Susp}];
    next unless $susp ne 'None' && $ev eq 'False'; my $m = is_motet($file); next if $m && $frame eq 'nomotet'; $tick /= 2 if $m && $frame eq 'half'; $arr{$file}{$tick} = 1; } }
close $cf;
my %ARR; $ARR{$_} = [ sort { $a <=> $b } keys %{$arr{$_}} ] for keys %arr;
my @ST = qw(arrival suspension approach body opening after-last-arrival);
sub next_arr_idx { my ($A,$t) = @_; my ($lo,$hi) = (0, scalar @$A); while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] > $t) { $hi = $m } else { $lo = $m+1 } } return $lo; }
sub station_at { my ($f,$t) = @_; my $A = $ARR{$f}; return 5 unless $A && @$A; return 4 if $t < $A->[0]; my $i = next_arr_idx($A,$t); return 5 if $i >= @$A; my $d = ($A->[$i] - $t)/$Q; return $d < 2 ? 0 : $d < 4 ? 1 : $d < 8 ? 2 : 3; }
sub station_segments { my ($f,$s,$e) = @_; my @acc = (0) x 6; my $A = $ARR{$f}; my $t = $s; if (!$A || !@$A) { $acc[5] = $e - $s; return @acc; }
  while ($t < $e) { my ($st,$end); if ($t < $A->[0]) { $st = 4; $end = $A->[0]; }
    else { my $i = next_arr_idx($A,$t); if ($i >= @$A) { $st = 5; $end = $e; } else { my $a = $A->[$i]; my $d = ($a - $t)/$Q;
        if ($d > 8) { $st = 3; $end = $a - 8*$Q } elsif ($d > 4) { $st = 2; $end = $a - 4*$Q } elsif ($d > 2) { $st = 1; $end = $a - 2*$Q } else { $st = 0; $end = $a } } }
    $end = $e if $end > $e; $acc[$st] += $end - $t; $t = $end; } return @acc; }
sub maj_order { my ($order, @acc) = @_; my ($best,$bv) = (-1,-1); for my $i (@$order) { if ($acc[$i] > $bv) { $bv = $acc[$i]; $best = $i } } return $best; }
my @RULES = qw(startopen majstart majfar majnear end);
my (%tot,%cell);
sub process_voice { my ($file,$on,$dur) = @_; my $n = @$on; return unless $n; my $first = $on->[0]; my $lastEnd = $on->[$n-1]+$dur->[$n-1];
  for my $L (384,768) { my $S0 = int($first/$L)*$L; my $E = ($lastEnd % $L) ? (int($lastEnd/$L)+1)*$L : $lastEnd; my $i = 0;
    for (my $s = $S0; $s < $E; $s += $L) { my $e = $s+$L; while ($i < $n && $on->[$i]+$dur->[$i] <= $s) { $i++ }
      my $pat = ''; my $cur = $s; my $j = $i;
      while ($j < $n && $on->[$j] < $e) { my $nend = $on->[$j]+$dur->[$j]; $nend = $e if $nend > $e;
        if ($on->[$j] < $s) { $pat .= 'H'.fmtq($nend-$s); $cur = $nend; } else { $pat .= 'R'.fmtq($on->[$j]-$cur) if $on->[$j] > $cur; $pat .= 'A'.fmtq($nend-$on->[$j]); $cur = $nend if $nend > $cur; } $j++; }
      $pat .= 'R'.fmtq($e-$cur) if $cur < $e;
      my @acc = station_segments($file,$s,$e); my $so = station_at($file,$s+1); my %r;
      $r{startopen} = $so; $r{majfar} = maj_order([5,4,3,2,1,0],@acc); $r{majnear} = maj_order([0,1,2,3,4,5],@acc); $r{end} = station_at($file,$e-1);
      { my @o = ($so, grep { $_ != $so } (5,4,3,2,1,0)); $r{majstart} = maj_order(\@o,@acc); }
      for my $k (@RULES) { $tot{$L}{$k}{$r{$k}}++; $cell{$L}{$k}{$r{$k}}{$pat}++; } } } }
open my $nf, '<', "$R/notes.csv" or die $!; { my $h = <$nf>; }
my $ck = ''; my $cfile = ''; my (@on,@dur);
while (<$nf>) { s/\r?\n$//; my @r = split /,/; my ($file,$voice,$rank,$pos,$on,$dur) = @r; my $m = is_motet($file); next if $m && $frame eq 'nomotet'; if ($m && $frame eq 'half') { $on /= 2; $dur /= 2; }
  my $k = "$file|$voice|$rank"; if ($k ne $ck) { process_voice($cfile,\@on,\@dur) if @on; @on=(); @dur=(); $ck=$k; $cfile=$file; } push @on,$on; push @dur,$dur; }
process_voice($cfile,\@on,\@dur) if @on; close $nf;
sub pc { my ($a,$b) = @_; return $b ? sprintf('%.2f',100*$a/$b) : 'n/a'; }
print "frame=$frame\n";
for my $L (384,768) { my $T = 0; $T += $_ for values %{$tot{$L}{startopen}}; print "L=$L spans=$T\n";
  for my $k (@RULES) { my $t = $tot{$L}{$k}; print "  rule=$k: ".join(' ', map { "$ST[$_]=".($t->{$_}//0) } 0..5)."\n";
    my $c = $cell{$L}{$k}; if ($L == 384) { printf "     arrival H2=%s%% (n=%d)  suspension A1A1=%s%%  body A1A1=%s%%\n", pc($c->{0}{H2}//0,$t->{0}//0), $t->{0}//0, pc($c->{1}{A1A1}//0,$t->{1}//0), pc($c->{3}{A1A1}//0,$t->{3}//0); }
    else { printf "     arrival H2A2=%d of %d = %s%%  suspension A4=%s%% (n=%d)\n", $c->{0}{H2A2}//0, $t->{0}//0, pc($c->{0}{H2A2}//0,$t->{0}//0), pc($c->{1}{A4}//0,$t->{1}//0), $t->{1}//0; } } }
