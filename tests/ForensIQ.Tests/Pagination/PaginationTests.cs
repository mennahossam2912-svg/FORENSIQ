using FluentAssertions;
using ForensIQ.Core.Pagination;

namespace ForensIQ.Tests.Pagination;

public sealed class PaginationTests
{
    [Fact]
    public void Defaults_are_first_page_with_default_page_size()
    {
        var request = new PageRequest().Normalized();

        request.Page.Should().Be(1);
        request.PageSize.Should().Be(PageRequest.DefaultPageSize);
        request.Skip.Should().Be(0);
    }

    [Fact]
    public void Page_size_is_clamped_to_the_hard_maximum()
    {
        var request = new PageRequest { Page = 3, PageSize = 5000 }.Normalized();

        request.Page.Should().Be(3);
        request.PageSize.Should().Be(PageRequest.MaxPageSize);
        request.Skip.Should().Be(200);
    }

    [Fact]
    public void Invalid_values_fall_back_to_safe_defaults()
    {
        var request = new PageRequest { Page = -4, PageSize = 0 }.Normalized();

        request.Page.Should().Be(1);
        request.PageSize.Should().Be(PageRequest.DefaultPageSize);
    }

    [Fact]
    public void PagedResult_computes_total_pages_and_next_page()
    {
        var result = new PagedResult<int>([1, 2, 3], page: 2, pageSize: 3, totalCount: 10);

        result.TotalPages.Should().Be(4);
        result.HasNextPage.Should().BeTrue();
    }

    [Fact]
    public void PagedResult_handles_empty_sets()
    {
        var result = new PagedResult<int>([], page: 1, pageSize: 20, totalCount: 0);

        result.TotalPages.Should().Be(0);
        result.HasNextPage.Should().BeFalse();
    }
}
