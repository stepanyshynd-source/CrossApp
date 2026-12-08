using FluentValidation;

namespace Api.Contracts;

public sealed record SaveBookRequest(string Isbn, bool IsIssued = false);

public sealed class SaveBookRequestValidator : AbstractValidator<SaveBookRequest>
{
    public SaveBookRequestValidator()
    {
        RuleFor(x => x.Isbn)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("ISBN обов'язковий.")
            .MaximumLength(20).WithMessage("ISBN — не більше 20 символів.")
            .Matches(@"^[0-9Xx\- ]+$").WithMessage("ISBN може містити лише цифри, 'X', дефіс і пробіли.");
    }
}
