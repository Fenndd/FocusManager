using FocusManager.App.Services;
using FocusManager.Core.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FocusManager.App.Views;

public sealed partial class DashboardPage : Page
{
    private readonly IAgentClient _agentClient = new AgentClient();

    private bool _isBusy;
    private bool _isUiUpdate;
    private bool _hasModeReport;
    private bool _hasWhitelist;
    private bool _lastKnownStudyMode;

    // A missing list must not trap a user in a reported active mode. Conversely,
    // do not enable a new Start with unknown configuration after a failed refresh.
    private bool CanChangeMode => _hasModeReport && (_lastKnownStudyMode || _hasWhitelist);

    public DashboardPage()
    {
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await RefreshDashboardAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDashboardAsync();
    }

    private async void StudyModeSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_isUiUpdate || _isBusy)
        {
            return;
        }

        var requestedState = StudyModeSwitch.IsOn;

        if (!CanChangeMode)
        {
            SetStudyModeSwitchSilently(_lastKnownStudyMode);
            return;
        }

        _isBusy = true;
        ApplyControlAvailability();

        try
        {
            await _agentClient.SetStudyModeAsync(requestedState);

            _lastKnownStudyMode = requestedState;
            StatusText.Text = "Agent status: connected";
            ModeStatusText.Text = requestedState
                ? "Current mode: enabled"
                : "Current mode: disabled";
        }
        catch (Exception ex)
        {
            await ReconcileAfterModeChangeErrorAsync(ex);
        }
        finally
        {
            _isBusy = false;
            ApplyControlAvailability();
        }
    }

    private async Task ReconcileAfterModeChangeErrorAsync(Exception commandError)
    {
        // The agent may have changed mode before returning an error. Read only:
        // retrying the command or restoring the old mode would make an unverified claim.
        var notice = $"The mode change reported an error ({commandError.Message}).";
        StatusText.Text = $"Agent status: checking. {notice}";
        ModeStatusText.Text = "Current mode: unknown";

        try
        {
            var reportedMode = await _agentClient.GetStudyModeStatusAsync();
            _hasModeReport = true;
            _lastKnownStudyMode = reportedMode;
            SetStudyModeSwitchSilently(reportedMode);
            StatusText.Text = $"Agent status: connected. {notice}";
            ModeStatusText.Text = reportedMode
                ? "Reported mode: enabled (restrictions not verified)."
                : "Reported mode: disabled (cleanup not verified).";
        }
        catch (Exception statusError)
        {
            _hasModeReport = false;
            SetStudyModeSwitchSilently(_lastKnownStudyMode);
            StatusText.Text = $"Agent status: unavailable ({statusError.Message}). {notice}";
            ModeStatusText.Text = "Current mode: unknown (switch shows the last confirmed state).";
        }
    }

    private async Task RefreshDashboardAsync()
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        StatusText.Text = "Agent status: refreshing...";
        ApplyControlAvailability();

        _hasModeReport = false;
        _hasWhitelist = false;
        try
        {
            _lastKnownStudyMode = await _agentClient.GetStudyModeStatusAsync();
            _hasModeReport = true;
            SetStudyModeSwitchSilently(_lastKnownStudyMode);

            var whitelist = await _agentClient.GetWhitelistAsync();
            UpdateWhitelistCounters(whitelist);
            _hasWhitelist = true;

            StatusText.Text = "Agent status: connected";
            ModeStatusText.Text = _lastKnownStudyMode
                ? "Current mode: enabled"
                : "Current mode: disabled";
        }
        catch (Exception ex)
        {
            if (_hasModeReport)
            {
                // A failed list read does not invalidate the earlier mode report
                // or establish what restrictions are actually enforced.
                StatusText.Text = "Agent answered the mode request; whitelist unavailable.";
                ModeStatusText.Text = _lastKnownStudyMode
                    ? "Last reported mode: enabled (restrictions not verified)."
                    : "Last reported mode: disabled (cleanup not verified).";
                ShowUnknownWhitelist($"Whitelist status: unavailable ({ex.Message}). Refresh before starting a session.");
            }
            else
            {
                StatusText.Text = $"Agent status: unavailable ({ex.Message}). Click Refresh to retry.";
                ModeStatusText.Text = "Current mode: unknown";
                ShowUnknownWhitelist("Whitelist status: not checked because mode is unknown.");
            }
        }
        finally
        {
            _isBusy = false;
            ApplyControlAvailability();
        }
    }

    private void ShowUnknownWhitelist(string message)
    {
        ReadinessText.Text = message;
        AppsButton.Content = "Applications (?)";
        FoldersButton.Content = "Folders (?)";
        SitesButton.Content = "Sites (?)";
    }

    private void UpdateWhitelistCounters(WhitelistConfig config)
    {
        var apps = config.AllowedApps.Count;
        var folders = config.AllowedFolders.Count;
        var sites = config.AllowedSites.Count;

        AppsButton.Content = $"Applications ({apps})";
        FoldersButton.Content = $"Folders ({folders})";
        SitesButton.Content = $"Sites ({sites})";

        if (apps == 0 || folders == 0 || sites == 0)
        {
            ReadinessText.Text = "Whitelist status: incomplete. Add at least one app, folder, and site before strict focus sessions.";
            return;
        }

        ReadinessText.Text = "Whitelist status: all categories configured.";
    }

    private void SetStudyModeSwitchSilently(bool value)
    {
        _isUiUpdate = true;
        try
        {
            StudyModeSwitch.IsOn = value;
        }
        finally
        {
            _isUiUpdate = false;
        }
    }

    private void ApplyControlAvailability()
    {
        RefreshButton.IsEnabled = !_isBusy;
        StudyModeSwitch.IsEnabled = !_isBusy && CanChangeMode;
    }

    private void OpenApps_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(AppsWhitelistPage));
    }

    private void OpenFolders_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(FoldersWhitelistPage));
    }

    private void OpenSites_Click(object sender, RoutedEventArgs e)
    {
        Frame.Navigate(typeof(SitesWhitelistPage));
    }
}
