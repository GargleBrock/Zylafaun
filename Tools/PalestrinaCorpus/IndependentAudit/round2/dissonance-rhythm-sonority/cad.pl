#!/usr/bin/perl
# cad.pl -- Findings 6 and 16 from cadences.csv.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = qr/\.mid$/;

open my $fh, '<', "$R/cadences.csv" or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;

my ($n, $ev, $nev, $susp, $susp_nev, $susp_ev) = (0,0,0,0,0,0);
my ($xn, $xev, $xnev, $xsusp_nev) = (0,0,0,0);
my %beat_all; my %beat_nev; my %beat_susp_nev; my %beat_susp_all; my %beat_ev;
my %beat_nev_duple;
my %susp_vals; my %ev_vals;
while (my $l = <$fh>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l;
    $n++;
    my $e = $f[$ix{Evaded}]; my $s = $f[$ix{Susp}]; my $b = $f[$ix{Beat}];
    $susp_vals{$s}++; $ev_vals{$e}++;
    my $isev = ($e eq 'True');
    my $iss  = ($s ne 'None');
    my $ismot = ($f[$ix{File}] =~ $MOTET);
    $beat_all{$b}++;
    if ($isev) { $ev++; $beat_ev{$b}++ } else { $nev++; $beat_nev{$b}++ }
    if ($iss)  { $susp++; $beat_susp_all{$b}++; if ($isev) { $susp_ev++ } else { $susp_nev++; $beat_susp_nev{$b}++ } }
    unless ($ismot) { $xn++; if ($isev) { $xev++ } else { $xnev++ } $xsusp_nev++ if $iss && !$isev }
}
print "rows $n ; evaded $ev ; not evaded $nev ; Susp!=None $susp (not evaded $susp_nev, evaded $susp_ev)\n";
print "motet excluded: rows $xn ; evaded $xev ; not evaded $xnev ; susp not evaded $xsusp_nev\n";
print "Susp values: ", join(' | ', map {"$_=$susp_vals{$_}"} sort keys %susp_vals), "\n";
print "Evaded values: ", join(' | ', map {"$_=$ev_vals{$_}"} sort keys %ev_vals), "\n";

sub show { my ($name, $h) = @_; my $t = 0; $t += $_ for values %$h;
    print "$name (n=$t): ", join('  ', map { sprintf("beat %s %d (%.1f%%)", $_, $h->{$_}, 100*$h->{$_}/$t) } sort { $a <=> $b } keys %$h), "\n" }
show('all cadence rows', \%beat_all);
show('not evaded', \%beat_nev);
show('evaded', \%beat_ev);
show('Susp!=None, all', \%beat_susp_all);
show('Susp!=None, not evaded (the 9,806)', \%beat_susp_nev);
