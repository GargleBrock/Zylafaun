#!/usr/bin/perl
# probe3.pl -- calibrate cadences.csv timing against notes.csv: for a few completed suspension cadences,
# print the cantizans and tenorizans voices' notes around the row's Tick, with the row's Ornament and SuspLenQ.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my @want;    # [file, tick, cantVoice, tenVoice, susp, lenq, ornament, beat, meas]
open(my $fh, '<', "$R/cadences.csv") or die $!; <$fh>;
my %seen;
while (my $l = <$fh>) {
  chomp $l; my @c = split /,/, $l, -1;
  my ($file,$tick,$meas,$beat,$pc,$pcn,$deg,$ev,$evk,$susp,$lenq,$cv,$cr,$tv,$tf,$ca,$kb,$at,$orn,$bm,$bv,$bik,$son,$ss,$mf,$fs,$pf,$kc) = @c;
  next unless $ev eq 'False' && $susp ne 'None' && $file =~ /\.krn$/;
  my $kind = "$susp|$orn";
  next if $seen{$kind}++;
  push @want, [$file,$tick,$cv,$tv,$susp,$lenq,$orn,$beat,$meas,$bv,$bm];
  last if @want >= 6;
}
close $fh;
my %byfile; push @{$byfile{$_->[0]}}, $_ for @want;
open($fh, '<', "$R/notes.csv") or die $!; <$fh>;
my %notes;
while (my $l = <$fh>) {
  my ($file) = $l =~ /^([^,]+)/;
  next unless $byfile{$file};
  chomp $l; my @c = split /,/, $l;
  push @{$notes{$file}{$c[1]}}, [@c[4,5,6,7,8,9,10]];
}
close $fh;
for my $w (@want) {
  my ($file,$tick,$cv,$tv,$susp,$lenq,$orn,$beat,$meas,$bv,$bm) = @$w;
  print "\n== $file  Tick=$tick Measure=$meas Beat=$beat Susp=$susp SuspLenQ=$lenq Ornament=[$orn] cant=$cv ten=$tv bass=$bv ($bm)\n";
  for my $v ($cv, $tv, $bv) {
    next unless $v && $notes{$file}{$v};
    print "  voice $v:\n";
    for my $nt (@{$notes{$file}{$v}}) {
      my ($on,$dur,$p,$nm,$m,$b,$pi) = @$nt;
      next if $on + $dur < $tick - 2304 || $on > $tick + 384;
      my $mark = ($on == $tick) ? ' <== Tick' : ($on + $dur == $tick ? ' (ends at Tick)' : '');
      print "    on=$on dur=$dur $nm($p) m$m b$b ph$pi$mark\n";
    }
  }
}
