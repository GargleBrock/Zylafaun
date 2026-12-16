#!/usr/bin/perl
# 05_station_def.pl -- which station-regime definition reproduces the Station column of crossing_episodes.csv?
# Spans from positional_spans.csv (section 13's inter-cadence spans); arrivals = span EndTick.
# Independent audit, round 1, auditor "voice-crossing".
use strict; use warnings;
my $res = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub openCsv { my ($name) = @_; open my $fh, '<', "$res/$name" or die "$name: $!";
  my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix); }

my (%arr, %open, %spanStart, %spanFiles, $nspans);
my ($fh, $ix) = openCsv('positional_spans.csv');
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1; $nspans++;
  my ($f,$s,$e,$op) = @v[$ix->{File},$ix->{StartTick},$ix->{EndTick},$ix->{Opening}];
  push @{$arr{$f}}, $e; $spanFiles{$f}++; $spanStart{$f}{$s}++;
  $open{$f} = [$s,$e] if $op eq 'True'; }
close $fh;
for (keys %arr) { my %u; @{$arr{$_}} = sort { $a <=> $b } grep { !$u{$_}++ } @{$arr{$_}}; }
printf "spans %d over %d files (doc 13.1: 9,804 over 1,276); files with an Opening span %d\n", $nspans, scalar(keys %spanFiles), scalar(keys %open);
# do consecutive spans abut (start of span k+1 == end of span k)?
my ($abut, $nonabut) = (0,0);
for my $f (keys %arr) { my @a = @{$arr{$f}}; for my $i (0..$#a-1) { if ($spanStart{$f}{$a[$i]}) { $abut++ } else { $nonabut++ } } }
print "arrival ticks that also start the next span: $abut; that do not: $nonabut\n";
# cross-check against cadences.csv (Susp true, not evaded)
($fh, $ix) = openCsv('cadences.csv');
my (%cad, %vals);
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1;
  $vals{Susp}{$v[$ix->{Susp}]}++; $vals{Evaded}{$v[$ix->{Evaded}]}++;
  $cad{$v[$ix->{File}]}{$v[$ix->{Tick}]}++ if $v[$ix->{Susp}] eq 'True' && $v[$ix->{Evaded}] eq 'False'; }
close $fh;
print "cadences.csv Susp values: ", join(' ', map { "$_=$vals{Susp}{$_}" } sort keys %{$vals{Susp}}), "; Evaded values: ", join(' ', map { "$_=$vals{Evaded}{$_}" } sort keys %{$vals{Evaded}}), "\n";
my ($same, $diff, $onlyCad) = (0,0,0);
for my $f (keys %arr) { my $a = join(',', @{$arr{$f}}); my $c = join(',', sort { $a <=> $b } keys %{$cad{$f}||{}}); if ($a eq $c) { $same++ } else { $diff++ } }
for my $f (keys %cad) { $onlyCad++ unless $arr{$f}; }
print "files where span arrivals == non-evaded suspension cadence ticks: $same; differ: $diff; files with such cadences but no spans: $onlyCad\n";

sub regime { my ($f, $t, $openWins, $le) = @_;
  my $A = $arr{$f}; return 'no-arrivals' unless $A && @$A;
  return 'after-last-arrival' if $t >= $A->[-1];
  my $next; for my $a (@$A) { if ($a > $t) { $next = $a; last; } }
  my $d = $next - $t;
  my $prox = $le ? ($d <= 384 ? 'arrival' : $d <= 768 ? 'suspension' : $d <= 1536 ? 'approach' : 'body')
                 : ($d <  384 ? 'arrival' : $d <  768 ? 'suspension' : $d <  1536 ? 'approach' : 'body');
  if ($t < $A->[0]) { return $openWins ? 'opening' : ($prox eq 'body' ? 'opening' : $prox); }
  return $prox; }

($fh, $ix) = openCsv('crossing_episodes.csv');
my (%conf, %noArr, $n);
while (my $l = <$fh>) { $l =~ s/\r?\n$//; next if $l eq ''; my @v = split /,/, $l, -1;
  my ($f,$t,$st,$kind,$dur) = @v[$ix->{File},$ix->{StartTick},$ix->{Station},$ix->{PairKind},$ix->{DurTicks}];
  $n++;
  for my $ow (1,0) { for my $le (1,0) { my $m = regime($f,$t,$ow,$le); $conf{"openWins=$ow le=$le"}{$st}{$m}++; } }
  # also: station by the episode's END tick, in case the analyzer classified there
  my $me = regime($f,$t+$dur,1,1); $conf{"END-tick openWins=1 le=1"}{$st}{$me}++;
  $noArr{$st}++ unless $arr{$f} && @{$arr{$f}}; }
close $fh;
print "\nepisodes in files without any span/arrival, by Station column: ", join(' ', map { "$_=$noArr{$_}" } sort keys %noArr), "\n";
for my $var (sort keys %conf) { my ($ok,$tot) = (0,0);
  for my $doc (keys %{$conf{$var}}) { for my $m (keys %{$conf{$var}{$doc}}) { my $c = $conf{$var}{$doc}{$m}; $tot += $c; $ok += $c if $doc eq $m; } }
  printf "\n== variant %s: %d of %d episodes classified as the CSV does (%.2f%%)\n", $var, $ok, $tot, 100*$ok/$tot;
  for my $doc (sort keys %{$conf{$var}}) { print "   CSV $doc -> ", join(', ', map { "$_=$conf{$var}{$doc}{$_}" } sort keys %{$conf{$var}{$doc}}), "\n"; } }
