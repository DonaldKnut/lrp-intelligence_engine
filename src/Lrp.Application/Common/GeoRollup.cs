using Lrp.Domain.Entities;

namespace Lrp.Application.Common;

public static class GeoRollup
{
    public static bool TryResolveBucket(
        Guid geographicUnitId,
        string targetLevel,
        IReadOnlyDictionary<Guid, GeographicUnit> lookup,
        out Guid bucketId)
    {
        bucketId = default;
        var currentId = geographicUnitId;
        var guard = 0;
        while (guard++ < 32)
        {
            if (!lookup.TryGetValue(currentId, out var unit))
                return false;

            if (string.Equals(unit.Level, targetLevel, StringComparison.OrdinalIgnoreCase))
            {
                bucketId = unit.Id;
                return true;
            }

            if (unit.ParentId is null)
                return false;
            currentId = unit.ParentId.Value;
        }

        return false;
    }

    public static HashSet<Guid> CollectDescendantIds(
        Guid rootId,
        IReadOnlyDictionary<Guid, GeographicUnit> lookup)
    {
        var result = new HashSet<Guid> { rootId };
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            var parentId = queue.Dequeue();
            foreach (var child in lookup.Values.Where(u => u.ParentId == parentId))
            {
                if (result.Add(child.Id))
                    queue.Enqueue(child.Id);
            }
        }

        return result;
    }
}