#!/usr/bin/perl
# s2_cadences.pl -- re-derive every Section 2 number from cadences.csv (+ notes.csv for movement lengths / bar lengths)
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
sub pc { my ($a,$b) = @_; return $b ? sprintf("%.2f%%", 100*$a/$b) : 'n/a'; }
sub median { my @s = sort { $a <=> $b } @_; return undef unless @s; return (@s % 2) ? $s[$#s/2] : ($s[@s/2-1]+$s[@s/2])/2; }
sub pct_nr { my ($r,$q) = @_; my @s = sort { $a <=> $b } @$r; my $i = int($q*@s + 0.999999)-1; $i=0 if $i<0; return $s[$i]; }

# ---- movement lengths and bar lengths from notes.csv
my (%endTick, %startTick, %barlen, %prevBS, %nfiles);
open(my $fh, '<', "$R/notes.csv") or die $!; <$fh>;
while (my $l = <$fh>) {
  chomp $l; my ($file,$voice,$rank,$position,$on,$dur,$pitch,$name,$meas,$beat) = split /,/, $l;
  $nfiles{$file}++;
  my $e = $on + $dur; $endTick{$file} = $e if !defined $endTick{$file} || $e > $endTick{$file};
  $startTick{$file} = $on if !defined $startTick{$file} || $on < $startTick{$file};
  my $bs = $on - ($beat-1)*192;
  if (exists $prevBS{$file}) { my ($pm,$pbs) = @{$prevBS{$file}}; if ($meas > $pm && (($bs-$pbs) % ($meas-$pm)) == 0) { my $bl = ($bs-$pbs)/($meas-$pm); $barlen{$file}{$bl}++ if $bl > 0; } }
  $prevBS{$file} = [$meas,$bs];
}
close $fh;
my %barQ; for my $f (keys %nfiles) { my $h = $barlen{$f}; my ($best) = sort { $h->{$b} <=> $h->{$a} } keys %$h; $barQ{$f} = $best ? $best/192 : 8; }

# ---- cadences.csv
open($fh, '<', "$R/cadences.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; chomp $hdr; my @h = split /,/, $hdr;
my %ix; $ix{$h[$_]} = $_ for 0..$#h;
my @rows; my %cross;
while (my $l = <$fh>) {
  chomp $l; my @c = split /,/, $l, -1;
  my %r; $r{$h[$_]} = $c[$_] for 0..$#h;
  push @rows, \%r;
  $cross{"Evaded=$r{Evaded}|Susp=$r{Susp}"}++;
}
close $fh;
print "rows = ", scalar(@rows), "\n";
print "cross-tab Evaded x Susp: ", join("; ", map {"$_: $cross{$_}"} sort keys %cross), "\n";

my @comp = grep { $_->{Evaded} eq 'False' && $_->{Susp} ne 'None' } @rows;    # completed suspension cadences
my @plain = grep { $_->{Evaded} eq 'False' && $_->{Susp} eq 'None' } @rows;   # plain stepwise arrivals
my @evaded = grep { $_->{Evaded} eq 'True' } @rows;
my $N = scalar @comp;
print "\n### line 151-153\n";
print "completed suspension cadences = $N\n";
print "plain stepwise arrivals (Evaded=False, Susp=None) = ", scalar(@plain), "; of them PhraseFinal or FullStop = ", scalar(grep { $_->{PhraseFinal} eq 'True' || $_->{FullStop} eq 'True' } @plain), " (PhraseFinal only ", scalar(grep { $_->{PhraseFinal} eq 'True' } @plain), ", FullStop only ", scalar(grep { $_->{FullStop} eq 'True' } @plain), ")\n";
print "all Susp=None rows (any Evaded) = ", scalar(grep { $_->{Susp} eq 'None' } @rows), "\n";
print "evaded (Evaded=True) = ", scalar(@evaded), "; evaded with Susp != None = ", scalar(grep { $_->{Susp} ne 'None' } @evaded), "\n";

print "\n### 2.1 kernel orientation\n";
my %susp; $susp{$_->{Susp}}++ for @comp;
print join("; ", map {"$_: $susp{$_} (" . pc($susp{$_},$N) . ")"} sort keys %susp), "\n";
my %ca; $ca{"$_->{Susp}|above=$_->{CantizansAbove}"}++ for @comp; print "  by CantizansAbove: ", join("; ", map {"$_: $ca{$_}"} sort keys %ca), "\n";

print "\n### 2.2 ficta\n";
my @ten = grep { $_->{Susp} ne 'FourThree' } @comp; my $NT = scalar @ten;
print "with a tenorizans (Susp != FourThree) = $NT; with a TenorizansVoice named = ", scalar(grep { $_->{TenorizansVoice} ne '' } @comp), "\n";
my %rf; $rf{"+$_->{CantizansRise}/-$_->{TenorizansFall}"}++ for @ten;
print join("; ", map {"$_: $rf{$_} (" . pc($rf{$_},$NT) . ")"} sort { $rf{$b} <=> $rf{$a} } keys %rf), "\n";

print "\n### 2.3 rhythm\n";
my (%arrBeat, %arrPos, %dissPos, %dissPos32, %lenq, $strongA, $strongD, $strongD2);
my %ornUnits;
for my $r (@comp) {
  my $bq = $barQ{$r->{File}} // 8;
  my $orn = 0; for my $tok (split /\s+/, $r->{Ornament}) { my ($d) = $tok =~ /:([\d.]+)$/; $orn += $d if defined $d; }
  my $ornQ = $orn * 96 / 192;
  my $arrQ = $r->{Beat} - 1;                               # quarters into the bar, 0-based
  $arrBeat{$r->{Beat}}++;
  my $ap = $arrQ; $ap -= $bq while $ap >= $bq; $arrPos{"$bq/$ap"}++;
  $strongA++ if ($ap == 0 || $ap == 4);
  my $dq = $arrQ - $ornQ - $r->{SuspLenQ}; $dq += $bq while $dq < 0; $dq -= $bq while $dq >= $bq;
  $dissPos{"$bq/$dq"}++;
  $strongD++ if ($dq == 0 || $dq == 4);
  $strongD2++ if ($dq == 0 || ($bq == 8 && $dq == 4));
  $lenq{$r->{SuspLenQ}}++;
}
print "arrival Beat: ", join("; ", map {"$_: $arrBeat{$_}"} sort { $a <=> $b } keys %arrBeat), "\n";
print "arrival position (barQ/quarter in bar): ", join("; ", map {"$_: $arrPos{$_}"} sort keys %arrPos), "\n";
print "arrival on quarter 0 or 4 of its bar = $strongA (", pc($strongA,$N), "); downbeat(Beat=1) = $arrBeat{1}, Beat=5 = $arrBeat{5}, ratio = ", sprintf("%.2f", $arrBeat{1}/$arrBeat{5}), "\n";
print "dissonance strike position (barQ/quarter in bar): ", join("; ", map {"$_: $dissPos{$_}"} sort keys %dissPos), "\n";
print "dissonance struck on quarter 0 or 4 of its bar = $strongD (", pc($strongD,$N), "); with 3/2 counting only quarter 0: $strongD2 (", pc($strongD2,$N), ")\n";
print "SuspLenQ: ", join("; ", map {"$_: $lenq{$_} (" . pc($lenq{$_},$N) . ")"} sort { $lenq{$b} <=> $lenq{$a} } keys %lenq), "\n";

print "\n### 2.4 resolution figures\n";
my %orn; $orn{$_->{Ornament}}++ for @comp;
my @ok = sort { $orn{$b} <=> $orn{$a} } keys %orn;
print "distinct figures = ", scalar(@ok), "\n";
my $cum = 0; for my $i (0..($#ok < 19 ? $#ok : 19)) { $cum += $orn{$ok[$i]}; printf "  %2d. [%s] %d (%s) cum %s\n", $i+1, $ok[$i], $orn{$ok[$i]}, pc($orn{$ok[$i]},$N), pc($cum,$N); }
my $plainN = 0; my %plainBy;
for my $k (keys %orn) { my @t = split /\s+/, $k; if (@t == 1 && $t[0] =~ /^(-1|-2):/) { $plainN += $orn{$k}; $plainBy{$1} += $orn{$k}; } }
print "plain (single-note figure -1:* or -2:*) = $plainN (", pc($plainN,$N), "); semitone ", $plainBy{-1}, ", tone ", $plainBy{-2}, "\n";
print "plain exactly -1:4 = ", ($orn{'-1:4'}//0), ", -2:4 = ", ($orn{'-2:4'}//0), ", sum ", ($orn{'-1:4'}//0)+($orn{'-2:4'}//0), " (", pc(($orn{'-1:4'}//0)+($orn{'-2:4'}//0),$N), ")\n";
my $lnp = 0; my $lnp2 = 0;
for my $k (keys %orn) { my @t = map { /^(-?\d+):/ ? $1 : () } split /\s+/, $k; next unless @t == 3; if ($t[0] == $t[2] && $t[1] == $t[0]-2) { $lnp += $orn{$k}; } if ($t[0] >= -2 && $t[0] <= -1 && $t[1] <= -3 && $t[1] >= -4 && $t[2] >= -2 && $t[2] <= -1) { $lnp2 += $orn{$k}; } }
print "lower-neighbour pair, strict (x, x-2, x) three-note figures = $lnp (", pc($lnp,$N), "); loose (-1|-2, -3|-4, -1|-2) = $lnp2 (", pc($lnp2,$N), "); all non-plain = ", $N-$plainN, " (", pc($N-$plainN,$N), ")\n";
my $tied = grep { $_->{ArrivalTied} eq 'True' } @comp; print "ArrivalTied among completed suspension cadences = $tied (", pc($tied,$N), ")\n";

print "\n### 2.5 lowest voice\n";
my $bk = grep { $_->{BassIsKernel} eq 'True' } @comp; print "BassIsKernel = $bk (", pc($bk,$N), "); free bass = ", $N-$bk, "\n";
my @free = grep { $_->{BassIsKernel} eq 'False' } @comp; my $NF = scalar @free;
my %bm; $bm{$_->{BassMotion}}++ for @free;
print join("; ", map {"$_: $bm{$_} (" . pc($bm{$_},$NF) . ")"} sort { $bm{$b} <=> $bm{$a} } keys %bm), "\n";
my $bassizans = ($bm{'falls-5th'}//0) + ($bm{'rises-4th'}//0); print "bassizans (falls-5th + rises-4th) = $bassizans (", pc($bassizans,$NF), ")\n";
my @su = grep { $_->{BassMotion} eq 'steps-up' } @free;
my ($six, $sec) = (0,0); for my $r (@su) { my %s = map { $_ => 1 } split /\+/, $r->{SonoritySet}; $six++ if $s{8} || $s{9}; $sec++ if $s{1} || $s{2}; }
print "steps-up: ", scalar(@su), "; arrival set contains a sixth (8 or 9) = $six; contains a second (1 or 2) = $sec\n";
my %suSet; $suSet{$_->{SonoritySet}}++ for @su; print "  steps-up sonority sets (top 8): ", join("; ", map {"[$_]=$suSet{$_}"} (sort { $suSet{$b} <=> $suSet{$a} } keys %suSet)[0..7]), "\n";

print "\n### 2.6 arrival sonority\n";
my %son; $son{$_->{Sonority}}++ for @comp;
print join("; ", map {"$_: $son{$_} (" . pc($son{$_},$N) . ")"} sort { $son{$b} <=> $son{$a} } keys %son), "\n";
my %oset; $oset{$_->{SonoritySet}}++ for grep { $_->{Sonority} eq 'other' } @comp;
print "inside other, top 8 sets: ", join("; ", map {"[$_]=$oset{$_}"} (sort { $oset{$b} <=> $oset{$a} } keys %oset)[0..7]), "\n";
my $pf = grep { $_->{PhraseFinal} eq 'True' } @comp; my $fs = grep { $_->{FullStop} eq 'True' } @comp;
print "PhraseFinal = $pf (", pc($pf,$N), "); FullStop = $fs\n";

print "\n### 2.7 evasion\n";
my $NE = scalar @evaded;
printf "evaded %d vs completed %d: evasion rate = %s\n", $NE, $N, pc($NE, $NE+$N);
my %ek; for my $r (@evaded) { my $k = $r->{EvasionKind}; $k =~ s/\(.*\)//; $ek{$k}++; }
print join("; ", map {"$_: $ek{$_} (" . pc($ek{$_},$NE) . ")"} sort { $ek{$b} <=> $ek{$a} } keys %ek), "\n";
my $misc = ($ek{'lower-voice-stops'}//0)+($ek{'irregular-arrival'}//0)+($ek{'cantizans-rests'}//0); print "stops+irregular+cantizans-rests = $misc (", pc($misc,$NE), ")\n";
my %es; $es{$_->{Susp}}++ for @evaded; print "evaded by Susp: ", join("; ", map {"$_: $es{$_}"} sort keys %es), "\n";

print "\n### 2.8 degrees\n";
my %deg; $deg{$_->{DegreeRelFinal}}++ for @comp;
print join("; ", map {"deg $_: $deg{$_} (" . pc($deg{$_},$N) . ")"} sort { $deg{$b} <=> $deg{$a} } keys %deg), "\n";
my (%last, %lastDeg, %cnt);
for my $r (@comp) { my $f = $r->{File}; $cnt{$f}++; if (!defined $last{$f} || $r->{Tick} > $last{$f}) { $last{$f} = $r->{Tick}; $lastDeg{$f} = [$r->{DegreeRelFinal}]; } elsif ($r->{Tick} == $last{$f}) { push @{$lastDeg{$f}}, $r->{DegreeRelFinal}; } }
my $have = scalar keys %cnt; my $onFinalAny = grep { grep { $_ == 0 } @{$lastDeg{$_}} } keys %lastDeg; my $onFinalAll = grep { !grep { $_ != 0 } @{$lastDeg{$_}} } keys %lastDeg;
my $ties = grep { @{$lastDeg{$_}} > 1 } keys %lastDeg;
print "movements with a completed suspension cadence = $have; without = ", scalar(keys %nfiles) - $have, "; last cadence on the final: $onFinalAny (any row at the last tick; ", pc($onFinalAny,$have), "), $onFinalAll (all rows at the last tick); movements with two rows at the last tick = $ties\n";
# the very last arrival of all (any row kind) per movement: BassMotion
my (%lastAny, %lastAnyRow); for my $r (@rows) { my $f = $r->{File}; if (!defined $lastAny{$f} || $r->{Tick} > $lastAny{$f}) { $lastAny{$f} = $r->{Tick}; $lastAnyRow{$f} = $r; } }
my %lbm; $lbm{$lastAnyRow{$_}{BassMotion}}++ for keys %lastAnyRow; my $la = scalar keys %lastAnyRow;
print "very last cadence row per movement ($la movements) BassMotion: ", join("; ", map {"$_: $lbm{$_} (" . pc($lbm{$_},$la) . ")"} sort { $lbm{$b} <=> $lbm{$a} } keys %lbm), "\n";
my $lastIsSusp = grep { $lastAnyRow{$_}{Susp} ne 'None' && $lastAnyRow{$_}{Evaded} eq 'False' } keys %lastAnyRow; print "  of which the last row is itself a completed suspension cadence: $lastIsSusp\n";

print "\n### 2.9 spacing\n";
my %byf; push @{$byf{$_->{File}}}, $_ for @comp;
my (@gaps, @gapsDistinct, $same, $pairs, @rates, @ratesAll, @ratesSpan);
for my $f (keys %byf) {
  my @s = sort { $a->{Tick} <=> $b->{Tick} } @{$byf{$f}};
  for my $i (1..$#s) { my $g = ($s[$i]{Tick} - $s[$i-1]{Tick})/192; push @gaps, $g; push @gapsDistinct, $g if $g > 0; $pairs++; $same++ if $s[$i]{DegreeRelFinal} == $s[$i-1]{DegreeRelFinal}; }
  my $lenQ = $endTick{$f}/192; push @rates, 100*scalar(@s)/$lenQ; push @ratesSpan, 100*scalar(@s)/(($endTick{$f}-$startTick{$f})/192);
}
for my $f (keys %nfiles) { my $k = $byf{$f} ? scalar(@{$byf{$f}}) : 0; push @ratesAll, 100*$k/($endTick{$f}/192); }
my @gs = sort { $a <=> $b } @gaps;
printf "gaps n = %d; median %s; p10 %s; p90 %s; max %s; min %s; zero gaps (same tick) = %d\n", scalar(@gaps), median(@gaps), pct_nr(\@gaps,.1), pct_nr(\@gaps,.9), $gs[-1], $gs[0], scalar(grep { $_ == 0 } @gaps);
printf "gaps excluding zero: n = %d; median %s; p10 %s; p90 %s\n", scalar(@gapsDistinct), median(@gapsDistinct), pct_nr(\@gapsDistinct,.1), pct_nr(\@gapsDistinct,.9);
printf "same degree consecutive = %d of %d (%s)\n", $same, $pairs, pc($same,$pairs);
printf "rate per 100 quarters: median over %d movements with cadences = %.3f (length = end of last note); over all %d movements (zeros in) = %.3f; using first-onset-to-end span = %.3f; pooled corpus rate = %.3f\n",
  scalar(@rates), median(@rates), scalar(@ratesAll), median(@ratesAll), median(@ratesSpan), 100*$N/(eval { my $s=0; $s += $endTick{$_}/192 for keys %nfiles; $s });
