#!/usr/bin/perl
# Probe: can the number in a kern file name stand for a work (one Mass)? Count files per number and
# the movement types each number carries; count modes per number.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %mode; open(my $fh, '<', "$R/skeleton_entries.csv") or die $!; <$fh>;
while (<$fh>) { my ($f,$m) = split /,/; $mode{$f} = $m; } close $fh;
my (%files, %types, %modes, %prefixcount);
for my $f (keys %mode) { my $b = $f; $b =~ s/.*\\//; $b =~ s/\.(krn|mid)$//;
    my $num = $b =~ /^Sicut/ ? 'motet' : $b =~ /_(\d+)/ ? $1 : 'none';
    my $type = $b; $type =~ s/_\d+.*//; $type =~ s/_[abc]$//; $type =~ s/_rpt.*//;
    $files{$num}++; $types{$num}{$type}++; $modes{$num}{$mode{$f}}++; $prefixcount{$type}++; }
print "movement types: ", join(' ', map {"$_=$prefixcount{$_}"} sort keys %prefixcount), "\n";
printf "numbers: %d ; files per number: min %d max %d\n", scalar(keys %files), (sort {$a<=>$b} values %files)[0], (sort {$b<=>$a} values %files)[0];
my %modesPer; $modesPer{scalar keys %{$modes{$_}}}++ for keys %modes;
print "numbers by count of distinct modes: ", join(' ', map {"$_ modes: $modesPer{$_}"} sort keys %modesPer), "\n";
for my $n (sort keys %files) { next unless $files{$n} > 16 || scalar(keys %{$types{$n}}) > 8;
    print "  number $n: $files{$n} files; types ", join(' ', map {"$_=$types{$n}{$_}"} sort keys %{$types{$n}}), "; modes ", join(' ', map {"$_=$modes{$n}{$_}"} sort keys %{$modes{$n}}), "\n"; }
# works per mode under 'number = work'
my %wpm; for my $n (keys %modes) { $wpm{$_}++ for keys %{$modes{$n}}; }
print "works per mode (number = work): ", join(' ', map {"$_=$wpm{$_}"} sort keys %wpm), "\n";
# how many numbers carry the full ordinary (Kyrie, Gloria, Credo, Sanctus, Agnus)?
my $full = grep { my $t = $types{$_}; $t->{Kyrie} && $t->{Gloria} && $t->{Credo} && $t->{Sanctus} && (grep { /^Agnus/ } keys %$t) } keys %types;
print "numbers carrying Kyrie+Gloria+Credo+Sanctus+Agnus: $full\n";
print "sample numbers: ", join(' | ', map { "$_: ".join(' ', sort keys %{$types{$_}}) } (sort keys %files)[0..5]), "\n";
