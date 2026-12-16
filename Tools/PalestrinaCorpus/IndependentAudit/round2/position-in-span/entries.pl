# entries.pl — findings 16 and 17 from positional_entries.csv (table 4): imitative/free split, rest-class
# shares, medians under several conventions, decile shares; with and without the motet.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
our ($MOTET);
my ($fh, $ix) = open_csv('positional_entries.csv');
my (%n, %cls, %rest, %dec, %decn, %bk);
my @rows;
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; push @rows, [ $f[$ix->{File}], $f[$ix->{RestTicks}], $f[$ix->{RestClass}], $f[$ix->{Imitative}], $f[$ix->{MovementOpening}], $f[$ix->{Decile}], $f[$ix->{Bucket}] ] }
close $fh;
sub median { my @s = sort { $a <=> $b } @_; my $n = @s; return 'n/a' unless $n; my $lo = $s[int(($n - 1) / 2)]; my $hi = $s[int($n / 2)];
    return sprintf('lower %s upper %s mean %.2f', $lo, $hi, ($lo + $hi) / 2) }
for my $scope ('all 1,276 movements', 'motet excluded') {
    my @r = $scope =~ /excluded/ ? grep { $_->[0] !~ /$MOTET/ } @rows : @rows;
    print "== $scope: ", scalar(@r), " entries\n";
    my %c; $c{$_->[3]}++ for @r; print "   Imitative True ", $c{True} // 0, "  False ", $c{False} // 0, "\n";
    for my $grp (['all', sub { 1 }], ['imitative', sub { $_[0][3] eq 'True' }], ['free', sub { $_[0][3] eq 'False' }]) { my ($lab, $sel) = @$grp; my @g = grep { $sel->($_) } @r;
        my %rc; $rc{$_->[2]}++ for @g; my $tot = @g;
        # classes: movement-opening; else rest <= 2q (<=minim), <= 4q (semibreve), <= 8q (breve), > 8q (longer)
        my %own; for (@g) { if ($_->[4] eq 'True') { $own{opening}++ } else { my $q = $_->[1] / 192; $own{ $q <= 2 ? 'minim' : $q <= 4 ? 'semibreve' : $q <= 8 ? 'breve' : 'longer' }++ } }
        printf "   %-9s n=%d  own classes: <=minim %.1f  semibreve %.1f  breve %.1f  longer %.1f  opening %.1f  | file RestClass: %s\n", $lab, $tot,
            map({ 100 * ($own{$_} // 0) / $tot } qw(minim semibreve breve longer opening)), join(' ', map { "$_=" . sprintf('%.1f', 100 * $rc{$_} / $tot) } sort keys %rc);
        my @nonopen = map { $_->[1] / 192 } grep { $_->[4] ne 'True' } @g; my %h; $h{$_}++ for @nonopen; my $no = @nonopen;
        my $le2 = grep { $_ <= 2 } @nonopen; my $lt2 = grep { $_ < 2 } @nonopen; my $eq2 = grep { $_ == 2 } @nonopen;
        printf "   %-9s non-opening n=%d median rest (quarters): %s; share <2q %.2f%%, =2q %.2f%%, <=2q %.2f%%; breve-or-more %.1f%%\n", $lab, $no, median(@nonopen), 100 * $lt2 / $no, 100 * $eq2 / $no, 100 * $le2 / $no,
            100 * (grep { $_ > 4 } @nonopen) / $no;
        # medians under alternative populations: all entries with opening counted as 0 rest; opening counted as infinite
        my @withzero = map { $_->[4] eq 'True' ? 0 : $_->[1] / 192 } @g; printf "   %-9s median with openings as 0: %s; rest-class distribution (quarters): %s\n", $lab, median(@withzero),
            join(' ', map { "$_:" . $h{$_} } sort { $a <=> $b } keys %h) if $lab eq 'free';
        # 'breve or more' share of all entries incl. opening (the document's 48.4 / 37.9 are breve+longer shares of the row)
        printf "   %-9s breve+longer share of the row: %.1f (own) \n", $lab, 100 * (($own{breve} // 0) + ($own{longer} // 0)) / $tot;
    }
    my (%d, $dn); for (@r) { next if $_->[5] eq '-1'; $d{$_->[5]}++; $dn++ } printf "   decile shares (n=%d): %s\n", $dn, join(' ', map { sprintf '%.2f', 100 * ($d{$_} // 0) / $dn } 0..9);
    my (%b, $bn); for (@r) { next if $_->[6] eq ''; $b{$_->[6]}++; $bn++ } printf "   bucket counts (n=%d): %s\n", $bn, join(' ', map { "$_=$b{$_}" } sort keys %b);
}
# the old split hypothesis: could 24,664 / 20,633 be imitation_entries.csv-based? count imitation_entries rows in the 1,276 movements
my $sp = load_spans(); my ($fh2, $ix2) = open_csv('imitation_entries.csv'); my ($im, $imsp, %imt) = (0, 0);
while (<$fh2>) { s/\r?\n$//; my @f = split /,/; $im++; $imsp++ if $sp->{$f[$ix2->{File}]}; $imt{"$f[$ix2->{File}]|$f[$ix2->{Rank}]|$f[$ix2->{Tick}]"} = 1 } close $fh2;
print "imitation_entries.csv rows: $im (in movements with spans $imsp)\n";
# how many entries in the entries file coincide with an imitation-entry (File, Rank, Tick)?
my ($fh3, $ix3) = open_csv('positional_entries.csv'); my ($hit, $hitT, $hitF) = (0, 0, 0);
while (<$fh3>) { s/\r?\n$//; my @f = split /,/, $_, -1; if ($imt{"$f[$ix3->{File}]|$f[$ix3->{Rank}]|$f[$ix3->{Tick}]"}) { $hit++; $f[$ix3->{Imitative}] eq 'True' ? $hitT++ : $hitF++ } } close $fh3;
print "entries coinciding with an imitation_entries row: $hit (flagged Imitative $hitT, not $hitF)\n";
