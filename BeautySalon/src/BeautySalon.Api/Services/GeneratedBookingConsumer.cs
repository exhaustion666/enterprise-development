using BeautySalon.Contracts.Messaging;
using BeautySalon.Domain.Entities;
using BeautySalon.Domain.Interfaces;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;

namespace BeautySalon.Api.Services;

/// <summary>
/// Получает сгенерированные записи из RabbitMQ и сохраняет их в PostgreSQL
/// </summary>
public sealed class GeneratedBookingConsumer(
    IServiceProvider serviceProvider,
    IServiceScopeFactory scopeFactory,
    ILogger<GeneratedBookingConsumer> logger) : BackgroundService
{
    private static readonly TimeSpan _connectionRetryDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _messageRetryDelay = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Запускает получение сообщений из очереди
    /// </summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Консьюмер записей запущен. Ожидание сообщений из очереди {Queue}",
                BookingGenerationMessaging.QueueName);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                IConnection connection = serviceProvider.GetRequiredService<IConnection>();
                await using IChannel channel = await connection.CreateChannelAsync(
                    cancellationToken: stoppingToken);

                await channel.ExchangeDeclareAsync(
                    exchange: BookingGenerationMessaging.ExchangeName,
                    type: ExchangeType.Direct,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await channel.QueueDeclareAsync(
                    queue: BookingGenerationMessaging.QueueName,
                    durable: true,
                    exclusive: false,
                    autoDelete: false,
                    cancellationToken: stoppingToken);

                await channel.QueueBindAsync(
                    queue: BookingGenerationMessaging.QueueName,
                    exchange: BookingGenerationMessaging.ExchangeName,
                    routingKey: BookingGenerationMessaging.RoutingKey,
                    cancellationToken: stoppingToken);

                await channel.BasicQosAsync(
                    prefetchSize: 0,
                    prefetchCount: 1,
                    global: false,
                    cancellationToken: stoppingToken);

                var consumer = new AsyncEventingBasicConsumer(channel);
                consumer.ReceivedAsync += (_, eventArgs) =>
                    ProcessMessageAsync(channel, eventArgs, stoppingToken);

                await channel.BasicConsumeAsync(
                    queue: BookingGenerationMessaging.QueueName,
                    autoAck: false,
                    consumer: consumer,
                    cancellationToken: stoppingToken);

                if (logger.IsEnabled(LogLevel.Information))
                {
                    logger.LogInformation(
                        "Консьюмер подключён к очереди {Queue}",
                        BookingGenerationMessaging.QueueName);
                }

                while (!stoppingToken.IsCancellationRequested && connection.IsOpen && channel.IsOpen)
                {
                    await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(
                    exception,
                    "Не удалось подключиться к RabbitMQ или продолжить получение сообщений. Повтор через {Delay} с",
                    _connectionRetryDelay.TotalSeconds);

                await Task.Delay(_connectionRetryDelay, stoppingToken);
            }
        }
    }

    /// <summary>
    /// Обрабатывает сообщение и подтверждает его только после сохранения записи
    /// </summary>
    private async Task ProcessMessageAsync(
        IChannel channel,
        BasicDeliverEventArgs eventArgs,
        CancellationToken cancellationToken)
    {
        BookingGenerationContract? contract;

        try
        {
            contract = JsonSerializer.Deserialize<BookingGenerationContract>(eventArgs.Body.ToArray());
        }
        catch (JsonException exception)
        {
            logger.LogError(
                exception,
                "Получено некорректное сообщение из очереди {Queue}. Сообщение будет отклонено",
                BookingGenerationMessaging.QueueName);

            await channel.BasicNackAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                requeue: false,
                cancellationToken: cancellationToken);
            return;
        }

        if (contract is null || !IsValid(contract))
        {
            logger.LogWarning(
                "Получено сообщение с некорректными данными из очереди {Queue}. Сообщение будет отклонено",
                BookingGenerationMessaging.QueueName);

            await channel.BasicNackAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                requeue: false,
                cancellationToken: cancellationToken);
            return;
        }

        try
        {
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            IRepository<Booking, int> repository = scope.ServiceProvider.GetRequiredService<IRepository<Booking, int>>();
            var booking = new Booking
            {
                Id = 0,
                StartAt = contract.StartAt,
                CustomerId = contract.CustomerId,
                SpecialistId = contract.SpecialistId,
                BeautyServiceId = contract.BeautyServiceId,
                IsRegularCustomer = contract.IsRegularCustomer
            };

            Booking savedBooking = await repository.AddAsync(booking, cancellationToken);

            await channel.BasicAckAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                cancellationToken: cancellationToken);

            if (logger.IsEnabled(LogLevel.Information))
            {
                logger.LogInformation(
                    "Сохранена сгенерированная запись {BookingId} из сообщения {MessageId}",
                    savedBooking.Id,
                    contract.MessageId);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Не удалось сохранить сгенерированную запись из сообщения {MessageId}. Сообщение будет возвращено в очередь",
                contract.MessageId);

            await Task.Delay(_messageRetryDelay, cancellationToken);
            await channel.BasicNackAsync(
                deliveryTag: eventArgs.DeliveryTag,
                multiple: false,
                requeue: true,
                cancellationToken: cancellationToken);
        }
    }

    /// <summary>
    /// Проверяет обязательные поля сообщения
    /// </summary>
    private static bool IsValid(BookingGenerationContract contract)
    {
        return contract.MessageId != Guid.Empty
            && contract.CustomerId > 0
            && contract.SpecialistId > 0
            && contract.BeautyServiceId > 0;
    }
}