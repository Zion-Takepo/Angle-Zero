using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Map;
using AngleZero.Objective;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Step 12-7 moves the two existing objective objects to their formal LaunchMap placements.
    /// The objects themselves are retained so all serialized objective/HUD/match references remain
    /// stable. No Step 12-8 spawn or camera work is performed here.
    /// </summary>
    public static class Step12_7BombSiteBuilder
    {
        private const string SiteAName = "BombSite_A";
        private const string SiteBName = "BombSite_B";
        private const float InteractRadius = 1.5f;
        private const float Tolerance = 0.001f;

        public static void Rebuild(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException(
                    "Step 12-7 requires a valid loaded scene.", nameof(scene));

            MapLayoutDefinition layout = MapLayoutCatalog.LaunchMap;
            BombSiteDefinition[] definitions = layout.BombSites
                .OrderBy(item => item.Position.x)
                .ToArray();
            if (definitions.Length != 2 ||
                definitions[0].Position.x >= layout.Center.x ||
                definitions[1].Position.x <= layout.Center.x)
            {
                throw new InvalidOperationException(
                    "LaunchMap must define exactly one west and one east BombSite.");
            }

            BombSite[] sceneSites = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<BombSite>(true))
                .ToArray();
            if (sceneSites.Length != 2)
                throw new InvalidOperationException(
                    $"Step 12-7 requires exactly two existing BombSites, not {sceneSites.Length}.");

            BombSite siteA = RequireRootSite(scene, SiteAName);
            BombSite siteB = RequireRootSite(scene, SiteBName);
            if (!sceneSites.Contains(siteA) || !sceneSites.Contains(siteB) || siteA == siteB)
                throw new InvalidOperationException("BombSite_A/B do not uniquely own the sites.");

            Configure(siteA, definitions[0], layout);
            Configure(siteB, definitions[1], layout);
            RewirePlanters(scene, siteA, siteB);
        }

        private static BombSite RequireRootSite(Scene scene, string name)
        {
            GameObject[] matches = scene.GetRootGameObjects()
                .Where(root => root.name == name)
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException(
                    $"Expected exactly one root {name}, found {matches.Length}.");

            BombSite site = matches[0].GetComponent<BombSite>();
            if (site == null || matches[0].GetComponents<BombSite>().Length != 1)
                throw new InvalidOperationException($"{name} must own exactly one BombSite.");
            if (matches[0].GetComponents<Collider2D>().Length != 0)
                throw new InvalidOperationException(
                    $"{name} unexpectedly has a Collider2D; refusing to alter its semantics.");
            return site;
        }

        private static void Configure(
            BombSite site,
            BombSiteDefinition definition,
            MapLayoutDefinition layout)
        {
            site.transform.position = definition.Position;
            site.transform.rotation = Quaternion.Euler(0f, 0f, definition.RotationDegrees);

            SpriteRenderer renderer = site.GetComponent<SpriteRenderer>();
            if (renderer == null || renderer.sprite == null)
                throw new InvalidOperationException($"{site.name} requires its existing sprite.");
            Vector2 spriteSize = renderer.sprite.bounds.size;
            if (spriteSize.x <= Tolerance || spriteSize.y <= Tolerance)
                throw new InvalidOperationException($"{site.name} sprite has invalid dimensions.");
            site.transform.localScale = new Vector3(
                definition.Size.x / spriteSize.x,
                definition.Size.y / spriteSize.y,
                1f);
            renderer.sortingOrder = -1;

            SerializedObject serializedSite = new SerializedObject(site);
            serializedSite.FindProperty("siteId").stringValue = definition.Id;
            serializedSite.FindProperty("interactRadius").floatValue = InteractRadius;
            serializedSite.ApplyModifiedPropertiesWithoutUndo();

            if (Mathf.Abs(site.transform.position.z - layout.WorldZ) > Tolerance)
                throw new InvalidOperationException($"{site.name} has the wrong world Z.");
        }

        private static void RewirePlanters(Scene scene, BombSite siteA, BombSite siteB)
        {
            BombPlanter[] planters = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<BombPlanter>(true))
                .ToArray();
            if (planters.Length == 0)
                throw new InvalidOperationException("Step 12-7 requires an existing BombPlanter.");

            foreach (BombPlanter planter in planters)
            {
                SerializedObject serializedPlanter = new SerializedObject(planter);
                SerializedProperty sites = serializedPlanter.FindProperty("sites");
                sites.arraySize = 2;
                sites.GetArrayElementAtIndex(0).objectReferenceValue = siteA;
                sites.GetArrayElementAtIndex(1).objectReferenceValue = siteB;
                serializedPlanter.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    public static class Step12_7BombSiteBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Build Step 12-7 Bomb Sites")]
        public static void Apply()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Step12_7BombSiteBuilder.Rebuild(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Step 12-7 formal BombSite A/B placements applied.");
        }
    }
}
