#!/usr/bin/perl
# mixcmp.pl - compare positional_duration_mix.csv with my_duration_mix.csv (both bucket conventions)
# and print the table-1 / table-2 cells the document quotes.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $me  = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/position-in-span";
sub load { my $f = shift; open(my $fh, '<', $f) or die $!; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %r;
  while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my %row; @row{@c} = @f; $r{join '|', @row{qw(Reading Coordinate Cell Group Declamatory)}} = \%row } \%r }
my $minePath = $ARGV[0] // "$me/my_duration_mix_C.csv"; print "comparing $minePath\n";
my $file = load("$res/positional_duration_mix.csv"); my $mine = load($minePath);
my @num = qw(Notes SemibrevePlusPct MinimPct CrotchetPct QuaverPct MeanDurQ MinimSyncopePer100);
for my $bc ('bucketLE', 'bucketLT') {
  my (%maxd, $cells, $over, %overlist, $notesExact);
  for my $k (sort keys %$file) { my $r = $file->{$k}; my $mk = $k; $mk =~ s/\|bucket\|/|$bc|/; my $m = $mine->{$mk} or do { print "missing mine: $mk\n"; next }; $cells++;
    my $cellOver = 0; for my $c (@num) { my $d = abs($r->{$c} - $m->{$c}); $maxd{$c} = $d if !defined $maxd{$c} || $d > $maxd{$c}; $cellOver = 1 if $c =~ /Pct|Per100/ && $d > 0.1; $cellOver = 1 if $c eq 'MeanDurQ' && $d > 0.01 }
    $notesExact++ if $r->{Notes} == $m->{Notes};
    if ($cellOver) { $over++; $overlist{$k} = join ' ', map { "$_: file $r->{$_} mine $m->{$_}" } grep { abs($r->{$_} - $m->{$_}) > ($_ eq 'MeanDurQ' ? 0.01 : $_ eq 'Notes' ? 0 : 0.1) } @num } }
  print "== bucket convention $bc: $cells cells compared; note counts exact in $notesExact; cells with a share off by > 0.1 pp (or mean > 0.01): ", $over // 0, "\n";
  print "   max abs diff per column: ", join(' ', map { sprintf "%s=%.3f", $_, $maxd{$_} } @num), "\n";
  my $i = 0; for (sort keys %overlist) { print "   $_ => $overlist{$_}\n"; last if ++$i >= 30 } }
# print the All/included written rows of mine (LE and LT) and the file, for the table-1 comparison
for my $reading ('written', 'tie-merged') { print "== $reading, All, included (file | mine LE | mine LT)\n";
  for my $cell ((map { "decile|$_" } 0..9), (map { "bucket|$_" } '0-2', '2-4', '4-8', '8+')) { my ($co, $ce) = split /\|/, $cell;
    my $r = $file->{"$reading|$co|$ce|All|included"}; my $mLE = $mine->{"$reading|" . ($co eq 'bucket' ? 'bucketLE' : $co) . "|$ce|All|included"}; my $mLT = $mine->{"$reading|" . ($co eq 'bucket' ? 'bucketLT' : $co) . "|$ce|All|included"};
    printf "  %-5s %-4s file n=%-6d %5.2f %5.2f %5.2f %5.2f %.3f %5.2f | LE n=%-6d %5.2f %5.2f %5.2f %5.2f %.3f %5.2f | LT n=%-6d %5.2f %5.2f %5.2f %5.2f %.3f %5.2f\n", $co, $ce, map { @{$_}{@num} } $r, $mLE, $mLT } }
