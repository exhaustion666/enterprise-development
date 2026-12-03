using BeautySalon.Contracts.Messaging;
using Bogus;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BeautySalon.Generator.Services;

/// <summary>
/// Генерирует записи салона красоты и передаёт их в RabbitMQ
/// </summary>
public sealed class BookingGeneratorService(
    RabbitMqBookingProducer producer,
    BeautySalonApiClient apiClient,
    IConfiguration configuration,
    ILogger<BookingGeneratorService> logger) : BackgroundService
{
    private static readonly TimeSpan _retryDelay = TimeSpan.FromSeconds(5);
    private static readonly Faker _faker = new();

    private readonly TimeSpan _generationInterval = GetGenerationInterval(configuration);

    /// <summary>
    /// Запускает непрерывную генерацию записей
    /// </summary>

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        logger.LogInformation("Генератор записей запущен");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var customerIds = await apiClient.GetCustomerIdsAsync(stoppingToken);
                var specialistIds = await apiClient.GetSpecialistIdsAsync(stoppingToken);
                var beautyServiceIds = await apiClient.GetBeautyServiceIdsAsync(stoppingToken);

                if (customerIds.Count == 0 ||
                    specialistIds.Count == 0 ||
                    beautyServiceIds.Count == 0)
                {
                    throw new InvalidOperationException(
                        "API вернул пустой список клиентов, специалистов или услуг");
                }

                logger.LogInformation(
                    "Получены ID: клиенты [{Customers}], специалисты [{Specialists}], услуги [{Services}]",
                    string.Join(", ", customerIds),
                    string.Join(", ", specialistIds),
                    string.Join(", ", beautyServiceIds));

                var contract = GenerateContract(
                    customerIds,
                    specialistIds,
                    beautyServiceIds);

                await producer.PublishAsync(contract, stoppingToken);

                await Task.Delay(_generationInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Ошибка генерации или отправки записи. Повтор через {Delay} с",
                    _retryDelay.TotalSeconds);

                await Task.Delay(_retryDelay, stoppingToken);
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
    private static BookingGenerationContract GenerateContract(
        List<int> customerIds,
        List<int> specialistIds,
        List<int> beautyServiceIds)
    {
        var date = _faker.Date.Between(
            DateTime.UtcNow.Date.AddDays(1),
            DateTime.UtcNow.Date.AddDays(30));

        var startAt = new DateTimeOffset(
            DateTime.SpecifyKind(
                date.Date
                    .AddHours(_faker.Random.Int(9, 19))
                    .AddMinutes(_faker.Random.ArrayElement(new[] { 0, 15, 30, 45 })),
                DateTimeKind.Utc));

        return new BookingGenerationContract
        {
            MessageId = _faker.Random.Guid(),
            GeneratedAt = DateTimeOffset.UtcNow,
            StartAt = startAt,
            CustomerId = _faker.PickRandom(customerIds),
            SpecialistId = _faker.PickRandom(specialistIds),
            BeautyServiceId = _faker.PickRandom(beautyServiceIds),
            IsRegularCustomer = _faker.Random.Bool()
        };
    }
}