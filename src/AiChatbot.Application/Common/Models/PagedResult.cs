namespace AiChatbot.Application.Common.Models;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalItems, int TotalPages)
{
    public bool HasPreviousPage => PageNumber > 1;
    public bool HasNextPage => PageNumber < TotalPages;
    public static PagedResult<T> Create(IReadOnlyList<T> items, int pageNumber, int pageSize, int totalItems)
        => new(items, pageNumber, pageSize, totalItems, totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize));
}
