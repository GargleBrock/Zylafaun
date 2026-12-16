#!/usr/bin/perl
# §8.3 voice-subset sectioning from notes.csv under several readings of "active", and the same statistics from subset_spans.csv.
# Grid: sample points t = 192k (a quarter; the file's span boundaries are all multiples of 192), k >= 0, t < movement end (last release).
# Section = maximal run of samples with the same active set, ActiveCount < TotalVoices, >= 16 samples (two bars of 4/2 = 3,072 ticks).
# Span start = first sample, end = last sample + 192, so DurQuarters = number of samples — the convention the file's rows follow.
# Readings of ACTIVE at t, with H = 1536 (one 4/2 bar):
#   V1 overlap-closed : some note overlaps [t-H, t+H]
#   V2 overlap-open   : some note overlaps (t-H, t+H)
#   V3 onset-in-halo  : some note STARTS in [t-H, t+H]
#   V4 onset-or-sound : V3, or the voice sounds at t
#   V5 both-sides     : some note overlaps [t-H, t] AND some note overlaps [t, t+H] (the gap is bridged only when sound lies on both sides)
#   V6 = V1 on the grid t = 384k (offset 0)
use strict; use warnings;
my $res = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'NA' unless $n; return $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2; }
sub pctl { my ($p, @v) = @_; my @s = sort { $a <=> $b } @v; my $n = @s; my $nr = $s[int($p*$n + 0.999999) - 1]; my $x = $p*($n-1); my $lo = int($x); my $hi = $lo < $n-1 ? $lo+1 : $lo; my $li = $s[$lo] + ($x-$lo)*($s[$hi]-$s[$lo]); return $nr == $li ? "$nr" : "$nr (nearest-rank) / $li (interp)"; }
sub p { sprintf('%.2f%%', 100*shift) }
my $H = 1536; my $GRID = 192; my $MINSAMP = 3072/$GRID;   # grid of a quarter (192 ticks): the file's span boundaries are all multiples of 192
my @VAR = (['V1 overlap-closed',0], ['V2 overlap-open',0], ['V3 onset-in-halo',0], ['V4 onset-or-sound',0], ['V5 both-sides',0],
  ['V7 discrete: sounds at some sample within one bar of samples either side',0],
  ['V9a gap-bridging: sounding at t, or t in a rest shorter than or equal to one bar (<= 1536) between two notes',0],
  ['V9d gap-bridging (<= 1536), plus one-bar halo before the first note and after the last',0]);
