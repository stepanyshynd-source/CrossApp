namespace Api.Contracts;

public sealed record BookDto(string Id, string Isbn, bool IsIssued);

/// <summary>Сторінка результатів. JSON: items, total, page, pageSize.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);
