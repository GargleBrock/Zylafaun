#!/usr/bin/perl
# Recompute §15.1 (census), §15.2 (by bass degree), §15.3 (by station), §15.4 (entry/duration)
# from slices.csv + cadences.csv, independently of the analyzer's pre-aggregated CSVs, then
# compare with those CSVs.
#
# Definitions chosen (stated in the report):
#  - figure = sorted distinct nonzero values of (pitch - lowest pitch) mod 12, per slice
#  - weight = DurTicks; sounding time = sum of DurTicks over all slices (there are no rest slices)
#  - struck = Attacks>=2, one-voice = Attacks==1, held = Attacks==0, shares by slice count
#  - median / p90 / max of slice DurTicks/192 (p90 = nearest-rank)
#  - final = movement's final pitch class, from cadences.csv (Pc - DegreeRelFinal mod 12), falling
#    back to the lowest pitch of the movement's last slice when the file has no cadence rows
#  - arrival = cadences.csv row with Susp != None and Evaded == False (§13.1 boundary ruling)
#  - stations: before first arrival = opening; at/after last arrival = after-last-arrival; else by
#    distance d to the next arrival: d<384 arrival, 384<=d<768 suspension, 768<=d<1536 approach,
#    else body. Both overlap-weighting and start-tick binning are computed.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/sonority-vocabulary';

sub csv_split { my $l = shift; my @f;
    while ($l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g) { push @f, defined $1 ? $1 : $2; last if pos($l) >= length $l; }
    return @f; }
my %LET = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; $n =~ /^([A-G])([#b]?)(-?\d+)$/ or die "bad pitch $n";
    my $p = $LET{$1} + ($2 eq '#' ? 1 : $2 eq 'b' ? -1 : 0) + 12*($3+1); return $p; }

# ---------- finals and arrivals from cadences.csv ----------
my (%final, %finalconf, %arr);
open(my $fh, '<', "$R/cadences.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1;
    my $file = $f[0];
    my $fin = ($f[$ix{Pc}] - $f[$ix{DegreeRelFinal}]) % 12;
    if (exists $final{$file} && $final{$file} != $fin) { $finalconf{$file}++ }
    $final{$file} = $fin;
    if ($f[$ix{Susp}] ne 'None' && $f[$ix{Evaded}] eq 'False') { $arr{$file}{$f[$ix{Tick}]}++; }
}
close $fh;
my $narr = 0; my $ndup = 0; my %arrs;
for my $file (keys %arr) { my @t = sort {$a<=>$b} keys %{$arr{$file}}; $arrs{$file} = \@t; $narr += @t;
    $ndup += $_ - 1 for grep { $_ > 1 } values %{$arr{$file}}; }
printf "finals from cadences: %d files (%d with conflicting finals); arrivals: %d distinct ticks in %d files (%d duplicate ticks)\n",
    scalar(keys %final), scalar(keys %finalconf), $narr, scalar(keys %arrs), $ndup;

# ---------- pass over slices.csv ----------
my (%ticks, %slices, %att, %durs, %classfig, %bassdeg, %stat_ov, %stat_st, %statT_ov, %statT_st);
my (%stat_ovB, %statT_ovB);   # variant B: opening subdivided by distance to first arrival
my ($total, $nslices) = (0, 0);
my (%attT, %attR, %runs, $sev_ticks); my ($runfile,$runend,$runfig) = ('',-1,'');
my %lastbass; my %firststart; my %classmismatch; my %sliceclass;
my $Q = 192;
sub station_of { my ($t, $A) = @_;   # t = a tick; A = sorted arrival list
    return 'opening' if $t < $A->[0];
    return 'after-last-arrival' if $t >= $A->[-1];
    # find next arrival > t
    my ($lo,$hi) = (0, $#$A);
    while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] <= $t) { $lo = $m+1 } else { $hi = $m } }
    my $d = $A->[$lo] - $t;
    return $d < 384 ? 'arrival' : $d < 768 ? 'suspension' : $d < 1536 ? 'approach' : 'body'; }
sub station_ofB { my ($t, $A) = @_;   # variant B: opening also cut by distance to first arrival
    return 'after-last-arrival' if $t >= $A->[-1];
    my ($lo,$hi) = (0, $#$A);
    while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] <= $t) { $lo = $m+1 } else { $hi = $m } }
    my $d = $A->[$lo] - $t;
    my $s = $d < 384 ? 'arrival' : $d < 768 ? 'suspension' : $d < 1536 ? 'approach' : 'body';
    return $t < $A->[0] ? "opening-$s" : $s; }
