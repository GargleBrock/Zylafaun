#!/usr/bin/perl
# durmix.pl - recompute table 1 (duration mix), table 2 (minim syncope), the by-position
# crotchet-or-shorter line, table 4 (rests before entries) and table 7 (crotchet episodes)
# from notes.csv plus the span boundaries in positional_spans.csv.
# Writes my_duration_mix.csv in the shape of positional_duration_mix.csv (two bucket conventions)
# and prints the other results.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my %tpb; { my ($fh, $ix) = openhdr("$me/file_summary.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; $tpb{$f[0]} = $f[5] } }
# spans per file: sorted arrays of [start, end, below, declamatory]
my (%spans, %declMovement);
{ my ($fh, $ix) = openhdr("$res/positional_spans.csv");
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
    my ($file, $s, $e, $below, $decl) = @f[$ix->{File}, $ix->{StartTick}, $ix->{EndTick}, $ix->{BelowDecileFloor}, $ix->{Declamatory}];
    push @{$spans{$file}}, [$s, $e, $below eq 'True' ? 1 : 0, $decl eq 'True' ? 1 : 0]; $declMovement{$file} = 1 if $decl eq 'True' } }
$_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %spans;
# imitative flag of entries from positional_entries.csv, keyed file|rank|tick
my (%imit, %entRest);
{ my ($fh, $ix) = openhdr("$res/positional_entries.csv");
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my $k = join '|', @f[$ix->{File}, $ix->{Rank}, $ix->{Tick}]; $imit{$k} = $f[$ix->{Imitative}]; $entRest{$k} = $f[$ix->{RestTicks}] } }

