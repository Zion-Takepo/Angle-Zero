using System;
using UnityEditor;
using UnityEngine;
using AngleZero.Recon;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12-11 gives Drone the same wall-blocking layers as Player/Bot: Wall + WallBlocking,
    /// so fixed walls, the map perimeter, and a destructible wall's movement-blocking collider
    /// (disabled only once large-holed) all stop the Drone's own movement.
    /// </summary>
    public static class Step12_11DroneWallCollisionBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Drone.prefab";

        public static void Rebuild()
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Drone drone = prefabRoot.GetComponent<Drone>();
                if (drone == null)
                    throw new InvalidOperationException("Drone.prefab must keep its Drone component.");

                SerializedObject serializedDrone = new SerializedObject(drone);
                serializedDrone.FindProperty("blockingMask").intValue =
                    (1 << LayerMask.NameToLayer("Wall")) |
                    (1 << LayerMask.NameToLayer("WallBlocking"));
                serializedDrone.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }
    }

    public static class Step12_11DroneWallCollisionBootstrap
    {
        [MenuItem("Angle Zero/Build Step 12-11 Drone Wall Collision")]
        public static void Apply()
        {
            Step12_11DroneWallCollisionBuilder.Rebuild();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-11 Drone wall collision footprint applied.");
        }
    }
}
