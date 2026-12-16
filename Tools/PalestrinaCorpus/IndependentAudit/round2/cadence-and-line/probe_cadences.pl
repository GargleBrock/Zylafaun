#!/usr/bin/perl
# Round-2 verifier `cadence-and-line`: shape probe of cadences.csv.
# Prints the distinct values (with counts) of the categorical columns, split by
# population (completed suspension / plain / evaded) and flags the motet's rows.
use strict; use warnings;
my $f = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/cadences.csv';
open my $in, '<', $f or die "$f: $!";
my $hdr = <$in>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
my @h = split /,/, $hdr; my %c; $c{$h[$_]} = $_ for 0..$#h;
print "columns: ", join(' ', @h), "\n";
my (%susp, %evk, %orn, %bm, %beat, %pop, %slen, %bassis, %son, %full, %pf, %kc, %tied, %cab);
my $n = 0; my $motet = 0;
while (my $l = <$in>) {
  $l =~ s/\r?\n$//; my @r = split /,/, $l, -1; $n++;
  my $isM = ($r[$c{File}] =~ /Sicut/ || $r[$c{File}] !~ /\.krn$/) ? 1 : 0; $motet += $isM;
  my $pop = $r[$c{Evaded}] eq 'True' ? 'evaded' : ($r[$c{Susp}] eq 'None' ? 'plain' : 'susp');
  $pop{$pop}++;
  $susp{"$pop|$r[$c{Susp}]"}++;
  $evk{"$pop|$r[$c{EvasionKind}]"}++ if $pop eq 'evaded';
  $orn{"$r[$c{Ornament}]"}++ if $pop eq 'susp';
  $bm{"$pop|$r[$c{BassMotion}]"}++;
  $beat{"$pop|$r[$c{Beat}]"}++;
  $slen{"$pop|$r[$c{SuspLenQ}]"}++;
  $bassis{"$pop|$r[$c{BassIsKernel}]"}++;
  $full{"$pop|FullStop=$r[$c{FullStop}]|PhraseFinal=$r[$c{PhraseFinal}]"}++;
  $kc{"$pop|$r[$c{KernelCount}]"}++;
  $tied{"$pop|$r[$c{ArrivalTied}]"}++;
  $cab{"$pop|$r[$c{Susp}]|CantizansAbove=$r[$c{CantizansAbove}]"}++;
}
close $in;
print "rows $n, motet rows $motet\n";
sub dump_h { my ($t,$h)=@_; print "\n== $t\n"; for (sort { $h->{$b} <=> $h->{$a} } keys %$h) { printf "%8d  %s\n", $h->{$_}, $_ } }
dump_h('population', \%pop);
dump_h('Susp by pop', \%susp);
dump_h('SuspLenQ by pop', \%slen);
dump_h('EvasionKind (evaded)', \%evk);
dump_h('BassMotion by pop', \%bm);
dump_h('Beat by pop', \%beat);
dump_h('BassIsKernel by pop', \%bassis);
dump_h('FullStop/PhraseFinal by pop', \%full);
dump_h('KernelCount by pop', \%kc);
dump_h('ArrivalTied by pop', \%tied);
dump_h('CantizansAbove by pop and Susp', \%cab);
print "\n== Ornament (completed suspension cadences), top 40 of ", scalar(keys %orn), " distinct\n";
my $i = 0; for (sort { $orn{$b} <=> $orn{$a} } keys %orn) { printf "%8d  %s\n", $orn{$_}, $_; last if ++$i >= 40 }
