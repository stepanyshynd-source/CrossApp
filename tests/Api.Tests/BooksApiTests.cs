using Xunit;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Contracts;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Api.Tests;

public sealed class BooksApiTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static object Body(string isbn, bool issued = false) => new { isbn, isIssued = issued };

    private async Task<(HttpResponseMessage Response, BookDto Dto)> CreateAsync(string isbn)
    {
        var response = await _client.PostAsJsonAsync("/api/books", Body(isbn));
        var dto = await response.Content.ReadFromJsonAsync<BookDto>();
        return (response, dto!);
    }

    [Fact]
    public async Task Post_Returns201_And_Location_Points_To_Existing_Resource()
    {
        var (response, dto) = await CreateAsync("978-966-03-4509-1");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);

        var get = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        Assert.Equal(dto, await get.Content.ReadFromJsonAsync<BookDto>());
    }

    [Fact]
    public async Task Full_Crud_Cycle_Ends_With_404_After_Delete()
    {
        var (_, created) = await CreateAsync("978-0-13-235088-4");
        var url = $"/api/books/{created.Id}";

        var put = await _client.PutAsJsonAsync(url, Body("0-306-40615-2"));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal("0-306-40615-2", (await put.Content.ReadFromJsonAsync<BookDto>())!.Isbn);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Post_With_Invalid_Isbn_Returns400_With_Errors_Dictionary()
    {
        var response = await _client.PostAsJsonAsync("/api/books", Body(""));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("errors").TryGetProperty("isbn", out _));
    }

    [Fact]
    public async Task Put_With_Empty_Isbn_Returns400()
    {
        var (_, created) = await CreateAsync("978-1-4028-9462-6");
        var response = await _client.PutAsJsonAsync($"/api/books/{created.Id}", Body(" "));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_Unknown_Id_Returns404()
    {
        var response = await _client.PutAsJsonAsync("/api/books/nope", Body("978-1-4028-9462-6"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ not json")]
    [InlineData("{\"isbn\":\"978-1\",\"isIssued\":\"abc\"}")]
    public async Task Broken_Body_Returns400_Not500(string json)
    {
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await _client.PostAsync("/api/books", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Exception", text);
    }

    [Fact]
    public async Task Issue_Twice_Returns409_Problem_Details()
    {
        var (_, created) = await CreateAsync("978-3-16-148410-0");
        var url = $"/api/books/{created.Id}/issue";

        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync(url, null)).StatusCode);

        var second = await _client.PostAsync(url, null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var doc = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal(409, doc.RootElement.GetProperty("status").GetInt32());

        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/api/books/nope/issue", null)).StatusCode);
    }

    [Fact]
    public async Task List_Supports_Search_And_Paging()
    {
        var prefix = Random.Shared.NextInt64(10_000_000, 99_999_999).ToString();
        for (var i = 1; i <= 3; i++) await CreateAsync($"{prefix}00{i}");

        var page1 = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?search={prefix}&page=1&pageSize=2");
        var page2 = await _client.GetFromJsonAsync<PagedResult<BookDto>>(
            $"/api/books?search={prefix}&page=2&pageSize=2");

        Assert.Equal(3, page1!.Total);
        Assert.Equal(2, page1.Items.Count);
        Assert.Single(page2!.Items);
    }

    [Fact]
    public async Task List_With_Bad_Paging_Returns400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/books?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/books?pageSize=1000")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/api/books?page=abc")).StatusCode);
    }
}
