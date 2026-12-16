# preps.pl — findings 13, 14, 15 from positional_suspension_preparations.csv (table 3), with a half-scale
# simulation of the motet's rows (bucket shift; sub-quarter gap rule).
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my $spans = load_spans();
my ($fh, $ix) = open_csv('positional_suspension_preparations.csv'); my @r;
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; push @r, { map { $_ => $f[$ix->{$_}] } keys %$ix } } close $fh;
my @written = grep { $_->{HiddenByRestrike} eq 'False' } @r; my @hidden = grep { $_->{HiddenByRestrike} eq 'True' } @r;
printf "rows %d: written %d, hidden-by-restrike %d; motet rows %d\n", scalar @r, scalar @written, scalar @hidden, scalar grep { $_->{File} =~ /$MOTET/ } @r;
sub shares { my ($lab, @g) = @_; my %c; $c{$_->{Entry}}++ for @g; my $n = @g || 1; printf "   %-22s n=%5d  sung-moving %.2f  sung-same-pitch %.2f  rest-entered %.2f  opening %.2f  | sung (moving+same) %.3f\n", $lab, scalar @g,
    map({ 100 * ($c{$_} // 0) / $n } 'sung-moving', 'sung-same-pitch', 'rest-entered', 'opening'), 100 * (($c{'sung-moving'} // 0) + ($c{'sung-same-pitch'} // 0)) / $n; return \%c }
print "== written reading\n"; shares('all', @written); shares('cadential', grep { $_->{Cadential} eq 'True' } @written); shares('body', grep { $_->{Cadential} eq 'False' } @written);
shares($_, grep { $_->{Group} eq $_ } @written) for 'outer-top', 'internal', 'outer-bottom';
print "== combined reading (written + hidden)\n"; my $c = shares('all', @r);
my $sung = $c->{'sung-moving'} + $c->{'sung-same-pitch'}; printf "   sung %d of %d = %.4f%%; rest-entered %d = %.4f%%; opening %d\n", $sung, scalar @r, 100 * $sung / @r, $c->{'rest-entered'}, 100 * $c->{'rest-entered'} / @r, $c->{opening} // 0;
print "== motet exclusion and half-scale simulation\n";
my @nomot = grep { $_->{File} !~ /$MOTET/ } @r; my %cm; $cm{$_->{Entry}}++ for @nomot; printf "   without the motet: sung %.4f%% (n=%d)\n", 100 * ($cm{'sung-moving'} + $cm{'sung-same-pitch'}) / @nomot, scalar @nomot;
# half scale: a rest of 192..383 ticks (one original crotchet) becomes a sub-quarter gap -> counts as no rest -> sung
my @mot = grep { $_->{File} =~ /$MOTET/ } @r; my %gap; for (@mot) { my $g = $_->{GapTicks}; $gap{ $g == 0 ? '0' : $g < 192 ? 'sub-quarter' : $g < 384 ? '192-383' : $g < 768 ? '384-767' : '768+' }{$_->{Entry}}++ }
for my $k (sort keys %gap) { print "   motet GapTicks $k: ", join(' ', map { "$_=$gap{$k}{$_}" } sort keys %{$gap{$k}}), "\n" }
my $flip = 0; for (@mot) { $flip++ if $_->{Entry} eq 'rest-entered' && $_->{GapTicks} >= 192 && $_->{GapTicks} < 384 } printf "   motet rest-entered rows with a one-crotchet rest (would read as sung at half scale): %d -> sung share would be %.4f%%\n", $flip, 100 * ($sung + $flip) / @r;
# cadential/body counts with the motet excluded
my ($cadm, $bodm) = (scalar(grep { $_->{Cadential} eq 'True' && $_->{File} =~ /$MOTET/ } @written), scalar(grep { $_->{Cadential} eq 'False' && $_->{File} =~ /$MOTET/ } @written)); print "   motet written rows: cadential $cadm, body $bodm\n";
print "== rest-entered share by position (combined reading)\n";
my (%dn, %dr, %bn, %br); for (@r) { if ($_->{Decile} ne '-1') { $dn{$_->{Decile}}++; $dr{$_->{Decile}}++ if $_->{Entry} eq 'rest-entered' } if ($_->{Bucket} ne '') { $bn{$_->{Bucket}}++; $br{$_->{Bucket}}++ if $_->{Entry} eq 'rest-entered' } }
print "   deciles: ", join(' ', map { sprintf '%.2f', 100 * ($dr{$_} // 0) / $dn{$_} } 0..9), "   (n: ", join(' ', map { $dn{$_} } 0..9), ")\n";
print "   buckets: ", join(' ', map { sprintf '%s=%.2f (%d/%d)', $_, 100 * ($br{$_} // 0) / $bn{$_}, $br{$_} // 0, $bn{$_} } '0-2', '2-4', '4-8', '8+'), "\n";
# half-scale: shift the motet's rows one bucket nearer (today's 2-4 -> 0-2, 4-8 -> 2-4, 8+ with distance < 16q -> 4-8)
my (%bn2, %br2); for (@r) { next if $_->{Bucket} eq ''; my $b = $_->{Bucket};
    if ($_->{File} =~ /$MOTET/) { my $sp = $spans->{$_->{File}}; my $i = span_S($sp, $_->{DissonanceTick}); my $dq = ($sp->[$i][1] - $_->{DissonanceTick}) / 192; $b = bucket($dq / 2) }
    $bn2{$b}++; $br2{$b}++ if $_->{Entry} eq 'rest-entered' }
print "   buckets with the motet at half scale: ", join(' ', map { sprintf '%s=%.2f (%d/%d)', $_, 100 * ($br2{$_} // 0) / $bn2{$_}, $br2{$_} // 0, $bn2{$_} } '0-2', '2-4', '4-8', '8+'), "\n";
my %mb; $mb{$_->{Bucket}}{$_->{Entry}}++ for grep { $_->{File} =~ /$MOTET/ } @r; for my $b (sort keys %mb) { print "   motet rows in today's bucket '$b': ", join(' ', map { "$_=$mb{$b}{$_}" } sort keys %{$mb{$b}}), "\n" }
# which tick is positioned? check that the Decile/Bucket follow the dissonance tick (done in boundary.pl); here the 2-4 cell listing
print "== the 49 preparations of the 2-4 bucket by entry class\n"; my %c24; $c24{$_->{Entry}}++ for grep { $_->{Bucket} eq '2-4' } @r; print "   ", join(' ', map { "$_=$c24{$_}" } sort keys %c24), "\n";
