using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AngleZero.AI
{
    /// <summary>
    /// Gameplay AI Pass 1: a small, hand-placed Navigation Graph for the one fixed launch map --
    /// deliberately not a general-purpose pathfinding system (no NavMesh, no runtime graph
    /// generation). Waypoints are plain child Transforms tagged with <see cref="NavWaypoint"/>
    /// under this component's own GameObject; edges are never hand-authored as separate "Link"
    /// objects -- instead, every pair of waypoints is tested for line-of-sight (the same
    /// Physics2D.Linecast-against-Wall/WallBlocking primitive gunfire/vision already use) fresh on
    /// every path request. That means a destructible wall opening (spec's "破壊壁が開通した場合の
    ///経路再評価") is picked up automatically the very next time a path is requested -- there is no
    /// separate graph state to invalidate or rebuild.
    ///
    /// The waypoint count for this map (~20) makes an O(n^2) Dijkstra over freshly-computed edges
    /// trivially cheap to run once per path request (a Bot only requests a new path when its
    /// destination changes or it's stuck -- never every frame), so no caching layer is needed.
    /// </summary>
    public class NavigationGraph : MonoBehaviour
    {
        [SerializeField] private LayerMask obstructionMask;

        // Fix (壁角でのBot詰まり): matches PlayerController/BotAI's own shared collisionRadius
        // default (Step 12-10's own doc: "matches PlayerController's own collisionRadius"). A
        // zero-width Physics2D.Linecast between two waypoint centers can report "clear" for a
        // route that actually grazes a wall corner -- the ray itself has no width, but the Bot
        // walking that same line does. Checking with a Bot-sized CircleCast instead means a route
        // only counts as usable if a Bot's own collision circle can actually travel it without
        // clipping anything, so a too-tight corner is rejected in favor of a wider alternate route
        // when one exists in the graph.
        [SerializeField] private float actorRadius = 0.15f;

        private Transform[] waypoints;

        private Transform[] Waypoints => waypoints ??=
            GetComponentsInChildren<NavWaypoint>(true).Select(w => w.transform).ToArray();

        public bool HasWaypoints => Waypoints.Length > 0;

        /// <summary>Whether a Bot-sized circle can travel the straight line from <paramref
        /// name="a"/> to <paramref name="b"/> without clipping anything on <see
        /// cref="obstructionMask"/> -- exposed publicly so BotAI's own movement can use the exact
        /// same clearance test to decide when it's safe to turn toward a later waypoint, not just
        /// this graph's own path-planning.</summary>
        public bool HasClearPath(Vector2 a, Vector2 b)
        {
            Vector2 offset = b - a;
            float distance = offset.magnitude;
            if (distance < 0.0001f)
                return true;
            return !Physics2D.CircleCast(a, actorRadius, offset / distance, distance, obstructionMask);
        }

        private bool HasLineOfSight(Vector2 a, Vector2 b) => HasClearPath(a, b);

        /// <summary>The closest waypoint this position has an unobstructed line to, falling back
        /// to the nearest waypoint overall if every one of them is currently behind a wall (a
        /// degraded-but-safe starting point rather than refusing to path at all).</summary>
        private int NearestUsableWaypoint(Vector2 position)
        {
            int bestVisible = -1;
            float bestVisibleDistanceSquared = float.MaxValue;
            int nearestAny = -1;
            float nearestAnyDistanceSquared = float.MaxValue;

            for (int i = 0; i < Waypoints.Length; i++)
            {
                Vector2 wp = Waypoints[i].position;
                float distanceSquared = (wp - position).sqrMagnitude;
                if (distanceSquared < nearestAnyDistanceSquared)
                {
                    nearestAnyDistanceSquared = distanceSquared;
                    nearestAny = i;
                }
                if (distanceSquared < bestVisibleDistanceSquared && HasLineOfSight(position, wp))
                {
                    bestVisibleDistanceSquared = distanceSquared;
                    bestVisible = i;
                }
            }

            return bestVisible >= 0 ? bestVisible : nearestAny;
        }

        /// <summary>
        /// Full route from <paramref name="from"/> to <paramref name="to"/>: the nearest reachable
        /// waypoint, every intermediate waypoint Dijkstra's shortest (line-of-sight-only) route
        /// through, then <paramref name="to"/> itself as the final step. Empty only if this graph
        /// has no waypoints at all (callers fall back to a direct line in that case).
        /// </summary>
        public List<Vector2> GetPath(Vector2 from, Vector2 to)
        {
            var path = new List<Vector2>();
            if (!HasWaypoints)
                return path;

            // Already a clear straight shot: no need to detour via any waypoint at all.
            if (HasLineOfSight(from, to))
            {
                path.Add(to);
                return path;
            }

            int start = NearestUsableWaypoint(from);
            int end = NearestUsableWaypoint(to);

            int n = Waypoints.Length;
            var dist = new float[n];
            var prev = new int[n];
            var visited = new bool[n];
            for (int i = 0; i < n; i++)
            {
                dist[i] = float.MaxValue;
                prev[i] = -1;
            }
            dist[start] = 0f;

            for (int iteration = 0; iteration < n; iteration++)
            {
                int current = -1;
                float currentBest = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (!visited[i] && dist[i] < currentBest)
                    {
                        currentBest = dist[i];
                        current = i;
                    }
                }
                if (current < 0)
                    break;
                visited[current] = true;
                if (current == end)
                    break;

                Vector2 currentPos = Waypoints[current].position;
                for (int neighbor = 0; neighbor < n; neighbor++)
                {
                    if (visited[neighbor] || neighbor == current)
                        continue;
                    Vector2 neighborPos = Waypoints[neighbor].position;
                    if (!HasLineOfSight(currentPos, neighborPos))
                        continue;

                    float candidate = dist[current] + Vector2.Distance(currentPos, neighborPos);
                    if (candidate < dist[neighbor])
                    {
                        dist[neighbor] = candidate;
                        prev[neighbor] = current;
                    }
                }
            }

            if (dist[end] >= float.MaxValue)
            {
                // No waypoint route found (e.g. genuinely disconnected graph); fall back to a
                // direct line rather than refusing to move -- MoveWithCollision's own wall check
                // still prevents actually clipping through anything solid.
                path.Add(to);
                return path;
            }

            var reverse = new List<int>();
            for (int at = end; at != -1; at = prev[at])
                reverse.Add(at);
            reverse.Reverse();

            foreach (int index in reverse)
                path.Add(Waypoints[index].position);

            // Skip a leading waypoint that HasLineOfSight already put behind us (avoids doubling
            // back onto the very first node once the Bot has already moved past it).
            while (path.Count > 1 && HasLineOfSight(from, path[1]))
                path.RemoveAt(0);

            path.Add(to);
            return path;
        }
    }
}
