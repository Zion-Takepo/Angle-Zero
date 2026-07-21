using System.IO;
using UnityEditor;
using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.EditorTools
{
    /// <summary>Creates the three WeaponDefinition assets with the exact values from spec §3.3's table.</summary>
    public static class Step3WeaponsBootstrap
    {
        private const string WeaponsDir = "Assets/_Project/Data/Weapons";

        [MenuItem("Angle Zero/Build Step3 Weapon Data")]
        public static void BuildStep3WeaponData()
        {
            if (!Directory.Exists(WeaponsDir))
                Directory.CreateDirectory(WeaponsDir);

            CreateWeapon("AR", bodyDamage: 28f, fireInterval: 0.1f,
                staticCone: 3f, fullMoveCone: 18f, effectiveRange: 12f);

            CreateWeapon("Shotgun", bodyDamage: 55f, fireInterval: 1.2f,
                staticCone: 8f, fullMoveCone: 25f, effectiveRange: 5f);

            CreateWeapon("Sniper", bodyDamage: 60f, fireInterval: 1.5f,
                staticCone: 1f, fullMoveCone: 12f, effectiveRange: 20f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 3 weapon data built.");
        }

        private static void CreateWeapon(string name, float bodyDamage, float fireInterval,
            float staticCone, float fullMoveCone, float effectiveRange)
        {
            string path = $"{WeaponsDir}/{name}.asset";
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (weapon == null)
            {
                weapon = ScriptableObject.CreateInstance<WeaponDefinition>();
                AssetDatabase.CreateAsset(weapon, path);
            }

            weapon.weaponName = name;
            weapon.bodyDamage = bodyDamage;
            weapon.fireInterval = fireInterval;
            weapon.staticConeHalfAngleDegrees = staticCone;
            weapon.fullMoveConeHalfAngleDegrees = fullMoveCone;
            weapon.effectiveRangeStaticMeters = effectiveRange;
            EditorUtility.SetDirty(weapon);
        }
    }
}
