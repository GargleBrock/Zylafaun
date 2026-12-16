#!/usr/bin/perl
# diss.pl -- Findings 1, 2, 3: event counts by Kind; ornaments (passing + neighbor + cambiata + escape)
# by voice Position and by Rank, per 100 notes; each also with the motet excluded.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = qr/\.mid$/;
my %ORN = map { $_ => 1 } qw(passing neighbor cambiata escape);

# notes by Position and Rank
my (%npos, %nrank, %npos_x, %nrank_x); my $notes = 0; my $notes_x = 0;
open my $nf, '<', "$R/notes.csv" or die $!;
my $hdr = <$nf>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$nf>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l; $notes++;
    $npos{$f[$ix{Position}]}++; $nrank{$f[$ix{Rank}]}++;
    next if $f[$ix{File}] =~ $MOTET;
    $notes_x++; $npos_x{$f[$ix{Position}]}++; $nrank_x{$f[$ix{Rank}]}++;
}
close $nf;

my (%kind, %kind_x, %kind_m, %opos, %opos_x, %orank, %orank_x); my ($ev, $struck, $held) = (0,0,0);
open my $df, '<', "$R/dissonance_events.csv" or die $!;
$hdr = <$df>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
@h = split /,/, $hdr; %ix = (); $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$df>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l; $ev++;
    my $k = $f[$ix{Kind}]; my $mot = ($f[$ix{File}] =~ $MOTET) ? 1 : 0;
    $kind{$k}++; if ($mot) { $kind_m{$k}++ } else { $kind_x{$k}++ }
    if ($f[$ix{Struck}] eq 'True') { $struck++ } else { $held++ }
    if ($ORN{$k}) { $opos{$f[$ix{Position}]}++; $orank{$f[$ix{Rank}]}++;
        unless ($mot) { $opos_x{$f[$ix{Position}]}++; $orank_x{$f[$ix{Rank}]}++ } }
}
close $df;
printf "events %d over %d notes = %.2f per 100 ; struck %d held %d\n", $ev, $notes, 100*$ev/$notes, $struck, $held;
print "Kind counts: all / motet excluded / motet only\n";
for my $k (sort { $kind{$b} <=> $kind{$a} } keys %kind) { printf "  %-20s %7d  %7d  %5d\n", $k, $kind{$k}, $kind_x{$k} // 0, $kind_m{$k} // 0 }
my $orn = 0; $orn += $kind{$_} // 0 for keys %ORN; my $orn_x = 0; $orn_x += $kind_x{$_} // 0 for keys %ORN;
print "ornaments (passing+neighbor+cambiata+escape): $orn ; motet excluded $orn_x\n";
print "By Position: ornaments / notes / per 100   (all)   | (motet excluded)\n";
for my $p (qw(outer-top internal outer-bottom)) {
    printf "  %-13s %6d / %7d / %.3f   | %6d / %7d / %.3f\n", $p, $opos{$p}, $npos{$p}, 100*$opos{$p}/$npos{$p},
        $opos_x{$p}, $npos_x{$p}, 100*$opos_x{$p}/$npos_x{$p};
}
print "By Rank: ornaments / notes / per 100\n";
for my $r (sort { $a <=> $b } keys %nrank) { printf "  rank %d  %6d / %7d / %.2f\n", $r, $orank{$r} // 0, $nrank{$r}, 100*($orank{$r} // 0)/$nrank{$r} }
