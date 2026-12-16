#!/usr/bin/perl
# works.pl -- Findings 13 and 21: mode per movement (root_trace_phrases.csv), work per movement
# (outer_motion_events.csv Mass column), which movements lack a work label, and whether any other
# CSV in Results carries a work identity. Writes map.tsv (File, Mode, Mass).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $OUT = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/dissonance-rhythm-sonority';

sub csvsplit {
    my ($line) = @_; my @f; my $cur = ''; my $q = 0;
    for my $ch (split //, $line) {
        if ($q) { if ($ch eq '"') { $q = 0 } else { $cur .= $ch } }
        else { if ($ch eq '"') { $q = 1 } elsif ($ch eq ',') { push @f, $cur; $cur = '' } else { $cur .= $ch } }
    }
    push @f, $cur; return @f;
}
sub header { my ($fh) = @_; my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//; my @h = csvsplit($hdr); my %ix; $ix{$h[$_]} = $_ for 0..$#h; return (\@h, \%ix) }

# all movements, from slices.csv (File column only; fast split)
my %files;
open my $sf, '<', "$R/slices.csv" or die $!; <$sf>;
while (my $l = <$sf>) { my $i = index($l, ','); $files{substr($l, 0, $i)}++ }
close $sf;
my @all = sort keys %files;
print "movements in slices.csv: ", scalar @all, "\n";

# mode
my %mode; my %mode_conf;
open my $rf, '<', "$R/root_trace_phrases.csv" or die $!; my ($rh, $rix) = header($rf);
while (my $l = <$rf>) { chomp $l; $l =~ s/\r$//; my @f = csvsplit($l); my ($file, $m) = ($f[$rix->{File}], $f[$rix->{Mode}]);
    $mode_conf{$file}++ if defined $mode{$file} && $mode{$file} ne $m; $mode{$file} = $m }
close $rf;
print "root_trace_phrases: movements ", scalar(keys %mode), " ; conflicting modes ", scalar(keys %mode_conf), "\n";

# work
my %mass; my %mass_conf; my %omode;
open my $of, '<', "$R/outer_motion_events.csv" or die $!; my ($oh, $oix) = header($of);
while (my $l = <$of>) { chomp $l; $l =~ s/\r$//; my @f = csvsplit($l); my ($file, $m, $w) = ($f[$oix->{File}], $f[$oix->{Mode}], $f[$oix->{Mass}]);
    $mass_conf{$file}++ if defined $mass{$file} && $mass{$file} ne $w; $mass{$file} = $w; $omode{$file} = $m }
close $of;
print "outer_motion_events: movements ", scalar(keys %mass), " ; conflicting masses ", scalar(keys %mass_conf), "\n";
my $dis = 0; for (keys %omode) { $dis++ if defined $mode{$_} && $mode{$_} ne $omode{$_} } print "mode disagreements between the two files: $dis\n";

my @nomass = grep { !defined $mass{$_} } @all;
print "movements with no Mass label: ", scalar @nomass, "\n"; print "  $_  (mode ", ($mode{$_} // '?'), ")\n" for @nomass;
my @nomode = grep { !defined $mode{$_} } @all; print "movements with no Mode: ", scalar @nomode, "\n";

# distinct works
my %works; $works{$mass{$_}}++ for keys %mass;
print "distinct Mass labels: ", scalar(keys %works), "\n";
# mode census
my %mc; $mc{$mode{$_} // 'MISSING'}++ for @all;
print "mode census: ", join(' | ', map {"$_=$mc{$_}"} sort keys %mc), "\n";
# works per mode
my %wpm; for (@all) { my $m = $mode{$_} // '?'; my $w = $mass{$_} // 'UNLABELLED'; $wpm{$m}{$w}++ }
for my $m (sort keys %wpm) { my @w = keys %{$wpm{$m}}; my $u = grep { $_ eq 'UNLABELLED' } @w; printf "  %-13s works %d (incl. UNLABELLED pseudo-work: %d)\n", $m, scalar(@w) - $u, scalar(@w) }
# works spanning > 1 mode
my %modes_of_work; for (@all) { next unless defined $mass{$_}; $modes_of_work{$mass{$_}}{$mode{$_} // '?'}++ }
my $multi = grep { scalar(keys %{$modes_of_work{$_}}) > 1 } keys %modes_of_work;
print "labelled works spanning more than one mode: $multi of ", scalar(keys %modes_of_work), "\n";

open my $o, '>', "$OUT/map.tsv" or die $!;
print $o join("\t", $_, $mode{$_} // 'MISSING', $mass{$_} // 'UNLABELLED'), "\n" for @all;
close $o;

# do other CSVs carry a Work / Mass column that names these five?
opendir my $d, $R or die $!;
for my $csv (sort grep { /\.csv$/ } readdir $d) {
    open my $fh, '<', "$R/$csv" or next; my $hdr = <$fh>; next unless defined $hdr; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; $hdr =~ s/\r$//;
    my @h = csvsplit($hdr);
    my @wc = grep { $h[$_] =~ /^(Mass|Work|NormalizedWork)$/ } 0..$#h;
    next unless @wc;
    my %ix; $ix{$h[$_]} = $_ for 0..$#h;
    my $fcol = defined $ix{File} ? $ix{File} : (defined $ix{RelPath} ? $ix{RelPath} : (defined $ix{Movement} ? $ix{Movement} : undef));
    my $hits = 0; my %seen;
    while (my $l = <$fh>) { chomp $l; $l =~ s/\r$//; my @f = csvsplit($l);
        my $txt = defined $fcol ? $f[$fcol] : $l;
        for my $nm (@nomass) { my ($base) = $nm =~ /([^\\\/]+)$/; if (index($txt, $base) >= 0) { $hits++; $seen{$base} = join(' / ', map { "$h[$_]=$f[$_]" } @wc) } } }
    close $fh;
    print "$csv has work columns (", join(',', map { $h[$_] } @wc), "); rows naming one of the five: $hits\n";
    print "    $_ -> $seen{$_}\n" for sort keys %seen;
}
