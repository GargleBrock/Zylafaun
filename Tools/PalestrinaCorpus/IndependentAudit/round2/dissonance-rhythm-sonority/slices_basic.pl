#!/usr/bin/perl
# slices_basic.pl -- from slices.csv: class census (findings 5), dissonant slices of an eighth or less
# (finding 4), merged dissonant runs (25a), slices after a gap (23), triad-to-triad successions and the
# diminished triad's participation (12), and per-movement figures for the mode study -> perfile.tsv.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/dissonance-rhythm-sonority';
my $MOTET = qr/\.mid$/;
my %PC = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub rootpc { my $r = shift; return undef unless defined $r && $r ne '';
    my ($l, $acc) = $r =~ /^([A-G])([#b\-+]*)$/ or return undef; my $p = $PC{$l};
    for (split //, $acc) { $p++ if $_ eq '#' || $_ eq '+'; $p-- if $_ eq 'b' || $_ eq '-' } return $p % 12 }

open my $fh, '<', "$R/slices.csv" or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;

my (%cls, %cls_x, %cls_m, %roots);
my ($nd, $nd96, $nd_x, $nd96_x, $nd96_old, $nx, $nx96, $nx_x, $nx96_x) = (0)x9;   # dissonant = X + D-dissonant ; nx = X alone
my ($drun_max, $drun_over4, $drun_n, $xrun_max, $xrun_over4) = (0,0,0,0,0);
my ($gaps, %gapclass, %openclass, $overlaps, $unsorted) = (0);
my ($tt, $rc, $sameroot, $samerootchg, $dim_either_rc, $dim_dim_rc, $dim_dim_same, $dim_either_all, $aug_either_rc) = (0)x9;
my (%qpair, %rootmove); my @dimdim;
my %pf;   # per file accumulators
my $prev; my $prevfile = ''; my ($drun_s, $drun_e, $xrun_s, $xrun_e);
my $nrows = 0;
sub closeruns {
    if (defined $drun_s) { my $len = $drun_e - $drun_s; $drun_n++; $drun_max = $len if $len > $drun_max; $drun_over4++ if $len > 768; undef $drun_s }
    if (defined $xrun_s) { my $len = $xrun_e - $xrun_s; $xrun_max = $len if $len > $xrun_max; $xrun_over4++ if $len > 768; undef $xrun_s }
}
while (my $l = <$fh>) {
    chomp $l; $l =~ s/\r$//; next if $l eq '';
    my @f = split /,/, $l, -1; $nrows++;
    my ($file, $s, $d, $cls, $q, $root, $inv, $att, $meas, $beat, $pit) = @f[ map { $ix{$_} } qw(File StartTick DurTicks Class Quality Root Inversion Attacks Measure Beat Pitches) ];
    my $e = $s + $d; my $mot = ($file =~ $MOTET) ? 1 : 0;
    $cls{$cls}++; if ($mot) { $cls_m{$cls}++ } else { $cls_x{$cls}++ }
    $roots{$root}++ if $cls eq 'T';
    my $isdiss = ($cls eq 'X' || $cls eq 'D-dissonant');
    if ($isdiss) { $nd++; $nd96++ if $d <= 96; unless ($mot) { $nd_x++; $nd96_x++ if $d <= 96; $nd96_old++ if $d <= 96 } else { $nd96_old++ if $d/2 <= 96 } }
    if ($cls eq 'X') { $nx++; $nx96++ if $d <= 96; unless ($mot) { $nx_x++; $nx96_x++ if $d <= 96 } }
    my $p = $pf{$file} //= { sound=>0, T=>0, maj=>0, min=>0, dim=>0, aug=>0, rc=>0, fifth=>0, up5=>0, up7=>0 };
    $p->{sound} += $d;
    if ($cls eq 'T') { $p->{T} += $d; $p->{$q} += $d if defined $p->{$q} }
    my $newfile = ($file ne $prevfile);
    if ($newfile) { closeruns(); $openclass{$cls}++; undef $prev }
    my $adjacent = 0;
    if (defined $prev) {
        if ($s > $prev->{e}) { $gaps++; $gapclass{$cls}++ }
        elsif ($s < $prev->{e}) { $overlaps++ }
        else { $adjacent = 1 }
        $unsorted++ if $s < $prev->{s};
    }
    # dissonant runs (merged contiguous slices)
    if ($isdiss && $adjacent && defined $drun_s) { $drun_e = $e }
    elsif ($isdiss) { if (defined $drun_s) { my $len = $drun_e - $drun_s; $drun_n++; $drun_max = $len if $len > $drun_max; $drun_over4++ if $len > 768 } $drun_s = $s; $drun_e = $e }
    else { if (defined $drun_s) { my $len = $drun_e - $drun_s; $drun_n++; $drun_max = $len if $len > $drun_max; $drun_over4++ if $len > 768; undef $drun_s } }
    if ($cls eq 'X' && $adjacent && defined $xrun_s) { $xrun_e = $e }
    elsif ($cls eq 'X') { if (defined $xrun_s) { my $len = $xrun_e - $xrun_s; $xrun_max = $len if $len > $xrun_max; $xrun_over4++ if $len > 768 } $xrun_s = $s; $xrun_e = $e }
    else { if (defined $xrun_s) { my $len = $xrun_e - $xrun_s; $xrun_max = $len if $len > $xrun_max; $xrun_over4++ if $len > 768; undef $xrun_s } }
    # triad to triad
    if ($adjacent && $prev->{cls} eq 'T' && $cls eq 'T') {
        $tt++;
        my $dimE = ($prev->{q} eq 'dim' || $q eq 'dim');
        $dim_either_all++ if $dimE;
        if ($prev->{root} ne $root) {
            $rc++; $p->{rc}++;
            my ($a, $b) = (rootpc($prev->{root}), rootpc($root));
            my $iv = defined $a && defined $b ? ($b - $a) % 12 : -1; $rootmove{$iv}++;
            if ($iv == 5 || $iv == 7) { $p->{fifth}++ } $p->{up5}++ if $iv == 5; $p->{up7}++ if $iv == 7;
            $qpair{"$prev->{q}>$q"}++;
            $dim_either_rc++ if $dimE; $aug_either_rc++ if ($prev->{q} eq 'aug' || $q eq 'aug');
            if ($prev->{q} eq 'dim' && $q eq 'dim') { $dim_dim_rc++; push @dimdim, "$file bar $prev->{meas} beat $prev->{beat} [$prev->{pit}] root $prev->{root} $prev->{inv} ($prev->{d} ticks) -> bar $meas beat $beat [$pit] root $root $inv ($d ticks)" }
        } else { $sameroot++; if ($prev->{q} ne $q || $prev->{inv} ne $inv) { $samerootchg++; $dim_dim_same++ if $prev->{q} eq 'dim' && $q eq 'dim' } }
    }
    $prev = { s=>$s, e=>$e, cls=>$cls, q=>$q, root=>$root, inv=>$inv, meas=>$meas, beat=>$beat, pit=>$pit, d=>$d };
    $prevfile = $file;
}
closeruns();
close $fh;
my $tot = 0; $tot += $_ for values %cls; my $tot_x = 0; $tot_x += $_ for values %cls_x;
print "rows $nrows ; unsorted $unsorted ; overlapping slices $overlaps\n";
print "class census: class  all  motet-excluded  motet-only\n";
for my $c (sort { $cls{$b} <=> $cls{$a} } keys %cls) { printf "  %-12s %7d  %7d  %5d\n", $c, $cls{$c}, $cls_x{$c} // 0, $cls_m{$c} // 0 }
print "  totals $tot ; motet excluded $tot_x\n";
printf "dissonant slices (X + D-dissonant): %d ; <=96 ticks %d = %.3f%%\n", $nd, $nd96, 100*$nd96/$nd;
printf "   motet excluded: %d ; <=96 %d = %.3f%%\n", $nd_x, $nd96_x, 100*$nd96_x/$nd_x;
printf "   motet in old (halved) frame: <=96 %d of %d = %.3f%%\n", $nd96_old, $nd, 100*$nd96_old/$nd;
printf "   X alone: %d ; <=96 %d = %.3f%% ; motet excluded %.3f%%\n", $nx, $nx96, 100*$nx96/$nx, 100*$nx96_x/$nx_x;
printf "merged dissonant runs (X+D-dissonant, contiguous): n %d ; longest %.2f q ; longer than 4 q: %d ; X-only runs: longest %.2f q, over 4 q: %d\n", $drun_n, $drun_max/192, $drun_over4, $xrun_max/192, $xrun_over4;
print "gaps between consecutive slices of a movement: $gaps ; class of the slice after the gap: ", join(' ', map {"$_=$gapclass{$_}"} sort keys %gapclass), "\n";
printf "   T after gap: %.2f%%\n", 100*($gapclass{T} // 0)/$gaps if $gaps;
print "movement openings (first slice): ", join(' ', map {"$_=$openclass{$_}"} sort keys %openclass), "\n";
print "adjacent T->T pairs: $tt ; root changes $rc ; same root $sameroot (of which quality/inversion changes $samerootchg)\n";
printf "quality succession among root changes (n=%d):\n", $rc;
for my $k (sort { $qpair{$b} <=> $qpair{$a} } keys %qpair) { printf "  %-10s %6d  %.2f%%\n", $k, $qpair{$k}, 100*$qpair{$k}/$rc }
printf "diminished on either side: of root changes %d = %.3f%% ; of all adjacent T->T pairs %d = %.3f%% ; of root changes + same-root quality/inversion changes = %.3f%%\n",
    $dim_either_rc, 100*$dim_either_rc/$rc, $dim_either_all, 100*$dim_either_all/$tt, 100*$dim_either_all/($rc+$samerootchg);
printf "augmented on either side of a root change: %d = %.3f%%\n", $aug_either_rc, 100*$aug_either_rc/$rc;
printf "dim -> dim with a root change: %d (%.3f%%) ; dim -> dim same root (inversion change): %d\n", $dim_dim_rc, 100*$dim_dim_rc/$rc, $dim_dim_same;
print "  $_\n" for @dimdim;
print "root motion (semitones up, mod 12): ", join('  ', map { sprintf("%s=%.2f%%", $_, 100*$rootmove{$_}/$rc) } sort { $a <=> $b } keys %rootmove), "\n";
print "distinct Root strings of T slices: ", join(' ', map {"$_=$roots{$_}"} sort keys %roots), "\n";
open my $o, '>', "$OUT/perfile.tsv" or die $!;
print $o join("\t", qw(File sound T maj min dim aug rc fifth up5 up7)), "\n";
for my $f (sort keys %pf) { my $p = $pf{$f}; print $o join("\t", $f, map { $p->{$_} } qw(sound T maj min dim aug rc fifth up5 up7)), "\n" }
close $o;
my $withT = grep { $pf{$_}{T} > 0 } keys %pf; my $withRC = grep { $pf{$_}{rc} > 0 } keys %pf;
print "movements: ", scalar(keys %pf), " ; with triad time $withT ; with a root change $withRC\n";
