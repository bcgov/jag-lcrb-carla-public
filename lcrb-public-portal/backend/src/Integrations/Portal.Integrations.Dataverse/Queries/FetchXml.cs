using System.Globalization;
using System.Xml.Linq;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse.Queries;

// Turns a query into one FetchXML request, joins included; XElement escapes all values.
internal static class FetchXml
{
    public static string From(RecordQuery query)
    {
        var entity = new XElement(
            "entity",
            new XAttribute("name", query.Table),
            Attributes(query.Columns),
            query.Sorts.Select(sort => new XElement(
                "order",
                new XAttribute("attribute", sort.Column),
                new XAttribute("descending", sort.Descending ? "true" : "false")
            )),
            query.Conditions.Count == 0
                ? null
                : new XElement(
                    "filter",
                    new XAttribute("type", "and"),
                    query.Conditions.Select(ConditionOf)
                ),
            query.Joins.Select(join => new XElement(
                "link-entity",
                new XAttribute("name", join.Table),
                new XAttribute("from", join.From),
                new XAttribute("to", join.To),
                new XAttribute("alias", join.Alias),
                new XAttribute("link-type", join.Outer ? "outer" : "inner"),
                Attributes(join.Columns)
            ))
        );
        return new XElement(
            "fetch",
            query.Top is int top ? new XAttribute("top", top) : null,
            entity
        ).ToString(SaveOptions.DisableFormatting);
    }

    private static IEnumerable<XElement> Attributes(IEnumerable<string> columns) =>
        columns.Select(column => new XElement("attribute", new XAttribute("name", column)));

    private static XElement ConditionOf(QueryCondition condition)
    {
        var element = new XElement("condition", new XAttribute("attribute", condition.Column));
        switch (condition.Operator)
        {
            case Condition.Equal:
                element.Add(
                    new XAttribute("operator", "eq"),
                    new XAttribute("value", Text(condition.Values[0]))
                );
                break;
            case Condition.In:
            case Condition.Between:
                element.Add(
                    new XAttribute(
                        "operator",
                        condition.Operator == Condition.In ? "in" : "between"
                    ),
                    condition.Values.Select(value => new XElement("value", Text(value)))
                );
                break;
            case Condition.Null:
                element.Add(new XAttribute("operator", "null"));
                break;
            case Condition.NotNull:
                element.Add(new XAttribute("operator", "not-null"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(condition));
        }

        return element;
    }

    private static string Text(object? value) =>
        value switch
        {
            null => throw new ArgumentException("Use Condition.Null for a null value"),
            bool flag => flag ? "1" : "0",
            Guid id => id.ToString("D"),
            DateTime time => Utc(time)
                .ToString("yyyy-MM-ddTHH:mm:ss'Z'", CultureInfo.InvariantCulture),
            RecordLink link => link.Id.ToString("D"),
            OptionValue option => option.Value.ToString(CultureInfo.InvariantCulture),
            MoneyValue money => money.Amount.ToString(CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? "",
        };

    // Dataverse date and time columns hold whole seconds; every value goes as UTC.
    private static DateTime Utc(DateTime time) =>
        time.Kind switch
        {
            DateTimeKind.Utc => time,
            DateTimeKind.Local => time.ToUniversalTime(),
            _ => throw new ArgumentException(
                "Give a UTC or local DateTime, not an unspecified one"
            ),
        };
}
