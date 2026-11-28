using COne.Application;
using COne.Infrastructure;
using COne.Worker;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.AddJsonConsole();

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<HeartbeatService>();

builder.Build().Run();
