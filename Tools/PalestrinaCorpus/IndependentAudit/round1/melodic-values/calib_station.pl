#!/usr/bin/perl
# calib_station.pl -- find the station definition (from cadences.csv) that reproduces the
# fusa dossier's Station and QuartersToArrival columns, so the main recomputation can state it.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub openrows { my ($name) = @_; open my $fh, '<', "$dir/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; chomp $h; $h =~ s/\r$//; my @c = split /,/, $h; return ($fh, \@c); }
# arrivals: suspension cadence, not evaded
my (%arr, %arrAll, %arrSusp);
{ my ($fh,$c) = openrows('cadences.csv'); my %ix; $ix{$c->[$_]} = $_ for 0..$#$c;
  while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1;
    my ($file,$t,$ev,$su) = @f[$ix{File},$ix{Tick},$ix{Evaded},$ix{Susp}];
    $arrAll{$file}{$t} = 1; $arrSusp{$file}{$t} = 1 if $su ne 'None';
    $arr{$file}{$t} = 1 if $su ne 'None' && $ev eq 'False'; } close $fh; }
my %A; for my $f (keys %arr) { $A{$f} = [ sort { $a <=> $b } keys %{$arr{$f}} ]; }
my $nArr = 0; $nArr += scalar(@{$A{$_}}) for keys %A; print "arrival ticks (susp, not evaded, distinct per file): $nArr over ", scalar(keys %A), " files\n";
sub nextArr { my ($list,$t,$strict) = @_; return undef unless $list; for my $a (@$list) { return $a if ($strict ? $a > $t : $a >= $t); } return undef; }
sub firstArr { my ($list) = @_; return $list && @$list ? $list->[0] : undef; }
# station rules
sub regime { my $d = shift; return $d < 2 ? 'arrival' : $d < 4 ? 'suspension' : $d < 8 ? 'approach' : 'body'; }
my ($fh,$c) = openrows('fusa_dossier.csv'); my %ix; $ix{$c->[$_]} = $_ for 0..$#$c;
my (%qmatch, %conf, %bl, @rowsk);
my $n = 0; my %qta_nonnum;
while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = split /,/, $l, -1; $n++;
  my ($file,$t,$st,$qta,$m,$b,$bc) = @f[$ix{File},$ix{Tick},$ix{Station},$ix{QuartersToArrival},$ix{Measure},$ix{Beat},$ix{BeatClass}];
  if ($m >= 2) { my $cand = ($t - ($b-1)*192)/($m-1); $bl{$file}{sprintf("%.0f",$cand)}++; }
  push @rowsk, [$file,$t,$st,$qta,$bc];
}
close $fh;
for my $variant ('ge','gt') {
  my $strict = $variant eq 'gt';
  my ($ok,$bad,$noarr,$noarr_dossier_nonnum) = (0,0,0,0); my %ex;
  for my $r (@rowsk) { my ($file,$t,$st,$qta) = @$r; my $a = nextArr($A{$file},$t,$strict);
    if (!defined $a) { $noarr++; $noarr_dossier_nonnum++ unless $qta =~ /^-?\d/ && $qta >= 0; next; }
    my $q = ($a-$t)/192; if ($qta =~ /^-?[\d.]+$/ && abs($q-$qta) < 0.001) { $ok++ } else { $bad++; $ex{"$st: mine=$q dossier=$qta"}++ if $bad <= 2000; } }
  print "QuartersToArrival check, next arrival $variant tick: match=$ok mismatch=$bad no-arrival-after=$noarr (dossier non-numeric/negative among those: $noarr_dossier_nonnum)\n";
  my @e = sort { $ex{$b} <=> $ex{$a} } keys %ex; print "   sample mismatches: $_ x$ex{$_}\n" for @e[0..($#e<5?$#e:5)];
}
# what does the dossier print for after-last-arrival?
{ my %v; for my $r (@rowsk) { $v{$r->[3]}++ if $r->[2] eq 'after-last-arrival'; } my @k = sort { $v{$b} <=> $v{$a} } keys %v; print "after-last-arrival QuartersToArrival values: ", join(", ", map { "$_ x$v{$_}" } @k[0..($#k<5?$#k:5)]), "\n"; }
# station rule variants
for my $op ('opening=before-first-arrival-any-distance','opening=before-first-arrival-and-d>=8','no-opening') {
  my %conf;
  for my $r (@rowsk) { my ($file,$t,$st) = @$r; my $a = nextArr($A{$file},$t,0); my $mine;
    if (!defined $a) { $mine = 'after-last-arrival'; }
    else { my $d = ($a-$t)/192; my $fa = firstArr($A{$file});
      if ($op eq 'opening=before-first-arrival-any-distance' && $t < $fa) { $mine = 'opening'; }
      elsif ($op eq 'opening=before-first-arrival-and-d>=8' && $t < $fa && $d >= 8) { $mine = 'opening'; }
      else { $mine = regime($d); } }
    $conf{$st}{$mine}++; }
  my ($agree,$tot) = (0,0); for my $s (keys %conf) { for my $m (keys %{$conf{$s}}) { $tot += $conf{$s}{$m}; $agree += $conf{$s}{$m} if $s eq $m; } }
  print "\nrule [$op]: agree $agree / $tot\n";
  for my $s (sort keys %conf) { print "  dossier $s -> ", join(", ", map { "$_=$conf{$s}{$_}" } sort keys %{$conf{$s}}), "\n"; }
}
# metric class check from bar lengths
{ my %barLen; for my $f (keys %bl) { my @c = sort { $bl{$f}{$b} <=> $bl{$f}{$a} } keys %{$bl{$f}}; $barLen{$f} = $c[0]; }
  my (%confA,%confB);
  for my $r (@rowsk) { my ($file,$t,$st,$qta,$bc) = @$r; my $L = $barLen{$file} || 1536; my $q = ($t % $L)/192;
    my $a = ($q == 0 || $q == 4) ? 'strong' : ($q == 2 || $q == 6) ? 'weak' : 'off';
    my $b = ($q == 0) ? 'strong' : ($L == 1152 && ($q == 2 || $q == 4)) ? 'weak' : ($q == 4) ? 'strong' : ($q == 2 || $q == 6) ? 'weak' : 'off';
    $confA{$bc}{$a}++; $confB{$bc}{$b}++; }
  print "\nmetric class A (strong q0,q4; weak q2,q6 in every bar length):\n"; for my $s (sort keys %confA) { print "  dossier $s -> ", join(", ", map { "$_=$confA{$s}{$_}" } sort keys %{$confA{$s}}), "\n"; }
  print "metric class B (3/2 bars: strong q0 only, weak q2,q4):\n"; for my $s (sort keys %confB) { print "  dossier $s -> ", join(", ", map { "$_=$confB{$s}{$_}" } sort keys %{$confB{$s}}), "\n"; }
  my %bls; $bls{$barLen{$_}}++ for keys %barLen; print "bar lengths among files with fusae: ", join(", ", map { "$_=$bls{$_}" } sort keys %bls), "\n"; }
