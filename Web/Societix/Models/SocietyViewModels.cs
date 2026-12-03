// Put this file in: Models/SocietyViewModels.cs
namespace Societix.Models;

/// <summary>One society as shown on a card: the database row plus everything computed for display.</summary>
public sealed class SocietyCard
{
    public Society Society { get; set; } = null!;
    public string Category { get; set; } = "General";
    public string Initials { get; set; } = "";
    public string Color { get; set; } = "#64748B";
    public IReadOnlyList<string> Domains { get; set; } = Array.Empty<string>();

    /// <summary>Signed-in student's latest application state for this society: "", "Pending", "Accepted" or "Rejected".</summary>
    public string Status { get; set; } = "";

    public int Applications { get; set; }
    public int Members { get; set; }
    public double? AcceptanceRate { get; set; }
    public DateTime? NextEvent { get; set; }
    public int UpcomingEvents { get; set; }
    public bool Trending { get; set; }

    public double Relevance { get; set; }
    public double Similarity { get; set; }

    /// <summary>Why this society is suggested to the signed-in student (empty when it is not).</summary>
    public string Reason { get; set; } = "";
}

public sealed class SocietyQuery
{
    public string? Search { get; set; }
    public string? Category { get; set; }
    public string? Domain { get; set; }
    public string? Sort { get; set; }
    public int Page { get; set; } = 1;
}

public sealed record FacetCount(string Name, int Count);

public sealed class SocietyDirectoryResult
{
    public SocietyQuery Query { get; set; } = new();
    public string Sort { get; set; } = "az";
    public IReadOnlyList<SocietyCard> Items { get; set; } = Array.Empty<SocietyCard>();
    public IReadOnlyList<SocietyCard> Suggested { get; set; } = Array.Empty<SocietyCard>();
    public IReadOnlyList<FacetCount> Categories { get; set; } = Array.Empty<FacetCount>();
    public IReadOnlyList<FacetCount> Domains { get; set; } = Array.Empty<FacetCount>();

    public int TotalSocieties { get; set; }
    public int TotalCategories { get; set; }
    public int MatchCount { get; set; }
    public int Page { get; set; } = 1;
    public int Pages { get; set; } = 1;
    public int PageSize { get; set; }
    public bool HasFilters => !string.IsNullOrWhiteSpace(Query.Search) || !string.IsNullOrWhiteSpace(Query.Category) || !string.IsNullOrWhiteSpace(Query.Domain);
    public int FirstShown => MatchCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastShown => Math.Min(Page * PageSize, MatchCount);
}

public sealed class SocietyEventRow
{
    public string Title { get; set; } = "";
    public DateTime Date { get; set; }
    public string? Venue { get; set; }
    public string? Description { get; set; }
}

public sealed class SocietyDetailsViewModel
{
    public SocietyCard Card { get; set; } = null!;
    public IReadOnlyList<string> Activities { get; set; } = Array.Empty<string>();
    public IReadOnlyList<SocietyEventRow> Events { get; set; } = Array.Empty<SocietyEventRow>();
    public IReadOnlyList<SocietyCard> Similar { get; set; } = Array.Empty<SocietyCard>();
    
}
