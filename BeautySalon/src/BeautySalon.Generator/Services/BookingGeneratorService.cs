using BeautySalon.Contracts.Messaging;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BeautySalon.Generator.Services;

/// <summary>
/// Генерирует записи салона красоты и передаёт их в RabbitMQ
/// </summary>
public sealed class BookingGeneratorService(
    RabbitMqBookingProducer producer,
    IConfiguration configuration,
    ILogger<BookingGeneratorService> logger) : BackgroundService
{
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(5);

    private readonly TimeSpan _generationInterval = GetGenerationInterval(configuration);

    /// <summary>
    /// Запускает непрерывную генерацию записей
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Генератор записей запущен. Интервал генерации: {Interval} с",
                _generationInterval.TotalSeconds);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            BookingGenerationContract contract = GenerateContract();
            var published = false;

            while (!published && !stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await producer.PublishAsync(contract, stoppingToken);
                    published = true;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        exception,
                        "Не удалось подключиться к RabbitMQ или отправить запись {MessageId}. Повтор через {Delay} с",
                        contract.MessageId,
                        _retryDelay.TotalSeconds);

                    await Task.Delay(_retryDelay, stoppingToken);
                }
            }

            if (published && !stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(_generationInterval, stoppingToken);
            }
        }
    }

    /// <summary>
    /// Возвращает интервал между генерациями
    /// </summary>
    private static TimeSpan GetGenerationInterval(IConfiguration configuration)
    {
        var intervalSeconds = int.TryParse(
            configuration["Generation:IntervalSeconds"],
            out var configuredInterval)
            ? configuredInterval
            : 5;

        return TimeSpan.FromSeconds(Math.Clamp(intervalSeconds, 1, 3600));
    }

    /// <summary>
    /// Создаёт контракт с данными записи
    /// </summary>
    private static BookingGenerationContract GenerateContract()
    {
        var startAt = new DateTimeOffset(
            DateTime.UtcNow.Date
                .AddDays(Random.Shared.Next(1, 31))
                .AddHours(Random.Shared.Next(9, 20))
                .AddMinutes(Random.Shared.Next(0, 4) * 15),
            TimeSpan.Zero);

        return new BookingGenerationContract
        {
            MessageId = Guid.NewGuid(),
            GeneratedAt = DateTimeOffset.UtcNow,
            StartAt = startAt,
            CustomerId = Random.Shared.Next(1, 11),
            SpecialistId = Random.Shared.Next(1, 11),
            BeautyServiceId = Random.Shared.Next(1, 11),
            IsRegularCustomer = Random.Shared.Next(0, 2) == 1
        };
    }
}
