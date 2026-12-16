#!/usr/bin/perl
# s4_files.pl -- check the analyzer's per-phrase / per-voice files against the document and against notes.csv;
# variants of the peak-measure disagreement count; the spelling claim.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub median { my @s = sort { $a <=> $b } @_; return 'n/a' unless @s; return (@s % 2) ? $s[$#s/2] : ($s[@s/2-1]+$s[@s/2])/2; }
sub pc { my ($a,$b) = @_; return $b ? sprintf("%.1f", 100*$a/$b) : 'n/a'; }
sub readcsv { my $f = shift; open(my $fh, '<', $f) or die "$f: $!"; my $h = <$fh>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $h; $h =~ s/"//g; my @h = split /,/, $h; my @rows; while (my $l = <$fh>) { chomp $l; $l =~ s/"//g; my @c = split /,/, $l, -1; my %r; $r{$h[$_]} = $c[$_] for 0..$#h; push @rows, \%r; } close $fh; return (\@h, \@rows); }

print "### phrase_extrema.csv\n";
my ($h, $pe) = readcsv("$R/phrase_extrema.csv");
print "rows = ", scalar(@$pe), "\n";
my %by; push @{$by{$_->{Position}}}, $_ for @$pe;
for my $pos ('outer-top','internal','outer-bottom') {
  my @q = grep { $_->{NoteCount} >= 4 } @{$by{$pos}}; my $n = @q;
  my $once = grep { $_->{MaxTouches} == 1 } @q; my $twice = grep { $_->{MaxTouches} == 2 } @q; my $minonce = grep { $_->{MinTouches} == 1 } @q;
  my @mp = map { $_->{MaxPosFirst} } @q; my @mnp = map { $_->{MinPosFirst} } @q;
  my $ft = grep { $_->{MaxPosFirst} < 0.1 } @q; my $mfd = grep { $_->{MinPosFirst} < 0.1 } @q; my $mld = grep { $_->{MinPosFirst} >= 0.9 } @q;
  my %dep; $dep{ (abs($_->{MaxDeparture}) =~ /^[12]$/) ? 'step' : $_->{MaxDeparture} }++ for @q;
  my %app; $app{ ($_->{MaxApproach} =~ /^[+-]?[12]$/) ? 'step' : ($_->{MaxApproach} =~ /^[+-]?\d+$/ && abs($_->{MaxApproach}) >= 3) ? 'leap' : $_->{MaxApproach} }++ for @q;
  my %mdep; $mdep{ ($_->{MinDeparture} =~ /^[+-]?[12]$/) ? 'step' : ($_->{MinDeparture} =~ /^[+-]?\d+$/ && abs($_->{MinDeparture}) >= 3) ? 'leap' : $_->{MinDeparture} }++ for @q;
  my %mdep2; $mdep2{ ($_->{MaxDeparture} =~ /^[+-]?[12]$/) ? 'step' : ($_->{MaxDeparture} =~ /^[+-]?\d+$/ && abs($_->{MaxDeparture}) >= 3) ? 'leap' : $_->{MaxDeparture} }++ for @q;
  printf "%s: phrases>=4 %d (all %d); max once %s%%, twice %s%%; min once %s%%; MaxPosFirst median %s, <0.1 %s%%; MinPosFirst median %s, <0.1 %s%%, >=0.9 %s%%\n", $pos, $n, scalar(@{$by{$pos}}), pc($once,$n), pc($twice,$n), pc($minonce,$n), median(@mp), pc($ft,$n), median(@mnp), pc($mfd,$n), pc($mld,$n);
  print "  MaxDeparture classes: ", join("; ", map {"$_: " . pc($mdep2{$_},$n) . "%"} sort { $mdep2{$b} <=> $mdep2{$a} } keys %mdep2), "\n";
  print "  MaxApproach classes: ", join("; ", map {"$_: " . pc($app{$_},$n) . "%"} sort { $app{$b} <=> $app{$a} } keys %app), "\n";
  print "  MinDeparture classes: ", join("; ", map {"$_: " . pc($mdep{$_},$n) . "%"} sort { $mdep{$b} <=> $mdep{$a} } keys %mdep), "\n";
}
my %rawdep; $rawdep{$_->{MaxDeparture}}++ for @$pe; print "MaxDeparture raw values (top 12): ", join("; ", map {"[$_]=$rawdep{$_}"} (sort { $rawdep{$b} <=> $rawdep{$a} } keys %rawdep)[0..11]), "\n";
my %rawapp; $rawapp{$_->{MaxApproach}}++ for @$pe; print "MaxApproach raw values (top 12): ", join("; ", map {"[$_]=$rawapp{$_}"} (sort { $rawapp{$b} <=> $rawapp{$a} } keys %rawapp)[0..11]), "\n";

print "\n### movement_extrema.csv\n";
my ($h2, $me) = readcsv("$R/movement_extrema.csv");
print "rows = ", scalar(@$me), "\n";
my @top = grep { $_->{Position} eq 'outer-top' } @$me; my $nt = @top;
printf "outer-top voices %d: MaxTouches median %s; MaxTouches==1 %d; PhrasesTouchingMax==1 %d; MaxPos median %s; PhraseCount sum %d\n", $nt, median(map { $_->{MaxTouches} } @top), scalar(grep { $_->{MaxTouches} == 1 } @top), scalar(grep { $_->{PhrasesTouchingMax} == 1 } @top), median(map { $_->{MaxPos} } @top), eval { my $s = 0; $s += $_->{PhraseCount} for @top; $s };
my %pcnt; $pcnt{$_->{Position}}++ for @$me; print "voices by position: ", join("; ", map {"$_: $pcnt{$_}"} sort keys %pcnt), "\n";

print "\n### ambitus.csv\n";
my ($h3, $am) = readcsv("$R/ambitus.csv");
print "rows = ", scalar(@$am), "\n";
my %ab; push @{$ab{$_->{Position}}}, $_ for @$am;
for my $pos ('outer-top','internal','outer-bottom') {
  my @v = @{$ab{$pos}}; my @sp = sort { $a <=> $b } map { $_->{SpanSemis} } @v;
  my $lo = $v[0]{MinPitch}; my $hi = $v[0]{MaxPitch}; for (@v) { $lo = $_->{MinPitch} if $_->{MinPitch} < $lo; $hi = $_->{MaxPitch} if $_->{MaxPitch} > $hi; }
  my $tw_is_1090 = grep { $_->{TessituraWidth} == $_->{P90} - $_->{P10} } @v; my $tw_is_0595 = grep { $_->{TessituraWidth} == $_->{P95} - $_->{P05} } @v;
  my $spanok = grep { $_->{SpanSemis} == $_->{MaxPitch} - $_->{MinPitch} } @v;
  printf "%s: voices %d; SpanSemis median %s [%d..%d]; range %d..%d; TessituraWidth median %s; P90-P10 median %s; P95-P05 median %s; TessituraWidth==P90-P10 in %d, ==P95-P05 in %d; SpanSemis==Max-Min in %d\n", $pos, scalar(@v), median(@sp), $sp[0], $sp[-1], $lo, $hi, median(map { $_->{TessituraWidth} } @v), median(map { $_->{P90}-$_->{P10} } @v), median(map { $_->{P95}-$_->{P05} } @v), $tw_is_1090, $tw_is_0595, $spanok;
}

print "\n### line_phrases.csv\n";
my ($h4, $lp) = readcsv("$R/line_phrases.csv");
print "rows = ", scalar(@$lp), "\n";
my %lpp; $lpp{$_->{Position}}++ for @$lp; print "by position: ", join("; ", map {"$_: $lpp{$_}"} sort keys %lpp), "\n";
my @nc = sort { $a <=> $b } map { $_->{NoteCount} } @$lp; print "NoteCount min $nc[0], max $nc[-1], median ", median(@nc), "; rows with NoteCount>=4: ", scalar(grep { $_ >= 4 } @nc), "\n";
my %fa; $fa{$_->{FinalApproach}}++ for @$lp; print "FinalApproach values: ", join("; ", map {"$_: $fa{$_}"} sort { $fa{$b} <=> $fa{$a} } keys %fa), "\n";
my %cf; $cf{$_->{CadenceFinal}}++ for @$lp; print "CadenceFinal: ", join("; ", map {"$_: $cf{$_}"} sort keys %cf), "\n";
my %lpfile; $lpfile{$_->{File}}++ for @$lp; print "distinct files in line_phrases = ", scalar(keys %lpfile), "\n";
my @lptop = grep { $_->{Position} eq 'outer-top' } @$lp; printf "outer-top rows %d: ApexTouches==1 %s%%; ApexPos median %s\n", scalar(@lptop), pc(scalar(grep { $_->{ApexTouches} == 1 } @lptop), scalar(@lptop)), median(map { $_->{ApexPos} } @lptop);

print "\n### peak-measure disagreement variants and spelling (notes.csv pass)\n";
open(my $fh, '<', "$R/notes.csv") or die $!; <$fh>;
my ($ck, @P, @O) = ('');
my %dis; my %names; my %spelled;
sub flush2 { return unless @P >= 4; my $n = @P; my $mx = $P[0]; $mx = $_ > $mx ? $_ : $mx for @P; my ($f) = grep { $P[$_] == $mx } 0..$#P; my $span = $O[-1]-$O[0]; my $t = $span ? ($O[$f]-$O[0])/$span : 0; my $i = $f/($n-1); my $i2 = $f/$n; my $t2 = $span ? ($O[$f]-$O[0])/$span : 0;
  $dis{exact}++ if $t != $i; $dis{r3}++ if sprintf("%.3f",$t) ne sprintf("%.3f",$i); $dis{r2}++ if sprintf("%.2f",$t) ne sprintf("%.2f",$i); $dis{tol005}++ if abs($t-$i) > 0.005; $dis{tol01}++ if abs($t-$i) > 0.01; $dis{tol02}++ if abs($t-$i) > 0.02; $dis{idx_over_n}++ if sprintf("%.3f",$t) ne sprintf("%.3f",$i2); $dis{n}++; }
while (my $l = <$fh>) {
  chomp $l; my ($f,$voice,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat,$pi,$si) = split /,/, $l;
  my $k = "$f|$rank|$pi"; if ($k ne $ck) { flush2(); $ck = $k; @P = (); @O = (); }
  push @P, $pitch; push @O, $on;
  my $src = $f =~ /\.mid$/i ? 'mid' : 'krn'; my ($letter, $acc) = $name =~ /^([A-G])([#b-]*)/; $names{$src}{"$letter$acc"}++;
}
flush2(); close $fh;
print "disagreement variants (phrases >= 4): ", join("; ", map {"$_: $dis{$_}"} sort keys %dis), "\n";
for my $src ('krn','mid') { my $h = $names{$src}; print "$src spelled pitch classes: ", join(", ", map {"$_=$h->{$_}"} sort keys %$h), "\n"; }
