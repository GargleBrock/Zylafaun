#!/usr/bin/perl
# Round-2 verifier `tension`: Finding 3 (populations: evaded kernels, between-cadence spans, blocks with windows)
# and Finding 9 (block counts across files). Also profiles Susp / Evaded / Struck-by-Kind.
use strict; use warnings;
my $dir = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results/';
my $MOTET = 'Sicut_cervus';
# --- movement ends and sounding coverage from tension_slices
my (%end, %cover); # cover: file -> sorted list of [start,end]
{
    open(my $fh, '<', $dir.'tension_slices.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my ($pf, $pe, %inb, %blocks);
    my ($inBlock, $bs) = (0, 0);
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my @a = split /,/, $l, -1;
        my ($f, $s, $d, $ib) = @a[$ix{File}, $ix{Start}, $ix{DurTicks}, $ix{InBlock}];
        my $e = $s + $d; $end{$f} = $e if !defined $end{$f} || $e > $end{$f};
        push @{$cover{$f}}, [$s, $e];
        # InBlock runs
        if ($f ne $pf || $s != $pe) { if ($inBlock) { $blocks{$pf}{"$bs-$pe"} = 1; $inBlock = 0; } }
        if ($ib eq 'True') { if (!$inBlock) { $inBlock = 1; $bs = $s; } }
        else { if ($inBlock) { $blocks{$f}{"$bs-$pe"} = 1; $inBlock = 0; } }
        $pf = $f; $pe = $e;
    }
    if ($inBlock) { $blocks{$pf}{"$bs-$pe"} = 1; }
    close $fh;
    my $nb = 0; $nb += scalar keys %{$blocks{$_}} for keys %blocks;
    print "Finding 9: InBlock runs in tension_slices.csv (contiguous InBlock=True): $nb\n";
    our %tsBlocks = %blocks;
}
our %tsBlocks;
# merge coverage into sounding intervals per file
for my $f (keys %cover) {
    my @iv = sort { $a->[0] <=> $b->[0] } @{$cover{$f}}; my @m;
    for my $x (@iv) { if (@m && $x->[0] <= $m[-1][1]) { $m[-1][1] = $x->[1] if $x->[1] > $m[-1][1]; } else { push @m, [@$x]; } }
    $cover{$f} = \@m;
}
sub fullySounding { my ($f, $a, $b) = @_; for my $iv (@{$cover{$f}}) { return 1 if $iv->[0] <= $a && $iv->[1] >= $b; } return 0; }
# --- triad_runs blocks
{
    open(my $fh, '<', $dir.'triad_runs.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my ($nb, $nb8, %tr, $both, $bothSound, $w1, $w1s, $strict, $noMotet, $noOverlapOtherBlock) = (0,0);
    my (@blk);
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my @a = split /,/, $l, -1;
        next unless $a[$ix{IsBlock}] eq 'True';
        $nb++; my ($f, $s, $e, $dq) = @a[$ix{File}, $ix{StartTick}, $ix{EndTick}, $ix{DurQuarters}];
        $nb8++ if $dq >= 8; $tr{$f}{"$s-$e"} = 1; push @blk, [$f, $s, $e];
    }
    close $fh;
    my $match = 0; my $trN = 0;
    for my $f (keys %tr) { for my $k (keys %{$tr{$f}}) { $trN++; $match++ if $tsBlocks{$f}{$k}; } }
    print "Finding 9: triad_runs.csv IsBlock=True rows: $nb (DurQuarters >= 8: $nb8); identical start-end to an InBlock run: $match of $trN\n";
    # windows
    my %byFile; push @{$byFile{$_->[0]}}, $_ for @blk;
    for my $b (@blk) {
        my ($f, $s, $e) = @$b; my $L = $end{$f};
        my $okBefore = $s >= 1536; my $okAfter = $e + 1536 <= $L;
        $both++ if $okBefore && $okAfter;
        $strict++ if $s > 1536 && $e + 1536 < $L;
        $bothSound++ if $okBefore && $okAfter && fullySounding($f, $s-1536, $s) && fullySounding($f, $e, $e+1536);
        $w1++ if $s >= 768 && $e + 768 <= $L;
        $w1s++ if $s >= 768 && $e + 768 <= $L && fullySounding($f, $s-768, $s) && fullySounding($f, $e, $e+768);
        $noMotet++ if $okBefore && $okAfter && $f !~ /$MOTET/;
        # windows must not touch another block
        if ($okBefore && $okAfter) { my $clash = 0; for my $o (@{$byFile{$f}}) { next if $o == $b; if ($o->[2] > $s-1536 && $o->[1] < $s) { $clash = 1; last; } if ($o->[2] > $e && $o->[1] < $e+1536) { $clash = 1; last; } } $noOverlapOtherBlock++ unless $clash; }
    }
    print "Finding 3 (blocks with a full two-semibreve window on both sides): start>=1536 and end+1536<=movement end: $both; strict inequalities: $strict; windows fully sounding: $bothSound; windows free of other blocks: $noOverlapOtherBlock; excluding the motet: $noMotet; one-semibreve windows: $w1 (fully sounding $w1s)\n";
}
# --- cadences
{
    open(my $fh, '<', $dir.'cadences.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my (%susp, %evaded, %kernelCount, $rows, $evRows, $compRows, %evTicks, %compTicks, $evMotet, $compMotet, %evByKind);
    my %arr; # file -> list of completed-suspension arrival ticks
    my %arrAll; # file -> all arrival ticks (any cadence)
    my %arrSuspAny; # file -> Susp != None arrival ticks (evaded or not)
    while (my $l = <$fh>) {
        $l =~ s/\r?\n$//; next unless length $l;
        my @a = split /,/, $l, -1; $rows++;
        my ($f, $t, $ev, $su, $kc) = @a[$ix{File}, $ix{Tick}, $ix{Evaded}, $ix{Susp}, $ix{KernelCount}];
        $susp{$su}++; $evaded{$ev}++; $kernelCount{$kc}++;
        push @{$arrAll{$f}}, $t;
        if ($ev eq 'True') { $evRows++; $evTicks{"$f|$t"}++; $evMotet++ if $f =~ /$MOTET/; $evByKind{$a[$ix{EvasionKind}]}++; }
        if ($su ne 'None') { push @{$arrSuspAny{$f}}, $t; }
        if ($ev eq 'False' && $su ne 'None') { $compRows++; $compTicks{"$f|$t"}++; push @{$arr{$f}}, $t; $compMotet++ if $f =~ /$MOTET/; }
    }
    close $fh;
    print "cadences.csv rows: $rows; Evaded: ", join(', ', map { "$_=$evaded{$_}" } sort keys %evaded), "; Susp: ", join(', ', map { "$_=$susp{$_}" } sort keys %susp), "; KernelCount: ", join(', ', map { "$_=$kernelCount{$_}" } sort keys %kernelCount), "\n";
    print "EvasionKind among evaded: ", join(', ', map { "'$_'=$evByKind{$_}" } sort keys %evByKind), "\n";
    my $evDistinct = scalar keys %evTicks; my $compDistinct = scalar keys %compTicks;
    printf "Finding 3 (kernels): evaded rows %d (distinct arrivals %d; in the motet %d); completed suspension rows %d (distinct %d; motet %d); evaded / (evaded + completed) = %.2f%% rows, %.2f%% distinct; evaded / all rows = %.2f%%\n",
        $evRows, $evDistinct, $evMotet||0, $compRows, $compDistinct, $compMotet||0, 100*$evRows/($evRows+$compRows), 100*$evDistinct/($evDistinct+$compDistinct), 100*$evRows/$rows;
    # spans between consecutive completed suspension cadences
    my %res;
    for my $variant ('rows', 'distinct', 'rows-no-motet', 'distinct-no-motet') {
        my ($nAll, $n4_64, $nLt4, $nGt64, $nZero, %gapHist) = (0,0,0,0,0);
        for my $f (keys %arr) {
            next if $variant =~ /no-motet/ && $f =~ /$MOTET/;
            my @t = sort { $a <=> $b } @{$arr{$f}};
            if ($variant =~ /^distinct/) { my %s; @t = grep { !$s{$_}++ } @t; }
            for my $i (1..$#t) { my $g = ($t[$i] - $t[$i-1]) / 192; $nAll++; $gapHist{$g}++; if ($g == 0) { $nZero++ } elsif ($g < 4) { $nLt4++ } elsif ($g > 64) { $nGt64++ } else { $n4_64++ } }
        }
        my $odd = grep { $_ != int($_) || int($_) % 2 } keys %gapHist;
        printf "Finding 3 (spans, %s): consecutive pairs %d; zero %d; 0<gap<4: %d; 4..64: %d; >64: %d; gap values that are not even whole quarters: %d\n", $variant, $nAll, $nZero, $nLt4, $n4_64, $nGt64, $odd;
        if ($variant eq 'rows') { print "   gap histogram near the bounds: ", join(', ', map { "$_ q: $gapHist{$_}" } grep { $_ <= 6 || ($_ >= 60 && $_ <= 68) } sort { $a <=> $b } keys %gapHist), "\n"; }
    }
    # alternative population: spans between consecutive suspension-kernel cadences of any evasion state, or any cadence
    for my $alt (['any suspension kernel (evaded or not)', \%arrSuspAny], ['any cadence row', \%arrAll]) {
        my ($name, $h) = @$alt; my $n = 0;
        for my $f (keys %$h) { my @t = sort { $a <=> $b } @{$h->{$f}}; for my $i (1..$#t) { my $g = ($t[$i]-$t[$i-1])/192; $n++ if $g >= 4 && $g <= 64; } }
        print "   alternative population '$name': spans 4..64 = $n\n";
    }
}
# --- Struck by Kind (T5 side check)
{
    open(my $fh, '<', $dir.'dissonance_events.csv') or die $!;
    my $hdr = <$fh>; $hdr =~ s/^\x{EF}\x{BB}\x{BF}//; $hdr =~ s/\r?\n$//;
    my @cols = split /,/, $hdr; my %ix; $ix{$cols[$_]} = $_ for 0..$#cols;
    my %sk;
    while (my $l = <$fh>) { $l =~ s/\r?\n$//; next unless length $l; my @a = split /,/, $l, -1; $sk{$a[$ix{Kind}]}{$a[$ix{Struck}]}++; }
    close $fh;
    print "Struck by Kind: ", join('; ', map { my $k = $_; "$k: " . join(',', map { "$_=$sk{$k}{$_}" } sort keys %{$sk{$k}}) } sort keys %sk), "\n";
}
