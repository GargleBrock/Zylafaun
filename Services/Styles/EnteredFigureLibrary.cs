using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using Zylafaun.Services.Generators.Counterpoint.Figures;

namespace Zylafaun.Services.Styles
{
    /// <summary>What <see cref="EnteredFigureLibrary.Changed"/> tells: the name a figure had before (null: it is new), and the figure as it is
    /// now (null: it was deleted). Both null: the list was read from its file.</summary>
    public sealed class EnteredFiguresChangedEventArgs : EventArgs
    {
        public EnteredFiguresChangedEventArgs(string? nameBefore, EnteredFigure? now) { NameBefore = nameBefore; Now = now; }
        public string? NameBefore { get; }
        public EnteredFigure? Now { get; }
    }

    /// <summary>
    /// The one list of the figures the user entered (ruling C204, twenty-second amendment, his "1c": one common list; every style
    /// can use any figure, each with its own weights). The figures stand in one file on this computer beside the style library's;
    /// their weights stand in the <see cref="StyleLibrary"/>, by the figures' names. A process reads the file only after
    /// <see cref="LoadFrom"/> (the program does so at its start, before the style library's); the test run never does.
    /// </summary>
    public sealed class EnteredFigureLibrary
    {
        /// <summary>The list every part of the program reads.</summary>
        public static EnteredFigureLibrary Current { get; } = new();

        /// <summary>The file, at its usual place.</summary>
        public static string DefaultFilePath => Path.Combine(Path.GetDirectoryName(StyleLibrary.DefaultFilePath)!, "EnteredFigures.json");

        private static readonly JsonSerializerOptions Written = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private sealed record InFile(List<EnteredFigure>? Figures);

        private readonly object _gate = new();
        private volatile IReadOnlyList<EnteredFigure> _figures = Array.Empty<EnteredFigure>();
        private readonly AsyncLocal<IReadOnlyList<EnteredFigure>?> _asStored = new();
        private string? _filePath;
        private bool _mayWrite;

        /// <summary>The figures, in the order they were entered.</summary>
        public IReadOnlyList<EnteredFigure> Figures => _figures;

        /// <summary>The figures the composing code reads: those a generated piece holds while it is composed again
        /// (<see cref="ComposeWith"/>), otherwise the list's.</summary>
        public IReadOnlyList<EnteredFigure> InForce => _asStored.Value ?? _figures;

        /// <summary>Why the file could not be read; null when it was read, or was not there. While it is set the file is never written.</summary>
        public string? FileNotRead { get; private set; }

        /// <summary>Raised after the list has changed.</summary>
        public event EventHandler<EnteredFiguresChangedEventArgs>? Changed;

        /// <summary>Reads the list from the file and keeps later changes there. A file that is not there is an empty list. One that cannot be read, or
        /// that holds something that is no figure, is left as it is and never written.</summary>
        public void LoadFrom(string filePath, bool mayWrite = true)
        {
            lock (_gate)
            {
                _filePath = filePath; _mayWrite = mayWrite; FileNotRead = null;
                var read = new List<EnteredFigure>();
                try
                {
                    if (File.Exists(filePath))
                        foreach (var figure in JsonSerializer.Deserialize<InFile>(File.ReadAllText(filePath))?.Figures ?? new())
                        {
                            string? wrong = figure.Lengths is null || figure.Moves is null ? "it holds no notes" : WhatIsWrongWithTheName(figure.Name, read, null)
                                ?? EnteredFigure.WhatIsWrong(figure.Lengths, figure.Moves, figure.LastLength);
                            if (wrong is not null) throw new JsonException($"\"{figure.Name}\" is no figure: {wrong}");
                            read.Add(figure);
                        }
                }
                catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
                {
                    read.Clear(); _mayWrite = false; FileNotRead = ex.Message;
                }
                _figures = read;
            }
            Changed?.Invoke(this, new EnteredFiguresChangedEventArgs(null, null));
        }

