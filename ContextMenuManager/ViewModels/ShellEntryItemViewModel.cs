using Windows.Graphics.Imaging;
using ContextMenuManager.Models;
using ContextMenuManager.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ContextMenuManager.ViewModels;

/// <summary>
/// WinUI presentation wrapper around <see cref="ShellEntry"/> holding UI-only state
/// (<see cref="IconSource"/>, <see cref="Visibility"/> properties).
/// </summary>
public sealed class ShellEntryItemViewModel : ObservableObject
{
    private SoftwareBitmapSource? _iconSource;

    public ShellEntryItemViewModel(ShellEntry entry)
    {
        Entry = entry;
        Entry.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(ShellEntry.HasSubItems))
            {
                RaisePropertyChanged(nameof(HasSubItemsVisibility));
            }
            else if (e.PropertyName is nameof(ShellEntry.CanEdit))
            {
                RaisePropertyChanged(nameof(EditMenuVisibility));
            }
            else if (!string.IsNullOrEmpty(e.PropertyName))
            {
                RaisePropertyChanged(e.PropertyName);
            }
        };
    }

    public ShellEntry Entry { get; }

    public string Title => Entry.Title;
    public string Tooltip => Entry.Tooltip;
    public Visibility HasSubItemsVisibility => Entry.HasSubItems ? Visibility.Visible : Visibility.Collapsed;
    public Visibility EditMenuVisibility => Entry.CanEdit ? Visibility.Visible : Visibility.Collapsed;

    public bool Visible
    {
        get => Entry.Visible;
        set => Entry.Visible = value;
    }

    public bool HasShield => Entry.HasShield;
    public bool IsPositionDefault => Entry.IsPositionDefault;
    public bool IsPositionTop => Entry.IsPositionTop;
    public bool IsPositionBottom => Entry.IsPositionBottom;
    public bool OnlyWithShift => Entry.OnlyWithShift;
    public bool OnlyInExplorer => Entry.OnlyInExplorer;
    public bool NoWorkingDirectory => Entry.NoWorkingDirectory;
    public bool NeverDefault => Entry.NeverDefault;

    public SoftwareBitmapSource? IconSource
    {
        get => _iconSource;
        set => SetProperty(ref _iconSource, value);
    }

    public async Task SetBitmapAsync(SoftwareBitmap? bitmap)
    {
        if (bitmap == null)
        {
            IconSource = null;
            return;
        }

        using (bitmap)
        {
            SoftwareBitmapSource source = new();
            await source.SetBitmapAsync(bitmap);
            IconSource = source;
        }
    }
}
