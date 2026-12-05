using Novolis.Cad.Primitives;
using Novolis.Ship.Primitives;

namespace Novolis.Ship.Topology;

internal static class ShipTopologyOpeningAnalysis
{
    internal sealed class OpeningState
    {
        public Dictionary<Guid, HashSet<Guid>> SealedAdj { get; } = [];
        public HashSet<Guid> Venting { get; } = [];
        public List<Guid> OrphanOpeningIds { get; } = [];
    }

    public static OpeningState AnalyzeOpenings(
        CadDocument document,
        List<CadEntity> spaces,
        IReadOnlyDictionary<Guid, CadEntity> byId,
        Dictionary<Guid, HashSet<Guid>> wallSpaces,
        IReadOnlyList<Guid> spaceIds)
    {
        var state = new OpeningState();
        foreach (var id in spaceIds)
            state.SealedAdj[id] = [];

        foreach (var opening in ShipCad.Openings(document))
            ProcessOpening(opening, spaces, byId, wallSpaces, state);

        return state;
    }

    private static void ProcessOpening(
        CadEntity opening,
        List<CadEntity> spaces,
        IReadOnlyDictionary<Guid, CadEntity> byId,
        Dictionary<Guid, HashSet<Guid>> wallSpaces,
        OpeningState state)
    {
        if (opening.HostWallId is not { } wallId || !byId.ContainsKey(wallId))
        {
            state.OrphanOpeningIds.Add(opening.Id);
            VentSpacesOnDeck(spaces, opening.Deck, state.Venting);
            return;
        }

        wallSpaces.TryGetValue(wallId, out var touching);
        touching ??= [];

        var airtightClosed = ShipCad.IsAirtightWhenClosed(opening)
                             && ShipCad.GetLeafState(opening) == ShipLeafState.Closed;

        if (!airtightClosed)
        {
            VentTouchingOrDeck(spaces, opening, touching, state.Venting);
            return;
        }

        AddSealedPairs(touching, state.SealedAdj);
    }

    private static void VentSpacesOnDeck(List<CadEntity> spaces, int deck, HashSet<Guid> venting)
    {
        foreach (var s in spaces.Where(s => s.Deck == deck))
            venting.Add(s.Id);
    }

    private static void VentTouchingOrDeck(
        List<CadEntity> spaces,
        CadEntity opening,
        HashSet<Guid> touching,
        HashSet<Guid> venting)
    {
        foreach (var sid in touching)
            venting.Add(sid);
        if (touching.Count == 0)
            VentSpacesOnDeck(spaces, opening.Deck, venting);
    }

    private static void AddSealedPairs(
        HashSet<Guid> touching,
        Dictionary<Guid, HashSet<Guid>> sealedAdj)
    {
        var list = touching.ToList();
        for (var i = 0; i < list.Count; i++)
        {
            for (var j = i + 1; j < list.Count; j++)
            {
                sealedAdj[list[i]].Add(list[j]);
                sealedAdj[list[j]].Add(list[i]);
            }
        }
    }
}