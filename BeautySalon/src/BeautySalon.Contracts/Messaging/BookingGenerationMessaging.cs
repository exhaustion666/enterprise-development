namespace BeautySalon.Contracts.Messaging;

/// <summary>
/// Настройки обмена сообщениями о сгенерированных записях
/// </summary>
public static class BookingGenerationMessaging
{
    /// <summary>
    /// Название обменника
    /// </summary>
    public const string ExchangeName = "beautysalon.generated";

    /// <summary>
    /// Название очереди
    /// </summary>
    public const string QueueName = "beautysalon.generated-bookings";

    /// <summary>
    /// Ключ маршрутизации
    /// </summary>
    public const string RoutingKey = "booking.generated";
}