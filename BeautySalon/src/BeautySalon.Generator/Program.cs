using BeautySalon.Generator.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.AddRabbitMQClient("messaging", settings => settings.DisableAutoActivation = true);
builder.Services.AddSingleton<RabbitMqBookingProducer>();
builder.Services.AddHostedService<BookingGeneratorService>();

await builder.Build().RunAsync();