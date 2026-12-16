#!/usr/bin/perl
# bndry.pl - for entries at an interior span boundary tick, cross-tabulate the analyzer's choice
# (ending span "B" = decile 9 / bucket 0-2, or next span "A" = decile 0 / bucket 8+) against the
# cadence row(s) at that tick and the entry's own fields, to find the rule.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my (%spans, %ends, %lastEnd);
{ my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $s, $e, $dq, $below) = @f[$ix->{File}, $ix->{StartTick}, $ix->{EndTick}, $ix->{DurQuarters}, $ix->{BelowDecileFloor}]; $ends{$file}{$e} = { dq => $dq, below => $below }; $spans{$file}{$s} = { dq => $dq, below => $below }; $lastEnd{$file} = $e if !defined $lastEnd{$file} || $e > $lastEnd{$file} } }
my %cad; { my ($fh, $ix) = openhdr("$res/cadences.csv"); my @keep = qw(Evaded Susp SuspLenQ CantizansVoice TenorizansVoice BassVoice ArrivalTied Ornament FullStop PhraseFinal MovementFinal KernelCount BassIsKernel Beat Sonority);
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my %r; $r{$_} = $f[$ix->{$_}] for @keep; push @{$cad{$f[$ix->{File}]}{$f[$ix->{Tick}]}}, \%r } }
# notes ending at t per file (voices sounding into the arrival), and notes starting at t
my (%endAt, %startAt); { my ($fh, $ix) = openhdr("$res/notes.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $rank, $on, $dur) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}]; next unless $ends{$file}; my $e = $on + $dur; $endAt{$file}{$e}{$rank} = 1 if $ends{$file}{$e}; $startAt{$file}{$on}{$rank} = 1 if $ends{$file}{$on} } }
my ($fh, $ix) = openhdr("$res/positional_entries.csv"); my %tab; my $n = 0;
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $voice, $rank, $group, $t, $rest, $rc, $imit, $open, $dec, $bk) = @f[$ix->{File}, $ix->{Voice}, $ix->{Rank}, $ix->{Group}, $ix->{Tick}, $ix->{RestTicks}, $ix->{RestClass}, $ix->{Imitative}, $ix->{MovementOpening}, $ix->{Decile}, $ix->{Bucket}];
  my $end = $ends{$file}{$t} or next; next if $t == $lastEnd{$file}; # interior boundary only
  my $choice = $bk eq '0-2' ? 'B(ending span)' : $bk eq '8+' ? 'A(next span)' : "other($dec/$bk)"; $n++;
  my $rows = $cad{$file}{$t} || []; my @res = grep { $_->{Susp} ne 'None' && $_->{Evaded} eq 'False' } @$rows;
  my $r = $res[0];
  my %feat = (
    'cadence rows at t' => scalar(@$rows), 'resolved rows at t' => scalar(@res), 'ArrivalTied' => $r->{ArrivalTied}, 'Ornament' => ($r->{Ornament} eq '' ? 'none' : $r->{Ornament}), 'FullStop' => $r->{FullStop}, 'PhraseFinal' => $r->{PhraseFinal},
    'KernelCount' => $r->{KernelCount}, 'BassIsKernel' => $r->{BassIsKernel}, 'SuspLenQ' => $r->{SuspLenQ}, 'Beat' => $r->{Beat}, 'Susp' => $r->{Susp},
    'entry voice is BassVoice' => ($r->{BassVoice} eq $voice ? 'yes' : 'no'), 'entry voice is Cantizans' => ($r->{CantizansVoice} eq $voice ? 'yes' : 'no'), 'entry voice is Tenorizans' => ($r->{TenorizansVoice} eq $voice ? 'yes' : 'no'),
    'RestClass' => $rc, 'Imitative' => $imit, 'MovementOpening' => $open, 'Group' => $group, 'ending span below floor' => $end->{below}, 'next span below floor' => ($spans{$file}{$t} ? $spans{$file}{$t}{below} : 'none'),
    'ending span DurQuarters>=32' => ($end->{dq} >= 32 ? 'yes' : 'no'), 'voices ending at t' => scalar(keys %{$endAt{$file}{$t} || {}}), 'voices starting at t' => scalar(keys %{$startAt{$file}{$t} || {}}),
    'some other voice also starts at t' => ((scalar(keys %{$startAt{$file}{$t} || {}}) > 1) ? 'yes' : 'no'), 'rank' => $rank, 'file kind' => ($file =~ /\.mid$/ ? 'midi' : 'kern'),
    'tick mod bar(1536)' => $t % 1536, 'rest quarters' => $rest / 192 );
  $tab{$_}{$feat{$_}}{$choice}++ for keys %feat }
print "interior-boundary entries: $n\n";
for my $f (sort keys %tab) { print "== $f\n"; for my $v (sort { ($tab{$f}{$b}{'A(next span)'} // 0) + ($tab{$f}{$b}{'B(ending span)'} // 0) <=> ($tab{$f}{$a}{'A(next span)'} // 0) + ($tab{$f}{$a}{'B(ending span)'} // 0) } keys %{$tab{$f}}) { my $h = $tab{$f}{$v}; my $tot = 0; $tot += $_ for values %$h; printf "   %-14s A=%-5d B=%-5d other=%-3d (A share %.0f%%)\n", $v, $h->{'A(next span)'} // 0, $h->{'B(ending span)'} // 0, $tot - ($h->{'A(next span)'} // 0) - ($h->{'B(ending span)'} // 0), 100*($h->{'A(next span)'} // 0)/$tot; last if $v eq (sort keys %{$tab{$f}})[-1] && 0 } }
