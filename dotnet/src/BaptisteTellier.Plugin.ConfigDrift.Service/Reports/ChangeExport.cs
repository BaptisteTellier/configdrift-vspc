using System.Globalization;
using System.Net;
using System.Text;
using BaptisteTellier.Plugin.ConfigDrift.Scanning;
using BaptisteTellier.Plugin.ConfigDrift.Storage;

namespace BaptisteTellier.Plugin.ConfigDrift.Reports;

/// <summary>The changes as a file for an audit or a customer. The names come from the backup servers, so nothing in them may become a formula or a tag.</summary>
public static class ChangeExport
{
    public static string Csv(IEnumerable<ChangeRecord> changes, TimeZoneInfo zone)
    {
        var text = new StringBuilder();
        Line(text, ["Time", "Not before", "Tenant", "Backup server", "Category", "Risky", "Reasons", "Action", "Kind", "Object", "Setting", "Before", "After", "User", "Result", "Reviewed at", "Reviewed by", "Comment"]);
        foreach (var change in changes)
        {
            var fields = DriftQueries.FieldsOf(change);
            foreach (var field in fields.Count > 0 ? fields : [new FieldChange("", FieldOperation.Changed, null, null)])
            {
                Line(text, [
                    Time(change.OccurredAt, zone), Time(change.NotBefore, zone), change.CompanyName, change.ServerName, $"{change.Category}", change.Risky ? "yes" : "no", change.Reasons.Replace('\n', ' '), $"{change.Action}",
                    ConfigCatalog.LabelOf(change.Kind), change.ObjectName, Label(field), field.Before ?? "", field.After ?? "", change.InitiatedBy, change.Result, Time(change.ReviewedAt, zone), change.ReviewedBy, change.ReviewComment,
                ]);
            }
        }

        return text.ToString();
    }

    public static string Html(IReadOnlyList<ChangeRecord> changes, TimeZoneInfo zone, string scope, DateTimeOffset now)
    {
        var html = new StringBuilder();
        html.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; style-src 'unsafe-inline'\"><title>Configuration changes</title><style>")
            .Append("body{font:14px/1.45 'Segoe UI',Arial,sans-serif;color:#222;margin:32px}h1{font-size:22px;margin:0 0 4px}h2{font-size:16px;margin:28px 0 8px}p{margin:0 0 12px}")
            .Append(".c{border-left:5px solid;padding:6px 12px;margin:0 0 10px;break-inside:avoid}.Job{border-color:#2EA44F}.Server{border-color:#E69A17}.Restore{border-color:#2D7DD2}.risky{border-color:#D83B2D}.m{color:#666}.r{color:#D83B2D;font-weight:600}")
            .Append("table{border-collapse:collapse;margin:6px 0}td,th{border:1px solid #ddd;padding:3px 8px;text-align:left;vertical-align:top}th{background:#f5f5f5}</style></head><body>")
            .Append("<h1>Configuration changes</h1><p class=\"m\">").Append(Safe(scope)).Append(" &middot; made ").Append(Time(now, zone)).Append(" &middot; ").Append(changes.Count).Append(" change(s), ")
            .Append(changes.Count(change => change.Risky)).Append(" risky</p>");

        foreach (var day in changes.GroupBy(change => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(change.OccurredAt, zone).DateTime)))
        {
            html.Append("<h2>").Append(day.Key.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("</h2>");
            foreach (var change in day)
            {
                html.Append("<div class=\"c ").Append(change.Risky ? "risky" : $"{change.Category}").Append("\"><b>").Append(Safe(ConfigCatalog.LabelOf(change.Kind))).Append(' ').Append(Safe(change.ObjectName)).Append("</b> ")
                    .Append($"{change.Action}".ToLowerInvariant()).Append("<br><span class=\"m\">").Append(Time(change.OccurredAt, zone)).Append(" &middot; ").Append(Safe(change.ServerName))
                    .Append(change.CompanyName.Length > 0 ? $" &middot; {Safe(change.CompanyName)}" : "").Append(change.InitiatedBy.Length > 0 ? $" &middot; by {Safe(change.InitiatedBy)}" : "")
                    .Append(change.Result.Length > 0 ? $" &middot; {Safe(change.Result)}" : "").Append("</span>");
                foreach (var reason in change.Reasons.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                    html.Append("<br><span class=\"r\">").Append(Safe(reason)).Append("</span>");

                var fields = DriftQueries.FieldsOf(change);
                if (fields.Count > 0)
                {
                    html.Append("<table><tr><th>Setting</th><th>Before</th><th>After</th></tr>");
                    foreach (var field in fields)
                        html.Append("<tr><td>").Append(Safe(Label(field))).Append("</td><td>").Append(Safe(field.Before ?? "-")).Append("</td><td>").Append(Safe(field.After ?? "-")).Append("</td></tr>");
                    html.Append("</table>");
                }

                if (change.ReviewedAt is { } reviewed)
                    html.Append("<br><span class=\"m\">Reviewed ").Append(Time(reviewed, zone)).Append(" by ").Append(Safe(change.ReviewedBy)).Append(change.ReviewComment.Length > 0 ? $": {Safe(change.ReviewComment)}" : "").Append("</span>");
                html.Append("</div>");
            }
        }

        return html.Append("</body></html>").ToString();
    }

    private static string Label(FieldChange field) => field.Operation switch
    {
        FieldOperation.Added => $"{ConfigDiff.Label(field.Path)} (added)",
        FieldOperation.Removed => $"{ConfigDiff.Label(field.Path)} (removed)",
        _ => ConfigDiff.Label(field.Path),
    };

    private static string Time(DateTimeOffset? time, TimeZoneInfo zone) => time is { } value ? TimeZoneInfo.ConvertTime(value, zone).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";

    private static string Safe(string text) => WebUtility.HtmlEncode(text);

    private static void Line(StringBuilder text, IEnumerable<string> cells) => text.AppendJoin(',', cells.Select(Cell)).Append("\r\n");

    /// <summary>A spreadsheet runs a cell that starts with one of these. An apostrophe in front makes it text.</summary>
    private static string Cell(string value)
    {
        if (value.Length > 0 && "=+-@\t\r".Contains(value[0]) && !decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\n', '\r', ';']) >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
