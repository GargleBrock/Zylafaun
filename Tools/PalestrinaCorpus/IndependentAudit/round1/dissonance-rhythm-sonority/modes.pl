#!/usr/bin/perl
# modes.pl -- build the File -> Mode / FinalPc / Mass map from root_trace_phrases.csv and
# outer_motion_events.csv, check the two against each other and against the slices.csv file list,
# and print the per-mode census of section 6.2.  Writes modes_map.tsv beside this script.
use strict; use warnings;
my $R = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results";
my $OUT = "E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round1/dissonance-rhythm-sonority";

sub split_csv { # minimal quoted-field CSV split
    my ($line) = @_; my @f; my $cur = ''; my $q = 0;
    for my $ch (split //, $line) {
        if ($q) { if ($ch eq '"') { $q = 0 } else { $cur .= $ch } }
        else { if ($ch eq '"') { $q = 1 } elsif ($ch eq ',') { push @f, $cur; $cur = '' } else { $cur .= $ch } }
    }
    push @f, $cur; return @f;
}
sub header { my ($fh) = @_; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split_csv($h); my %i; $i{$h[$_]} = $_ for 0..$#h; return %i; }

# 1. file list from slices.csv
my %files;
open my $S, '<', "$R/slices.csv" or die; my %si = header($S);
while (<$S>) { my $f = (split /,/, $_, 2)[0]; $files{$f}++; }
close $S;
printf "slices.csv: %d distinct files\n", scalar keys %files;

# 2. root_trace_phrases
my (%rtpMode, %rtpFinal);
open my $P, '<', "$R/root_trace_phrases.csv" or die; my %pi = header($P);
while (my $l = <$P>) { $l =~ s/\r?\n$//; my @f = split_csv($l); my $file = $f[$pi{File}];
    $rtpMode{$file}{$f[$pi{Mode}]}++; $rtpFinal{$file}{$f[$pi{FinalPc}]}++; }
close $P;
printf "root_trace_phrases: %d files\n", scalar keys %rtpMode;

# 3. outer_motion_events
my (%omeMode, %omeMass);
open my $O, '<', "$R/outer_motion_events.csv" or die; my %oi = header($O);
while (my $l = <$O>) { $l =~ s/\r?\n$//; my @f = split_csv($l); my $file = $f[$oi{File}];
    $omeMode{$file}{$f[$oi{Mode}]}++; $omeMass{$file}{$f[$oi{Mass}]}++; }
close $O;
printf "outer_motion_events: %d files\n", scalar keys %omeMode;

# 4. checks
my ($missR, $missO, $multiR, $multiO, $disagree) = (0,0,0,0,0);
my %modeOf; my %finalOf; my %massOf;
open my $M, '>', "$OUT/modes_map.tsv" or die;
print $M "File\tMode\tFinalPc\tMass\tFolder\n";
for my $f (sort keys %files) {
    my ($mr, $mo, $fin, $mass) = ('', '', '', '');
    if (exists $rtpMode{$f}) { my @m = keys %{$rtpMode{$f}}; $multiR++ if @m > 1; $mr = join '|', sort @m; my @fi = keys %{$rtpFinal{$f}}; $fin = join '|', sort @fi; } else { $missR++; }
    if (exists $omeMode{$f}) { my @m = keys %{$omeMode{$f}}; $multiO++ if @m > 1; $mo = join '|', sort @m; my @ma = keys %{$omeMass{$f}}; $mass = join '|', sort @ma; } else { $missO++; }
    if ($mr ne '' && $mo ne '' && $mr ne $mo) { $disagree++; print "DISAGREE $f rtp=$mr ome=$mo\n"; }
    my $mode = $mr ne '' ? $mr : $mo;
    if ($mode eq '') { print "NO MODE for $f\n"; }
    my $folder = $f; $folder =~ s/[\\\/][^\\\/]*$//; $folder =~ s/^.*[\\\/]//;
    $modeOf{$f} = $mode; $finalOf{$f} = $fin; $massOf{$f} = $mass ne '' ? $mass : $folder;
    print $M join("\t", $f, $mode, $fin, $massOf{$f}, $folder), "\n";
}
close $M;
print "missing in rtp: $missR; missing in ome: $missO; multi-mode files rtp: $multiR ome: $multiO; disagreements: $disagree\n";

# 5. census
my (%movs, %works, %finals, %workModes, %allWorks);
for my $f (keys %modeOf) { my $m = $modeOf{$f}; $movs{$m}++; $works{$m}{$massOf{$f}}++; $finals{$m}{$finalOf{$f}}++; $workModes{$massOf{$f}}{$m}++; $allWorks{$massOf{$f}}++; }
printf "distinct works (Mass column / folder): %d\n", scalar keys %allWorks;
my $multi = grep { scalar(keys %{$workModes{$_}}) > 1 } keys %workModes;
printf "works spanning more than one mode: %d\n", $multi;
my $multiCls = 0; for my $w (keys %workModes) { my @m = grep { $_ ne 'unclassified' && $_ ne 'unknown' } keys %{$workModes{$w}}; $multiCls++ if @m > 1; }
printf "works spanning more than one classified mode: %d\n", $multiCls;
my @pcn = qw(C C# D Eb E F F# G Ab A Bb B);
for my $m (sort { $movs{$b} <=> $movs{$a} } keys %movs) {
    my $fin = join ', ', map { "$pcn[$_] x$finals{$m}{$_}" } sort { $finals{$m}{$b} <=> $finals{$m}{$a} } keys %{$finals{$m}};
    printf "%-14s movements %4d  works %3d  finals: %s\n", $m, $movs{$m}, scalar(keys %{$works{$m}}), $fin;
}
my %fam = (Lydian=>'major', Mixolydian=>'major', Ionian=>'major', Dorian=>'minor', Phrygian=>'minor', Aeolian=>'minor');
my (%fm, %fw); for my $f (keys %modeOf) { my $fa = $fam{$modeOf{$f}} or next; $fm{$fa}++; $fw{$fa}{$massOf{$f}}++; }
printf "family %-6s movements %4d works %3d\n", $_, $fm{$_}, scalar keys %{$fw{$_}} for sort keys %fm;
print "\nworks (Mass) list with movement counts:\n";
printf "  %-60s %d\n", $_, $allWorks{$_} for sort keys %allWorks;
