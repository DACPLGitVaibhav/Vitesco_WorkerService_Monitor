using WorkerService2;
using WorkerService2.Services;
using Microsoft.Extensions.Hosting.WindowsServices; // Add this using directive

var builder = Host.CreateDefaultBuilder(args)
    .UseWindowsService()
    .ConfigureServices(services =>
    {
        services.AddSingleton<WindowsServiceManager>();
        services.AddSingleton<BridgePipeServer>();
        services.AddHostedService<Worker>();
    });

builder.Build().Run();