#!/usr/bin/perl
# Recompute §15.5 (sevenths above the lowest voice) from slices.csv + notes.csv + cadences.csv and
# compare with seventh_onsets.csv.
#
# Definitions tried for an "onset" of a sonority carrying a 7th above the bass (a slice whose
# bass-relative figure holds interval 10 or 11):
#   A: the previous contiguous slice of the movement carried no 7th above its bass
#   B: the previous contiguous slice had a different figure
#   C: the previous contiguous slice had a different pitch-class set
# Unprepared: at the onset tick a note is attacked (notes.csv OnTick == tick) whose pitch forms the 7th
#   (interval 10/11 above the slice's bass) -- variant U2 also counts the bass itself attacking.
# Phrase opening: an attacked seventh-forming note is the first note of its phrase (PhraseIndex changes).
# Movement opening: the onset is the movement's first slice (also tested: first slice with >= 2 voices).
# Beat class from the slice's Beat (1-based quarter in the bar): 1 or 5 strong, 3 or 7 weak, else off.
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
my %LET = (C=>0, D=>2, E=>4, F=>5, G=>7, A=>9, B=>11);
sub midi { my $n = shift; $n =~ /^([A-G])([#b]?)(-?\d+)$/ or die "bad pitch $n";
    return $LET{$1} + ($2 eq '#' ? 1 : $2 eq 'b' ? -1 : 0) + 12*($3+1); }
sub csv_split { my $l = shift; my @f;
    while ($l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g) { push @f, defined $1 ? $1 : $2; last if pos($l) >= length $l; }
    return @f; }

# arrivals (as in census.pl)
my %arr;
open(my $fh, '<', "$R/cadences.csv") or die $!;
my $hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; my @h = split /,/, $hdr; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1;
    $arr{$f[0]}{$f[$ix{Tick}]}++ if $f[$ix{Susp}] ne 'None' && $f[$ix{Evaded}] eq 'False'; }
close $fh;
my %arrs; for my $f (keys %arr) { $arrs{$f} = [ sort {$a<=>$b} keys %{$arr{$f}} ]; }
sub station_of { my ($t, $file) = @_; my $A = $arrs{$file}; return 'after-last-arrival' unless $A;
    return 'opening' if $t < $A->[0]; return 'after-last-arrival' if $t >= $A->[-1];
    my ($lo,$hi) = (0, $#$A); while ($lo < $hi) { my $m = int(($lo+$hi)/2); if ($A->[$m] <= $t) { $lo = $m+1 } else { $hi = $m } }
    my $d = $A->[$lo] - $t; return $d < 384 ? 'arrival' : $d < 768 ? 'suspension' : $d < 1536 ? 'approach' : 'body'; }

# ---------- pass 1: slices ----------
my (%onsA, %onsB, %onsC);      # file -> tick -> [bass, {seventh pitches}, beat, voices, figure]
my ($nA,$nB,$nC) = (0,0,0); my ($sev_ticks,$total) = (0,0);
my %first_tick; my %first_tick2v; my %maxbeat;
open($fh, '<', "$R/slices.csv") or die $!; <$fh>;
my ($pf,$pend,$pfig,$pset,$p7) = ('',-1,'','',0);
while (my $l = <$fh>) { chomp $l; my ($file,$st,$dur,$meas,$beat,$v,$atk,$pitches,$pcs) = split /,/, $l;
    $total += $dur; $first_tick{$file} = $st unless exists $first_tick{$file}; $first_tick2v{$file} = $st if $v >= 2 && !exists $first_tick2v{$file};
    $maxbeat{$file} = $beat if !exists $maxbeat{$file} || $beat > $maxbeat{$file};
    my @p = sort {$a<=>$b} map { midi($_) } split / /, $pitches; my $bass = $p[0];
    my %iv; my @sevp; for (@p) { my $i = ($_ - $bass) % 12; $iv{$i}++; push @sevp, $_ if $i == 10 || $i == 11; } delete $iv{0};
    my $fig = join ',', sort {$a<=>$b} keys %iv; my $has7 = @sevp ? 1 : 0;
    $sev_ticks += $dur if $has7;
    my $contig = ($file eq $pf && $st == $pend);
    if ($has7) { my $rec = [$bass, [@sevp], $beat, $v, $fig];
        if (!($contig && $p7))            { $onsA{$file}{$st} = $rec; $nA++; }
        if (!($contig && $pfig eq $fig))  { $onsB{$file}{$st} = $rec; $nB++; }
        if (!($contig && $pset eq $pcs))  { $onsC{$file}{$st} = $rec; $nC++; } }
    ($pf,$pend,$pfig,$pset,$p7) = ($file,$st+$dur,$fig,$pcs,$has7); }
close $fh;
printf "7th time %.2f%% ; onsets A=%d B=%d C=%d\n", 100*$sev_ticks/$total, $nA, $nB, $nC;

# ---------- compare onset tick sets with the file ----------
open($fh, '<', "$R/seventh_onsets.csv") or die $!; <$fh>;
my %F; my $nf = 0; my %fstation; my %funp; my %fpo;
while (my $l = <$fh>) { chomp $l; my @f = csv_split($l); $nf++;
    my ($file,$tick,$meas,$beat,$bc,$fig,$name,$stn,$unp,$po,$mo,$vs,$pitches) = @f;
    $F{$file}{$tick} = { bc=>$bc, fig=>$fig, stn=>$stn, unp=>$unp, po=>$po, mo=>$mo, vs=>$vs, pitches=>$pitches }; }
close $fh;
for my $def (['A',\%onsA],['B',\%onsB],['C',\%onsC]) { my ($name,$h) = @$def; my ($both,$onlyMine,$onlyFile) = (0,0,0);
    for my $file (keys %$h) { for my $t (keys %{$h->{$file}}) { if (exists $F{$file}{$t}) { $both++ } else { $onlyMine++ } } }
    for my $file (keys %F) { for my $t (keys %{$F{$file}}) { $onlyFile++ unless exists $h->{$file}{$t}; } }
    printf "definition %s: in both=%d only mine=%d only file=%d\n", $name, $both, $onlyMine, $onlyFile; }
# figure agreement on common rows (definition A)
my ($figok,$figbad,$stnok,$stnbad,%stnpairs) = (0,0,0,0);
for my $file (keys %onsA) { for my $t (keys %{$onsA{$file}}) { next unless exists $F{$file}{$t};
    if ($F{$file}{$t}{fig} eq $onsA{$file}{$t}[4]) { $figok++ } else { $figbad++ }
    my $s = station_of($t, $file); if ($s eq $F{$file}{$t}{stn}) { $stnok++ } else { $stnbad++; $stnpairs{"$F{$file}{$t}{stn}->$s"}++ } } }
print "figure agreement: ok=$figok bad=$figbad ; station agreement: ok=$stnok bad=$stnbad ", join(' ', map {"$_=$stnpairs{$_}"} sort keys %stnpairs), "\n";

# ---------- pass 2: notes.csv for attacks and phrase openings (voice identity = Rank) ----------
# The onset set used from here on is definition B (figure-run start), which reproduces the file's rows exactly.
my %attacked;   # file -> tick -> list of [pitch, phraseFirst, afterRest>=192]
my ($nn, $order_viol) = (0,0); my ($pfile,$prank,$pon,$pphr,$pend) = ('',-1,-1,-1,-1);
open($fh, '<', "$R/notes.csv") or die $!;
$hdr = <$fh>; $hdr =~ s/^\xEF\xBB\xBF//; chomp $hdr; @h = split /,/, $hdr; %ix = (); $ix{$h[$_]} = $_ for 0..$#h;
while (my $l = <$fh>) { chomp $l; my @f = split /,/, $l, -1; $nn++;
    my ($file,$rank,$on,$dur,$pitch,$phr) = ($f[$ix{File}], $f[$ix{Rank}], $f[$ix{OnTick}], $f[$ix{DurTicks}], $f[$ix{Pitch}], $f[$ix{PhraseIndex}]);
    my $samevoice = ($file eq $pfile && $rank == $prank);
    $order_viol++ if $samevoice && $on < $pon;
    my $phraseFirst = (!$samevoice || $phr != $pphr) ? 1 : 0;
    my $afterRest = (!$samevoice || $on - $pend >= 192) ? 1 : 0;
    push @{$attacked{$file}{$on}}, [$pitch, $phraseFirst, $afterRest, $rank] if exists $onsB{$file}{$on};
    ($pfile,$prank,$pon,$pphr,$pend) = ($file,$rank,$on,$phr,$on+$dur); }
close $fh;
print "notes=$nn ordering violations within (file,rank)=$order_viol\n";

# ---------- classify each onset (definition B) ----------
my (%bc, $unp1, $unp2, $po1, $po2, $po3, $po4, $mo1, $mo2, %stn, $n) = ();
($unp1,$unp2,$po1,$po2,$po3,$po4,$mo1,$mo2,$n) = (0,0,0,0,0,0,0,0,0);
my ($unp_agree,$unp_dis,$bc_agree,$bc_dis,%bcpairs) = (0,0,0,0);
my %po_agree = (1=>0,2=>0,3=>0,4=>0); my %unp_cross; my ($stn_agree,$stn_dis) = (0,0);
for my $file (keys %onsB) { for my $t (keys %{$onsB{$file}}) { my ($bass,$sevp,$beat,$v,$fig) = @{$onsB{$file}{$t}}; $n++;
    my %is7 = map { $_ => 1 } @$sevp;
    my $att = $attacked{$file}{$t} // [];
    my $sev_attacked = grep { $is7{$_->[0]} } @$att;
    my $bass_attacked = grep { $_->[0] == $bass } @$att;
    my $u1 = $sev_attacked ? 1 : 0; my $u2 = ($sev_attacked || $bass_attacked) ? 1 : 0; $unp1 += $u1; $unp2 += $u2;
    my $p1 = (grep { $is7{$_->[0]} && $_->[1] } @$att) ? 1 : 0; $po1 += $p1;   # the 7th tone's note opens a phrase
    my $p2 = (grep { $_->[1] } @$att) ? 1 : 0; $po2 += $p2;                     # any attacked note opens a phrase
    my $p3 = (grep { $is7{$_->[0]} && $_->[2] } @$att) ? 1 : 0; $po3 += $p3;   # the 7th tone enters after a rest >= 1 quarter
    my $p4 = (grep { $_->[2] } @$att) ? 1 : 0; $po4 += $p4;                     # any attacked note enters after a rest >= 1 quarter
    $mo1++ if $t == $first_tick{$file}; $mo2++ if defined $first_tick2v{$file} && $t == $first_tick2v{$file};
    my $triple = $maxbeat{$file} < 7;   # 3/2 movement: beat 5 is weak, only beat 1 strong
    my $b = ($beat == 1 || ($beat == 5 && !$triple)) ? 'strong-quarter' : ($beat == 3 || $beat == 7 || ($beat == 5 && $triple)) ? 'weak-quarter' : 'off-quarter'; $bc{$b}++;
    my $s = station_of($t,$file); $stn{$s}++;
    if (exists $F{$file}{$t}) { my $fr = $F{$file}{$t};
        my $fu = $fr->{unp} eq 'True' ? 1 : 0; if ($fu == $u1) { $unp_agree++ } else { $unp_dis++; $unp_cross{"file=$fu mine=$u1 bass_att=$bass_attacked"}++ }
        my $fp = $fr->{po} eq 'True' ? 1 : 0; $po_agree{1}++ if $fp == $p1; $po_agree{2}++ if $fp == $p2; $po_agree{3}++ if $fp == $p3; $po_agree{4}++ if $fp == $p4;
        if ($fr->{stn} eq $s) { $stn_agree++ } else { $stn_dis++ }
        if ($fr->{bc} eq $b) { $bc_agree++ } else { $bc_dis++; my $k = "$fr->{bc}->$b beat=$beat maxbeat=$maxbeat{$file}"; $bcpairs{$k}++; } } } }
printf "onsets (B) n=%d ; unprepared (7th tone attacked)=%d (%.1f%%) ; (7th tone or bass attacked)=%d ; movement opening: first slice=%d first 2-voice slice=%d\n",
    $n, $unp1, 100*$unp1/$n, $unp2, $mo1, $mo2;
printf "phrase opening variants: 7th-tone phrase-first=%d (%.1f%%) ; any-attacked phrase-first=%d (%.1f%%) ; 7th-tone after rest>=1q=%d ; any-attacked after rest>=1q=%d\n", $po1, 100*$po1/$n, $po2, 100*$po2/$n, $po3, $po4;
print "beat class: ", join(' ', map {"$_=$bc{$_}"} sort keys %bc), "\n";
print "station: ", join(' ', map {"$_=$stn{$_}"} sort keys %stn), "\n";
print "vs file: unprepared agree=$unp_agree disagree=$unp_dis (", join('; ', map {"$_: $unp_cross{$_}"} sort keys %unp_cross), ")\n";
print "vs file: phrase-opening agreement by variant: ", join(' ', map {"v$_=$po_agree{$_}"} 1..4), " of $n ; station agree=$stn_agree disagree=$stn_dis ; beat class agree=$bc_agree disagree=$bc_dis\n";
my @bk = sort { $bcpairs{$b} <=> $bcpairs{$a} } keys %bcpairs; print "  beat-class disagreements: ", join(' | ', map {"$_ x$bcpairs{$_}"} @bk[0..($#bk < 11 ? $#bk : 11)]), "\n" if @bk;
