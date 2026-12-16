#!/usr/bin/perl
# §2.10 texture blocks: windows around blocks (triad_runs.csv IsBlock=True and InBlock runs in tension_slices.csv); all-time InBlock split.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my (%rows, %fileEnd); my ($W, %ibW, %ibS, %ibA);
{
    open my $fh, '<', $dir.'tension_slices.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        my ($s,$d,$t,$ib) = ($c[$i{Start}]+0, $c[$i{DurTicks}]+0, $c[$i{Tension}]+0, $c[$i{InBlock}]);
        push @{$rows{$c[0]}}, [$s, $s+$d, $t, $ib eq 'True' ? 1 : 0];
        $fileEnd{$c[0]} = $s+$d if !defined $fileEnd{$c[0]} || $s+$d > $fileEnd{$c[0]};
        $W += $d; $ibW{$ib} += $d; $ibS{$ib} += $t*$d; $ibA{$ib} += $d if $t > 11.5+1e-9;
    }
    close $fh;
    $_ = [ sort { $a->[0] <=> $b->[0] } @$_ ] for values %rows;
}
print "== all time by InBlock ==\n";
printf "InBlock=%s share=%.2f%% mean=%.2f above=%.2f%%\n", $_, 100*$ibW{$_}/$W, $ibS{$_}/$ibW{$_}, 100*$ibA{$_}/$ibW{$_} for qw(True False);

sub window {
    my ($r, $a, $b) = @_;
    my ($w, $s, $ab) = (0,0,0);
    my ($lo, $hi) = (0, scalar(@$r)-1); my $idx = scalar @$r;
    while ($lo <= $hi) { my $m = int(($lo+$hi)/2); if ($r->[$m][1] > $a) { $idx = $m; $hi = $m-1 } else { $lo = $m+1 } }
    for (my $k = $idx; $k < @$r; $k++) {
        my ($st, $en, $t) = @{$r->[$k]};
        last if $st >= $b;
        my $ov = ($en < $b ? $en : $b) - ($st > $a ? $st : $a);
        next if $ov <= 0;
        $w += $ov; $s += $t*$ov; $ab += $ov if $t > 11.5+1e-9;
    }
    return ($w, $s, $ab);
}
# blocks from triad_runs.csv
my %blocksA; my %runs4;
{
    open my $fh, '<', $dir.'triad_runs.csv' or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/[\r\n]+$//;
    my @h = split /,/, $hdr; my %i; $i{$h[$_]} = $_ for 0..$#h;
    while (my $l = <$fh>) {
        $l =~ s/[\r\n]+$//; next unless length $l;
        my @c = split /,/, $l, -1;
        push @{$runs4{$c[0]}}, [$c[$i{StartTick}]+0, $c[$i{EndTick}]+0] if $c[$i{DurQuarters}] >= 4;
        next unless $c[$i{IsBlock}] eq 'True';
        push @{$blocksA{$c[0]}}, [$c[$i{StartTick}]+0, $c[$i{EndTick}]+0];
    }
    close $fh;
}
# semibreve-minimum comparison: time inside runs of >= 4 quarters vs outside
{
    my ($n4, $wIn, $sIn, $aIn) = (0,0,0,0); my $full4 = 0;
    for my $f (keys %runs4) {
        my $r = $rows{$f} or next;
        for my $b (@{$runs4{$f}}) { $n4++; my ($w,$s,$a) = window($r, $b->[0], $b->[1]); $wIn += $w; $sIn += $s; $aIn += $a;
            $full4++ unless $b->[0]-1536 < 0 || $b->[1]+1536 > $fileEnd{$f}; }
    }
    my $wOut = $W - $wIn; my $sOut = 0; $sOut += $ibS{$_} for keys %ibS; $sOut -= $sIn; my $aOut = 0; $aOut += $ibA{$_} for keys %ibA; $aOut -= $aIn;
    printf "\nsemibreve minimum (runs >= 4 q): runs=%d (with full 2-semibreve windows %d); inside share=%.2f%% mean=%.2f above=%.2f%% ; outside share=%.2f%% mean=%.2f above=%.2f%%\n", $n4, $full4, 100*$wIn/$W, $sIn/$wIn, 100*$aIn/$wIn, 100*$wOut/$W, $sOut/$wOut, 100*$aOut/$wOut;
}
# blocks from InBlock runs
my %blocksB; my $nB = 0;
for my $f (keys %rows) {
    my ($rs, $re, $prevEnd);
    for my $s (@{$rows{$f}}) {
        my ($st,$en,$t,$ib) = @$s;
        if ($ib && defined $rs && $st == $prevEnd) { $re = $en; }
        elsif ($ib) { push @{$blocksB{$f}}, [$rs,$re] if defined $rs; $rs = $st; $re = $en; }
        else { push @{$blocksB{$f}}, [$rs,$re] if defined $rs; undef $rs; }
        $prevEnd = $en;
    }
    push @{$blocksB{$f}}, [$rs,$re] if defined $rs;
}
my $nA = 0; $nA += scalar @{$blocksA{$_}} for keys %blocksA; $nB += scalar @{$blocksB{$_}} for keys %blocksB;
print "\nblocks: triad_runs IsBlock=True: $nA ; InBlock runs in tension_slices: $nB\n";
# overlap of the two sets
{ my $same = 0; my %setB; for my $f (keys %blocksB) { $setB{"$f|$_->[0]|$_->[1]"} = 1 for @{$blocksB{$f}}; } for my $f (keys %blocksA) { $same++ for grep { $setB{"$f|$_->[0]|$_->[1]"} } @{$blocksA{$f}}; } print "blocks identical in both sets: $same\n"; }

for my $WIN (768, 1536) {
  print "\n##### window length $WIN ticks (", $WIN/768, " semibreve(s)) #####\n";
  for my $set ('A triad_runs') {
    my $bl = $set =~ /^A/ ? \%blocksA : \%blocksB;
    for my $cond ('inside movement span', 'windows fully sounding') {
        my ($n, %Wd, %Sd, %Ad, %Mc, %Ac) = (0);
        for my $f (keys %$bl) {
            my $r = $rows{$f} or next;
            for my $b (@{$bl->{$f}}) {
                my ($s,$e) = @$b;
                next if $s - $WIN < 0 || $e + $WIN > $fileEnd{$f};
                my @pre = window($r, $s-$WIN, $s); my @in = window($r, $s, $e); my @post = window($r, $e, $e+$WIN);
                next if $cond =~ /fully/ && ($pre[0] != $WIN || $post[0] != $WIN);
                $n++;
                for my $pair (['before',\@pre],['inside',\@in],['after',\@post]) {
                    my ($nm,$w) = @$pair; next unless $w->[0];
                    $Wd{$nm} += $w->[0]; $Sd{$nm} += $w->[1]; $Ad{$nm} += $w->[2]; $Mc{$nm} += $w->[1]/$w->[0]; $Ac{$nm} += $w->[2]/$w->[0];
                }
            }
        }
        printf "\n-- %s, %s: n=%d (doc 7,700) --\n", $set, $cond, $n;
        printf "%-7s pooled mean=%.2f above=%.1f%% | per-block mean of means=%.2f mean of above=%.1f%%\n", $_, $Sd{$_}/$Wd{$_}, 100*$Ad{$_}/$Wd{$_}, $Mc{$_}/$n, 100*$Ac{$_}/$n for qw(before inside after);
    }
  }
}
