#!/usr/bin/perl
# susp.pl - table 3 from positional_suspension_preparations.csv, plus an independent re-classification
# of every preparation's entry from notes.csv (previous note in the same voice: gap and pitch).
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my (%rows, %prep, %hiddenPrepEqDiss, %gapVsEntry);
my (%T); # T{reading}{rowname}{entry}
{ my ($fh, $ix) = openhdr("$res/positional_suspension_preparations.csv");
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
    my ($file, $rank, $group, $diss, $po, $gap, $entry, $cad, $hidden, $dec, $bucket) = @f[$ix->{File}, $ix->{Rank}, $ix->{Group}, $ix->{DissonanceTick}, $ix->{PreparationOnset}, $ix->{GapTicks}, $ix->{Entry}, $ix->{Cadential}, $ix->{HiddenByRestrike}, $ix->{Decile}, $ix->{Bucket}];
    my @readings = ('combined'); push @readings, 'written' if $hidden eq 'False';
    $hiddenPrepEqDiss{ $po == $diss ? 'prep=diss' : 'prep<diss' }++ if $hidden eq 'True';
    $gapVsEntry{"$entry|gap=" . ($gap < 0 ? 'none' : $gap == 0 ? '0' : $gap < 192 ? 'sub-quarter' : '>=quarter')}++;
    for my $r (@readings) { $T{$r}{all}{$entry}++; $T{$r}{ $cad eq 'True' ? 'cadential' : 'body' }{$entry}++; $T{$r}{$group}{$entry}++;
      $T{$r}{"decile $dec"}{$entry}++; $T{$r}{"bucket " . ($bucket eq '' ? 'none' : $bucket)}{$entry}++ }
    push @{$prep{"$file|$rank|$po"}}, [$entry, $gap, $hidden, $diss];
  } }
print "hidden rows: preparation onset vs dissonance tick: ", join(' ', map {"$_=$hiddenPrepEqDiss{$_}"} sort keys %hiddenPrepEqDiss), "\n";
print "Entry vs GapTicks consistency: ", join('; ', map {"$_=$gapVsEntry{$_}"} sort keys %gapVsEntry), "\n";
for my $r ('written', 'combined') { print "== $r reading\n";
  for my $row ('all', 'cadential', 'body', 'outer-top', 'internal', 'outer-bottom') { my $h = $T{$r}{$row}; my $n = 0; $n += $_ for values %$h;
    printf "  %-13s n=%-6d sung-moving %.1f%%  sung-same-pitch %.1f%%  rest-entered %.1f%%  opening %.1f%%  | sung (moving+same) %.2f%%  rest %.2f%%\n", $row, $n, map({ 100*($h->{$_} // 0)/$n } 'sung-moving', 'sung-same-pitch', 'rest-entered', 'movement-opening'), 100*(($h->{'sung-moving'}//0)+($h->{'sung-same-pitch'}//0))/$n, 100*($h->{'rest-entered'}//0)/$n }
  my @dec; for my $d (0..9) { my $h = $T{$r}{"decile $d"}; my $n = 0; $n += $_ for values %$h; push @dec, sprintf "%.2f", 100*($h->{'rest-entered'}//0)/$n }
  my @buck; for my $b ('0-2', '2-4', '4-8', '8+', 'none') { my $h = $T{$r}{"bucket $b"} or next; my $n = 0; $n += $_ for values %$h; push @buck, sprintf "%s=%.2f%%(n=%d)", $b, 100*($h->{'rest-entered'}//0)/$n, $n }
  print "  rest-entered share by decile: @dec; by bucket: @buck\n" }
# independent re-classification from notes.csv
my ($fh, $ix) = openhdr("$res/notes.csv"); my @prev; my %cmp; my %found;
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1;
  my ($file, $rank, $on, $dur, $pitch) = @f[$ix->{File}, $ix->{Rank}, $ix->{OnTick}, $ix->{DurTicks}, $ix->{Pitch}];
  my $k = "$file|$rank|$on";
  if (my $list = $prep{$k}) { $found{$k} = 1;
    my ($myEntry, $myGap);
    if (@prev && $prev[0] eq $file && $prev[1] == $rank) { my $gap = $on - ($prev[2] + $prev[3]); $myGap = $gap;
      if ($gap >= 192) { $myEntry = 'rest-entered' } elsif ($pitch == $prev[4]) { $myEntry = 'sung-same-pitch' } else { $myEntry = 'sung-moving' } }
    else { $myEntry = 'movement-opening'; $myGap = -1 }
    for my $p (@$list) { my ($entry, $gap, $hidden) = @$p; $cmp{ $entry eq $myEntry ? 'entry-agrees' : "entry-differs: file=$entry mine=$myEntry" }++; $cmp{ $gap == $myGap ? 'gap-agrees' : 'gap-differs' }++;
      $cmp{'hidden-row: ' . ($entry eq $myEntry ? 'agrees' : "file=$entry mine=$myEntry")}++ if $hidden eq 'True' } }
  @prev = ($file, $rank, $on, $dur, $pitch);
}
my $nprep = 0; $nprep += scalar @{$prep{$_}} for keys %prep;
print "preparations: $nprep rows, ", scalar(keys %prep), " distinct (file,rank,onset); matched to a note: ", scalar(keys %found), "\n";
print "re-classification vs file: ", join('; ', map {"$_=$cmp{$_}"} sort keys %cmp), "\n";