sub durclass { my $d = shift; $d >= 768 ? 0 : $d >= 384 ? 1 : $d >= 192 ? 2 : 3 }  # semibreve+, minim, crotchet, quaver
# Which span does a note AT an arrival tick belong to?  $ENV{CONVENTION}:
#   A = [start, end): the next span (position 0); notes at the movement's last arrival are outside every span.
#   B = (start, end] (opening span [start, end]): the span that ends there (position 1, distance 0) --
#       the document's reading in 13.2 ("0-2 quarters ... the arrival note, held").
#   C = the analyzer's apparent lookup (verified on all 1,225 boundary-tick entries by bsearch.pl):
#       a binary search over CLOSED intervals [start, end] that returns the first span it visits that
#       contains the tick -- so a boundary tick lands in the ending span or the next one depending on
#       the search path, not on a rule.
my $CONV = $ENV{CONVENTION} // 'C';
sub locate { # returns (spanref, decile or -1, dist quarters) or () when outside every span
  my ($sp, $on) = @_;
  my $lo;
  if ($CONV eq 'A') { return () if $on >= $sp->[-1][1] || $on < $sp->[0][0];
    my $hi; ($lo, $hi) = (0, $#$sp); while ($lo < $hi) { my $mid = int(($lo + $hi + 1) / 2); if ($sp->[$mid][0] <= $on) { $lo = $mid } else { $hi = $mid - 1 } } }
  elsif ($CONV eq 'B') { return () if $on > $sp->[-1][1] || $on < $sp->[0][0];
    my $hi; ($lo, $hi) = (0, $#$sp); while ($lo < $hi) { my $mid = int(($lo + $hi + 1) / 2); if ($sp->[$mid][0] < $on) { $lo = $mid } else { $hi = $mid - 1 } } }
  else { my ($l, $h) = (0, $#$sp); my $found = -1;
    while ($l <= $h) { my $m = ($l + $h) >> 1; if ($on >= $sp->[$m][0] && $on <= $sp->[$m][1]) { $found = $m; last } if ($on < $sp->[$m][0]) { $h = $m - 1 } else { $l = $m + 1 } }
    return () if $found < 0; $lo = $found }
  my $s = $sp->[$lo]; my $dec = $s->[2] ? -1 : int(10 * ($on - $s->[0]) / ($s->[1] - $s->[0])); $dec = 9 if $dec > 9;
  return ($s, $dec, ($s->[1] - $on) / 192);
}
sub bucketLE { my $d = shift; $d <= 2 ? '0-2' : $d <= 4 ? '2-4' : $d <= 8 ? '4-8' : '8+' }
sub bucketLT { my $d = shift; $d < 2 ? '0-2' : $d < 4 ? '2-4' : $d < 8 ? '4-8' : '8+' }

my %acc;  # $acc{reading}{coord}{cell}{group}{declset} = [n, c0, c1, c2, c3, sumdur, syncAnalyzer, syncStated]
sub add { my ($reading, $coord, $cell, $group, $declset, $cls, $dur, $sync) = @_;
  for my $g ('All', $group) { for my $ds (@$declset) { my $a = $acc{$reading}{$coord}{$cell}{$g}{$ds} //= [0,0,0,0,0,0,0,0]; $a->[0]++; $a->[1+$cls]++; $a->[5] += $dur; $a->[6] += $sync->[0]; $a->[7] += $sync->[1] } } }
# Two syncope definitions, both "onset on a weak minim":
#   analyzer's (reproduces positional_duration_mix.csv exactly): the note is a semibreve or longer (>= 768 ticks)
#   stated (13.3 / 5: "lasting across the strong one that follows"): the note lasts past the next strong minim (> 384 ticks),
#   which also admits the dotted minim.
sub syncope { my ($file, $beat, $dur, $tb) = @_;
  return [0,0] if $beat != int($beat); my $q = $beat - 1; return [0,0] if $q % 2; # minim positions only
  my $strong = ($tb == 1536) ? ($q == 0 || $q == 4) : ($q == 0);
  return [0,0] if $strong; return [ $dur >= 768 ? 1 : 0, $dur > 384 ? 1 : 0 ] }

my (%episodes, %epiMed, %entries, @entryRest, %entryRestBy, %entryDecile, %entryWhere, %restClassCmp, %entryStatus);
my ($nfiles, $tail, $noSpanNotes, $anomaly, $notesInSpans) = (0,0,0,0,0);
my %epiFile; my ($epiAll, $epiInSpan) = (0, 0);
my $curFile = ''; my @cur;
sub process_file {
  my ($file, $notes) = @_;  # notes: rows [rank, position, on, dur, pitch, beat, phrase]
  my $sp = $spans{$file}; my $tb = $tpb{$file};
  my @declset = ('included'); push @declset, 'excluded' unless $declMovement{$file};
  my %byrank; push @{$byrank{$_->[0]}}, $_ for @$notes;
  for my $rank (sort { $a <=> $b } keys %byrank) {
    my @v = sort { $a->[2] <=> $b->[2] } @{$byrank{$rank}};
    # --- written reading
    my $prevEnd; my $prevPhrase;
    for my $i (0..$#v) { my $nt = $v[$i]; my ($pos, $on, $dur, $beat, $phrase) = @$nt[1,2,3,5,6];
      # entries (table 4): first note of a phrase
      if (!defined $prevPhrase || $phrase != $prevPhrase) {
        my $rest = defined $prevEnd ? $on - $prevEnd : -1;
        my $cls = $rest < 0 ? 'movement-opening' : $rest <= 384 ? '<=minim' : $rest <= 768 ? 'semibreve' : $rest <= 1536 ? 'breve' : 'longer';
        my $k = "$file|$rank|$on"; my $im = $imit{$k};
        if (defined $im) { $entryStatus{matched}++; $restClassCmp{ ($entRest{$k} == ($rest < 0 ? 0 : $rest)) ? 'rest-agrees' : 'rest-differs' }++ } else { $entryStatus{'not-in-entries-file'}++ }
        my $where; my ($s, $dec, $dist);
        if ($sp) { ($s, $dec, $dist) = locate($sp, $on); $where = $s ? 'in-span' : ($on >= $sp->[-1][1] ? 'after-last-arrival' : 'before-first-span') } else { $where = 'no-span-movement' }
        $entryWhere{$where}++;
        if (defined $im) { $entries{$cls}{all}++; $entries{$cls}{ $im eq 'True' ? 'imitative' : 'free' }++;
          if ($rest >= 0) { push @{$entryRestBy{all}}, $rest; push @{$entryRestBy{ $im eq 'True' ? 'imitative' : 'free' }}, $rest }
          if ($s && $dec >= 0) { $entryDecile{$dec}++ } }
      }
      $prevPhrase = $phrase; $prevEnd = $on + $dur;
      next unless $sp;
      my ($s, $dec, $dist) = locate($sp, $on);
      if (!$s) { if ($on >= $sp->[-1][1]) { $tail++ } else { $anomaly++ } next }
      $epiFile{atLastEnd}++ if $on == $sp->[-1][1];
      $notesInSpans++;
      my $cls = durclass($dur); my $sy = syncope($file, $beat, $dur, $tb);
      add('written', 'decile', $dec, $pos, \@declset, $cls, $dur / 192, $sy) if $dec >= 0;
      add('written', 'bucketLE', bucketLE($dist), $pos, \@declset, $cls, $dur / 192, $sy);
      add('written', 'bucketLT', bucketLT($dist), $pos, \@declset, $cls, $dur / 192, $sy);
    }
    # --- crotchet episodes (written reading): maximal runs of >= 3 consecutive notes within one phrase, each <= 192 ticks
    my $i = 0;
    while ($i <= $#v) {
      if ($v[$i][3] <= 192) { my $j = $i; while ($j + 1 <= $#v && $v[$j+1][3] <= 192 && $v[$j+1][6] == $v[$i][6]) { $j++ }
        my $len = $j - $i + 1;
        if ($len >= 3) { my $on = $v[$i][2]; my $sumdur = 0; $sumdur += $v[$_][3] for $i..$j; my $spanq = ($v[$j][2] + $v[$j][3] - $on) / 192;
          $epiAll++; push @{$epiMed{notes}}, $len; push @{$epiMed{sumq}}, $sumdur / 192; push @{$epiMed{spanq}}, $spanq;
          if ($sp) { my ($s, $dec, $dist) = locate($sp, $on);
            if ($s) { $epiInSpan++; $episodes{group}{$v[$i][1]}++; $episodes{group}{All}++;
              $episodes{decile}{$dec}++ if $dec >= 0; $episodes{bucketLE}{bucketLE($dist)}++; $episodes{bucketLT}{bucketLT($dist)}++ }
            else { $episodes{outside}++ } } else { $episodes{outside}++; $episodes{noSpanMovement}++ } }
        $i = $j + 1 } else { $i++ }
    }
    next unless $sp;
    # --- tie-merged reading: merge same-pitch exactly contiguous chains
    my @m; for my $nt (@v) { if (@m && $m[-1][4] == $nt->[4] && $m[-1][2] + $m[-1][3] == $nt->[2]) { $m[-1][3] += $nt->[3] } else { push @m, [@$nt] } }
    for my $nt (@m) { my ($pos, $on, $dur, $beat) = @$nt[1,2,3,5];
      my ($s, $dec, $dist) = locate($sp, $on); next unless $s;
      my $cls = durclass($dur); my $sy = syncope($file, $beat, $dur, $tb);
      add('tie-merged', 'decile', $dec, $pos, \@declset, $cls, $dur / 192, $sy) if $dec >= 0;
      add('tie-merged', 'bucketLE', bucketLE($dist), $pos, \@declset, $cls, $dur / 192, $sy);
      add('tie-merged', 'bucketLT', bucketLT($dist), $pos, \@declset, $cls, $dur / 192, $sy);
    }
  }
}
my ($fh, $ix) = openhdr("$res/notes.csv");
my %seen;
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
  my ($file, $rank, $pos, $on, $dur, $pitch, $beat, $phrase) = @f[$ix->{File}, $ix->{Rank}, $ix->{Position}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{Pitch}, $ix->{Beat}, $ix->{PhraseIndex}];
  if ($file ne $curFile) { process_file($curFile, \@cur) if @cur; @cur = (); $curFile = $file; $nfiles++; die "file $file not contiguous" if $seen{$file}++ }
  push @cur, [$rank, $pos, $on, $dur, $pitch, $beat, $phrase];
}
process_file($curFile, \@cur) if @cur;
print "convention: $CONV; files $nfiles; notes in spans $notesInSpans (of which at the last arrival tick ", $epiFile{atLastEnd} // 0, "); after last arrival $tail; anomalies (before first span) $anomaly\n";
print "episodes in the boundary-less movements: ", $episodes{noSpanMovement} // 0, "\n";
# write my mix file
open(my $o, '>', "$me/my_duration_mix_$CONV.csv") or die $!;
print $o "Reading,Coordinate,Cell,Group,Declamatory,Notes,SemibrevePlusPct,MinimPct,CrotchetPct,QuaverPct,MeanDurQ,MinimSyncopePer100,MinimSyncopeStatedPer100\n";
for my $reading ('written', 'tie-merged') { for my $coord ('decile', 'bucketLE', 'bucketLT') {
  my @cells = $coord eq 'decile' ? (0..9) : ('0-2', '2-4', '4-8', '8+');
  for my $group ('All', 'outer-top', 'internal', 'outer-bottom') { for my $ds ('included', 'excluded') { for my $cell (@cells) {
    my $a = $acc{$reading}{$coord}{$cell}{$group}{$ds} or next; my $n = $a->[0];
    printf $o "%s,%s,%s,%s,%s,%d,%.2f,%.2f,%.2f,%.2f,%.3f,%.2f,%.2f\n", $reading, $coord, $cell, $group, $ds, $n, 100*$a->[1]/$n, 100*$a->[2]/$n, 100*$a->[3]/$n, 100*$a->[4]/$n, $a->[5]/$n, 100*$a->[6]/$n, 100*$a->[7]/$n } } } } }
close $o;
# crotchet-or-shorter by position per decile (written, included)
for my $g ('outer-top', 'internal', 'outer-bottom') { my @sh; my $n = 0; for my $d (0..9) { my $a = $acc{written}{decile}{$d}{$g}{included}; push @sh, sprintf("%.1f", 100*($a->[3]+$a->[4])/$a->[0]); $n += $a->[0] } print "crotchet-or-shorter $g (n=$n): @sh\n" }
# table 7
sub median { my @s = sort { $a <=> $b } @{$_[0]}; my $n = @s; $n % 2 ? $s[($n-1)/2] : ($s[$n/2-1] + $s[$n/2]) / 2 }
printf "episodes: %d in all, %d inside spans, %d outside; median notes %s, median quarters (sum of durations) %s, (first onset to last end) %s\n", $epiAll, $epiInSpan, $episodes{outside} // 0, median($epiMed{notes}), median($epiMed{sumq}), median($epiMed{spanq});
print "episodes per 100 notes, deciles: ", join(' ', map { sprintf "%.1f", 100*($episodes{decile}{$_} // 0)/$acc{written}{decile}{$_}{All}{included}[0] } 0..9), "\n";
for my $bc ('bucketLE', 'bucketLT') { print "episodes per 100 notes, $bc: ", join(' ', map { sprintf "%s=%.1f", $_, 100*($episodes{$bc}{$_} // 0)/$acc{written}{$bc}{$_}{All}{included}[0] } '0-2', '2-4', '4-8', '8+'), "\n" }
for my $g ('outer-top', 'internal', 'outer-bottom', 'All') { my $n = 0; $n += $acc{written}{bucketLE}{$_}{$g}{included}[0] for '0-2', '2-4', '4-8', '8+'; printf "episodes per 100 notes, %s: %.2f (episodes %d / notes %d)\n", $g, 100*$episodes{group}{$g}/$n, $episodes{group}{$g}, $n }
print "episode decile counts: ", join(' ', map { "$_=" . ($episodes{decile}{$_} // 0) } 0..9), "; bucketLE: ", join(' ', map { "$_=" . ($episodes{bucketLE}{$_} // 0) } '0-2','2-4','4-8','8+'), "\n";
# table 4
print "entries: ", join('; ', map {"$_=$entryStatus{$_}"} sort keys %entryStatus), "; where: ", join(' ', map {"$_=$entryWhere{$_}"} sort keys %entryWhere), "; rest vs file: ", join(' ', map {"$_=$restClassCmp{$_}"} sort keys %restClassCmp), "\n";
for my $set ('all', 'imitative', 'free') { my $n = 0; $n += $entries{$_}{$set} // 0 for keys %entries;
  print "entries $set n=$n: ", join(' ', map { sprintf "%s=%.1f%%", $_, 100*($entries{$_}{$set} // 0)/$n } '<=minim', 'semibreve', 'breve', 'longer', 'movement-opening'), sprintf("; median rest (non-opening) %.1f quarters", median($entryRestBy{$set}) / 192), "\n" }
my $ne = 0; $ne += $_ for values %entryDecile; print "entry decile shares (n=$ne): ", join(' ', map { sprintf "%.1f", 100*($entryDecile{$_} // 0)/$ne } 0..9), "\n";
