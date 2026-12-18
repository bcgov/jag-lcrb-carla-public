using Microsoft.Xrm.Sdk;
using Portal.Platform.Data;

namespace Portal.Integrations.Dataverse.Repositories;

// Changes Dataverse values into the neutral Platform values and back.
internal static class RecordMapping
{
    public static Record ToRecord(Entity entity) =>
        new(
            entity.LogicalName,
            entity.Id,
            entity.Attributes.ToDictionary(pair => pair.Key, pair => FromDataverse(pair.Value))
        );

    public static Entity ToEntity(Record record)
    {
        var entity = new Entity(record.Table, record.Id);
        foreach (var (column, value) in record.Values)
        {
            entity[column] = ToDataverse(value);
        }

        return entity;
    }

    private static object? FromDataverse(object? value) =>
        value switch
        {
            AliasedValue aliased => FromDataverse(aliased.Value),
            EntityReference reference => new RecordLink(reference.LogicalName, reference.Id),
            OptionSetValue option => new OptionValue(option.Value),
            OptionSetValueCollection options => options
                .Select(option => new OptionValue(option.Value))
                .ToList(),
            Money money => new MoneyValue(money.Value),
            null or string or bool or int or long or decimal or double or DateTime or Guid => value,
            _ => throw new NotSupportedException($"Dataverse value type {value.GetType().Name}"),
        };

    private static object? ToDataverse(object? value) =>
        value switch
        {
            RecordLink link => new EntityReference(link.Table, link.Id),
            OptionValue option => new OptionSetValue(option.Value),
            IEnumerable<OptionValue> options => new OptionSetValueCollection(
                options.Select(option => new OptionSetValue(option.Value)).ToList()
            ),
            MoneyValue money => new Money(money.Amount),
            null or string or bool or int or long or decimal or double or DateTime or Guid => value,
            _ => throw new NotSupportedException($"Record value type {value.GetType().Name}"),
        };
}
