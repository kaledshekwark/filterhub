using FluentValidation;

namespace FilterHub.Application.Common;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>Query-string paging shared by every list: page starts at 1, pageSize is at most 50.</summary>
public abstract class PagedQuery
{
    public const int MaxPageSize = 50;

    /// <summary>Keeps (page - 1) * pageSize far away from integer overflow.</summary>
    public const int MaxPage = 100_000;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public abstract class PagedQueryValidator<T> : AbstractValidator<T> where T : PagedQuery
{
    protected PagedQueryValidator()
    {
        RuleFor(x => x.Page).InclusiveBetween(1, PagedQuery.MaxPage);
        RuleFor(x => x.PageSize).InclusiveBetween(1, PagedQuery.MaxPageSize);
    }
}
