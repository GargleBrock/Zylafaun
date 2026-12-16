using System;
using System.Windows;

namespace Zylafaun.Views
{
    /// <summary>
    /// The one outstanding "choose an asset" request, if any. An atom entry whose
    /// value type is Asset raises a request with <see cref="Begin"/>; the Assets
    /// panel answers it by calling <see cref="Complete"/> with the double-clicked
    /// asset, exactly where it would otherwise have opened that asset's editor.
    /// Same list, same gesture — what varies is only where the asset is sent, and
    /// that is decided by whether anyone asked.
    ///
    /// At most one request is outstanding at a time; a new Begin cancels the one
    /// before it. A request also cancels itself when its requester leaves the
    /// screen (its dialog closed), so a stale request can never capture a
    /// double-click made for an unrelated reason.
    /// </summary>
    public static class AssetPickRequest
    {
        private static Action<AssetListItem>? _onChosen;
        private static Action? _onCancelled;
        private static FrameworkElement? _requester;

        /// <summary>True while a request is outstanding.</summary>
        public static bool IsPending { get; private set; }

        /// <summary>True while the outstanding request is <paramref name="requester"/>'s
        /// own, so a control can end its own request without ending another's.</summary>
        public static bool IsPendingFor(FrameworkElement requester) =>
            IsPending && ReferenceEquals(_requester, requester);

        /// <summary>What the asset is being chosen for, shown on the Assets panel's strip.</summary>
        public static string Purpose { get; private set; } = "";

        /// <summary>
        /// Raised when a request begins or ends, so the Assets panel's strip can
        /// follow the state.
        /// </summary>
        public static event EventHandler? StateChanged;

        /// <summary>
        /// Opens a request. <paramref name="requester"/> is the control asking (the
        /// request dies with it); <paramref name="purpose"/> names what the asset is
        /// for; <paramref name="onChosen"/> receives the chosen asset, whose Tag is
        /// the asset's data object. <paramref name="onCancelled"/>, when given, is called
        /// once if the request ends without an answer, however it ends: its Cancel on the
        /// Assets panel's strip, another request taking its place, or the requester
        /// leaving the screen.
        /// </summary>
        public static void Begin(FrameworkElement requester, string purpose, Action<AssetListItem> onChosen,
            Action? onCancelled = null)
        {
            Cancel();

            _requester = requester;
            _onChosen = onChosen;
            _onCancelled = onCancelled;
            IsPending = true;
            Purpose = purpose;
            requester.Unloaded += RequesterUnloaded;
            StateChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>
        /// Answers the outstanding request with the chosen asset. The request ends
        /// first and the answer is delivered after, so the strip is already gone when
        /// the value lands.
        /// </summary>
        public static void Complete(AssetListItem chosen)
        {
            if (!IsPending) return;

            var onChosen = _onChosen;
            End();
            onChosen?.Invoke(chosen);
        }

        /// <summary>Ends the outstanding request without an answer. Safe when there is none.</summary>
        public static void Cancel()
        {
            if (!IsPending) return;
            var onCancelled = _onCancelled;
            End();
            onCancelled?.Invoke();
        }

        private static void RequesterUnloaded(object sender, RoutedEventArgs e) => Cancel();

        private static void End()
        {
            if (_requester != null) _requester.Unloaded -= RequesterUnloaded;
            _requester = null;
            _onChosen = null;
            _onCancelled = null;
            IsPending = false;
            Purpose = "";
            StateChanged?.Invoke(null, EventArgs.Empty);
        }
    }
}
