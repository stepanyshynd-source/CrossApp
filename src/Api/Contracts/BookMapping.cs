using Core.Domain;

namespace Api.Contracts;

public static class BookMapping
{
    public static BookDto ToBookDto(this BookCopy copy) => new(copy.Id, copy.Isbn, copy.IsIssued);
}
