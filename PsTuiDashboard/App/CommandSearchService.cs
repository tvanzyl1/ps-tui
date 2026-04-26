using PsTuiDashboard.Models;

namespace PsTuiDashboard.App;

public sealed class CommandSearchService
{
    public IReadOnlyList<CommandHistoryItem> Search(IReadOnlyList<CommandHistoryItem> history, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return history
                .OrderByDescending(item => item.ExecutedAt)
                .Take(100)
                .ToList();
        }

        return history
            .Where(item => item.Command.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(item => item.ExecutedAt)
            .Take(100)
            .ToList();
    }
}
