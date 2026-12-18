using System.Collections.ObjectModel;
using FocusManager.App.Services;
using FocusManager.Core.Models;
using FocusManager.Core.Rules;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace FocusManager.App.Views;

public sealed partial class SitesWhitelistPage : Page
{
    private readonly IAgentClient _agentClient = new AgentClient();
    private readonly ObservableCollection<AllowedSite> _items = [];
    private bool _ready;
    private bool _busy;

    private bool CanEdit => _ready && !_busy;

    public SitesWhitelistPage()
    {
        InitializeComponent();
        AllowedSitesList.ItemsSource = _items;
        UpdateControls();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async void ReloadSites_Click(object sender, RoutedEventArgs e) => await ReloadAsync();

    private async Task ReloadAsync()
    {
        if (_busy)
        {
            return;
        }

        _ready = false;
        _busy = true;
        UpdateControls();
        StatusText.Text = "Status: loading...";
        try
        {
            var config = await _agentClient.GetWhitelistAsync();
            ShowSites(config.AllowedSites);
            _ready = true;
            StatusText.Text = "Status: ready";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Status: failed to load ({ex.Message})";
        }
        finally
        {
            _busy = false;
            UpdateControls();
        }
    }

    private void BackToDashboard_Click(object sender, RoutedEventArgs e)
    {
        if (!_busy)
        {
            Frame.Navigate(typeof(DashboardPage));
        }
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit)
        {
            return;
        }

        var hostPattern = SiteInputNormalizer.NormalizePattern(SiteHostInput.Text);
        if (string.IsNullOrWhiteSpace(hostPattern))
        {
            StatusText.Text = "Status: enter a valid host pattern (example: wikipedia.org or *.wikipedia.org).";
            return;
        }

        var displayName = SiteDisplayNameInput.Text.Trim();
        var addition = new AllowedSite(string.IsNullOrWhiteSpace(displayName) ? hostPattern : displayName, hostPattern);

        await ApplySiteEditAsync(sites =>
        {
            if (SiteInputNormalizer.IsDuplicate(hostPattern, sites.Select(site => site.HostPattern)))
            {
                return "Status: this host pattern is already in the whitelist.";
            }

            sites.Add(addition);
            return null;
        }, onSaved: () =>
        {
            SiteDisplayNameInput.Text = string.Empty;
            SiteHostInput.Text = string.Empty;
        });
    }

    private async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (!CanEdit)
        {
            return;
        }

        if (AllowedSitesList.SelectedItem is not AllowedSite selected)
        {
            StatusText.Text = "Status: select an item to remove.";
            return;
        }

        await ApplySiteEditAsync(sites =>
        {
            // An older UI selection must not remove a changed or ambiguous current entry.
            var index = sites.IndexOf(selected);
            if (index < 0 || index != sites.LastIndexOf(selected))
            {
                return "Status: the selected item changed. Select it again from the refreshed list.";
            }

            sites.RemoveAt(index);
            return null;
        });
    }

    private async Task ApplySiteEditAsync(Func<List<AllowedSite>, string?> edit, Action? onSaved = null)
    {
        if (!CanEdit)
        {
            return;
        }

        _busy = true;
        UpdateControls();
        try
        {
            // Apply one requested change to the freshly read list. Never replace the
            // latest list with the entire local display, which may be empty or stale.
            var config = await _agentClient.GetWhitelistAsync();
            var sites = config.AllowedSites.ToList();
            var rejection = edit(sites);
            if (rejection is not null)
            {
                ShowSites(config.AllowedSites);
                StatusText.Text = rejection;
                return;
            }

            config.AllowedSites = sites;
            await _agentClient.SaveWhitelistAsync(config);
            ShowSites(sites);
            onSaved?.Invoke();
            StatusText.Text = "Status: saved";
        }
        catch (Exception ex)
        {
            // A failed response may follow a committed write. Reload before allowing
            // another edit instead of rolling forward or retrying uncertain writes.
            _ready = false;
            StatusText.Text = $"Status: failed to save ({ex.Message}). Reload to check the current list.";
        }
        finally
        {
            _busy = false;
            UpdateControls();
        }
    }

    private void ShowSites(IEnumerable<AllowedSite> sites)
    {
        _items.Clear();
        foreach (var site in sites)
        {
            _items.Add(site);
        }
    }

    private void UpdateControls()
    {
        AddSiteButton.IsEnabled = CanEdit;
        RemoveSiteButton.IsEnabled = CanEdit;
        ReloadSitesButton.IsEnabled = !_busy;
        BackButton.IsEnabled = !_busy;
        SiteDisplayNameInput.IsEnabled = !_busy;
        SiteHostInput.IsEnabled = !_busy;
    }
}
