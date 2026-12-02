namespace BeautySalon.Contracts.Messaging;

/// <summary>
/// Сообщение с данными сгенерированной записи на услугу
/// </summary>
public sealed record BookingGenerationContract
{
    /// <summary>
    /// Идентификатор сообщения
    /// </summary>
    public required Guid MessageId { get; init; }

    /// <summary>
    /// Время создания сообщения
    /// </summary>
    public required DateTimeOffset GeneratedAt { get; init; }

    /// <summary>
    /// Время начала записи
    /// </summary>
    public required DateTimeOffset StartAt { get; init; }

    /// <summary>
    /// Идентификатор клиента
    /// </summary>
    public required int CustomerId { get; init; }

    /// <summary>
    /// Идентификатор мастера
    /// </summary>
    public required int SpecialistId { get; init; }

    /// <summary>
    /// Идентификатор услуги
    /// </summary>
    public required int BeautyServiceId { get; init; }

    /// <summary>
    /// Признак постоянного клиента
    /// </summary>
    public required bool IsRegularCustomer { get; init; }
}