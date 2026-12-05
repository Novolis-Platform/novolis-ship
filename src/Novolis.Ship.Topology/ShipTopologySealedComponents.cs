namespace Novolis.Ship.Topology;

internal static class ShipTopologySealedComponents
{
    public static List<IReadOnlyList<Guid>> Build(
        IReadOnlyList<Guid> spaceIds,
        ShipTopologyOpeningAnalysis.OpeningState openingState)
    {
        var sealedIds = spaceIds.Where(id => !openingState.Venting.Contains(id)).ToHashSet();
        var visited = new HashSet<Guid>();
        var components = new List<IReadOnlyList<Guid>>();
        foreach (var start in sealedIds)
        {
            if (!visited.Add(start))
                continue;
            components.Add(ExploreComponent(start, sealedIds, openingState.SealedAdj, visited));
        }

        return components;
    }

    private static List<Guid> ExploreComponent(
        Guid start,
        HashSet<Guid> sealedIds,
        Dictionary<Guid, HashSet<Guid>> sealedAdj,
        HashSet<Guid> visited)
    {
        var comp = new List<Guid>();
        var q = new Queue<Guid>();
        q.Enqueue(start);
        while (q.Count > 0)
        {
            var n = q.Dequeue();
            comp.Add(n);
            foreach (var next in sealedAdj[n])
            {
                if (!sealedIds.Contains(next) || !visited.Add(next))
                    continue;
                q.Enqueue(next);
            }
        }

        return comp;
    }
}