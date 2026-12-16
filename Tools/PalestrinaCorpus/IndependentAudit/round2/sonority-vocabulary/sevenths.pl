#!/usr/bin/perl
# Round-2 verifier `sonority-vocabulary`. Finding 4: "a seventh stands at a phrase opening 444 times" - which voice's phrase?
# Readings: R1 any voice attacking at the onset tick begins a phrase there; R2 the seventh-forming voice (10 or 11 above the lowest pitch) attacks and begins a phrase;
# R3 the lowest voice attacks and begins a phrase; R4 every voice attacking at the onset begins a phrase. Phrase starts from phrases.csv (File, Rank, StartTick) and,
# as a second source, from notes.csv PhraseIndex changes within (File, Rank).
use strict; use warnings;
my $R = 'E:/ZylaphonX/Branches/Zylafaun-palestrina/Tools/PalestrinaCorpus/Results';
sub csvsplit { my $l = shift; my @f; push @f, defined $1 ? $1 : $2 while $l =~ /\G(?:"([^"]*)"|([^,]*))(?:,|$)/g; pop @f if @f && $f[-1] eq '' && $l !~ /,$/; return @f; }

my (%onsets, $rows, $flagPhrase, $flagUnprep, $flagMov);
{ open my $fh, '<', "$R/seventh_onsets.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  die "no Pitches column: @h" unless defined $ix{Pitches};
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; my @f = csvsplit($l); $rows++;
      $flagPhrase++ if $f[$ix{PhraseOpening}] eq 'True'; $flagUnprep++ if $f[$ix{Unprepared}] eq 'True'; $flagMov++ if $f[$ix{MovementOpening}] eq 'True';
      push @{ $onsets{ $f[$ix{File}] } }, [ $f[$ix{Tick}], $f[$ix{Pitches}], $f[$ix{PhraseOpening}] ]; } }
printf "seventh_onsets.csv rows=%d PhraseOpening=True %d Unprepared=True %d MovementOpening=True %d\n", $rows, $flagPhrase // 0, $flagUnprep // 0, $flagMov // 0;

my %pstart;   # File|Rank|StartTick from phrases.csv
{ open my $fh, '<', "$R/phrases.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; $pstart{ join '|', $f[$ix{File}], $f[$ix{Rank}], $f[$ix{StartTick}] } = 1; } }
printf "phrases.csv phrase starts=%d\n", scalar keys %pstart;

my %cnt; my ($agreeR1, $disagreeR1) = (0, 0); my @r2list;
{ open my $fh, '<', "$R/notes.csv" or die; my $h = <$fh>; $h =~ s/^\xEF\xBB\xBF//; $h =~ s/\r?\n$//; my @h = split /,/, $h; my %ix; $ix{$h[$_]} = $_ for 0..$#h;
  my ($cur, %att, %lastPI, %piStart, %sounding);
  my $flush = sub { return unless defined $cur && $onsets{$cur};
      for my $o (@{ $onsets{$cur} }) { my ($tick, $pitches, $flag) = @$o; my @p = split / /, $pitches; my $L = $p[0]; for (@p) { $L = $_ if $_ < $L }
          my %sev = map { $_ => 1 } grep { my $d = ($_ - $L) % 12; $d == 10 || $d == 11 } @p;
          my $a = $att{$tick} || [];   # notes attacking at this tick: [pitch, rank]
          my ($r1, $r1b, $r2, $r2b, $r3, $r4) = (0, 0, 0, 0, 0, @$a ? 1 : 0);
          for my $n (@$a) { my ($p, $rk) = @$n; my $ps = $pstart{"$cur|$rk|$tick"} ? 1 : 0; my $pb = $piStart{"$rk|$tick"} ? 1 : 0;
              $r1 = 1 if $ps; $r1b = 1 if $pb; $r2 = 1 if $ps && $sev{$p}; $r2b = 1 if $pb && $sev{$p}; $r3 = 1 if $ps && $p == $L; $r4 = 0 unless $ps; }
          $cnt{R1_any_attacking_voice_phrase_start}++ if $r1; $cnt{R1b_same_by_PhraseIndex}++ if $r1b;
          $cnt{R2_seventh_voice_phrase_start}++ if $r2; $cnt{R2b_same_by_PhraseIndex}++ if $r2b; $cnt{R3_lowest_voice_phrase_start}++ if $r3; $cnt{R4_all_attacking_voices_phrase_start}++ if $r4;
          $cnt{no_attack_at_tick}++ unless @$a;
          if (($flag eq 'True') == !!$r1) { $agreeR1++ } else { $disagreeR1++ }
          push @r2list, "$cur tick $tick [$pitches]" if $r2; } };
  while (my $l = <$fh>) { $l =~ s/\r?\n$//; my @f = split /,/, $l, -1; my $file = $f[$ix{File}];
      if (defined $cur && $file ne $cur) { $flush->(); %att = (); %lastPI = (); %piStart = (); }
      $cur = $file; my ($on, $p, $rk, $pi) = @f[ $ix{OnTick}, $ix{Pitch}, $ix{Rank}, $ix{PhraseIndex} ];
      push @{ $att{$on} }, [$p, $rk];
      if (!exists $lastPI{$rk} || $lastPI{$rk} ne $pi) { $piStart{"$rk|$on"} = 1 } $lastPI{$rk} = $pi; }
  $flush->(); }
print "\n== Finding 4: phrase-opening counts under each reading (of $rows onsets)\n";
printf "   %-40s %d\n", $_, $cnt{$_} // 0 for sort keys %cnt;
printf "   file PhraseOpening flag agrees with R1 on %d rows, disagrees on %d\n", $agreeR1, $disagreeR1;
print "   the R2 cases:\n"; print "      $_\n" for @r2list;
