using UnityEngine;

namespace AngleZero.Combat
{
    /// <summary>Per-weapon stats from spec §3.3's table. Values are the spec's fixed initial values.</summary>
    [CreateAssetMenu(fileName = "WeaponDefinition", menuName = "Angle Zero/Weapon Definition")]
    public class WeaponDefinition : ScriptableObject
    {
        public string weaponName;
        public float bodyDamage;
        public float fireInterval;
        public float staticConeHalfAngleDegrees;
        public float fullMoveConeHalfAngleDegrees;
        public float effectiveRangeStaticMeters;

        /// <summary>0 (the default for any WeaponDefinition that doesn't set this, e.g. test
        /// mocks predating the reload system) disables reloading entirely -- unlimited ammo,
        /// matching pre-reload behavior. The three real weapon assets set this to their spec'd
        /// magazine size.</summary>
        public int magazineSize;
        public float reloadSeconds;
    }
}
