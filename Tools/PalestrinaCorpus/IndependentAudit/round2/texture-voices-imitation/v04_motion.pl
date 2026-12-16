#!/usr/bin/perl
# v04_motion.pl - Findings 9, 10, 11 from notes.csv: dyad transitions, motion types, parallels, chains.
# Transition: a tick where at least one voice of a pair attacks while both voices sound immediately before
# (a note ending exactly there, or held) and both sound after. Re-struck dyads (no pitch change) are not counted.
# Variants: GAP = how long a rest before the attack may be and the voice still count as "sounding before" (0 strict, <192, <=96).
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my @GAPS = (0, 96, 191);
my (%tot, %chain, %chainlen);
my (%V); my $cur = ''; my %seen; my $dup_rank = 0;

sub cls { my ($i) = @_; my $m = $i % 12; return $m }
sub flush {
    my $f = $cur; return unless %V;
    my @ranks = sort { $a <=> $b } keys %V;
    for my $r (@ranks) { @{$V{$r}} = sort { $a->[0] <=> $b->[0] || $a->[1] <=> $b->[1] } @{$V{$r}}; }
    for my $ia (0..$#ranks-1) { for my $ib ($ia+1..$#ranks) {
        my ($A, $B) = ($V{$ranks[$ia]}, $V{$ranks[$ib]});
        # attack ticks of the pair
        my %tick; $tick{$_->[0]} = 1 for @$A, @$B;
        my @ticks = sort { $a <=> $b } keys %tick;
        my ($pa, $pb) = (0, 0); # pointers: index of last note with on <= t
        my %prevmotion; # gap -> last transition record for chains
        my %chainstate; # gap|reading -> [len, lastkind]
        for my $t (@ticks) {
            while ($pa+1 < @$A && $A->[$pa+1][0] <= $t) { $pa++; }
            while ($pb+1 < @$B && $B->[$pb+1][0] <= $t) { $pb++; }
            # after-note: the latest note with on <= t that is still sounding (on+dur > t)
            my $na = ($A->[$pa][0] <= $t && $A->[$pa][0]+$A->[$pa][1] > $t) ? $A->[$pa] : undef;
            my $nb = ($B->[$pb][0] <= $t && $B->[$pb][0]+$B->[$pb][1] > $t) ? $B->[$pb] : undef;
            next unless $na && $nb;
            # before-note: the latest note with on < t; it must end at >= t - GAP
            my $qa = $pa; $qa-- while $qa >= 0 && $A->[$qa][0] >= $t; my $qb = $pb; $qb-- while $qb >= 0 && $B->[$qb][0] >= $t;
            next if $qa < 0 || $qb < 0;
            my ($ba, $bb) = ($A->[$qa], $B->[$qb]);
            my $gapA = $t - ($ba->[0]+$ba->[1]); my $gapB = $t - ($bb->[0]+$bb->[1]);
            $gapA = 0 if $gapA < 0; $gapB = 0 if $gapB < 0;
            my $attackA = $na->[0] == $t; my $attackB = $nb->[0] == $t;
            next unless $attackA || $attackB;
            my ($p1a, $p1b, $p2a, $p2b) = ($ba->[2], $bb->[2], $na->[2], $nb->[2]);
            my $moveA = $p2a - $p1a; my $moveB = $p2b - $p1b;
            for my $G (@GAPS) {
                next if $gapA > $G || $gapB > $G;
                my $T = $tot{$G} //= {};
                if ($moveA == 0 && $moveB == 0) { $T->{restruck}++; next; }
                $T->{transitions}++;
                my $kind;
                if ($moveA == 0 || $moveB == 0) { $T->{oblique}++; $kind = 'oblique'; }
                else {
                    $T->{both}++;
                    my $i1 = abs($p1a - $p1b); my $i2 = abs($p2a - $p2b);
                    my ($c1, $c2) = ($i1 % 12, $i2 % 12);
                    if (($moveA > 0) != ($moveB > 0)) { $T->{contrary}++; $kind = 'contrary'; }
                    else {
                        $T->{similar}++;
                        my %r;
                        # same-size (mod 12) parallels
                        if ($c1 == $c2 && $c1 == 7) { $r{same}{p5}++ } elsif ($c1 == $c2 && $c1 == 0 && $i1 && $i2) { $r{same}{p8}++ } elsif ($i1 == 0 && $i2 == 0) { $r{same}{unison}++ }
                        elsif ($c1 == $c2 && ($c1 == 3 || $c1 == 4)) { $r{same}{p3}++ } elsif ($c1 == $c2 && ($c1 == 8 || $c1 == 9)) { $r{same}{p6}++ } elsif ($c1 == $c2 && $c1 == 5) { $r{same}{p4}++ } else { $r{same}{nonpar}++ }
                        # exact semitone parallels
                        if ($i1 == $i2 && $c1 == 7) { $r{exact}{p5}++ } elsif ($i1 == $i2 && $c1 == 0 && $i1) { $r{exact}{p8}++ } elsif ($i1 == 0 && $i2 == 0) { $r{exact}{unison}++ }
                        elsif ($i1 == $i2 && ($c1 == 3 || $c1 == 4)) { $r{exact}{p3}++ } elsif ($i1 == $i2 && ($c1 == 8 || $c1 == 9)) { $r{exact}{p6}++ } elsif ($i1 == $i2 && $c1 == 5) { $r{exact}{p4}++ } else { $r{exact}{nonpar}++ }
                        # generic parallels (3rd of either size to 3rd of either size etc.)
                        my $g1 = ($c1 == 3 || $c1 == 4) ? '3' : ($c1 == 8 || $c1 == 9) ? '6' : $c1 == 5 ? '4' : $c1 == 7 ? '5' : $c1 == 0 ? '8' : 'x';
                        my $g2 = ($c2 == 3 || $c2 == 4) ? '3' : ($c2 == 8 || $c2 == 9) ? '6' : $c2 == 5 ? '4' : $c2 == 7 ? '5' : $c2 == 0 ? '8' : 'x';
                        if ($g1 eq $g2 && $g1 eq '3') { $r{generic}{p3}++ } elsif ($g1 eq $g2 && $g1 eq '6') { $r{generic}{p6}++ } elsif ($g1 eq $g2 && $g1 eq '4') { $r{generic}{p4}++ }
                        elsif ($g1 eq $g2 && $g1 eq '5') { $r{generic}{p5}++ } elsif ($g1 eq $g2 && $g1 eq '8' && $i1 && $i2) { $r{generic}{p8}++ } elsif ($i1 == 0 && $i2 == 0) { $r{generic}{unison}++ } else { $r{generic}{nonpar}++ }
                        for my $rd (keys %r) { for my $k (keys %{$r{$rd}}) { $T->{$rd}{$k}++; } }
                        $kind = { map { $_ => 1 } map { "$_:" . (keys %{$r{$_}})[0] } keys %r };
                    }
                }
                # chains of parallel 3rds/6ths, per reading; two break rules
                for my $rd (qw(same generic exact)) {
                    my $is_par = ref $kind && ($kind->{"$rd:p3"} || $kind->{"$rd:p6"});
                    my $which = ref $kind ? ($kind->{"$rd:p3"} ? '3' : $kind->{"$rd:p6"} ? '6' : '') : '';
                    for my $br (qw(oblique_breaks oblique_passes same_kind_only)) {
                        my $key = "$G|$rd|$br"; my $cs = $chainstate{$key} //= [0, ''];
                        if ($is_par && ($br ne 'same_kind_only' || $cs->[0] == 0 || $cs->[1] eq $which)) { $cs->[0]++; $cs->[1] = $which; }
                        elsif ($br eq 'oblique_passes' && !ref $kind && $kind eq 'oblique') { }
                        else { $chainlen{$key}{$cs->[0]}++ if $cs->[0] >= 2; @$cs = ($is_par ? 1 : 0, $which); }
                    }
                }
            }
        }
        for my $key (keys %chainstate) { my $cs = $chainstate{$key}; $chainlen{$key}{$cs->[0]}++ if $cs->[0] >= 2; }
    } }
    %V = ();
}
open my $N, '<', "$dir/notes.csv" or die;
my $h = <$N>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h; my %ix; $ix{$H[$_]} = $_ for 0..$#H;
my %voice_of_rank;
while (my $l = <$N>) {
    $l =~ s/\r?\n$//; my @c = split /,/, $l, -1;
    if ($c[0] ne $cur) { flush(); die "not contiguous $c[0]" if $seen{$c[0]}++; $cur = $c[0]; %voice_of_rank = (); }
    my $r = $c[$ix{Rank}];
    if (defined $voice_of_rank{$r} && $voice_of_rank{$r} ne $c[$ix{Voice}]) { $dup_rank++; }
    $voice_of_rank{$r} = $c[$ix{Voice}];
    push @{$V{$r}}, [$c[$ix{OnTick}], $c[$ix{DurTicks}], $c[$ix{Pitch}]];
}
flush(); close $N;
printf "ranks shared by two voice names within a movement: %d\n", $dup_rank;
for my $G (@GAPS) {
    my $T = $tot{$G};
    printf "\n== GAP tolerance %d ticks ==\n", $G;
    printf "dyad transitions %d (doc 1,162,935); re-struck dyads not counted %d; oblique %d = %.2f%% (doc 63.3); both-moved %d (doc 426,797)\n", $T->{transitions}, $T->{restruck}, $T->{oblique}, 100*$T->{oblique}/$T->{transitions}, $T->{both};
    printf "contrary %d = %.2f%% (doc 56.5); similar %d = %.2f%%\n", $T->{contrary}, 100*$T->{contrary}/$T->{both}, $T->{similar}, 100*$T->{similar}/$T->{both};
    for my $rd (qw(same exact generic)) {
        my $R = $T->{$rd};
        printf "  %-8s par3 %6d %.2f%% (doc 6.6) | par6 %6d %.2f%% (doc 1.9) | par4 %6d %.2f%% (doc 2.3) | similar non-parallel %6d %.2f%% (doc 32.7) | p5 %d p8 %d (doc 76/76) unison %d (doc 110)\n", $rd,
          $R->{p3}||0, 100*($R->{p3}||0)/$T->{both}, $R->{p6}||0, 100*($R->{p6}||0)/$T->{both}, $R->{p4}||0, 100*($R->{p4}||0)/$T->{both}, $R->{nonpar}||0, 100*($R->{nonpar}||0)/$T->{both}, $R->{p5}||0, $R->{p8}||0, $R->{unison}||0;
    }
    print "  chains of parallel 3rds/6ths (doc 2,422: 2x2,091 3x255 4x69 5x6 one of 6+, max 7)\n";
    for my $rd (qw(same exact generic)) { for my $br (qw(oblique_breaks oblique_passes same_kind_only)) {
        my $cl = $chainlen{"$G|$rd|$br"} || {}; my $n = 0; $n += $_ for values %$cl;
        printf "    %-8s %-15s total %6d : %s\n", $rd, $br, $n, join(' ', map { "$_" . "x" . $cl->{$_} } sort { $a <=> $b } keys %$cl);
    } }
}
