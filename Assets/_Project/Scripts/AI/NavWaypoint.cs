using UnityEngine;

namespace AngleZero.AI
{
    /// <summary>
    /// Gameplay AI Pass 1: a plain marker for one hand-placed node in the fixed launch map's
    /// Navigation Graph (see <see cref="NavigationGraph"/>). Carries no data of its own -- a
    /// waypoint's only meaningful property is its Transform's world position, and edges between
    /// waypoints are computed dynamically (line-of-sight against the Wall/WallBlocking layers) at
    /// pathfinding time rather than hand-authored, so a destructible wall opening up is reflected
    /// immediately without needing separate "Link" objects to update.
    /// </summary>
    public class NavWaypoint : MonoBehaviour
    {
    }
}
