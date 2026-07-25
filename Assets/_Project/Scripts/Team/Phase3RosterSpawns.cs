using System.Collections.Generic;
using UnityEngine;

namespace AngleZero.Team
{
    /// <summary>Phase 3 §20.19/§20.20: the minimal role tag every Bot carries so tests (and,
    /// later, richer AI) can tell follower/site/roamer apart without re-deriving it from
    /// position. Deliberately not used to branch Tick() logic itself -- BotAI decides
    /// follow-vs-patrol from whether <c>followTarget</c>/<c>patrolEnabled</c> are wired, not from
    /// this enum -- so it stays pure metadata, matching the spec's "不要な複雑な戦術状態は追加しない".</summary>
    public enum BotRole
    {
        AttackerFollower,
        DefenderSiteA,
        DefenderSiteB,
        DefenderRoamer,
    }

    public sealed class ActorSpawnDefinition
    {
        public string ActorId { get; }
        public TeamId TeamId { get; }
        public Vector3 Position { get; }
        public float FacingDegrees { get; }
        public BotRole Role { get; }

        public ActorSpawnDefinition(string actorId, TeamId teamId, Vector3 position, float facingDegrees, BotRole role)
        {
            ActorId = actorId;
            TeamId = teamId;
            Position = position;
            FacingDegrees = facingDegrees;
            Role = role;
        }
    }

    /// <summary>
    /// Phase 3 Step 3-2's single source of truth for the four brand-new Actors this step adds
    /// (attacker_bot_01/02, defender_bot_02/03). attacker_player and defender_bot_01 keep using
    /// MapLayoutCatalog.LaunchMap's existing spawn_player/spawn_bot (Step 12-8) unchanged -- Step
    /// 3-2 does not move either of those two, so their coordinates are never duplicated here.
    ///
    /// Coordinates were independently authored for this step (game_spec.md/MapLayoutCatalog only
    /// define the Phase 1/2 1v1 pair), following the spec's placement intent:
    /// - attacker_bot_01/02 sit in the same west outdoor entrance lane as spawn_player (-20, 8),
    ///   spaced 2m north/south of it (region_outdoor_west spans x -22..-18, y -22..22, so both
    ///   remain inside the lane with >1.8m clearance from the perimeter wall at x=-21.85).
    /// - defender_bot_02 mirrors defender_bot_01's site-room placement into the east site room
    ///   (region_site_east, x 4..12 / y -4..4), keeping it clear of BombSite_B's 3x3 footprint at
    ///   (8,0) (x 6.5..9.5, y -1.5..1.5) the same way defender_bot_01 already clears BombSite_A.
    /// - defender_bot_03 sits in the south connector (region_south_connector, x -8..8, y
    ///   -10..-6), off the x=0 centerline and behind the "fixed_interior_south_east_inner"
    ///   divider wall. A first real batch test run showed x=0 (the map's own symmetry axis) is
    ///   also the single most reused "convenient" coordinate across a dozen pre-Phase-3 PlayMode
    ///   tests (Player/Bot repositioned to (0,0)/(0,8) for isolated combat-wiring checks, e.g.
    ///   FullMatchIntegrationTests, Fix18DroneWorldSeparationTests) -- an original (0,-4) roamer
    ///   placement had a clear, unobstructed line of sight to (0,0) and started winning real
    ///   fights those tests never anticipated. Moving off-axis, with a fixed wall between it and
    ///   that whole coordinate cluster, avoids the collision while still satisfying spec
    ///   §20.20's "中央または連絡経路" (a connector corridor, not required to sit exactly on the
    ///   symmetry axis).
    /// All four are >=8m from every attacker/defender Actor of the opposite side at round start
    /// (verified by Step 3-2's own PlayMode spawn test), so no side gets an immediate sightline.
    /// </summary>
    public static class Phase3RosterCatalog
    {
        public static IReadOnlyList<ActorSpawnDefinition> NewActorSpawns { get; } = new[]
        {
            new ActorSpawnDefinition("attacker_bot_01", TeamId.Attackers,
                new Vector3(-20f, 6f, 0f), 0f, BotRole.AttackerFollower),
            new ActorSpawnDefinition("attacker_bot_02", TeamId.Attackers,
                new Vector3(-20f, 10f, 0f), 0f, BotRole.AttackerFollower),
            new ActorSpawnDefinition("defender_bot_02", TeamId.Defenders,
                new Vector3(8f, -3f, 0f), 135f, BotRole.DefenderSiteB),
            new ActorSpawnDefinition("defender_bot_03", TeamId.Defenders,
                new Vector3(5f, -8f, 0f), 180f, BotRole.DefenderRoamer),
        };
    }
}