# split [s,e) into station pieces (overlap weighting): walk breakpoints
sub split_station { my ($s, $e, $A, $fn) = @_; my %acc;
    my $t = $s;
    while ($t < $e) {
        # next breakpoint: smallest boundary > t among: arrivals and arrival-384/-768/-1536
        my $nb = $e;
        for my $ar (@$A) { for my $b ($ar, $ar-384, $ar-768, $ar-1536) { $nb = $b if $b > $t && $b < $nb; } }
        # the piece [t,nb) has one station throughout; evaluate it at the midpoint, not the left edge
        my $st = $fn->(($t + $nb)/2, $A);
        $acc{$st} += $nb - $t; $t = $nb;
    }
    return \%acc; }

open($fh, '<', "$R/slices.csv") or die $!;
$hdr = <$fh>;
my @pending; my $curfile = '';
while (my $l = <$fh>) { chomp $l;
    my ($file,$st,$dur,$meas,$beat,$v,$atk,$pitches,$pcs,$cls) = split /,/, $l;
    my @p = sort {$a<=>$b} map { midi($_) } split / /, $pitches;
    my $bass = $p[0];
    my %iv; $iv{ ($_ - $bass) % 12 }++ for @p; delete $iv{0};
    my $fig = join ',', sort {$a<=>$b} keys %iv;
    my $ac = $atk>=2 ? "struck" : $atk==1 ? "one" : "held";
    $ticks{$fig} += $dur; $slices{$fig}++; $att{$fig}{$ac}++;
    $attT{$fig}{$ac} += $dur;                                   # time-weighted variant
    # figure-run entry variant: a run = contiguous slices of one file with the same figure
    if ($file eq $runfile && $st == $runend && $fig eq $runfig) { $runend = $st + $dur; }
    else { $runs{$fig}++; $attR{$fig}{$ac}++; ($runfile,$runend,$runfig) = ($file,$st+$dur,$fig); }
    $sev_ticks += $dur if $fig =~ /(^|,)1[01](,|$)/;            # a 7th above the lowest voice
    push @{$durs{$fig}}, $dur;
    $classfig{$fig}{$cls} += $dur;
    $total += $dur; $nslices++;
    $lastbass{$file} = $bass; $firststart{$file} = $st unless exists $firststart{$file};
    push @pending, [$file, $st, $dur, $fig, $bass % 12];
    if (@pending > 20000) { flush(); }
}
flush();
close $fh;
sub flush {
    for my $r (@pending) { my ($file,$st,$dur,$fig,$bpc) = @$r;
        my $fin = exists $final{$file} ? $final{$file} : $lastbass{$file} % 12;
        $bassdeg{$fig}{ ($bpc - $fin) % 12 } += $dur;
        if (exists $arrs{$file}) { my $A = $arrs{$file};
            my $acc = split_station($st, $st+$dur, $A, \&station_of);
            for my $s (keys %$acc) { $stat_ov{$fig}{$s} += $acc->{$s}; $statT_ov{$s} += $acc->{$s}; }
            my $accB = split_station($st, $st+$dur, $A, \&station_ofB);
            for my $s (keys %$accB) { $stat_ovB{$fig}{$s} += $accB->{$s}; $statT_ovB{$s} += $accB->{$s}; }
            my $s0 = station_of($st, $A); $stat_st{$fig}{$s0} += $dur; $statT_st{$s0} += $dur;
        } else { # movement with no arrival: all of it is 'after-last-arrival' (uncovered by any span); also tallied separately
                 $stat_ov{$fig}{'after-last-arrival'} += $dur; $statT_ov{'after-last-arrival'} += $dur; $statT_ov{'no-arrival'} += $dur;
                 $stat_ovB{$fig}{'after-last-arrival'} += $dur; $statT_ovB{'after-last-arrival'} += $dur;
                 $stat_st{$fig}{'after-last-arrival'} += $dur; $statT_st{'after-last-arrival'} += $dur; }
    }
    @pending = ();
}
my $nofinal = grep { !exists $final{$_} } keys %lastbass;
printf "slices=%d sounding ticks=%d distinct figures=%d files without cadence rows (final from last bass)=%d\n",
    $nslices, $total, scalar(keys %ticks), $nofinal;

