#!/usr/bin/perl
# Round 2 verifier `sonority-sequence` -- findings 4 and 9.
# Today's dissonance_events.csv counted two ways (per event row, per note after a join to
# notes.csv), the ornament-on-substituted-note residue, and a per-file comparison of the
# exception kinds against the August skeleton_exceptions.csv.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';

# ---------- notes: per File|Voice|Rank, sorted onsets ----------
my %notes;
open my $fh, '<', "$R/notes.csv" or die $!;
my $hdr = <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$voice,$rank,$pos,$on,$dur,$pitch) = split /,/, $line;
    push @{$notes{"$file|$voice|$rank"}}, [$on+0, $dur+0, $pitch+0];
}
close $fh;
for my $k (keys %notes) { @{$notes{$k}} = sort { $a->[0] <=> $b->[0] } @{$notes{$k}}; }
print "notes loaded: ", scalar(keys %notes), " voice streams\n";

sub find_note {
    my ($arr, $tick, $pitch) = @_;
    my ($lo, $hi) = (0, scalar(@$arr)-1);
    while ($lo < $hi) { my $mid = int(($lo+$hi+1)/2); if ($arr->[$mid][0] <= $tick) { $lo = $mid } else { $hi = $mid-1 } }
    for (my $i = $lo; $i >= 0 && $i > $lo-8; $i--) {
        my $n = $arr->[$i];
        return $n->[0] if $n->[0] <= $tick && $n->[0]+$n->[1] > $tick && $n->[2] == $pitch;
    }
    return undef;
}

# ---------- events ----------
my (%ev_kind, %note_kinds, $unmatched, %unmatched_kind);
my (%file_kind_ev, %file_kind_notes_seen);
open $fh, '<', "$R/dissonance_events.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$voice,$rank,$pos,$tick,$meas,$beat,$dur,$pitch,$name,$struck,$kind,$bc) = split /,/, $line;
    $ev_kind{$kind}++;
    $file_kind_ev{$file}{$kind}++;
    my $arr = $notes{"$file|$voice|$rank"};
    my $on = $arr ? find_note($arr, $tick, $pitch) : undef;
    if (!defined $on) { $unmatched++; $unmatched_kind{$kind}++; $on = "T$tick"; }
    my $id = "$file|$voice|$rank|$on|$pitch";
    $note_kinds{$id}{$kind}++;
    $file_kind_notes_seen{$file}{$kind}{$id} = 1;
}
close $fh;
print "events not matched to a note: ", ($unmatched||0), " (", join(', ', map {"$_=$unmatched_kind{$_}"} sort keys %unmatched_kind), ")\n";

# per kind: events vs distinct notes
my (%note_kind_count, %multi);
for my $id (keys %note_kinds) {
    for my $k (keys %{$note_kinds{$id}}) { $note_kind_count{$k}++; $multi{$k}++ if $note_kinds{$id}{$k} > 1; }
}
my %s4 = ('passive-hold'=>56995,'agent-of-suspension'=>53241,'irregular-hold'=>36191,'passing'=>32025,'suspension'=>30023,
          'neighbor'=>7944,'appoggiatura'=>2279,'other-struck'=>1543,'escape'=>1501,'cambiata'=>659,'anticipation'=>460,'entered-from-rest'=>323);
my %s18 = ('passing'=>31929,'neighbor'=>7789,'escape'=>1502,'cambiata'=>659,'anticipation'=>460,'suspension'=>29506,'appoggiatura'=>2279,
           'irregular-hold'=>36124,'other-struck'=>1542,'entered-from-rest'=>323);
print "\nkind | today's events | today's distinct notes | notes with >1 event of the kind | section-4 table | section-18\n";
for my $k (sort { $ev_kind{$b} <=> $ev_kind{$a} } keys %ev_kind) {
    printf "%-20s | %6d | %6d | %5d | %6s | %6s\n", $k, $ev_kind{$k}, $note_kind_count{$k}, $multi{$k}||0, $s4{$k}//'-', $s18{$k}//'-';
}

