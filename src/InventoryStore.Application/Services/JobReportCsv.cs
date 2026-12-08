using System.Globalization;
using System.Text;
using InventoryStore.Application.DTOs;

namespace InventoryStore.Application.Services;

public static class JobReportCsv
{
    public static string Write(IEnumerable<JobSummaryDto> jobs)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Job,Item,Type,Quantity,Who,CheckedOut (UTC),Ended (UTC),MinutesOut,Status");

        foreach (var job in jobs)
        {
            foreach (var used in job.Consumables)
                AppendRow(job.JobNumber, used.ItemName, "Consumable", Number(used.QuantityUsed), "", "", "", "", "");

            foreach (var item in job.Reusables)
            foreach (var c in item.Checkouts)
                AppendRow(job.JobNumber, item.ItemName, "Reusable", Number(c.Quantity), c.Who, Time(c.CheckedOutAt),
                    c.EndedAt is { } ended ? Time(ended) : "", Number((long)c.Duration.TotalMinutes), c.Standing);
        }

        return csv.ToString();

        void AppendRow(params string[] cells) => csv.AppendLine(string.Join(',', cells.Select(Escape)));
    }

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Time(DateTime value) => value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    // A leading =, +, - or @ makes a spreadsheet run the cell as a formula; these values are typed by users.
    private static string Escape(string cell)
    {
        if (cell.Length > 0 && "=+-@\t".Contains(cell[0]) && !long.TryParse(cell, out _)) cell = "'" + cell;
        return cell.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{cell.Replace("\"", "\"\"")}\"" : cell;
    }
}
