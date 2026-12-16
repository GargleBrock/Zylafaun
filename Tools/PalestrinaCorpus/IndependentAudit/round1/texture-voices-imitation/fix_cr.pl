#!/usr/bin/perl
# housekeeping: the CSVs are CRLF; make every script strip the carriage return after chomp (a botched sed left "s{$}{};" or a raw CR behind)
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/texture-voices-imitation';
for my $f (glob("$dir/s*.pl")) {
  open my $in, '<', $f or die; local $/; my $src = <$in>; close $in;
  my $n = ($src =~ s/chomp; s\{[^}]*\}\{\};/chomp; tr\/\\r\/\/d;/g);
  my $m = ($src =~ s/chomp \$h;/chomp \$h; \$h =~ tr\/\\r\/\/d;/g);
  open my $out, '>', $f or die; print $out $src; close $out;
  print "$f: $n row fixes, $m header fixes\n"; }
