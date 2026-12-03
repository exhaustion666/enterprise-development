using System.Text.Json;

namespace BeautySalon.Generator.Services;

/// <summary>
/// Получает идентификаторы объектов салона через API
/// </summary>
public sealed class BeautySalonApiClient(HttpClient httpClient)
{
    /// <summary>
    /// Получает идентификаторы клиентов
    /// </summary>
    public Task<List<int>> GetCustomerIdsAsync(CancellationToken cancellationToken)
    {
        return GetIdsAsync("/api/customers", cancellationToken);
    }

    /// <summary>
    /// Получает идентификаторы специалистов
    /// </summary>
    public Task<List<int>> GetSpecialistIdsAsync(CancellationToken cancellationToken)
    {
        return GetIdsAsync("/api/specialists", cancellationToken);
    }

    /// <summary>
    /// Получает идентификаторы услуг
    /// </summary>
    public Task<List<int>> GetBeautyServiceIdsAsync(CancellationToken cancellationToken)
    {
        return GetIdsAsync("/api/beauty-services", cancellationToken);
    }

    /// <summary>
    /// Получает идентификаторы из JSON-ответа API
    /// </summary>
    private async Task<List<int>> GetIdsAsync(
        string endpoint,
        CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync(endpoint, cancellationToken);

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);

        using var document = await JsonDocument.ParseAsync(
            stream,
            cancellationToken: cancellationToken);

        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(
                $"API вернул некорректный список: {endpoint}");
        }

        var ids = new List<int>();

        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (!item.TryGetProperty("id", out var idElement) &&
                !item.TryGetProperty("Id", out idElement))
            {
                throw new InvalidOperationException(
                    $"В ответе API отсутствует поле Id: {endpoint}");
            }

            if (!idElement.TryGetInt32(out var id))
            {
                throw new InvalidOperationException(
                    $"Некорректный идентификатор в ответе API: {endpoint}");
            }

            ids.Add(id);
        }

        return ids;
    }
}