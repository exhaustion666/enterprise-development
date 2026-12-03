using BeautySalon.Generator.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddServiceDiscovery();

builder.Services.ConfigureHttpClientDefaults(http =>
{
    http.AddServiceDiscovery();
});

builder.Services.AddHttpClient<BeautySalonApiClient>(client =>
{
    client.BaseAddress = new Uri("http://api");
});

builder.AddRabbitMQClient("messaging", settings =>
    settings.DisableAutoActivation = true);

builder.Services.AddSingleton<RabbitMqBookingProducer>();
builder.Services.AddHostedService<BookingGeneratorService>();

await builder.Build().RunAsync();