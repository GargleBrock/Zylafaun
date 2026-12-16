#!/usr/bin/perl
# v04b_motion_motet_chains.pl - Findings 9 and 11: the motet's share of the dyad transitions, and further chain-breaking rules
#   (same-size parallel 3rds/6ths; GAP tolerance 0). Chain variants:
#     A oblique breaks, mixed 3rds/6ths allowed            B same kind only (auditor's reading)
#     C re-struck dyad also breaks                         D same direction required throughout
#     E thirds only                                        F sixths only
#     G same kind + same direction + re-struck breaks
use strict; use warnings;
my $dir = '/e/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my $MOTET = 'Palestrina_Curated_MIDI\Motets\Sicut_cervus_and_Sitivit_anima_mea.mid';
my (%V, %tot, %chainlen); my $cur = ''; my %seen;
sub flush {
    my $f = $cur; return unless %V; my $grp = ($f eq $MOTET) ? 'motet' : 'kern';
    my @ranks = sort { $a <=> $b } keys %V;
    for my $r (@ranks) { @{$V{$r}} = sort { $a->[0] <=> $b->[0] } @{$V{$r}}; }
    for my $ia (0..$#ranks-1) { for my $ib ($ia+1..$#ranks) {
        my ($A, $B) = ($V{$ranks[$ia]}, $V{$ranks[$ib]});
        my %tick; $tick{$_->[0]} = 1 for @$A, @$B; my @ticks = sort { $a <=> $b } keys %tick;
        my ($pa, $pb) = (0, 0); my %cs; # variant -> [len, kind, dir]
        my $close = sub { my ($v, $reset_len, $kind, $dirn) = @_; my $c = $cs{$v} //= [0,'',0]; $chainlen{$v}{$c->[0]}++ if $c->[0] >= 2; @$c = ($reset_len, $kind, $dirn); };
        for my $t (@ticks) {
            while ($pa+1 < @$A && $A->[$pa+1][0] <= $t) { $pa++; } while ($pb+1 < @$B && $B->[$pb+1][0] <= $t) { $pb++; }
            my $na = ($A->[$pa][0] <= $t && $A->[$pa][0]+$A->[$pa][1] > $t) ? $A->[$pa] : undef;
            my $nb = ($B->[$pb][0] <= $t && $B->[$pb][0]+$B->[$pb][1] > $t) ? $B->[$pb] : undef;
            next unless $na && $nb;
            my $qa = $pa; $qa-- while $qa >= 0 && $A->[$qa][0] >= $t; my $qb = $pb; $qb-- while $qb >= 0 && $B->[$qb][0] >= $t;
            next if $qa < 0 || $qb < 0;
            my ($ba, $bb) = ($A->[$qa], $B->[$qb]);
            next if $t > $ba->[0]+$ba->[1] || $t > $bb->[0]+$bb->[1];
            next unless $na->[0] == $t || $nb->[0] == $t;
            my $moveA = $na->[2] - $ba->[2]; my $moveB = $nb->[2] - $bb->[2];
            my $event;
            if ($moveA == 0 && $moveB == 0) { $tot{$grp}{restruck}++; $event = 'restruck'; }
            elsif ($moveA == 0 || $moveB == 0) { $tot{$grp}{transitions}++; $tot{$grp}{oblique}++; $event = 'oblique'; }
            else {
                $tot{$grp}{transitions}++; $tot{$grp}{both}++;
                my $i1 = abs($ba->[2]-$bb->[2]); my $i2 = abs($na->[2]-$nb->[2]); my ($c1, $c2) = ($i1 % 12, $i2 % 12);
                if (($moveA > 0) != ($moveB > 0)) { $tot{$grp}{contrary}++; $event = 'contrary'; }
                elsif ($c1 == $c2 && ($c1 == 3 || $c1 == 4)) { $tot{$grp}{par3}++; $event = 'par3'; }
                elsif ($c1 == $c2 && ($c1 == 8 || $c1 == 9)) { $tot{$grp}{par6}++; $event = 'par6'; }
                else { $tot{$grp}{similar_other}++; $event = 'similar_other'; }
            }
            my $is_par = ($event eq 'par3' || $event eq 'par6'); my $dirn = $is_par ? ($moveA > 0 ? 1 : -1) : 0;
            for my $v (qw(A B C D E F G)) {
                my $c = $cs{$v} //= [0,'',0];
                my $accept = $is_par;
                $accept = 0 if $v eq 'E' && $event ne 'par3'; $accept = 0 if $v eq 'F' && $event ne 'par6';
                my $continues = $accept && ($c->[0] == 0
                    || (($v eq 'B' || $v eq 'G') ? $c->[1] eq $event : 1)
                    && (($v eq 'D' || $v eq 'G') ? $c->[2] == $dirn : 1));
                if ($continues) { $c->[0]++; $c->[1] = $event; $c->[2] = $dirn; }
                elsif ($event eq 'restruck' && $v ne 'C' && $v ne 'G') { }
                else { $close->($v, $accept ? 1 : 0, $event, $dirn); }
            }
        }
        $close->($_, 0, '', 0) for keys %cs;
    } }
    %V = ();
}
open my $N, '<', "$dir/notes.csv" or die; my $h = <$N>; $h =~ s/^\x{EF}\x{BB}\x{BF}//; $h =~ s/\r?\n$//; my @H = split /,/, $h; my %ix; $ix{$H[$_]} = $_ for 0..$#H;
while (my $l = <$N>) { $l =~ s/\r?\n$//; my @c = split /,/, $l, -1; if ($c[0] ne $cur) { flush(); $cur = $c[0]; } push @{$V{$c[$ix{Rank}]}}, [$c[$ix{OnTick}], $c[$ix{DurTicks}], $c[$ix{Pitch}]]; }
flush(); close $N;
for my $g (qw(kern motet)) { my $T = $tot{$g}; printf "%-6s transitions %8d  oblique %7d  both-moved %6d  contrary %6d  par3 %5d  par6 %4d  similar-other %6d  re-struck %6d\n", $g, map { $T->{$_}||0 } qw(transitions oblique both contrary par3 par6 similar_other restruck); }
printf "all    transitions %d (doc 1,162,935; auditor 1,162,961)  both-moved %d (doc 426,797; auditor 427,025)\n", $tot{kern}{transitions}+$tot{motet}{transitions}, $tot{kern}{both}+$tot{motet}{both};
print "chains (doc 2,422: 2x2,091 3x255 4x69 5x6 one of 6+, max 7):\n";
my %desc = (A => 'oblique breaks, mixed 3rds/6ths', B => 'same kind only', C => 're-struck dyad also breaks', D => 'same direction required', E => 'thirds only', F => 'sixths only', G => 'same kind + same direction + re-struck breaks');
for my $v (qw(A B C D E F G)) { my $cl = $chainlen{$v} || {}; my $n = 0; $n += $_ for values %$cl; printf "  %s %-45s total %5d : %s\n", $v, $desc{$v}, $n, join(' ', map { "${_}x$cl->{$_}" } sort { $a <=> $b } keys %$cl); }
