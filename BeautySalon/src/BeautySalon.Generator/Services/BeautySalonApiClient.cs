using BeautySalon.Contracts.Dtos;
using System.Net.Http.Json;

namespace BeautySalon.Generator.Services;

/// <summary>
/// Получает данные салона через API
/// </summary>
public sealed class BeautySalonApiClient(HttpClient httpClient)
{
    /// <summary>
    /// Получает идентификаторы клиентов
    /// </summary>
    public async Task<List<int>> GetCustomerIdsAsync(CancellationToken cancellationToken)
    {
        var customers = await httpClient.GetFromJsonAsync<List<CustomerDto>>(
            "/api/customers",
            cancellationToken);

        return customers?.Select(customer => customer.Id).ToList()
            ?? throw new InvalidOperationException("Не удалось получить список клиентов");
    }

    /// <summary>
    /// Получает идентификаторы специалистов
    /// </summary>
    public async Task<List<int>> GetSpecialistIdsAsync(CancellationToken cancellationToken)
    {
        var specialists = await httpClient.GetFromJsonAsync<List<SpecialistDto>>(
            "/api/specialists",
            cancellationToken);

        return specialists?.Select(specialist => specialist.Id).ToList()
            ?? throw new InvalidOperationException("Не удалось получить список специалистов");
    }

    /// <summary>
    /// Получает идентификаторы услуг
    /// </summary>
    public async Task<List<int>> GetBeautyServiceIdsAsync(CancellationToken cancellationToken)
    {
        var services = await httpClient.GetFromJsonAsync<List<BeautyServiceDto>>(
            "/api/beauty-services",
            cancellationToken);

        return services?.Select(service => service.Id).ToList()
            ?? throw new InvalidOperationException("Не удалось получить список услуг");
    }
}