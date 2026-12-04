using System;
using MedievalWarfare.Core.Hashing;
using MedievalWarfare.Sim.Ecs;
using MedievalWarfare.Sim.Threading;

namespace MedievalWarfare.Sim.Snapshots;

/// <summary>
/// Per-tick and full-state hashes. Both are xxHash64 through <see cref="StateHasher"/>, whose
/// length-prefix contract keeps adjacent spans from aliasing; the full hash's large arrays go in as the xxHash3
/// of their fixed chunks.
/// </summary>
/// <remarks>
/// <b>Tick hash</b>: version tag, tick, entity registry, every hot store (in registration order: store index, then
/// its entity and component spans), player states, RNG streams. <b>Full hash</b>: the tick hash's inputs plus every
/// cold store and the map's dynamic layers (obstacle version, blockers, occupancy), the decals, the group counter, the paths, the path-request queue
/// and the extension state of in-sim controllers such as the AI.
/// </remarks>
public static class StateHashing
{
    /// <summary>Changes whenever the hashed layout changes; part of every hash.</summary>
    public const int LayoutVersion = 22; // 20: the land units' steps; 21: the tavern exchange under way

    /// <summary>Computes the per-tick hash of <paramref name="world"/>.</summary>
    public static ulong ComputeTickHash(World world, StateHasher hasher)
    {
        ArgumentNullException.ThrowIfNull(hasher);
        hasher.Reset();
        AppendHot(world, hasher, tag: 1);
        return hasher.GetHashAndReset();
    }

    /// <summary>Computes the full-state hash of <paramref name="world"/>.</summary>
    /// <remarks>
    /// The map's layers and the visibility bitsets go in through <paramref name="bulk"/>: hashed in fixed chunks, on
    /// <paramref name="pool"/>'s workers when given. The value does not depend on either.
    /// </remarks>
    public static ulong ComputeFullHash(World world, StateHasher hasher, BulkHash? bulk = null, DeterministicWorkerPool? pool = null)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(hasher);
        bulk ??= new BulkHash();
        bulk.Clear();
        world.Map.CollectBulk(bulk);
        world.Visibility.CollectBulk(bulk);
        bulk.Run(pool);
        hasher.Reset();
        AppendHot(world, hasher, tag: 2);
        int index = 0;
        foreach (IComponentStore store in world.Components.All)
        {
            if (store.Tier == ComponentTier.Cold)
            {
                hasher.Add(index);
                store.AppendTo(hasher);
            }

            index++;
        }

        world.Map.AppendTo(hasher, bulk);
        world.Decals.AppendTo(hasher);
        hasher.Add(world.NextGroupId);
        world.Paths.AppendTo(hasher);
        world.PathQueue.AppendTo(hasher);
        world.Visibility.AppendTo(hasher, bulk);
        world.Extensions.AppendTo(hasher); // nothing without extensions
        return hasher.GetHashAndReset();
    }

    private static void AppendHot(World world, StateHasher hasher, int tag)
    {
        ArgumentNullException.ThrowIfNull(world);
        hasher.Add(LayoutVersion).Add(tag).Add(world.Tick.Value);
        world.Entities.AppendTo(hasher);
        int index = 0;
        foreach (IComponentStore store in world.Components.All)
        {
            if (store.Tier == ComponentTier.Hot)
            {
                hasher.Add(index);
                store.AppendTo(hasher);
            }

            index++;
        }

        hasher.AddSpan<PlayerState>(world.Players);
        world.AppendKingdomsTo(hasher);
        world.Rng.AppendTo(hasher);
    }
}
