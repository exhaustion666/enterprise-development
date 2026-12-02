using BeautySalon.Contracts.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using System.Text.Json;

namespace BeautySalon.Generator.Services;

/// <summary>
/// Отправляет сгенерированные записи в RabbitMQ
/// </summary>
public sealed class RabbitMqBookingProducer(
    IServiceProvider serviceProvider,
    ILogger<RabbitMqBookingProducer> logger)
{
    /// <summary>
    /// Публикует запись в очередь RabbitMQ
    /// </summary>
    public async Task PublishAsync(
        BookingGenerationContract contract,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contract);

        IConnection connection = serviceProvider.GetRequiredService<IConnection>();
        await using IChannel channel = await connection.CreateChannelAsync(
            cancellationToken: cancellationToken);

        await channel.ExchangeDeclareAsync(
            exchange: BookingGenerationMessaging.ExchangeName,
            type: ExchangeType.Direct,
            durable: true,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: BookingGenerationMessaging.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: cancellationToken);

        await channel.QueueBindAsync(
            queue: BookingGenerationMessaging.QueueName,
            exchange: BookingGenerationMessaging.ExchangeName,
            routingKey: BookingGenerationMessaging.RoutingKey,
            cancellationToken: cancellationToken);

        var body = JsonSerializer.SerializeToUtf8Bytes(contract);
        var properties = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = contract.MessageId.ToString()
        };

        await channel.BasicPublishAsync(
            exchange: BookingGenerationMessaging.ExchangeName,
            routingKey: BookingGenerationMessaging.RoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation(
                "Опубликована сгенерированная запись {MessageId} в очередь {Queue}",
                contract.MessageId,
                BookingGenerationMessaging.QueueName);
        }
    }
}