# ---------- notes carrying more than one kind ----------
my %combo; my (%residue_ev, %residue_notes);
my %subst = map {$_=>1} ('suspension','appoggiatura');
my %orn = map {$_=>1} ('passing','neighbor','escape','cambiata','anticipation');
for my $id (keys %note_kinds) {
    my @k = sort keys %{$note_kinds{$id}};
    next if @k == 1;
    $combo{join('+',@k)}++;
    my $has_sub = grep { $subst{$_} } @k;
    if ($has_sub) { for my $k (@k) { if ($orn{$k}) { $residue_notes{$k}++; $residue_ev{$k} += $note_kinds{$id}{$k}; } } }
}
print "\nnotes with more than one kind (combination: count):\n";
printf "  %-60s %d\n", $_, $combo{$_} for sort { $combo{$b} <=> $combo{$a} } keys %combo;
print "residue (ornament kind on a note that also carries suspension or appoggiatura): ",
    join(', ', map {"$_ notes=$residue_notes{$_} events=$residue_ev{$_}"} sort keys %residue_notes), "\n";

# ---------- the section-18 model applied to today's data ----------
print "\nSection 18 reconstruction from today's data:\n";
for my $k ('passing','neighbor','escape','cambiata','anticipation') {
    printf "  deleted %-13s events-minus-residue %6d | notes-minus-residue %6d | section 18 prints %6d\n", $k,
        $ev_kind{$k} - ($residue_ev{$k}||0), $note_kind_count{$k} - ($residue_notes{$k}||0), $s18{$k};
}
for my $k ('suspension','appoggiatura') {
    printf "  substituted %-9s events %6d | notes %6d | section 18 prints %6d\n", $k, $ev_kind{$k}, $note_kind_count{$k}, $s18{$k};
}
for my $k ('irregular-hold','other-struck','entered-from-rest') {
    printf "  exception %-11s events %6d | notes %6d | section 18 prints %6d\n", $k, $ev_kind{$k}, $note_kind_count{$k}, $s18{$k};
}

# ---------- motet alone? ----------
print "\nMotet (Sicut cervus) today, by kind: ", join(', ', map {"$_=$file_kind_ev{$MOTET}{$_}"} sort keys %{$file_kind_ev{$MOTET}}), "\n";

# ---------- August exceptions per file per kind vs today's ----------
my (%aug, %aug_dupe, %aug_rows_seen);
open $fh, '<', "$R/skeleton_exceptions.csv" or die $!; <$fh>;
while (my $line = <$fh>) {
    $line =~ s/\r?\n$//;
    my ($file,$mode,$meas,$beat,$voice,$pos,$pitch,$pname,$kind,$bc,$tick,$dur) = split /,/, $line;
    $aug{$file}{$kind}++;
    my $key = "$file|$voice|$pitch|$tick"; $aug_dupe{$kind}++ if $aug_rows_seen{$key}++;
}
close $fh;
print "\nAugust exceptions: duplicate (file,voice,pitch,tick) rows by kind: ", join(', ', map {"$_=$aug_dupe{$_}"} sort keys %aug_dupe) || 'none', "\n";
for my $k ('irregular-hold','other-struck','entered-from-rest') {
    my ($files_diff, $sum_aug, $sum_today_ev, $sum_today_notes, $motet_aug, $motet_today) = (0,0,0,0,0,0);
    my %dist;
    my %allf = map {$_=>1} (keys %aug, keys %file_kind_ev);
    for my $f (keys %allf) {
        my $a = $aug{$f}{$k}||0; my $e = $file_kind_ev{$f}{$k}||0; my $n = scalar keys %{$file_kind_notes_seen{$f}{$k}||{}};
        $sum_aug += $a; $sum_today_ev += $e; $sum_today_notes += $n;
        if ($f eq $MOTET) { $motet_aug = $a; $motet_today = $e; next; }
        if ($a != $e) { $files_diff++; $dist{$e-$a}++; }
    }
    printf "%-17s August %d | today events %d | today notes %d | kern files differing (events vs August): %d, deltas %s | motet August %d today %d\n",
        $k, $sum_aug, $sum_today_ev, $sum_today_notes, $files_diff, join(' ', map {"$_:$dist{$_}"} sort {$a<=>$b} keys %dist), $motet_aug, $motet_today;
}
# residue rows in the August file vs today's residue
for my $k ('neighbor','passing') {
    my $a = 0; $a += $aug{$_}{$k}||0 for keys %aug;
    printf "residue %-9s August exceptions %d | today's residue notes %d events %d\n", $k, $a, $residue_notes{$k}||0, $residue_ev{$k}||0;
}
