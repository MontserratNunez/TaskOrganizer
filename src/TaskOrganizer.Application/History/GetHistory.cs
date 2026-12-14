using FluentValidation;
using TaskOrganizer.Application.Abstractions;

namespace TaskOrganizer.Application.History;

public sealed class GetHistoryValidator : AbstractValidator<HistoryQuery>
{
    public const int MaxPageSize = 200;

    public GetHistoryValidator()
    {
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(x => x.To).GreaterThan(x => x.From).When(x => x.From is not null && x.To is not null);
        RuleFor(x => x.Search).MaximumLength(200);
    }
}

public sealed class GetHistoryHandler(INoteReader reader, IValidator<HistoryQuery> validator)
{
    public async Task<HistoryPageDto> HandleAsync(HistoryQuery query, CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(query, cancellationToken);
        return await reader.GetHistoryAsync(query, cancellationToken);
    }
}
