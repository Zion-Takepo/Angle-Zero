using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AngleZero.Team
{
    /// <summary>
    /// Phase 3 §20.17: the single, explicitly-registered source of truth for who's on which team,
    /// who's alive, and whether a team has been wiped out. Deliberately not a static/DontDestroy
    /// singleton -- it's a plain scene object with plain instance fields, wired to each
    /// <see cref="TeamMember"/> via a serialized reference (the same pattern as every other
    /// cross-object reference in this project, e.g. FogOfWarRenderer.viewer). That means a Scene
    /// reload (Step 3-9) discards all roster state for free just by destroying the old GameObject
    /// -- there's no persistent state to explicitly reset.
    ///
    /// Registration/lookup is a plain in-memory bookkeeping operation performed once per Actor at
    /// Start()/OnDestroy(), never a per-frame Scene scan.
    /// </summary>
    public class TeamRoster : MonoBehaviour
    {
        private readonly HashSet<TeamMember> members = new HashSet<TeamMember>();
        private readonly Dictionary<string, TeamMember> membersByActorId = new Dictionary<string, TeamMember>();
        private readonly HashSet<TeamMember> deadMembers = new HashSet<TeamMember>();
        private readonly Dictionary<TeamMember, Action> deathHandlers = new Dictionary<TeamMember, Action>();
        private readonly HashSet<TeamId> eliminatedTeamsFired = new HashSet<TeamId>();

        /// <summary>Fired exactly once per team the first time its alive count reaches zero
        /// (spec §20.17's "全滅判定" + "重複死亡カウント防止" extended to the team level). Step 3-1
        /// deliberately stops here -- nothing in this class decides a round winner or reloads the
        /// scene; that's Step 3-6/3-9's job.</summary>
        public event Action<TeamId> TeamEliminated;

        public TeamRegistrationResult Register(TeamMember member)
        {
            if (member == null || member.TeamId == TeamId.Neutral)
                return TeamRegistrationResult.Rejected;

            if (members.Contains(member))
                return TeamRegistrationResult.AlreadyRegistered;

            if (string.IsNullOrEmpty(member.ActorId))
            {
                Debug.LogError($"TeamRoster: refusing to register {member.name} with an empty ActorId.");
                return TeamRegistrationResult.Rejected;
            }

            if (membersByActorId.ContainsKey(member.ActorId))
            {
                Debug.LogError($"TeamRoster: ActorId '{member.ActorId}' is already registered; refusing to overwrite it.");
                return TeamRegistrationResult.DuplicateActorId;
            }

            members.Add(member);
            membersByActorId.Add(member.ActorId, member);

            if (member.Health != null)
            {
                if (member.Health.IsDead)
                {
                    // Registered already-dead (e.g. a mid-round join in some future flow): reflect
                    // that immediately rather than waiting on a Died event that already fired.
                    HandleMemberDied(member);
                }
                else
                {
                    Action handler = () => HandleMemberDied(member);
                    deathHandlers[member] = handler;
                    member.Health.Died += handler;
                }
            }

            return TeamRegistrationResult.Registered;
        }

        public bool Unregister(TeamMember member)
        {
            if (member == null || !members.Contains(member))
                return false;

            if (deathHandlers.TryGetValue(member, out Action handler))
            {
                if (member.Health != null)
                    member.Health.Died -= handler;
                deathHandlers.Remove(member);
            }

            members.Remove(member);
            deadMembers.Remove(member);
            if (!string.IsNullOrEmpty(member.ActorId))
                membersByActorId.Remove(member.ActorId);
            return true;
        }

        public IReadOnlyCollection<TeamMember> Survivors =>
            members.Where(m => !deadMembers.Contains(m)).ToArray();

        public IReadOnlyCollection<TeamMember> Casualties => deadMembers.ToArray();

        public int TotalCount(TeamId team) => members.Count(m => m.TeamId == team);

        public int AliveCount(TeamId team) => members.Count(m => m.TeamId == team && !deadMembers.Contains(m));

        public int DeadCount(TeamId team) => members.Count(m => m.TeamId == team && deadMembers.Contains(m));

        /// <summary>A team with zero registered members is not considered eliminated -- there's
        /// nothing to eliminate yet (relevant before Step 3-2 fills out the full roster).</summary>
        public bool IsTeamEliminated(TeamId team) => TotalCount(team) > 0 && AliveCount(team) == 0;

        private void HandleMemberDied(TeamMember member)
        {
            if (!members.Contains(member))
                return;

            // Guards against the same death being recorded twice, whether from a duplicate Died
            // invocation or (as in this class's own tests) a direct duplicate call.
            if (!deadMembers.Add(member))
                return;

            if (IsTeamEliminated(member.TeamId) && eliminatedTeamsFired.Add(member.TeamId))
                TeamEliminated?.Invoke(member.TeamId);
        }
    }
}
