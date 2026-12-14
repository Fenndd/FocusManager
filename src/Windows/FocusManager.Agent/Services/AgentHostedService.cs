using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using FocusManager.Agent.Tray;
using FocusManager.Contracts;
using FocusManager.Core.Models;
using FocusManager.Core.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FocusManager.Agent.Services;

public sealed class AgentHostedService : IHostedService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILogger<AgentHostedService> _logger;
    private readonly IHostApplicationLifetime _hostApplicationLifetime;
    private readonly TrayHost _trayHost;
    private readonly SessionController _sessionController;

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;

    public AgentHostedService(
        ILogger<AgentHostedService> logger,
        IHostApplicationLifetime hostApplicationLifetime,
        TrayHost trayHost,
        SessionController sessionController)
    {
        _logger = logger;
        _hostApplicationLifetime = hostApplicationLifetime;
        _trayHost = trayHost;
        _sessionController = sessionController;

        _sessionController.StudyModeStateChanged += OnStudyModeStateChanged;
        _sessionController.DiagnosticOccurred += OnSessionDiagnosticOccurred;
        _trayHost.StudyModeToggleRequested += OnTrayStudyModeToggleRequested;
        _trayHost.ExitRequested += OnTrayExitRequested;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("FocusManager.Agent starting. IPC server booting on pipe {PipeName}.", IpcProtocol.PipeName);

        var isStudyModeEnabled = await _sessionController.StartAsync(cancellationToken);
        _trayHost.Start(initialStudyModeEnabled: isStudyModeEnabled);
        _trayHost.SetStudyModeState(isStudyModeEnabled);

        _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loopTask = RunIpcLoopAsync(_loopCts.Token);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("FocusManager.Agent stopping.");

        _loopCts?.Cancel();

        _sessionController.StudyModeStateChanged -= OnStudyModeStateChanged;
        _sessionController.DiagnosticOccurred -= OnSessionDiagnosticOccurred;
        _trayHost.StudyModeToggleRequested -= OnTrayStudyModeToggleRequested;
        _trayHost.ExitRequested -= OnTrayExitRequested;

        await _sessionController.StopAsync(cancellationToken);
        _trayHost.Stop();

        if (_loopTask is null)
        {
            return;
        }

        try
        {
            await _loopTask.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Graceful shutdown path.
        }
    }

    private async Task RunIpcLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                using var server = IpcPipeFactory.CreateServerStream(IpcProtocol.PipeName);

                await server.WaitForConnectionAsync(cancellationToken);
                await HandleClientAsync(server, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "IPC server loop error.");

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }

    private async Task HandleClientAsync(NamedPipeServerStream stream, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
        {
            AutoFlush = true
        };

        var requestJson = await reader.ReadLineAsync(cancellationToken);
        var responseJson = await ProcessRawRequestAsync(requestJson, cancellationToken);
        await writer.WriteLineAsync(responseJson);
    }

    internal async Task<string> ProcessRawRequestAsync(
        string? requestJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(requestJson))
        {
            return JsonSerializer.Serialize(AgentResponseEnvelope.Fail("Empty IPC request."), JsonOptions);
        }

        AgentResponseEnvelope response;

        try
        {
            var request = JsonSerializer.Deserialize<AgentRequestEnvelope>(requestJson, JsonOptions)
                ?? throw new InvalidOperationException("Request could not be parsed.");

            response = await HandleRequestAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to process IPC request.");
            response = AgentResponseEnvelope.Fail(ex.Message);
        }

        return JsonSerializer.Serialize(response, JsonOptions);
    }

    private async Task<AgentResponseEnvelope> HandleRequestAsync(
        AgentRequestEnvelope request,
        CancellationToken cancellationToken)
    {
        switch (request.Command)
        {
            case AgentCommandType.GetStudyModeStatus:
            {
                return AgentResponseEnvelope.Ok(
                    studyModeStatus: new StudyModeStatusResponse(_sessionController.IsStudyModeEnabled));
            }
            case AgentCommandType.SetStudyMode:
            {
                var payload = request.SetStudyMode
                    ?? throw new InvalidOperationException("SetStudyMode payload is missing.");

                await _sessionController.SetStudyModeAsync(payload.Enabled, cancellationToken);
                return AgentResponseEnvelope.Ok();
            }
            case AgentCommandType.GetWhitelist:
            {
                var config = await _sessionController.GetWhitelistAsync(cancellationToken);
                return AgentResponseEnvelope.Ok(whitelist: new GetWhitelistResponse(MapToDto(config)));
            }
            case AgentCommandType.SaveWhitelist:
            {
                var payload = request.SaveWhitelist
                    ?? throw new InvalidOperationException("SaveWhitelist payload is missing.");

                var config = MapToCore(payload.Config);
                await _sessionController.SaveWhitelistAsync(config, cancellationToken);
                return AgentResponseEnvelope.Ok();
            }
            default:
                return AgentResponseEnvelope.Fail("Unknown command.");
        }
    }

    private void OnStudyModeStateChanged(object? sender, bool isEnabled)
    {
        _trayHost.SetStudyModeState(isEnabled);
    }

    private void OnSessionDiagnosticOccurred(object? sender, SessionDiagnosticEvent diagnostic)
    {
        switch (diagnostic.Level)
        {
            case SessionDiagnosticLevel.Information:
                _logger.LogInformation("{Message}", diagnostic.Message);
                break;
            case SessionDiagnosticLevel.Warning:
                _logger.LogWarning("{Message}", diagnostic.Message);
                break;
            case SessionDiagnosticLevel.Error:
                _logger.LogError(diagnostic.Exception, "{Message}", diagnostic.Message);
                break;
        }
    }

    private async void OnTrayStudyModeToggleRequested(bool enabled)
    {
        try
        {
            await _sessionController.SetStudyModeAsync(enabled, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to change study mode from tray.");
            _trayHost.SetStudyModeState(_sessionController.IsStudyModeEnabled);
        }
    }

    private void OnTrayExitRequested()
    {
        _hostApplicationLifetime.StopApplication();
    }

    private static WhitelistConfigDto MapToDto(WhitelistConfig config)
    {
        return new WhitelistConfigDto(
            config.AllowedApps.Select(x => new AllowedAppDto(x.DisplayName, x.ExecutablePath)).ToList(),
            config.AllowedFolders.Select(x => new AllowedFolderDto(x.DisplayName, x.FolderPath, x.AllowSubfolders)).ToList(),
            config.AllowedSites.Select(x => new AllowedSiteDto(x.DisplayName, x.HostPattern)).ToList());
    }

    private static WhitelistConfig MapToCore(WhitelistConfigDto dto)
    {
        return new WhitelistConfig
        {
            AllowedApps = dto.AllowedApps.Select(x => new AllowedApp(x.DisplayName, x.ExecutablePath)).ToList(),
            AllowedFolders = dto.AllowedFolders.Select(x => new AllowedFolder(x.DisplayName, x.FolderPath, x.AllowSubfolders)).ToList(),
            AllowedSites = dto.AllowedSites.Select(x => new AllowedSite(x.DisplayName, x.HostPattern)).ToList()
        };
    }


}