# ---------- class mapping by figure (§6.1 classes) ----------
my %TRIAD = map { $_ => 1 } ('4,7','3,7','3,8','4,9','5,8','5,9','3,6','3,9','6,9','4,8');
sub class_of { my $fig = shift; return 'U' if $fig eq '';
    return 'T' if $TRIAD{$fig};
    my @iv = split /,/, $fig;
    if (@iv == 1) { return ($iv[0]==3||$iv[0]==4||$iv[0]==8||$iv[0]==9) ? 'D-imperfect' : ($iv[0]==5||$iv[0]==7) ? 'D-open' : 'D-dissonant'; }
    return 'X'; }

# ---------- write my census ----------
my @figs = sort { $ticks{$b} <=> $ticks{$a} } keys %ticks;
open(my $oc, '>', "$OUT/my_census.csv") or die $!;
print $oc "Figure,Class,Slices,Ticks,Share,StruckPct,OnePct,HeldPct,MedQ,P90Q,MaxQ,SliceClassColumn\n";
my (%myshare, %mycls, %classtime, %classslices, %clscount);
for my $f (@figs) {
    my @d = sort {$a<=>$b} @{$durs{$f}}; my $n = @d;
    my $med = $n % 2 ? $d[($n-1)/2] : ($d[$n/2-1] + $d[$n/2])/2;
    my $p90 = $d[ int(0.9*$n + 0.999999) - 1 ]; $p90 = $d[-1] if int(0.9*$n+0.999999) > $n;
    my $max = $d[-1];
    my $cls = class_of($f);
    $myshare{$f} = 100*$ticks{$f}/$total; $mycls{$f} = $cls;
    $classtime{$cls} += $ticks{$f}; $classslices{$cls} += $slices{$f}; $clscount{$cls}++;
    my $sc = join('/', map {"$_:" . sprintf('%.0f', 100*$classfig{$f}{$_}/$ticks{$f})} sort keys %{$classfig{$f}});
    printf $oc "\"%s\",%s,%d,%d,%.4f,%.2f,%.2f,%.2f,%g,%g,%g,%s\n", $f, $cls, $slices{$f}, $ticks{$f}, $myshare{$f},
        100*($att{$f}{struck}//0)/$slices{$f}, 100*($att{$f}{one}//0)/$slices{$f}, 100*($att{$f}{held}//0)/$slices{$f},
        $med/$Q, $p90/$Q, $max/$Q, $sc;
}
close $oc;

# ---------- §15.1 headline numbers ----------
print "\n== 15.1 ==\n";
my @ge07 = grep { $myshare{$_} >= 0.7 } @figs;          # threshold as printed: 'at least 0.7%'
my @ge07r = grep { sprintf('%.2f',$myshare{$_}) >= 0.70 } @figs;
my @mid = grep { $myshare{$_} < 0.7 && $myshare{$_} >= 0.10 } @figs;
my @low = grep { $myshare{$_} < 0.10 } @figs;
my $sum = sub { my $s = 0; $s += $myshare{$_} for @_; $s };
printf "figures >=0.7%%: %d holding %.2f%% ; 0.10-0.7: %d holding %.2f%% ; <0.10: %d holding %.2f%%\n",
    scalar(@ge07), $sum->(@ge07), scalar(@mid), $sum->(@mid), scalar(@low), $sum->(@low);
printf "unlisted (all but top %d): %d figures holding %.2f%%\n", scalar(@ge07), scalar(@figs)-@ge07, 100 - $sum->(@ge07);
print "top figures (struck/one/held by slice count | by ticks | by figure-run entry, with run count):\n";
for my $f (@figs[0..24]) { printf "  %-8s %7.4f%% slices=%6d  %5.2f/%5.2f/%4.2f | %5.2f/%5.2f/%4.2f | %5.2f/%5.2f/%4.2f runs=%d  class=%s\n", $f eq '' ? '(none)' : $f,
    $myshare{$f}, $slices{$f}, (map { 100*($att{$f}{$_}//0)/$slices{$f} } qw(struck one held)),
    (map { 100*($attT{$f}{$_}//0)/$ticks{$f} } qw(struck one held)), (map { 100*($attR{$f}{$_}//0)/$runs{$f} } qw(struck one held)), $runs{$f}, $mycls{$f}; }
printf "time carrying a 7th above the lowest voice (raw slices): %d ticks = %.2f%%\n", $sev_ticks, 100*$sev_ticks/$total;
print "class aggregation (by figure->class): ", join('  ', map { sprintf "%s %.2f%% (%d figs, %d slices)", $_, 100*$classtime{$_}/$total, $clscount{$_}, $classslices{$_} } sort keys %classtime), "\n";
my %sc_time; my %sc_slices;
for my $f (@figs) { for my $c (keys %{$classfig{$f}}) { $sc_time{$c} += $classfig{$f}{$c}; } }
print "class aggregation (by slices.csv Class column): ", join('  ', map { sprintf "%s %.2f%%", $_, 100*$sc_time{$_}/$total } sort keys %sc_time), "\n";
# figure->class mismatches against the Class column
for my $f (@figs) { my @c = keys %{$classfig{$f}}; if (@c > 1 || $c[0] ne $mycls{$f}) { printf "  class mismatch: figure %s mine=%s column=%s\n", $f eq ''?'(none)':$f, $mycls{$f}, join('/', map {"$_=$classfig{$f}{$_}"} @c); } }
printf "two root-position triads: %.2f%% ; six figures: %.2f%% ; 6/4 both: %.2f%% ; bare 4th: %.2f%%\n",
    $myshare{'4,7'}+$myshare{'3,7'}, $myshare{'4,7'}+$myshare{'3,7'}+$myshare{'4'}+$myshare{'3'}+$myshare{'3,8'}+$myshare{'4,9'},
    $myshare{'5,8'}+$myshare{'5,9'}, $myshare{'5'};
# held share for X figures exactly
my $xheld = 0; my $xsl = 0; for my $f (@figs) { next unless $mycls{$f} eq 'X'; $xheld += $att{$f}{held}//0; $xsl += $slices{$f}; }
printf "X-class slices with Attacks==0 (held): %d of %d\n", $xheld, $xsl;
my @xheldfigs = grep { $mycls{$_} eq 'X' && ($att{$_}{held}//0) > 0 } @figs;
print "  X figures with any held slice: ", join(' ', map { "$_(".$att{$_}{held}.")" } @xheldfigs), "\n" if @xheldfigs;
my $ddheld = 0; for my $f (@figs) { next unless $mycls{$f} eq 'D-dissonant'; $ddheld += $att{$f}{held}//0; }
print "D-dissonant held slices: $ddheld\n";

# ---------- compare with sonority_census.csv ----------
print "\n== compare sonority_census.csv ==\n";
open($fh, '<', "$R/sonority_census.csv") or die $!;
$hdr = <$fh>; my $nrow = 0; my %filefig;
while (my $l = <$fh>) { chomp $l; my @f = csv_split($l); $nrow++;
    my ($fig,$name,$card,$sl,$tk,$share,$struck,$one,$held,$med,$p90,$max,$c61) = @f;
    $filefig{$fig} = \@f;
    if (!exists $ticks{$fig}) { print "  file figure $fig not in my census\n"; next; }
    my @d = sort {$a<=>$b} @{$durs{$fig}}; my $n = @d;
    my $mymed = ($n % 2 ? $d[($n-1)/2] : ($d[$n/2-1] + $d[$n/2])/2)/$Q;
    my $myp90 = $d[ int(0.9*$n + 0.999999) - 1 ]/$Q;
    my $mymax = $d[-1]/$Q;
    my @diff;
    push @diff, "slices $sl vs $slices{$fig}" if $sl != $slices{$fig};
    push @diff, "ticks $tk vs $ticks{$fig}" if $tk != $ticks{$fig};
    push @diff, sprintf("share %s vs %.4f", $share, $myshare{$fig}) if abs($share - $myshare{$fig}) > 0.00051;
    push @diff, sprintf("struck %s vs %.2f", $struck, 100*($att{$fig}{struck}//0)/$slices{$fig}) if abs($struck - 100*($att{$fig}{struck}//0)/$slices{$fig}) > 0.0051;
    push @diff, sprintf("one %s vs %.2f", $one, 100*($att{$fig}{one}//0)/$slices{$fig}) if abs($one - 100*($att{$fig}{one}//0)/$slices{$fig}) > 0.0051;
    push @diff, sprintf("held %s vs %.2f", $held, 100*($att{$fig}{held}//0)/$slices{$fig}) if abs($held - 100*($att{$fig}{held}//0)/$slices{$fig}) > 0.0051;
    push @diff, "med $med vs $mymed" if $med != $mymed;
    push @diff, "p90 $p90 vs $myp90" if $p90 != $myp90;
    push @diff, "max $max vs $mymax" if $max != $mymax;
    push @diff, "class $c61 vs $mycls{$fig}" if $c61 ne $mycls{$fig};
    push @diff, "card $card vs ".(($fig eq '' ? 0 : scalar(split /,/, $fig))+1) if $card != (($fig eq '' ? 0 : scalar(split /,/, $fig))+1);
    print "  $fig: ", join('; ', @diff), "\n" if @diff;
}
close $fh;
print "  file rows=$nrow, my figures=".scalar(@figs)."; file figures missing from mine: ", join(' ', grep { !exists $ticks{$_} } keys %filefig), "\n";
print "  my figures missing from file: ", join(' ', grep { !exists $filefig{$_} } @figs), "\n";

# ---------- §15.2 bass degree ----------
print "\n== 15.2 by bass degree (share of figure time) ==\n";
for my $f ('4,7','3,7','5,7','3,9','3,10','7') {
    printf "  %-5s ", $f; for my $d (0..11) { printf "%d:%6.2f ", $d, 100*($bassdeg{$f}{$d}//0)/$ticks{$f}; } print "\n"; }
printf "  4,7 on 0+5+7: %.2f ; 3,7 on 0+5+7: %.2f\n", 100*($bassdeg{'4,7'}{0}+$bassdeg{'4,7'}{5}+$bassdeg{'4,7'}{7})/$ticks{'4,7'},
    100*($bassdeg{'3,7'}{0}+$bassdeg{'3,7'}{5}+$bassdeg{'3,7'}{7})/$ticks{'3,7'};
print "compare sonority_census_by_bass_degree.csv (diff > 0.05 pt or ticks):\n";
open($fh, '<', "$R/sonority_census_by_bass_degree.csv") or die $!;
$hdr = <$fh>; $nrow = 0; my $nbad = 0;
while (my $l = <$fh>) { chomp $l; my @f = csv_split($l); $nrow++; my ($fig,$name,$deg,$tk,$sh) = @f;
    my $mine = $bassdeg{$fig}{$deg} // 0; my $mysh = 100*$mine/$ticks{$fig};
    if ($tk != $mine || abs($sh - $mysh) > 0.051) { $nbad++; printf "  %s deg %s: file %d (%.2f) mine %d (%.2f)\n", $fig, $deg, $tk, $sh, $mine, $mysh if $nbad <= 40; } }
close $fh; print "  rows=$nrow differing=$nbad\n";

# ---------- §15.3 stations ----------
print "\n== 15.3 stations ==\n";
my @ST = ('opening','body','approach','suspension','arrival','after-last-arrival','no-arrival');
my $Ttot = 0; $Ttot += $_ for values %statT_ov;
print "station shares of corpus (overlap, variant A opening undivided): ", join(' ', map { sprintf "%s %.2f%%", $_, 100*($statT_ov{$_}//0)/$total } @ST), "\n";
print "station shares of corpus (start-tick binning):                   ", join(' ', map { sprintf "%s %.2f%%", $_, 100*($statT_st{$_}//0)/$total } @ST), "\n";
print "station shares (overlap, variant B opening subdivided): ", join(' ', map { sprintf "%s %.2f%%", $_, 100*($statT_ovB{$_}//0)/$total } sort keys %statT_ovB), "\n";
for my $f ('4,7','3,7','5,7','3,10','3,9','4,9','') {
    printf "  %-5s overlap: ", $f eq '' ? '(none)' : $f; for my $s (@ST[0..5]) { printf "%s %6.2f ", substr($s,0,4), 100*($stat_ov{$f}{$s}//0)/$statT_ov{$s}; }
    print " | start-tick: "; for my $s (@ST[0..5]) { printf "%s %6.2f ", substr($s,0,4), 100*($stat_st{$f}{$s}//0)/$statT_st{$s}; } print "\n"; }
printf "  5,7 susp/body ratio %.1f ; 3,10 susp/body %.1f ; 3,9 arrival/body %.1f ; 4,7 arrival/corpus %.2f ; (none) opening/body %.1f\n",
    ($stat_ov{'5,7'}{suspension}/$statT_ov{suspension})/($stat_ov{'5,7'}{body}/$statT_ov{body}),
    ($stat_ov{'3,10'}{suspension}/$statT_ov{suspension})/($stat_ov{'3,10'}{body}/$statT_ov{body}),
    ($stat_ov{'3,9'}{arrival}/$statT_ov{arrival})/($stat_ov{'3,9'}{body}/$statT_ov{body}),
    ($stat_ov{'4,7'}{arrival}/$statT_ov{arrival})/($ticks{'4,7'}/$total),
    ($stat_ov{''}{opening}/$statT_ov{opening})/($stat_ov{''}{body}/$statT_ov{body});
printf "  5,7 + 3,10 share of suspension cell: %.1f%%\n", 100*($stat_ov{'5,7'}{suspension}+$stat_ov{'3,10'}{suspension})/$statT_ov{suspension};
print "compare sonority_census_by_station.csv (overlap weighting; diff > 0.05 pt or ticks):\n";
open($fh, '<', "$R/sonority_census_by_station.csv") or die $!;
$hdr = <$fh>; $nrow = 0; $nbad = 0; my $nbad_st = 0; my %filestation;
while (my $l = <$fh>) { chomp $l; my @f = csv_split($l); $nrow++; my ($fig,$name,$st,$tk,$shf,$shs) = @f;
    $filestation{$st} += $tk;
    my $mine = $stat_ov{$fig}{$st} // 0; my $mys = 100*$mine/$statT_ov{$st}; my $myf = 100*$mine/$ticks{$fig};
    if ($tk != $mine || abs($shs - $mys) > 0.051 || abs($shf - $myf) > 0.051) { $nbad++; printf "  %s %s: file %d (fig %.2f, station %.2f) mine-overlap %d (%.2f, %.2f) mine-start %d\n", $fig, $st, $tk, $shf, $shs, $mine, $myf, $mys, $stat_st{$fig}{$st}//0 if $nbad <= 30; }
    my $mst = $stat_st{$fig}{$st} // 0; $nbad_st++ if $tk != $mst; }
close $fh; print "  rows=$nrow differing from overlap=$nbad ; differing from start-tick=$nbad_st\n";
print "  file station totals: ", join(' ', map { sprintf "%s %d (%.2f%%)", $_, $filestation{$_}, 100*$filestation{$_}/$total } sort keys %filestation), "\n";
print "  my overlap totals:   ", join(' ', map { sprintf "%s %d (%.2f%%)", $_, $statT_ov{$_}//0, 100*($statT_ov{$_}//0)/$total } sort keys %filestation), "\n";
print "  my start-tick totals:", join(' ', map { sprintf "%s %d (%.2f%%)", $_, $statT_st{$_}//0, 100*($statT_st{$_}//0)/$total } sort keys %filestation), "\n";

# ---------- §15.4 ----------
print "\n== 15.4 ==\n";
for my $f ('5,7','3,10','2,7','3,7,10','4,7,11','2,4,7','3,5','4,5,7') {
    my @d = sort {$a<=>$b} @{$durs{$f}}; my $n = @d;
    my $med = ($n % 2 ? $d[($n-1)/2] : ($d[$n/2-1] + $d[$n/2])/2)/$Q;
    my $p90 = $d[ int(0.9*$n + 0.999999) - 1 ]/$Q;
    printf "  %-7s events=%5d struck=%.1f one=%.1f held=%.2f med=%gq p90=%gq max=%gq\n", $f, $slices{$f},
        100*($att{$f}{struck}//0)/$slices{$f}, 100*($att{$f}{one}//0)/$slices{$f}, 100*($att{$f}{held}//0)/$slices{$f}, $med, $p90, $d[-1]/$Q; }
# write station table for record
open(my $os, '>', "$OUT/my_station.csv") or die $!;
print $os "Figure,Station,TicksOverlap,ShareOfStationOverlap,TicksStartTick,ShareOfStationStartTick\n";
for my $f (@figs) { for my $s (@ST[0..5]) { my $a = $stat_ov{$f}{$s}//0; my $b = $stat_st{$f}{$s}//0; next unless $a||$b;
    printf $os "\"%s\",%s,%d,%.4f,%d,%.4f\n", $f, $s, $a, 100*$a/$statT_ov{$s}, $b, 100*$b/$statT_st{$s}; } }
close $os;
open(my $ob, '>', "$OUT/my_bass_degree.csv") or die $!;
print $ob "Figure,Degree,Ticks,ShareOfFigure\n";
for my $f (@figs) { for my $d (0..11) { my $a = $bassdeg{$f}{$d}//0; next unless $a; printf $ob "\"%s\",%d,%d,%.4f\n", $f, $d, $a, 100*$a/$ticks{$f}; } }
close $ob;
