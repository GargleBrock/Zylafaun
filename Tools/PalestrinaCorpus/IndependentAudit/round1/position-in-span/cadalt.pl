#!/usr/bin/perl
# cadalt.pl - section 13.1: boundary alternatives from cadences.csv, and the span boundaries
# in positional_spans.csv checked against the resolved suspension cadences.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
# file summary (first onset, end tick, ticks per bar)
my %fs; { my ($fh, $ix) = openhdr("$me/file_summary.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; $fs{$f[0]} = { first => $f[3], end => $f[4], tpb => $f[5] } } }
# cadences: per file, sets of ticks under each rule
my (%all, %susp, %suspres, %pf, %rows, %cross);
{ my ($fh, $ix) = openhdr("$res/cadences.csv");
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
    my ($file, $tick, $meas, $evaded, $susp, $phf) = @f[$ix->{File}, $ix->{Tick}, $ix->{Measure}, $ix->{Evaded}, $ix->{Susp}, $ix->{PhraseFinal}];
    $rows{all}++; $all{$file}{$tick} = $meas;
    $cross{"susp=" . ($susp ne 'None' ? 'yes' : 'no') . " evaded=$evaded"}++;
    if ($susp ne 'None') { $rows{susp}++; $susp{$file}{$tick} = $meas; if ($evaded eq 'False') { $rows{suspres}++; $suspres{$file}{$tick} = $meas } }
    if ($phf eq 'True') { $rows{pf}++; $pf{$file}{$tick} = $meas }
  } }
print "cadence rows: ", join(', ', map {"$_=$rows{$_}"} sort keys %rows), "\n";
print "cross: ", join('; ', map {"$_ => $cross{$_}"} sort keys %cross), "\n";
my $nfiles = scalar keys %fs;
for my $pair (['every detected cadence', \%all], ['suspension incl. evaded', \%susp], ['suspension not evaded', \%suspres], ['phrase-final', \%pf]) {
  my ($name, $h) = @$pair; my ($distinct, $withany, @spanmeas) = (0, 0);
  for my $file (keys %$h) { my @t = sort { $a <=> $b } keys %{$h->{$file}}; $distinct += @t; $withany++;
    for my $i (1..$#t) { push @spanmeas, $h->{$file}{$t[$i]} - $h->{$file}{$t[$i-1]} }
    # include the opening span (first onset to first boundary) measured in measures: skip, boundaries only
  }
  @spanmeas = sort { $a <=> $b } @spanmeas; my $med = @spanmeas ? $spanmeas[int(@spanmeas/2)] : 'n/a';
  my @ticks; # median span in quarters between consecutive distinct boundaries
  printf "%-26s distinct boundaries %d; per movement /1319 = %.1f, /%d movements with any = %.1f; median gap between boundaries %s measures (n=%d)\n",
    $name, $distinct, $distinct/1319, $withany, $distinct/$withany, $med, scalar @spanmeas;
}
# spans file check
my ($fh, $ix) = openhdr("$res/positional_spans.csv");
my (%spans, $n, $bad_contig, $bad_open, $bad_end, %endset, $openStartMismatch);
my %prevEnd;
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
  my ($file, $idx, $s, $e, $dq, $open) = @f[$ix->{File}, $ix->{Index}, $ix->{StartTick}, $ix->{EndTick}, $ix->{DurQuarters}, $ix->{Opening}];
  $n++;
  $bad_end++ unless exists $suspres{$file}{$e};
  $endset{$file}{$e} = 1;
  if ($open eq 'True') { $openStartMismatch++ unless $fs{$file} && $fs{$file}{first} == $s }
  else { $bad_contig++ unless defined $prevEnd{$file} && $prevEnd{$file} == $s }
  $prevEnd{$file} = $e;
  $bad_contig++ if ($e - $s) != $dq * 192;
}
my $missing = 0; for my $file (keys %suspres) { for my $t (keys %{$suspres{$file}}) { $missing++ unless $endset{$file}{$t} } }
print "spans: $n; EndTick not a resolved suspension arrival: ", $bad_end // 0, "; resolved suspension arrivals with no span ending there: $missing; opening spans not starting at first onset: ", $openStartMismatch // 0, "; contiguity/duration faults: ", $bad_contig // 0, "\n";
