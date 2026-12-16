using System.Windows;
using System.Windows.Controls;
using Nexora.Core;
using Nexora.Desktop.Themes;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Key = System.Windows.Input.Key;
using UserControl = System.Windows.Controls.UserControl;

namespace Nexora.Desktop.Modules;

public partial class QuickNotesView : UserControl
{
    private readonly NoteController _controller;
    private ResolvedTheme? _lastTheme;
    private bool _isApplyingSnapshot;
    private int _savedCaretIndex;
    private int _savedSelectionLength;

    public QuickNotesView(NoteController controller)
    {
        _controller = controller;
        InitializeComponent();
        _controller.Changed += OnControllerChanged;
        Loaded += (_, _) => RestoreSelectionState();
        Render(_controller.Snapshot);
    }

    public void ApplyTheme(ResolvedTheme theme)
    {
        _lastTheme = theme;
        NoteSurface.Background = theme.SurfaceBrush;
        StatusPill.Background = theme.SubtleFillBrush;
        NoteEditor.Foreground = theme.TextPrimaryBrush;
        NoteEditor.CaretBrush = theme.AccentBrush;
        NoteEditor.SelectionBrush = theme.AccentBrush;
        NoteEditor.FontSize = 13.5 * theme.FontScale;
        CountText.Foreground = theme.TextSecondaryBrush;
        ClearButton.Foreground = theme.TextSecondaryBrush;
        UndoClearButton.Foreground = theme.AccentBrush;
        RetryButton.Foreground = theme.ErrorBrush;
        UpdateStatusColors(_controller.Snapshot.SaveStatus);
    }

    public void SaveSelectionState()
    {
        _savedCaretIndex = NoteEditor.CaretIndex;
        _savedSelectionLength = NoteEditor.SelectionLength;
    }

    public void RestoreSelectionState()
    {
        var len = NoteEditor.Text?.Length ?? 0;
        var caret = Math.Clamp(_savedCaretIndex, 0, len);
        var selLen = Math.Clamp(_savedSelectionLength, 0, len - caret);
        NoteEditor.Select(caret, selLen);
    }

    private void OnControllerChanged(NoteSnapshot snapshot) =>
        Dispatcher.InvokeAsync(() => Render(snapshot));

    private void Render(NoteSnapshot snap)
    {
        if (NoteEditor.Text != snap.Text)
        {
            _isApplyingSnapshot = true;
            var prevCaret = NoteEditor.CaretIndex;
            NoteEditor.Text = snap.Text;
            NoteEditor.CaretIndex = Math.Clamp(prevCaret, 0, snap.Text.Length);
            _isApplyingSnapshot = false;
        }

        StatusText.Text = snap.SaveStatus switch
        {
            NoteSaveStatus.loading => "Loading…",
            NoteSaveStatus.clean => "Saved",
            NoteSaveStatus.dirty => "Editing…",
            NoteSaveStatus.saving => "Saving…",
            NoteSaveStatus.failed => snap.ErrorMessage ?? "Not saved",
            _ => "Saved"
        };
        UpdateStatusColors(snap.SaveStatus);

        var wordCount = string.IsNullOrWhiteSpace(snap.Text)
            ? 0
            : snap.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        CountText.Text = wordCount == 1 ? "1 word" : $"{wordCount} words";

        RetryButton.Visibility = snap.SaveStatus == NoteSaveStatus.failed ? Visibility.Visible : Visibility.Collapsed;
        UndoClearButton.Visibility = _controller.CanUndoClear ? Visibility.Visible : Visibility.Collapsed;
        ClearButton.IsEnabled = !string.IsNullOrEmpty(snap.Text);
    }

    private void UpdateStatusColors(NoteSaveStatus status)
    {
        if (_lastTheme is null) return;
        StatusDot.Fill = status switch
        {
            NoteSaveStatus.clean => _lastTheme.SuccessBrush,
            NoteSaveStatus.dirty or NoteSaveStatus.saving => _lastTheme.WarningBrush,
            NoteSaveStatus.failed => _lastTheme.ErrorBrush,
            _ => _lastTheme.TextSecondaryBrush
        };
        StatusText.Foreground = status == NoteSaveStatus.failed
            ? _lastTheme.ErrorBrush
            : _lastTheme.TextPrimaryBrush;
    }

    private void OnEditorTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isApplyingSnapshot) return;
        SaveSelectionState();
        _controller.OnUserEdit(NoteEditor.Text ?? string.Empty);
    }

    private void OnEditorSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (!_isApplyingSnapshot) SaveSelectionState();
    }

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Left or Key.Right or Key.Up or Key.Down)
            e.Handled = false;
    }

    private void OnClearClick(object sender, RoutedEventArgs e) => _controller.ClearWithUndo();
    private void OnUndoClearClick(object sender, RoutedEventArgs e) => _controller.UndoClear();
    private void OnRetryClick(object sender, RoutedEventArgs e) => _ = _controller.FlushAsync();
}
