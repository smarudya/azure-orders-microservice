using Orders.Api.Contracts;
using System.Net;
using System.Net.Http.Json;

namespace Orders.Tests.Integration;

public sealed class HttpPipelineTests : IClassFixture<OrdersApiFactory>
{
    private readonly HttpClient _client;

    public HttpPipelineTests(OrdersApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Inbound_Correlation_Id_Is_Echoed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Correlation-ID", "test-corr-123");

        var response = await _client.SendAsync(request);

        Assert.Equal("test-corr-123", response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task Unsafe_Correlation_Id_Is_Replaced()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.TryAddWithoutValidation("X-Correlation-ID", new string('x', 200));

        var response = await _client.SendAsync(request);

        var echoed = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.Equal(32, echoed.Length);
    }

    [Fact]
    public async Task Security_Headers_Are_Present()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
    }

    [Fact]
    public async Task Order_Without_Items_Returns_ProblemDetails_400()
    {
        var request = new CreateOrderRequest
        {
            CustomerId = Guid.NewGuid(),
            Items = Array.Empty<CreateOrderItemRequest>()
        };

        var response = await _client.PostAsJsonAsync("/orders", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Swagger_Document_Is_Served_Outside_Production()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        response.EnsureSuccessStatusCode();
        Assert.Contains("/orders", await response.Content.ReadAsStringAsync());
    }
}
