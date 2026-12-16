#!/usr/bin/perl
# tiecmp.pl - same-pitch exactly-contiguous pairs per (file, rank) from notes.csv, compared with
# tie_ambiguity_pairs.csv; also the share of notes at large whose onset is a detected cadence tick.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
# cadence ticks per file: all rows, suspension rows, resolved-suspension rows
my (%cadAll, %cadSusp, %cadRes);
{ my ($fh, $ix) = openhdr("$res/cadences.csv");
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $tick, $ev, $susp) = @f[$ix->{File}, $ix->{Tick}, $ix->{Evaded}, $ix->{Susp}];
    $cadAll{$file}{$tick} = 1; if ($susp ne 'None') { $cadSusp{$file}{$tick} = 1; $cadRes{$file}{$tick} = 1 if $ev eq 'False' } } }
# last arrival per file (from spans)
my %lastEnd; { my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $e) = @f[$ix->{File}, $ix->{EndTick}]; $lastEnd{$file} = $e if !defined $lastEnd{$file} || $e > $lastEnd{$file} } }
# tie file per (file) count and per second onset
my (%tieFile, %tieKey);
{ my ($fh, $ix) = openhdr("$res/tie_ambiguity_pairs.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $voice, $on2) = @f[$ix->{File}, $ix->{Voice}, $ix->{SecondOnset}]; $tieFile{$file}++; $tieKey{"$file|$voice|$on2"}++ } }
my ($fh, $ix) = openhdr("$res/notes.csv");
my (%myFile, @prev, $pairs, $same, $sameInSpan, $sameNoSpanMovement, $sameAfterLast, %notFound, $nf);
my ($notes, $atAll, $atSusp, $atRes, $notesInSpan, $atAllInSpan) = (0,0,0,0,0,0);
my %pairsAt; # pairs whose second onset is a cadence tick, by kind
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
  my ($file, $voice, $rank, $on, $dur, $pitch) = @f[$ix->{File}, $ix->{Voice}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{Pitch}];
  $notes++; $atAll++ if $cadAll{$file}{$on}; $atSusp++ if $cadSusp{$file}{$on}; $atRes++ if $cadRes{$file}{$on};
  if (exists $lastEnd{$file} && $on < $lastEnd{$file}) { $notesInSpan++; $atAllInSpan++ if $cadAll{$file}{$on} }
  if (@prev && $prev[0] eq $file && $prev[1] == $rank) { $pairs++;
    if ($pitch == $prev[4] && $on == $prev[2] + $prev[3]) { $same++; $myFile{$file}++;
      $pairsAt{all}++ if $cadAll{$file}{$on}; $pairsAt{susp}++ if $cadSusp{$file}{$on}; $pairsAt{res}++ if $cadRes{$file}{$on};
      if (!exists $lastEnd{$file}) { $sameNoSpanMovement++ } elsif ($on >= $lastEnd{$file}) { $sameAfterLast++ } else { $sameInSpan++ }
      unless ($tieKey{"$file|$voice|$on"}) { $nf++; $notFound{$file}++ }
    } }
  @prev = ($file, $rank, $on, $dur, $pitch);
}
print "adjacent pairs (file,rank): $pairs; same-pitch contiguous: $same (", sprintf("%.2f%%", 100*$same/$pairs), "); of which in a span $sameInSpan, after the last arrival $sameAfterLast, in a boundary-less movement $sameNoSpanMovement\n";
print "pairs in tie file: ", eval { my $s = 0; $s += $_ for values %tieFile; $s }, "; my pairs not found in tie file (by file|voice|second onset): ", $nf // 0, " in ", scalar(keys %notFound), " files\n";
my $diffFiles = 0; for my $f (sort keys %myFile) { my $t = $tieFile{$f} // 0; if ($t != $myFile{$f}) { $diffFiles++; print "  $f: mine $myFile{$f} file $t\n" if $diffFiles <= 12 } }
print "files where counts differ: $diffFiles\n";
printf "second note at a cadence tick: all-cadence %d (%.2f%%), suspension %d (%.2f%%), resolved-suspension %d (%.2f%%)\n", $pairsAt{all}, 100*$pairsAt{all}/$same, $pairsAt{susp}, 100*$pairsAt{susp}/$same, $pairsAt{res}, 100*$pairsAt{res}/$same;
printf "notes at large whose onset is a cadence tick: all-cadence %.2f%%, suspension %.2f%%, resolved-suspension %.2f%% (n=%d); within spans only: %.2f%% (n=%d)\n", 100*$atAll/$notes, 100*$atSusp/$notes, 100*$atRes/$notes, $notes, 100*$atAllInSpan/$notesInSpan, $notesInSpan;
