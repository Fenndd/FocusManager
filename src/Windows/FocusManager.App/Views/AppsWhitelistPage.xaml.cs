using System.Collections.ObjectModel;
using FocusManager.App.Services;
using FocusManager.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FocusManager.App.Views;

public sealed partial class AppsWhitelistPage : Page
{
    private readonly IAgentClient _agentClient = new AgentClient();
    private readonly ObservableCollection<AllowedApp> _items = [];
    private bool _hasLoadedApps;
    private bool _isBusy;

    private bool CanEditApps => _hasLoadedApps && !_isBusy;

    public AppsWhitelistPage()
    {
        InitializeComponent();
        AllowedAppsList.ItemsSource = _items;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async void ReloadApps_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async Task ReloadAsync()
    {
        if (_isBusy)
        {
            return;
        }

        _hasLoadedApps = false;
        _isBusy = true;
        UpdateEditControls();
        StatusText.Text = "Status: loading...";
        try
        {
            var config = await _agentClient.GetWhitelistAsync();
            ShowApps(config.AllowedApps);

            _hasLoadedApps = true;
            StatusText.Text = "Status: ready";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Status: failed to load ({ex.Message}). Reload to retry.";
        }
        finally
        {
            _isBusy = false;
            UpdateEditControls();
        }
    }

    private void BackToDashboard_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy)
        {
            Frame.Navigate(typeof(DashboardPage));
        }
    }

    private async void BrowseExecutable_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEditApps)
        {
            return;
        }

        var originalDraft = GetDraft();
        _isBusy = true;
        UpdateEditControls();
        try
        {
            var window = App.WindowInstance;
            if (window is null)
            {
                StatusText.Text = "Status: app window is not available for picker.";
                return;
            }

            var picker = new FileOpenPicker
            {
                SuggestedStartLocation = PickerLocationId.Desktop
            };

            picker.FileTypeFilter.Add(".exe");

            var hwnd = WindowNative.GetWindowHandle(window);
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file is null || GetDraft() != originalDraft)
            {
                return;
            }

            AppPathInput.Text = NormalizeExecutablePath(CleanExecutablePath(file.Path));

            if (string.IsNullOrWhiteSpace(AppDisplayNameInput.Text))
            {
                AppDisplayNameInput.Text = Path.GetFileNameWithoutExtension(file.Name);
            }

            StatusText.Text = "Status: file selected";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Status: failed to open picker ({ex.Message})";
        }
        finally
        {
            _isBusy = false;
            UpdateEditControls();
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEditApps)
        {
            return;
        }

        var draft = GetDraft();
        var path = CleanExecutablePath(draft.Path);

        if (string.IsNullOrWhiteSpace(path))
        {
            StatusText.Text = "Status: executable path is required.";
            return;
        }

        // Do not infer the selected file from the launch directory or current drive.
        if (!Path.IsPathFullyQualified(path))
        {
            StatusText.Text = "Status: enter a full executable path or use Browse.";
            return;
        }

        var executablePath = NormalizeExecutablePath(path);
        if (!executablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            StatusText.Text = "Status: executable path must point to .exe file.";
            return;
        }

        if (!File.Exists(executablePath))
        {
            StatusText.Text = "Status: executable file does not exist.";
            return;
        }

        var displayName = draft.DisplayName.Trim();
        var addition = new AllowedApp(
            string.IsNullOrWhiteSpace(displayName) ? Path.GetFileNameWithoutExtension(executablePath) : displayName,
            executablePath);

        await ApplyAppEditAsync(apps =>
        {
            if (apps.Any(app => string.Equals(app.ExecutablePath, executablePath, StringComparison.OrdinalIgnoreCase)))
            {
                return "Status: this executable path is already in the whitelist.";
            }

            apps.Add(addition);
            return null;
        }, onSaved: () =>
        {
            if (GetDraft() == draft)
            {
                AppDisplayNameInput.Text = string.Empty;
                AppPathInput.Text = string.Empty;
            }
        });
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEditApps)
        {
            return;
        }

        if (AllowedAppsList.SelectedItem is not AllowedApp selected)
        {
            StatusText.Text = "Status: select an item to remove.";
            return;
        }

        await ApplyAppEditAsync(apps =>
        {
            // Exact value and a unique match: do not remove a changed label or a different row.
            var index = apps.IndexOf(selected);
            if (index < 0 || index != apps.LastIndexOf(selected))
            {
                return "Status: the selected item changed. Select it again from the refreshed list.";
            }

            apps.RemoveAt(index);
            return null;
        });
    }

    private async Task ApplyAppEditAsync(Func<List<AllowedApp>, string?> edit, Action? onSaved = null)
    {
        if (!CanEditApps)
        {
            return;
        }

        _isBusy = true;
        UpdateEditControls();
        try
        {
            // The local view may be stale. Apply only the requested change to the fresh list.
            var config = await _agentClient.GetWhitelistAsync();
            var apps = config.AllowedApps.ToList();
            var rejection = edit(apps);
            if (rejection is not null)
            {
                ShowApps(config.AllowedApps);
                StatusText.Text = rejection;
                return;
            }

            config.AllowedApps = apps;
            await _agentClient.SaveWhitelistAsync(config);
            ShowApps(apps);
            onSaved?.Invoke();
            StatusText.Text = "Status: saved";
        }
        catch (Exception ex)
        {
            // A failed request does not confirm whether the edited snapshot reached storage.
            _hasLoadedApps = false;
            StatusText.Text = $"Status: failed to save ({ex.Message}). Reload to check the current list.";
        }
        finally
        {
            _isBusy = false;
            UpdateEditControls();
        }
    }

    private void ShowApps(IEnumerable<AllowedApp> apps)
    {
        _items.Clear();
        foreach (var app in apps)
        {
            _items.Add(app);
        }
    }

    private (string DisplayName, string Path) GetDraft() => (AppDisplayNameInput.Text, AppPathInput.Text);

    private void UpdateEditControls()
    {
        AddAppButton.IsEnabled = CanEditApps;
        RemoveAppButton.IsEnabled = CanEditApps;
        BrowseAppButton.IsEnabled = CanEditApps;
        BackButton.IsEnabled = !_isBusy;
        ReloadAppsButton.IsEnabled = !_isBusy;
    }

    private static string CleanExecutablePath(string path) => path.Trim().Trim('"');

    private static string NormalizeExecutablePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        try
        {
            return Path.GetFullPath(path);
        }
        catch
        {
            // Keep raw value if normalization fails.
            return path;
        }
    }
}
