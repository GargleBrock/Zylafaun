using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Views
{
    /// <summary>
    /// D508 fifteenth amendment (2026-12-26, his "yes, show the voices' phrases in notation too"): the
    /// notes a voice's phrase shows on its face, read from the score whose tree this is, and read
    /// again when the score changes.
    /// </summary>
    public partial class DeepStructureControl
    {
        /// <summary>Changes to the score that follow one another within this time are read once.</summary>
        private static readonly System.TimeSpan ScoreSettlesFor = System.TimeSpan.FromMilliseconds(200);

        /// <summary>
        /// Finds the score that a tree's root belongs to, the one its voices sing in; null where the
        /// score being worked on has another tree. Set by the main window.
        /// </summary>
        internal Func<DeepStructureNode, Composition?>? ScoreOfTree { get; set; }

        /// <summary>The voices' phrases read so far. One is the same object until its notes change.</summary>
        private readonly Dictionary<DeepStructureNode, VoicePhraseNotation?> _voicePhrases = new();
        private Composition? _voicePhrasesOf;
        private CompositionChangeRelay? _scoreChanges;
        private DispatcherTimer? _scoreSettled;

        private VoicePhraseNotation? VoicePhraseOf(DeepStructureNode node)
        {
            if (_rootNode is null || !VoicePhraseNotes.IsPhraseOfAVoice(node) || ScoreOfTree?.Invoke(_rootNode) is not { } score) return null;
            if (!ReferenceEquals(score, _voicePhrasesOf))
            {
                ForgetVoicePhrases();
                _voicePhrasesOf = score;
                _scoreChanges = new CompositionChangeRelay(score.Measures, score);
                _scoreChanges.ContentChanged += (_, _) => ReadVoicePhrasesSoon();
            }
            if (!_voicePhrases.TryGetValue(node, out var phrase))
                _voicePhrases[node] = phrase = VoicePhraseNotes.Of(score, _rootNode, node);
            return phrase;
        }

        private void ReadVoicePhrasesSoon()
        {
            if (_voicePhrases.Count == 0) return;
            if (_scoreSettled is null)
            {
                _scoreSettled = new DispatcherTimer(DispatcherPriority.Background, Dispatcher) { Interval = ScoreSettlesFor };
                _scoreSettled.Tick += (_, _) => ReadVoicePhrasesAgain();
            }
            _scoreSettled.Stop();
            _scoreSettled.Start();
        }

        /// <summary>The score has changed: the phrases whose notes are others now are shown with those.</summary>
        private void ReadVoicePhrasesAgain()
        {
            _scoreSettled?.Stop();
            if (_rootNode is null || _voicePhrasesOf is not { } score) return;
            foreach (var (node, before) in _voicePhrases.ToList())
            {
                var now = VoicePhraseNotes.Of(score, _rootNode, node);
                if (now is null ? before is null : now.IsWrittenAs(before)) continue;
                _voicePhrases[node] = now;
                // The picture of the notes before stands until the new one is engraved.
                if (before is not null && _phrasePictures.Remove(before, out var picture))
                {
                    picture.Outdated = true;
                    if (now is not null) _phrasePictures[now] = new PhraseOnFace { Width = 0, Height = 0, Picture = picture.Picture };
                }
                MakeLabelAgain(node);
            }
        }

        private void ForgetVoicePhrases()
        {
            _scoreSettled?.Stop();
            _scoreChanges?.Dispose();
            (_scoreChanges, _voicePhrasesOf) = (null, null);
            _voicePhrases.Clear();
        }
    }
}
