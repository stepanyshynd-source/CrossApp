using System.Security.Cryptography;
using Api.Contracts;
using Api.Infrastructure;
using Core.Abstractions;
using Core.Domain;
using Core.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Api.Endpoints;

public static class BookEndpoints
{
    public static void MapBooks(this WebApplication app)
    {
        var group = app.MapGroup("/api/books").WithTags("Books");

        group.MapGet("/", List)
            .WithSummary("Список примірників (пагінація, фільтри search/isbn/available)")
            .ProducesValidationProblem();

        group.MapGet("/{id}", GetById).WithSummary("Примірник за id");

        group.MapPost("/", Create)
            .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
            .ProducesValidationProblem()
            .WithSummary("Створити примірник (201 + Location)");

        group.MapPut("/{id}", Replace)
            .AddEndpointFilter<ValidationFilter<SaveBookRequest>>()
            .ProducesValidationProblem()
            .WithSummary("Повністю замінити примірник");

        group.MapDelete("/{id}", Delete).WithSummary("Видалити примірник");

        group.MapPost("/{id}/issue", Issue)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Видати примірник (409, якщо вже виданий)");

        group.MapPost("/{id}/return", Return)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .WithSummary("Повернути примірник (409, якщо не був виданий)");
    }

    private static Results<Ok<PagedResult<BookDto>>, ValidationProblem> List(
        IBookStore store, int? page, int? pageSize, string? search, string? isbn, bool? available)
    {
        var p = page ?? 1;
        var size = pageSize ?? 20;

        var errors = new Dictionary<string, string[]>();
        if (p is < 1 or > 100_000) errors["page"] = ["page має бути від 1 до 100000."];
        if (size is < 1 or > 100) errors["pageSize"] = ["pageSize має бути від 1 до 100."];
        if (errors.Count > 0) return TypedResults.ValidationProblem(errors);

        IEnumerable<BookCopy> query = store.List();

        if (!string.IsNullOrWhiteSpace(isbn))
        {
            var wanted = isbn.Trim();
            query = query.Where(b => string.Equals(b.Isbn, wanted, StringComparison.OrdinalIgnoreCase));
        }
        if (available is { } isAvailable)
            query = query.Where(b => b.IsIssued != isAvailable);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(b => b.Isbn.Contains(s, StringComparison.OrdinalIgnoreCase)
                                  || b.Id.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = query.OrderBy(b => b.Id, StringComparer.Ordinal).ToList();
        var items = ordered.Skip((p - 1) * size).Take(size).Select(b => b.ToBookDto()).ToList();

        return TypedResults.Ok(new PagedResult<BookDto>(items, ordered.Count, p, size));
    }

    private static Results<Ok<BookDto>, NotFound> GetById(string id, IBookStore store)
    {
        var found = store.GetById(id);
        if (found is null) return TypedResults.NotFound();
        return TypedResults.Ok(found.ToBookDto());
    }

    private static Created<BookDto> Create(SaveBookRequest request, IBookStore store)
    {
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();
        var copy = BookCopy.Create(id, request.Isbn);
        if (request.IsIssued) copy.Issue();
        store.Add(copy);
        return TypedResults.Created($"/api/books/{copy.Id}", copy.ToBookDto());
    }

    private static Results<Ok<BookDto>, NotFound> Replace(string id, SaveBookRequest request, IBookStore store)
    {
        var existing = store.GetById(id);
        if (existing is null) return TypedResults.NotFound();

        // PUT замінює стан цілком: Isbn має лише get, тому створюємо новий примірник з тим самим id.
        var replacement = BookCopy.Create(existing.Id, request.Isbn);
        if (request.IsIssued) replacement.Issue();
        store.Update(replacement);
        return TypedResults.Ok(replacement.ToBookDto());
    }

    private static Results<NoContent, NotFound> Delete(string id, IBookStore store)
    {
        if (!store.Remove(id)) return TypedResults.NotFound();
        return TypedResults.NoContent();
    }

    private static Results<Ok<BookDto>, NotFound> Issue(string id, IBookStore store, LendingService lending)
    {
        if (store.GetById(id) is null) return TypedResults.NotFound();
        lending.IssueCopy(id); // DomainException -> 409 через GlobalExceptionHandler
        return TypedResults.Ok(store.GetById(id)!.ToBookDto());
    }

    private static Results<Ok<BookDto>, NotFound> Return(string id, IBookStore store, LendingService lending)
    {
        if (store.GetById(id) is null) return TypedResults.NotFound();
        lending.ReturnCopy(id);
        return TypedResults.Ok(store.GetById(id)!.ToBookDto());
    }
}
