using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Threading;

using WorkerService2.Model;
using WorkerService2.Services;

public class BridgePipeServer
{
    private const string PipeName = "BridgeServicePipe";

    private readonly WindowsServiceManager _serviceManager;

    private readonly SemaphoreSlim _clientLimit = new(4, 4);
    private readonly SemaphoreSlim _operationLock = new(1, 1);

    private CancellationTokenSource? _cts;
    private Task? _serverTask;

    private readonly List<Task> _clients = new();
    private readonly object _lock = new();

    private volatile bool _stopping;

    public BridgePipeServer(WindowsServiceManager serviceManager)
    {
        _serviceManager = serviceManager;
    }

    // ================= START =================
    public Task StartAsync(CancellationToken token)
    {
        if (_serverTask != null && !_serverTask.IsCompleted)
            return Task.CompletedTask;

        _stopping = false;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(token);

        _serverTask = Task.Run(() => RunAsync(_cts.Token));

        return _serverTask;
    }

    // ================= SERVER LOOP =================
    private async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && !_stopping)
        {
            NamedPipeServerStream? pipe = null;

            try
            {
                pipe = CreatePipeServer();

                var connectTask = pipe.WaitForConnectionAsync(token);

                var completed = await Task.WhenAny(
                    connectTask,
                    Task.Delay(5000, token));

                if (completed != connectTask)
                {
                    pipe.Dispose();
                    continue;
                }

                _ = HandleClient(pipe, token);
            }
            catch
            {
                pipe?.Dispose();
                await Task.Delay(500);
            }
        }
    }

    // ================= CLIENT HANDLER =================
    private async Task HandleClient(NamedPipeServerStream pipe, CancellationToken token)
    {
        await _clientLimit.WaitAsync();

        var task = Task.Run(async () =>
        {
            try
            {
                using var reader = new StreamReader(pipe);
                using var writer = new StreamWriter(pipe) { AutoFlush = true };

                var requestJson = await reader.ReadLineAsync();

                if (string.IsNullOrWhiteSpace(requestJson))
                    return;

                var request = JsonSerializer.Deserialize<ServiceCommandRequest>(requestJson);

                if (request == null)
                    return;

                var response = await Execute(request, token);

                await writer.WriteLineAsync(JsonSerializer.Serialize(response));
            }
            catch { }
            finally
            {
                try { pipe.Dispose(); } catch { }
                _clientLimit.Release();
            }
        });

        lock (_lock)
            _clients.Add(task);

        task.ContinueWith(_ =>
        {
            lock (_lock)
                _clients.Remove(task);
        });
    }

    // ================= COMMAND EXECUTION =================
    private async Task<ServiceCommandResponse> Execute(ServiceCommandRequest request, CancellationToken token)
    {
        await _operationLock.WaitAsync();

        try
        {
            string action = request.Action.ToLower();

            if (action == "start")
                return Ok(_serviceManager.StartService(request.ServiceName), "started", request);

            if (action == "stop")
                return Ok(_serviceManager.StopService(request.ServiceName), "stopped", request);

            if (action == "restart")
                return Ok(_serviceManager.RestartService(request.ServiceName), "restarted", request);

            if (action == "status")
                return new ServiceCommandResponse
                {
                    Success = true,
                    Message = "status fetched",
                    Status = _serviceManager.GetServiceStatus(request.ServiceName)
                };

            return new ServiceCommandResponse
            {
                Success = false,
                Message = "invalid action"
            };
        }
        finally
        {
            _operationLock.Release();
        }
    }

    private ServiceCommandResponse Ok(bool success, string msg, ServiceCommandRequest req)
    {
        return new ServiceCommandResponse
        {
            Success = success,
            Message = success ? $"Service {msg}" : $"Failed to {msg}",
            Status = _serviceManager.GetServiceStatus(req.ServiceName)
        };
    }

    // ================= PIPE SECURITY =================
    private static NamedPipeServerStream CreatePipeServer()
    {
        var security = new PipeSecurity();

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null),
            PipeAccessRights.ReadWrite,
            AccessControlType.Allow));

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        security.AddAccessRule(new PipeAccessRule(
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
            PipeAccessRights.FullControl,
            AccessControlType.Allow));

        return NamedPipeServerStreamAcl.Create(
            PipeName,
            PipeDirection.InOut,
            NamedPipeServerStream.MaxAllowedServerInstances,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous,
            4096,
            4096,
            security,
            HandleInheritability.None,
            0);
    }

    // ================= STOP =================
    public async Task StopAsync()
    {
        _stopping = true;

        _cts?.Cancel();

        if (_serverTask != null)
            await Task.WhenAny(_serverTask, Task.Delay(5000));

        Task[] running;

        lock (_lock)
            running = _clients.ToArray();

        if (running.Length > 0)
            await Task.WhenAny(Task.WhenAll(running), Task.Delay(5000));

        _clientLimit.Dispose();
        _operationLock.Dispose();
        _cts?.Dispose();
    }
}