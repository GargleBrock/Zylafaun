# motetpreps.pl — finding 15 follow-up: the motet's 57 preparation rows (decile, bucket, class, gap), and the
# decile-0 rest-entered count with and without them; finding 13: the motet's cadential/body rows.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my ($fh, $ix) = open_csv('positional_suspension_preparations.csv'); my (%d0, %d0m, @mot);
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; my $ismot = $f[$ix->{File}] =~ /$MOTET/;
    if ($f[$ix->{Decile}] eq '0') { $d0{n}++; $d0{r}++ if $f[$ix->{Entry}] eq 'rest-entered'; if ($ismot) { $d0m{n}++; $d0m{r}++ if $f[$ix->{Entry}] eq 'rest-entered' } }
    push @mot, [ @f[$ix->{Measure}, $ix->{DissonanceTick}, $ix->{GapTicks}, $ix->{Entry}, $ix->{Cadential}, $ix->{HiddenByRestrike}, $ix->{Decile}, $ix->{Bucket}] ] if $ismot }
close $fh;
printf "decile 0: rest-entered %d of %d = %.2f%%; motet's share of that: %d rest-entered of %d; without the motet %.2f%%\n", $d0{r}, $d0{n}, 100 * $d0{r} / $d0{n}, $d0m{r} // 0, $d0m{n} // 0, 100 * ($d0{r} - ($d0m{r} // 0)) / ($d0{n} - ($d0m{n} // 0));
print "motet rows (measure, tick, gap, entry, cadential, hidden, decile, bucket):\n"; print "   ", join(',', @$_), "\n" for @mot;
# in the old frame the arrival at 56064..58368 (12 quarters, span index 7) was below the floor: rows in it lose their decile
my $sp = load_spans(); my $m = (grep { /$MOTET/ } keys %$sp)[0]; my @s = @{$sp->{$m}}; my $short = (grep { $_->[2] == 12 } @s)[0];
my $in = grep { $_->[1] > $short->[0] && $_->[1] <= $short->[1] } @mot; print "motet rows positioned inside the 12-quarter span (would lose their decile at half scale): $in\n";