        /// <summary>Why a figure cannot have this name, in plain words; null where it can. <paramref name="inPlaceOf"/>: the name of the figure being changed.</summary>
        public string? WhatIsWrongWithTheName(string? name, string? inPlaceOf) => WhatIsWrongWithTheName(name, _figures, inPlaceOf);

        private static string? WhatIsWrongWithTheName(string? name, IReadOnlyList<EnteredFigure> among, string? inPlaceOf)
        {
            if (string.IsNullOrWhiteSpace(name)) return "The figure has no name.";
            if (name.Contains(StyleValueTree.Separator)) return $"A figure's name cannot hold the sign {StyleValueTree.Separator}.";
            // A name is a figure's identity, whatever its letter case.
            return among.Any(f => Same(f.Name, name.Trim()) && !Same(f.Name, inPlaceOf)) ? $"There is a figure named \"{name.Trim()}\" already." : null;
        }

        private static bool Same(string? one, string? other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

        /// <summary>Puts a figure into the list, or in the place of the one named <paramref name="inPlaceOf"/>, and keeps the list in its file.
        /// Null when done; otherwise the reason in plain words, and nothing is changed.</summary>
        public string? Save(EnteredFigure figure, string? inPlaceOf = null)
        {
            string? before = null;
            lock (_gate)
            {
                figure = figure with { Name = figure.Name.Trim() };
                if ((WhatIsWrongWithTheName(figure.Name, _figures, inPlaceOf) ?? EnteredFigure.WhatIsWrong(figure.Lengths, figure.Moves, figure.LastLength)) is { } wrong) return wrong;
                var figures = _figures.ToList();
                int at = inPlaceOf is null ? -1 : figures.FindIndex(f => Same(f.Name, inPlaceOf));
                if (at < 0) figures.Add(figure); else { before = figures[at].Name; figures[at] = figure; }
                if (Write(figures) is { } notWritten) return notWritten;
                _figures = figures;
            }
            Changed?.Invoke(this, new EnteredFiguresChangedEventArgs(before, figure));
            return null;
        }

        /// <summary>Takes a figure out of the list and its weights out of every style. The caller asks first. False where there is no such figure or the
        /// file cannot be written.</summary>
        public bool Delete(string name)
        {
            lock (_gate)
            {
                var figures = _figures.Where(f => !Same(f.Name, name)).ToList();
                if (figures.Count == _figures.Count || Write(figures) is not null) return false;
                _figures = figures;
            }
            Changed?.Invoke(this, new EnteredFiguresChangedEventArgs(name, null));
            return true;
        }

        private string? Write(List<EnteredFigure> figures)
        {
            if (FileNotRead is not null) return $"The file of the figures could not be read, so it is not written: {_filePath}";
            if (_filePath is null || !_mayWrite) return null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
                string beside = _filePath + ".new";
                File.WriteAllText(beside, JsonSerializer.Serialize(new InFile(figures), Written));
                File.Move(beside, _filePath, overwrite: true);
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return $"The figures' file could not be written: {ex.Message}";
            }
        }

        /// <summary>Puts the figures a generated piece holds in force for what is composed until the scope is disposed, in the place of the list's
        /// (as <see cref="StyleLibrary.ComposeWithStoredValues"/> does for its style values, D583 seventh amendment).</summary>
        public IDisposable ComposeWith(IReadOnlyList<EnteredFigure> figures)
        {
            var before = _asStored.Value;
            _asStored.Value = figures;
            return new Scope(this, before);
        }

        private sealed class Scope : IDisposable
        {
            private readonly EnteredFigureLibrary _library; private readonly IReadOnlyList<EnteredFigure>? _before; private bool _done;
            public Scope(EnteredFigureLibrary library, IReadOnlyList<EnteredFigure>? before) { _library = library; _before = before; }
            public void Dispose() { if (_done) return; _done = true; _library._asStored.Value = _before; }
        }
    }
}
