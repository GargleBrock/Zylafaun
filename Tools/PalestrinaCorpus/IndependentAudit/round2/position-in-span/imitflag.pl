# imitflag.pl — finding 16: what rule gives the Imitative flag (26,490), and can any cluster rule give the
# printed 24,664? Candidate: an entry is imitative when its imitation_entries cluster has >= k members.
use strict; use warnings;
require "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/position-in-span/common.pl";
my ($fh, $ix) = open_csv('imitation_entries.csv'); my (%row, %csize, %cvoices);
while (<$fh>) { s/\r?\n$//; my @f = split /,/, $_, -1; my $k = "$f[$ix->{File}]|$f[$ix->{Rank}]|$f[$ix->{Tick}]"; $row{$k} = [ $f[$ix->{File}], $f[$ix->{Cluster}], $f[$ix->{Head}], $f[$ix->{HeadDurs}] ];
    $csize{"$f[$ix->{File}]|$f[$ix->{Cluster}]"}++; $cvoices{"$f[$ix->{File}]|$f[$ix->{Cluster}]"}{$f[$ix->{Rank}]} = 1 } close $fh;
my ($fh2, $ix2) = open_csv('positional_entries.csv'); my (%agree, %count, $n, $nohit, %flagbysize);
while (<$fh2>) { s/\r?\n$//; my @f = split /,/, $_, -1; $n++; my $k = "$f[$ix2->{File}]|$f[$ix2->{Rank}]|$f[$ix2->{Tick}]"; my $flag = $f[$ix2->{Imitative}] eq 'True' ? 1 : 0; $count{file} += $flag;
    my $r = $row{$k}; if (!$r) { $nohit++; $flagbysize{'no row'}{$flag}++; next } my $ck = "$r->[0]|$r->[1]"; my $sz = $csize{$ck}; my $nv = scalar keys %{$cvoices{$ck}}; $flagbysize{$sz}{$flag}++;
    for my $k2 (2..4) { my $c = $sz >= $k2 ? 1 : 0; $count{"cluster size >= $k2"} += $c; $agree{"cluster size >= $k2"}++ if $c == $flag; my $cv = $nv >= $k2 ? 1 : 0; $count{"cluster voices >= $k2"} += $cv; $agree{"cluster voices >= $k2"}++ if $cv == $flag } }
close $fh2;
print "entries $n; flagged Imitative $count{file}; entries with no imitation_entries row: $nohit\n";
for my $k (sort keys %agree) { printf "   rule %-22s flags %6d, agrees with the file on %6d of %d\n", $k, $count{$k}, $agree{$k}, $n }
print "flag by cluster size (size => True/False):\n"; for my $s (sort { ($a eq 'no row' ? -1 : $a) <=> ($b eq 'no row' ? -1 : $b) } keys %flagbysize) { printf "   %-7s True %6d  False %6d\n", $s, $flagbysize{$s}{1} // 0, $flagbysize{$s}{0} // 0 }
