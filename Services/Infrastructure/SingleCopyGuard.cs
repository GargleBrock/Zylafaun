using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Zylafaun.Services.Infrastructure
{
    /// <summary>
    /// Ruling D510 (his words 2026-11-15): "wouldn't it be simpler and more foolproof for the
    /// released app to refuse a second instance? Then, here in development, we can just live
    /// with it." — "yes, do both". Every running copy of the program shares one set of library
    /// files (melodies, rhythms, palettes, tone rows, meters, the word store, the settings), and
    /// a save in one copy can drop what another copy added. One copy at a time closes all of
    /// them at once.
    /// <para>The first copy to start claims a name (<see cref="TryClaim"/>) and listens on a
    /// pipe of the same name. A later copy finds the name taken, hands the running copy the
    /// file it was started with, if any (<see cref="HandToRunningCopy"/>), and ends; the
    /// running copy comes to the front and opens that file (<see cref="Summoned"/>). The name
    /// holds the Windows account's identifier, so two people signed in to one machine each
    /// have their own copy.</para>
    /// <para>Whether the rule applies is decided by the caller (<c>App.OnStartup</c>): the
    /// released build always; a development build only when asked, so his several copies, one
    /// per branch, and the test copies run as before.</para>
    /// </summary>
    public sealed class SingleCopyGuard : IDisposable
    {
        private readonly Mutex _claim;
        private readonly string _pipeName;
        private readonly CancellationTokenSource _stop = new();

        /// <summary>
        /// Raised when a later copy hands this one its start: the file it was given (a full
        /// path), or null when it was started with none. Raised on a worker thread; the
        /// listener moves to its own thread.
        /// </summary>
        public event Action<string?>? Summoned;

        private SingleCopyGuard(Mutex claim, string name)
        {
            _claim = claim;
            _pipeName = PipeNameFor(name);
            _ = Task.Run(ListenAsync);
        }

        /// <summary>The name the program's copies agree on for this Windows account.</summary>
        public static string NameForThisAccount()
        {
            string account;
            try { account = WindowsIdentity.GetCurrent().User?.Value ?? "account"; }
            catch { account = "account"; }
            return "Zylafaun.OneCopy." + account;
        }

        /// <summary>
        /// Claims <paramref name="name"/> for this copy and starts listening for later copies.
        /// Null when another copy holds it already.
        /// </summary>
        public static SingleCopyGuard? TryClaim(string name)
        {
            var claim = new Mutex(initiallyOwned: false, @"Local\" + name, out bool createdNew);
            if (!createdNew)
            {
                claim.Dispose();
                return null;
            }
            return new SingleCopyGuard(claim, name);
        }

        /// <summary>
        /// Hands the copy holding <paramref name="name"/> the file this copy was started with
        /// (null for none) and lets it take the front of the screen. True when it was reached.
        /// </summary>
        public static bool HandToRunningCopy(string name, string? filePath, int timeoutMs = 3000)
        {
            try
            {
                // This copy was just started by him, so it may give the front of the screen
                // away; the running copy could not take it on its own.
                AllowSetForegroundWindow(AnyProcess);
                using var pipe = new NamedPipeClientStream(".", PipeNameFor(name), PipeDirection.Out);
                pipe.Connect(timeoutMs);
                byte[] message = Encoding.UTF8.GetBytes(filePath ?? string.Empty);
                pipe.Write(message, 0, message.Length);
                pipe.Flush();
                return true;
            }
            catch
            {
                return false;
            }
        }

        private async Task ListenAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    // Ruling D602: open to this Windows account only. Without CurrentUserOnly,
                    // Windows lets administrators write to the pipe and every account read it.
                    using var pipe = new NamedPipeServerStream(_pipeName, PipeDirection.In, 1,
                        PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                    using var reader = new StreamReader(pipe, Encoding.UTF8);
                    string text = await reader.ReadToEndAsync(_stop.Token).ConfigureAwait(false);
                    string? path = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
                    try { Summoned?.Invoke(path); } catch { }
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch
                {
                    // A broken connection is the caller's loss, not this copy's: listen again,
                    // after a pause so a fault that repeats does not spin.
                    try { await Task.Delay(200, _stop.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { return; }
                }
            }
        }

        private static string PipeNameFor(string name) => name + ".pipe";

        /// <summary>Gives the name up; the next copy to start claims it.</summary>
        public void Dispose()
        {
            _stop.Cancel();
            _claim.Dispose();
        }

        private const int AnyProcess = -1;   // ASFW_ANY

        [DllImport("user32.dll")]
        private static extern bool AllowSetForegroundWindow(int processId);
    }
}
