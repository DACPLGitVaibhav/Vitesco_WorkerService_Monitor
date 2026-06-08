using Microsoft.Extensions.Hosting;
using System.Threading;
using System.Threading.Tasks;
using WorkerService2.Services;

namespace WorkerService2
{
    public class Worker : BackgroundService
    {
        private readonly BridgePipeServer _pipeServer;

        public Worker(BridgePipeServer pipeServer)
        {
            _pipeServer = pipeServer;
        }

        protected override Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Start in background (DO NOT block SCM)
            _ = _pipeServer.StartAsync(stoppingToken);

            // Keep service alive
            return Task.Delay(Timeout.Infinite, stoppingToken);
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            await _pipeServer.StopAsync();
            await base.StopAsync(cancellationToken);
        }
    }
}