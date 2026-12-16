#!/usr/bin/perl
# entcmp.pl - per-entry comparison of the file's Decile/Bucket (positional_entries.csv) with mine
# under both boundary conventions, to find the analyzer's rule for events at a span boundary tick.
use strict; use warnings;
my $res = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub openhdr { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n//; my @c = split /,/, $h; my %ix; $ix{$c[$_]} = $_ for 0..$#c; return ($fh, \%ix) }
my %spans; { my ($fh, $ix) = openhdr("$res/positional_spans.csv"); while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; push @{$spans{$f[$ix->{File}]}}, [$f[$ix->{StartTick}], $f[$ix->{EndTick}], $f[$ix->{BelowDecileFloor}] eq 'True' ? 1 : 0, $f[$ix->{Index}]] } }
$_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %spans;
sub bucket { my $d = shift; $d < 2 ? '0-2' : $d < 4 ? '2-4' : $d < 8 ? '4-8' : '8+' }
sub where { my ($sp, $t, $closedEnd) = @_;  # returns (index, decile, bucket) or ()
  return () if $t < $sp->[0][0]; return () if $closedEnd ? $t > $sp->[-1][1] : $t >= $sp->[-1][1];
  my ($lo, $hi) = (0, $#$sp); while ($lo < $hi) { my $m = int(($lo+$hi+1)/2); my $ok = $closedEnd ? $sp->[$m][0] < $t : $sp->[$m][0] <= $t; if ($ok) { $lo = $m } else { $hi = $m - 1 } }
  my $s = $sp->[$lo]; my $dec = $s->[2] ? -1 : int(10 * ($t - $s->[0]) / ($s->[1] - $s->[0])); $dec = 9 if $dec > 9; return ($lo, $dec, bucket(($s->[1] - $t) / 192)) }
my ($fh, $ix) = openhdr("$res/positional_entries.csv");
my (%tab, %ex, $n, %atBoundary);
while (<$fh>) { s/\r?\n//; my @f = split /,/, $_, -1; my ($file, $voice, $rank, $t, $dec, $bk, $open) = @f[$ix->{File}, $ix->{Voice}, $ix->{Rank}, $ix->{Tick}, $ix->{Decile}, $ix->{Bucket}, $ix->{MovementOpening}];
  my $sp = $spans{$file} or next; $n++;
  my @A = where($sp, $t, 0); my @B = where($sp, $t, 1);
  my $fileCell = "$dec/$bk"; my $cellA = @A ? "$A[1]/$A[2]" : "-1/"; my $cellB = @B ? "$B[1]/$B[2]" : "-1/";
  my $isBoundary = 0; for (@$sp) { $isBoundary = 1 if $_->[1] == $t } $isBoundary = 2 if $sp->[0][0] == $t;
  my $k = ($fileCell eq $cellA ? 'A' : '') . ($fileCell eq $cellB ? 'B' : ''); $k = 'neither' if $k eq '';
  $tab{"boundary=$isBoundary agrees-with=$k"}++;
  if ($k eq 'neither' || ($isBoundary == 1 && $k ne 'AB')) { my $key = "boundary=$isBoundary agrees-with=$k file=$fileCell A=$cellA B=$cellB"; $atBoundary{$key}++;
    push @{$ex{$key}}, "$file rank $rank tick $t open=$open" if @{$ex{$key} || []} < 2 } }
print "entries in span movements: $n\n", join("\n", map {"  $_ => $tab{$_}"} sort keys %tab), "\n";
print "boundary-tick patterns (file cell vs A=[start,end) vs B=(start,end]):\n";
for (sort { $atBoundary{$b} <=> $atBoundary{$a} } keys %atBoundary) { print "  $_ => $atBoundary{$_}\n    e.g. ", join('; ', @{$ex{$_}}), "\n" }
