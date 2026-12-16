#!/usr/bin/perl
# 07d_station_variants.pl -- search for the station definition that reproduces the Station column:
# reference point (start / midpoint / end) x thresholds (<= / <) x which point decides 'opening' and 'after-last-arrival'.
# Arrivals = positional_spans.csv EndTick (= non-evaded suspension cadences, verified by 07c).
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub openCsv { my ($name) = @_; open my $fh, '<', "$res/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }
my %arr;
{ my ($fh, $ix) = openCsv('positional_spans.csv');
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $arr{$v[$ix->{File}]}{$v[$ix->{EndTick}]}++; } close $fh;
  for my $f (keys %arr) { $arr{$f} = [ sort { $a <=> $b } keys %{$arr{$f}} ]; } }
sub prox { my ($A, $t, $le, $geNext) = @_;
  my $next; for my $x (@$A) { if ($geNext ? $x >= $t : $x > $t) { $next = $x; last; } }
  return 'after-last-arrival' unless defined $next;
  my $d = $next - $t;
  return $le ? ($d <= 384 ? 'arrival' : $d <= 768 ? 'suspension' : $d <= 1536 ? 'approach' : 'body')
             : ($d <  384 ? 'arrival' : $d <  768 ? 'suspension' : $d <  1536 ? 'approach' : 'body'); }
sub regime { my ($f, $start, $dur, $point, $le, $geNext, $edgeByStart) = @_;
  my $A = $arr{$f}; return 'after-last-arrival' unless $A && @$A;
  my $t = $point eq 'start' ? $start : $point eq 'mid' ? $start + $dur/2 : $start + $dur;
  my $edge = $edgeByStart ? $start : $t;
  return 'after-last-arrival' if $edge >= $A->[-1];
  return 'opening' if $edge < $A->[0];
  return prox($A, $t, $le, $geNext); }
my ($fh, $ix) = openCsv('crossing_episodes.csv');
my (%ok, %tot, %conf);
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1;
  my ($f,$t,$dur,$st) = @v[$ix->{File},$ix->{StartTick},$ix->{DurTicks},$ix->{Station}];
  for my $point (qw(start mid end)) { for my $le (1,0) { for my $ge (0,1) { for my $eb (0,1) {
    my $k = sprintf('point=%-5s thresholds=%s nextArrival=%s edges-by=%s', $point, $le ? '<=' : '< ', $ge ? '>=t' : '> t', $eb ? 'start' : 'point');
    my $m = regime($f,$t,$dur,$point,$le,$ge,$eb); $tot{$k}++; $ok{$k}++ if $m eq $st; $conf{$k}{$st}{$m}++; } } } } }
close $fh;
my @ranked = sort { ($ok{$b}||0) <=> ($ok{$a}||0) } keys %tot;
printf "   %-60s %6d of %6d  %.2f%%\n", $_, $ok{$_}||0, $tot{$_}, 100*($ok{$_}||0)/$tot{$_} for @ranked;
my $best = $ranked[0];
print "\nconfusion for the best variant ($best): CSV station -> my regime\n";
for my $doc (sort keys %{$conf{$best}}) { print "   $doc -> ", join(', ', map { "$_=$conf{$best}{$doc}{$_}" } sort keys %{$conf{$best}{$doc}}), "\n"; }
