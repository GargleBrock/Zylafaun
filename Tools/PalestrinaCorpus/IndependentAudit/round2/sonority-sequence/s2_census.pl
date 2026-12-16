#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- findings 3 and 10.
# Counts unnamed and "?" classes in sonority_class_census.csv and in skeleton_entries.csv,
# finds class names that appear under more than one root-basis tag, and checks that every
# census row carries a tag.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';

my (%rows, %byname, $tot_ticks, $tot_entries, $nrows, $untagged);
my (%unnamed, %qmark);
open my $fh, '<', "$R/sonority_class_census.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($class,$basis,$ticks,$n) = split /,/, $line;
    $nrows++; $tot_ticks += $ticks; $tot_entries += $n;
    $untagged++ if !defined $basis || $basis eq '';
    push @{$byname{$class}}, [$basis,$ticks,$n];
    $rows{"$class|$basis"} = [$ticks,$n];
    if ($class =~ /unnamed/) { $unnamed{rows}++; $unnamed{ticks} += $ticks; $unnamed{entries} += $n; $unnamed{basis}{$basis}++; }
    elsif ($class =~ /\?/) { $qmark{rows}++; $qmark{ticks} += $ticks; $qmark{entries} += $n; $qmark{basis}{$basis}++; }
}
close $fh;
printf "census rows %d, distinct names %d, untagged rows %d, total ticks %d, total entries %d\n",
    $nrows, scalar(keys %byname), $untagged||0, $tot_ticks, $tot_entries;
printf "unnamed {...} classes: %d rows, %d entries (%.2f%% of entries), %d ticks (%.2f%% of time); tags: %s\n",
    $unnamed{rows}, $unnamed{entries}, 100*$unnamed{entries}/$tot_entries, $unnamed{ticks}, 100*$unnamed{ticks}/$tot_ticks,
    join(', ', map {"$_=$unnamed{basis}{$_}"} sort keys %{$unnamed{basis}});
printf "'?' inside name (not unnamed): %d rows, %d entries (%.3f%%), %d ticks (%.3f%% of time); tags: %s\n",
    $qmark{rows}, $qmark{entries}, 100*$qmark{entries}/$tot_entries, $qmark{ticks}, 100*$qmark{ticks}/$tot_ticks,
    join(', ', map {"$_=$qmark{basis}{$_}"} sort keys %{$qmark{basis}});
printf "either kind: %d rows, %d entries, %.2f%% of time\n", $unnamed{rows}+$qmark{rows}, $unnamed{entries}+$qmark{entries},
    100*($unnamed{ticks}+$qmark{ticks})/$tot_ticks;

print "\nNames under more than one tag:\n";
for my $name (sort keys %byname) {
    next unless @{$byname{$name}} > 1;
    print "  $name: ", join('; ', map { "$_->[0] ticks=$_->[1] entries=$_->[2]" } @{$byname{$name}}), "\n";
}

# does the "unnamed {set}" naming keep two different sets apart? list unnamed names that share a root letter and set size
my %unnamed_sets;
for my $name (keys %byname) { next unless $name =~ /unnamed \{([^}]*)\}/; $unnamed_sets{$1}++; }
printf "\ndistinct pitch-class sets among unnamed classes: %d (of %d unnamed rows)\n", scalar(keys %unnamed_sets), $unnamed{rows};
my %setsize; for (keys %unnamed_sets) { my @p = split ' ', $_; $setsize{scalar @p}++; }
print "  set sizes: ", join(', ', map {"$_ notes: $setsize{$_}"} sort {$a<=>$b} keys %setsize), "\n";

# ---------- cross-check against skeleton_entries.csv ----------
my (%ent, %tick, %seen_pair, $E, $T);
my (%un_e, %q_e);
open $fh, '<', "$R/skeleton_entries.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$class,$rootpc,$basis,$start,$dur,$st,$pause) = split /,/, $line;
    $E++; $T += $dur;
    $seen_pair{"$class|$basis"}++;
    $ent{"$class|$basis"}++; $tick{"$class|$basis"} += $dur;
    if ($class =~ /unnamed/) { $un_e{e}++; $un_e{t} += $dur; $un_e{files}{$file}++; }
    elsif ($class =~ /\?/) { $q_e{e}++; $q_e{t} += $dur; $q_e{files}{$file}++; }
}
close $fh;
printf "\nskeleton_entries: %d entries, %d ticks; (class,tag) pairs %d; unnamed entries %d in %d movements (%.2f%% of time); '?' entries %d in %d movements\n",
    $E, $T, scalar(keys %seen_pair), $un_e{e}, scalar(keys %{$un_e{files}}), 100*$un_e{t}/$T, $q_e{e}, scalar(keys %{$q_e{files}});
my $mism = 0;
for my $k (keys %rows) { my ($t,$n) = @{$rows{$k}}; $mism++ unless defined $ent{$k} && $ent{$k}==$n && $tick{$k}==$t; }
for my $k (keys %ent) { $mism++ unless exists $rows{$k}; }
print "census vs skeleton_entries mismatching (class,tag) rows: $mism\n";

# the duplicate-name class: where do its dyad entries sit (for the slice spot check)
open my $out, '>', 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/IndependentAudit/round2/sonority-sequence/dup_name_entries.csv' or die $!;
print $out "File,Class,RootBasis,StartTick,DurTicks\n";
open $fh, '<', "$R/skeleton_entries.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$class,$rootpc,$basis,$start,$dur,$st,$pause) = split /,/, $line;
    next unless $class eq 'C Major Seventh';
    print $out join(',', $file,$class,$basis,$start,$dur), "\n";
}
close $fh; close $out;
print "wrote dup_name_entries.csv\n";
