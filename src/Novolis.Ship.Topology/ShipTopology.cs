using System.Numerics;
using Novolis.Cad.Primitives;
using Novolis.Ship.Primitives;

namespace Novolis.Ship.Topology;

/// <summary>Builds airtight topology from a Cad ship document.</summary>
public static class ShipTopology
{
    /// <summary>
    /// Graph: spaces are nodes. Closed airtight openings between two spaces (via host wall sides)
    /// are sealed edges. Open or non-airtight openings, or openings without a host wall, vent
    /// touching spaces to exterior. A closed airtight hatch on a wall touched by only one space
    /// is an exterior hatch that seals that space against vacuum (does not vent). An open or
    /// non-airtight exterior hatch vents the single touching space.
    /// </summary>
    public static ShipTopologyResult Analyze(CadDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var spaces = ShipCad.Spaces(document).ToList();
        var spaceIds = spaces.Select(s => s.Id).ToList();
        var byId = document.Entities.ToDictionary(e => e.Id);
        var wallSpaces = BuildWallSpaceTouchMap(document, spaces);
        var openingState = ShipTopologyOpeningAnalysis.AnalyzeOpenings(
            document, spaces, byId, wallSpaces, spaceIds);
        var components = ShipTopologySealedComponents.Build(spaceIds, openingState);

        return new ShipTopologyResult
        {
            SpaceIds = spaceIds,
            VentingToExterior = openingState.Venting,
            SealedComponents = components,
            OrphanOpeningIds = openingState.OrphanOpeningIds,
        };
    }

    /// <summary>Refresh <see cref="CadSpaceFlags.Enclosed"/> from topology (hollow left as-is).</summary>
    public static void ApplySpaceFlags(CadDocument document, ShipTopologyResult? result = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        result ??= Analyze(document);
        foreach (var space in ShipCad.Spaces(document))
        {
            space.Flags ??= new CadSpaceFlags();
            space.Flags.Enclosed = result.IsSpaceSealed(space.Id);
        }
    }

    private static Dictionary<Guid, HashSet<Guid>> BuildWallSpaceTouchMap(
        CadDocument document,
        List<CadEntity> spaces)
    {
        var map = new Dictionary<Guid, HashSet<Guid>>();
        foreach (var wall in ShipCad.Walls(document))
        {
            var set = new HashSet<Guid>();
            foreach (var space in spaces)
            {
                if (space.Deck != wall.Deck)
                    continue;
                if (WallTouchesSpace(wall, space))
                    set.Add(space.Id);
            }

            map[wall.Id] = set;
        }

        return map;
    }

    private static bool WallTouchesSpace(CadEntity wall, CadEntity space)
    {
        if (space.Points is not { Count: >= 3 } pts)
            return false;
        BoundsOf(pts, out var sMin, out var sMax);
        const float eps = 0.35f;
        sMin = new Vector3(sMin.X - eps, sMin.Y, sMin.Z - eps);
        sMax = new Vector3(sMax.X + eps, sMax.Y, sMax.Z + eps);

        if (wall.A is { Length: >= 3 } && wall.B is { Length: >= 3 })
        {
            var a = CadVec.To(wall.A);
            var b = CadVec.To(wall.B);
            return PointInAabbXZ(a, sMin, sMax) || PointInAabbXZ(b, sMin, sMax)
                   || SegmentHitsAabbXZ(a, b, sMin, sMax);
        }

        if (wall.Points is { Count: >= 2 } wpts)
        {
            foreach (var wp in wpts)
            {
                if (PointInAabbXZ(CadVec.To(wp), sMin, sMax))
                    return true;
            }
        }

        return false;
    }

    private static void BoundsOf(List<float[]> pts, out Vector3 min, out Vector3 max)
    {
        min = new Vector3(float.MaxValue);
        max = new Vector3(float.MinValue);
        foreach (var p in pts)
        {
            var v = CadVec.To(p);
            min = Vector3.Min(min, v);
            max = Vector3.Max(max, v);
        }
    }

    private static bool PointInAabbXZ(Vector3 p, Vector3 min, Vector3 max) =>
        p.X >= min.X && p.X <= max.X && p.Z >= min.Z && p.Z <= max.Z;

    private static bool SegmentHitsAabbXZ(Vector3 a, Vector3 b, Vector3 min, Vector3 max)
    {
        for (var i = 0; i <= 8; i++)
        {
            var p = Vector3.Lerp(a, b, i / 8f);
            if (PointInAabbXZ(p, min, max))
                return true;
        }

        return false;
    }
}
