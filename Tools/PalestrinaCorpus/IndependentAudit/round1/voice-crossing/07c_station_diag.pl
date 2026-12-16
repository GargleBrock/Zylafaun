#!/usr/bin/perl
# 07c_station_diag.pl -- which arrival set reproduces the Station column of crossing_episodes.csv?
# Candidates built from positional_spans.csv (section 13's spans) and from cadences.csv with several filters.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub openCsv { my ($name) = @_; open my $fh, '<', "$res/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
my %sets;   # setname -> file -> [sorted ticks]
{ my ($fh, $ix) = openCsv('positional_spans.csv');
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $sets{spans}{$v[$ix->{File}]}{$v[$ix->{EndTick}]}++; } close $fh; }
{ my ($fh, $ix) = openCsv('cadences.csv'); my %vals;
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; my $f = $v[$ix->{File}]; my $t = $v[$ix->{Tick}];
    my ($ev,$su,$fs,$pf,$mf) = @v[$ix->{Evaded},$ix->{Susp},$ix->{FullStop},$ix->{PhraseFinal},$ix->{MovementFinal}];
    $vals{FullStop}{$fs}++; $vals{PhraseFinal}{$pf}++; $vals{MovementFinal}{$mf}++;
    $sets{'cad:all'}{$f}{$t}++;
    $sets{'cad:not-evaded'}{$f}{$t}++ if $ev eq 'False';
    $sets{'cad:susp'}{$f}{$t}++ if $su ne 'None';
    $sets{'cad:susp,not-evaded'}{$f}{$t}++ if $su ne 'None' && $ev eq 'False';
    $sets{'cad:fullstop'}{$f}{$t}++ if $fs eq 'True';
    $sets{'cad:phrasefinal'}{$f}{$t}++ if $pf eq 'True';
    $sets{'cad:susp,not-evaded,or-fullstop'}{$f}{$t}++ if ($su ne 'None' && $ev eq 'False') || $fs eq 'True';
    $sets{'cad:not-evaded,fullstop-or-phrasefinal'}{$f}{$t}++ if $ev eq 'False' && ($fs eq 'True' || $pf eq 'True'); }
  close $fh;
  for my $k (sort keys %vals) { print "cadences.csv $k values: ", join(' ', map { "$_=$vals{$k}{$_}" } sort keys %{$vals{$k}}), "\n"; } }
my %A; for my $s (keys %sets) { for my $f (keys %{$sets{$s}}) { $A{$s}{$f} = [ sort { $a <=> $b } keys %{$sets{$s}{$f}} ]; } }
# spans vs susp,not-evaded
{ my ($same,$diff) = (0,0); for my $f (keys %{$A{spans}}) { my $x = join(',', @{$A{spans}{$f}}); my $y = join(',', @{$A{'cad:susp,not-evaded'}{$f} || []}); $x eq $y ? $same++ : $diff++; }
  print "files where span arrivals == (Susp != None, Evaded == False) cadence ticks: $same; differ: $diff\n"; }
sub regime { my ($Aref, $t, $mode) = @_;
  return 'after-last-arrival' unless $Aref && @$Aref;
  return 'after-last-arrival' if $t >= $Aref->[-1];
  my $next; for my $a (@$Aref) { if ($a > $t) { $next = $a; last; } }
  my $d = $next - $t;
  my $prox = $d <= 384 ? 'arrival' : $d <= 768 ? 'suspension' : $d <= 1536 ? 'approach' : 'body';
  return 'opening' if $t < $Aref->[0];
  return $prox; }
my ($fh, $ix) = openCsv('crossing_episodes.csv');
my (%ok, %tot, %conf, @rows);
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1;
  my ($f,$t,$dur,$st) = @v[$ix->{File},$ix->{StartTick},$ix->{DurTicks},$ix->{Station}];
  push @rows, [$f,$t,$dur,$st];
  for my $s (keys %A) { my $m = regime($A{$s}{$f}, $t, 0); $tot{$s}++; $ok{$s}++ if $m eq $st; $conf{$s}{$st}{$m}++;
    my $mm = regime($A{$s}{$f}, $t + int($dur/2), 0); $tot{"$s|midpoint"}++; $ok{"$s|midpoint"}++ if $mm eq $st; } }
close $fh;
print "\nmatch rate of the Station column by arrival set (start tick; opening wins; <= thresholds):\n";
printf "   %-50s %6d of %6d  %.2f%%\n", $_, $ok{$_}||0, $tot{$_}, 100*($ok{$_}||0)/$tot{$_} for sort { ($ok{$b}||0)/$tot{$b} <=> ($ok{$a}||0)/$tot{$a} } keys %tot;
my ($best) = sort { ($ok{$b}||0)/$tot{$b} <=> ($ok{$a}||0)/$tot{$a} } grep { !/midpoint/ } keys %A;
print "\nconfusion for best set '$best' (rows: CSV station -> my regime):\n";
for my $doc (sort keys %{$conf{$best}}) { print "   $doc -> ", join(', ', map { "$_=$conf{$best}{$doc}{$_}" } sort keys %{$conf{$best}{$doc}}), "\n"; }
# detail dump: first two files with mismatches under the spans set
my %shown; my $shownN = 0;
for my $r (@rows) { my ($f,$t,$dur,$st) = @$r; my $m = regime($A{spans}{$f}, $t, 0); next if $m eq $st; next if $shown{$f}; $shown{$f} = 1; last if ++$shownN > 2;
  print "\nDETAIL $f\n   span arrivals: ", join(' ', @{$A{spans}{$f} || []}), "\n   all cadence ticks: ", join(' ', @{$A{'cad:all'}{$f} || []}), "\n   susp,not-evaded: ", join(' ', @{$A{'cad:susp,not-evaded'}{$f} || []}), "\n";
  for my $r2 (grep { $_->[0] eq $f } @rows) { my $m2 = regime($A{spans}{$f}, $r2->[1], 0); printf "   episode tick %6d dur %5d CSV %-18s spans-reading %-18s %s\n", $r2->[1], $r2->[2], $r2->[3], $m2, $m2 eq $r2->[3] ? '' : '<-- differs'; } }