# the file's rows, for matching
my (%fileRows, @dur, %rest2, %redu2, $c2, $cd2, %byfile); my $rows = 0;
open my $S, '<', "$res/subset_spans.csv" or die; my $h = <$S>;
while (<$S>) { chomp; tr/\r//d; next unless length; my @c; if (/^([^,]*),(\d+),(\d+),(\d+),(\d+),(\d+),([^,]*),(.*)$/) { @c = ($1,$2,$3,$4,$5,$6,$7,$8) } else { die "parse: $_" }
  my ($f,$st,$en,$dq,$ac,$tv,$ar,$rv) = @c; $rv =~ s/^"|"$//g; $rows++; push @dur, $dq; $redu2{"$ac-of-$tv"}++; $rest2{$_}++ for split /, /, $rv; push @{$byfile{$f}}, [$st, $ar]; $fileRows{"$f|$st|$en"} = 1; }
close $S;
my %R; my ($curf, %v, %name);
sub active { my ($var, $A, $t, $ptrs) = @_; # $ptrs: hashref of pointers per pointer-kind for this voice
  # p1: first note with off >= t-H ; p2: first note with off >= t ; p3: first note with on >= t-H ; p0: first note with off > t ; p1o: first note with off > t-H
  my $adv = sub { my ($k, $test) = @_; my $i = $ptrs->{$k} || 0; while ($i < @$A && $test->($A->[$i])) { $i++ } $ptrs->{$k} = $i; return $i; };
  if ($var =~ /^V1|^V6/) { my $i = $adv->('p1', sub { $_[0][1] < $t-$H }); return ($i < @$A && $A->[$i][0] <= $t+$H) ? 1 : 0; }
  if ($var =~ /^V2/) { my $i = $adv->('p1o', sub { $_[0][1] <= $t-$H }); return ($i < @$A && $A->[$i][0] < $t+$H) ? 1 : 0; }
  if ($var =~ /^V3/) { my $i = $adv->('p3', sub { $_[0][0] < $t-$H }); return ($i < @$A && $A->[$i][0] <= $t+$H) ? 1 : 0; }
  if ($var =~ /^V4/) { my $i = $adv->('p3', sub { $_[0][0] < $t-$H }); return 1 if $i < @$A && $A->[$i][0] <= $t+$H; my $j = $adv->('p0', sub { $_[0][1] <= $t }); return ($j < @$A && $A->[$j][0] <= $t) ? 1 : 0; }
  if ($var =~ /^V5/) { my $i = $adv->('p1', sub { $_[0][1] < $t-$H }); my $before = ($i < @$A && $A->[$i][0] <= $t); my $j = $adv->('p2', sub { $_[0][1] < $t }); my $after = ($j < @$A && $A->[$j][0] <= $t+$H); return ($before && $after) ? 1 : 0; }
  if ($var =~ /^V7/) { my $hs = $H/$GRID; for my $d (-$hs..$hs) { my $u = $t + $GRID*$d; my $k = "q$d"; my $i = $adv->($k, sub { $_[0][1] <= $u }); return 1 if $i < @$A && $A->[$i][0] <= $u; } return 0; }
  if ($var =~ /^V9(\w)/) { my $kind = $1; my $lim = $kind eq 'c' ? 3072 : 1536; my $i = $adv->('p0', sub { $_[0][1] <= $t }); # first note ending after t
    if ($i >= @$A) { return ($kind eq 'd' && $A->[-1][1] + $H >= $t) ? 1 : 0; } # after the last note
    return 1 if $A->[$i][0] <= $t; # sounding at t
    if ($i == 0) { return ($kind eq 'd' && $A->[0][0] - $H <= $t) ? 1 : 0; } # before the first note
    my $gap = $A->[$i][0] - $A->[$i-1][1]; return ($kind eq 'b' ? $gap < $lim : $gap <= $lim) ? 1 : 0; }
  die; }
sub flush { my $f = shift; return unless $f; my @ranks = sort { $a <=> $b } keys %v; @{$v{$_}} = sort { $a->[0] <=> $b->[0] } @{$v{$_}} for @ranks; my $tv = @ranks; my $fend = 0; for my $r (@ranks) { for (@{$v{$r}}) { $fend = $_->[1] if $_->[1] > $fend } }
  for my $vd (@VAR) { my ($var, $OFF) = @$vd; my $R = $R{$var} ||= {}; my @ptrs = map { {} } 1..$tv; my @runs; my ($prevKey, $runLen, $runStartK);
    for (my $k = 0; ; $k++) { my $t = $OFF + $GRID*$k; last if $t >= $fend; my $key = ''; my $n = 0;
      for my $i (0..$tv-1) { my $a = active($var, $v{$ranks[$i]}, $t, $ptrs[$i]); $key .= $a; $n += $a; }
      $R->{samples}++; if ($n == $tv) { $R->{full}++ } elsif ($n == $tv-1) { $R->{one}++ } else { $R->{two}++ }
      if (defined $prevKey && $key eq $prevKey) { $runLen++ } else { push @runs, [$prevKey, $runStartK, $runLen] if defined $prevKey; $prevKey = $key; $runStartK = $k; $runLen = 1; } }
    push @runs, [$prevKey, $runStartK, $runLen] if defined $prevKey;
    my $prevSec; for my $r (@runs) { my ($key,$k0,$len) = @$r; my $n = ($key =~ tr/1//); next if $n == $tv; next if $len < $MINSAMP;
      my $start = $OFF + $GRID*$k0; my $end = $OFF + $GRID*($k0+$len); my $dq = ($end-$start)/192; push @{$R->{dur}}, $dq; $R->{redu}{"$n-of-$tv"}++; $R->{match}++ if $fileRows{"$f|$start|$end"};
      for my $i (0..$tv-1) { next if substr($key,$i,1) eq '1'; $R->{rest}{lc $name{$ranks[$i]}}++ }
      if (defined $prevSec) { $R->{consec}++; $R->{consecDiff}++ if $key ne $prevSec } $prevSec = $key; } }
  %v = (); %name = (); }
open my $N, '<', "$res/notes.csv" or die; $h = <$N>;
while (<$N>) { chomp; tr/\r//d; next unless length; my @c = split /,/; my ($f,$voice,$rank,$on,$du) = @c[0,1,2,4,5]; if (defined $curf && $f ne $curf) { flush($curf) } $curf = $f; push @{$v{$rank}}, [$on, $on+$du]; $name{$rank} = $voice; }
flush($curf); close $N;
for my $vd (@VAR) { my $var = $vd->[0]; my $R = $R{$var}; my $s = $R->{samples}; my @d = @{$R->{dur}||[]};
  printf "\n%s: samples %d; full ensemble %s; one resting %s; two+ resting %s\n", $var, $s, p(($R->{full}||0)/$s), p(($R->{one}||0)/$s), p(($R->{two}||0)/$s);
  printf "  reduced sections %d (exactly matching a file row: %d of the file's %d); median %s q; p90 %s; max %d\n", scalar(@d), $R->{match}||0, $rows, median(@d), pctl(0.9,@d), (sort { $b <=> $a } @d)[0];
  print "  resting appearances: ", join(', ', map { "$_=$R->{rest}{$_}" } sort { $R->{rest}{$b} <=> $R->{rest}{$a} } keys %{$R->{rest}}), "\n";
  printf "  4-of-5 %d, 3-of-4 %d; consecutive reduced sections %d, different subset %d = %s\n", $R->{redu}{'4-of-5'}||0, $R->{redu}{'3-of-4'}||0, $R->{consec}||0, $R->{consecDiff}||0, p(($R->{consecDiff}||0)/($R->{consec}||1)); }
for my $f (keys %byfile) { my @s = sort { $a->[0] <=> $b->[0] } @{$byfile{$f}}; for my $i (1..$#s) { $c2++; $cd2++ if $s[$i][1] ne $s[$i-1][1] } }
my $under = grep { $_ < 16 } @dur;
printf "\nSUBSET_SPANS.CSV: rows %d (DurQuarters < 16: %d); median %s q; p90 %s; max %d\n", $rows, $under, median(@dur), pctl(0.9,@dur), (sort { $b <=> $a } @dur)[0];
print "resting appearances: ", join(', ', map { "$_=$rest2{$_}" } sort { $rest2{$b} <=> $rest2{$a} } keys %rest2), "\n";
print "reductions: ", join(', ', map { "$_=$redu2{$_}" } sort { $redu2{$b} <=> $redu2{$a} } keys %redu2), "\n";
printf "consecutive reduced sections: %d, different subset %d = %s\n", $c2, $cd2, p($cd2/$c2);
