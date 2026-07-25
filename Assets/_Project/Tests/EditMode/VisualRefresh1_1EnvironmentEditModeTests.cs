using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Environment;

namespace AngleZero.Tests
{
    /// <summary>
    /// Visual Refresh 1-1 coverage (Angle_Zero_Visual_Refresh_1_Spec.md §3): the formal M_VR1_*
    /// Material assets exist and are correctly, uniquely assigned; floor/wall categories are
    /// visually differentiated in the correct dark-to-light order; the destructible-wall intact
    /// state no longer matches a plain fixed wall; BombSite_A/B are distinguishable by label, not
    /// color; the new corridor-line/room-label/prop decorations carry no Collider and sit under a
    /// single idempotent root; and running the builder twice does not duplicate anything.
    ///
    /// Uses reflection to reach AngleZero.EditorTools.VisualRefresh1_1EnvironmentBuilder (an
    /// Editor-only assembly this Tests assembly does not directly reference), matching the existing
    /// convention already used by Step12_6DestructibleWallLayoutEditModeTests's own builder-rerun
    /// test.
    /// </summary>
    public class VisualRefresh1_1EnvironmentEditModeTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";
        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string WallPrefabPath = "Assets/_Project/Prefabs/Wall.prefab";
        private const string DestructibleWallPrefabPath = "Assets/_Project/Prefabs/DestructibleWall.prefab";
        private const string EnvironmentRootName = "VisualRefresh_Environment";

        private static readonly string[] ExpectedMaterialNames =
        {
            "M_VR1_Floor_Exterior",
            "M_VR1_Floor_Corridor",
            "M_VR1_Floor_Room",
            "M_VR1_Wall_Normal",
            "M_VR1_Wall_Reinforced",
            "M_VR1_Wall_Exterior",
            "M_VR1_Wall_Destructible",
            "M_VR1_BombSite_Marking",
            "M_VR1_Marking_White",
            "M_VR1_Prop_Metal",
            "M_VR1_Prop_Wood",
        };

        [Test]
        public void TestA_FormalMaterialAssetsExistAreUniqueAndHaveNoMissingShader()
        {
            foreach (string name in ExpectedMaterialNames)
            {
                string path = $"{MaterialsFolder}/{name}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.That(material, Is.Not.Null, $"{path} must exist as a saved Material asset.");
                Assert.That(material.shader, Is.Not.Null, $"{name} must not have a missing shader.");
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.Not.Empty,
                    $"{path} must be a registered (.meta-backed) asset, not an orphaned/Resources-only file.");
            }

            string[] onDisk = AssetDatabase.FindAssets("t:Material", new[] { MaterialsFolder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToArray();
            Assert.That(onDisk.Length, Is.EqualTo(ExpectedMaterialNames.Length),
                "No stray/duplicate Material assets (e.g. a Unity-appended ' 1' copy) should exist in " + MaterialsFolder + ".");
        }

        [Test]
        public void TestB_NormalAndDestructibleWallPrefabsUseDistinctMaterialsAndColors()
        {
            GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPrefabPath);
            Assert.That(wallPrefab, Is.Not.Null);
            SpriteRenderer wallRenderer = wallPrefab.GetComponent<SpriteRenderer>();
            Assert.That(wallRenderer.sharedMaterial, Is.Not.Null);
            Assert.That(wallRenderer.sharedMaterial.name, Is.EqualTo("M_VR1_Wall_Normal"));

            GameObject destructiblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DestructibleWallPrefabPath);
            Assert.That(destructiblePrefab, Is.Not.Null);
            SpriteRenderer[] occlusionRenderers = destructiblePrefab.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(occlusionRenderers, Has.Length.EqualTo(2));
            foreach (SpriteRenderer renderer in occlusionRenderers)
            {
                Assert.That(renderer.sharedMaterial, Is.Not.Null);
                Assert.That(renderer.sharedMaterial.name, Is.EqualTo("M_VR1_Wall_Destructible"),
                    "Destructible walls must use a distinct Material from ordinary fixed walls.");
            }

            DestructibleWall destructibleComponent = destructiblePrefab.GetComponent<DestructibleWall>();
            var serialized = new SerializedObject(destructibleComponent);
            Color intactColor = serialized.FindProperty("intactColor").colorValue;
            Color normalWallColor = wallRenderer.color;
            Assert.That(ColorDistance(intactColor, normalWallColor), Is.GreaterThan(0.1f),
                "An intact destructible wall must be visually distinguishable from a plain fixed wall (spec §3.3).");

            Color smallHoleColor = serialized.FindProperty("smallHoleColor").colorValue;
            Color largeHoleColor = serialized.FindProperty("largeHoleColor").colorValue;
            Assert.That(ColorDistance(intactColor, smallHoleColor), Is.GreaterThan(0.1f));
            Assert.That(ColorDistance(smallHoleColor, largeHoleColor), Is.GreaterThan(0.1f));
        }

        [Test]
        public void TestC_FloorRegionsUseCorrectMaterialsInDarkToLightOrder()
        {
            WithScene(scene =>
            {
                Color exterior = SingleColor(scene, "Stage12_4_Generated/OutdoorRoutes", "M_VR1_Floor_Exterior");
                Color corridor = SingleColor(scene, "Stage12_5_Interior_Generated/Corridors", "M_VR1_Floor_Corridor");
                Color room = SingleColor(scene, "Stage12_5_Interior_Generated/Rooms", "M_VR1_Floor_Room");

                float exteriorBrightness = Brightness(exterior);
                float corridorBrightness = Brightness(corridor);
                float roomBrightness = Brightness(room);

                Assert.That(corridorBrightness, Is.GreaterThan(exteriorBrightness),
                    "Corridor floor must be brighter than the outdoor/exterior floor (spec §3.2).");
                Assert.That(roomBrightness, Is.GreaterThan(corridorBrightness),
                    "Room floor must be brighter than corridor floor (spec §3.2).");
            });
        }

        [Test]
        public void TestD_WallCategoriesUseDistinctMaterialsAndOuterShellIsDarkerThanInterior()
        {
            WithScene(scene =>
            {
                Color interior = SingleColor(scene, "Stage12_5_Interior_Generated/InteriorWalls", "M_VR1_Wall_Normal");
                Color reinforced = SingleColor(scene, "Stage12_5_Interior_Generated/FixedCovers", "M_VR1_Wall_Reinforced");
                Color exteriorOuter = SingleColor(scene, "Stage12_4_Generated/OuterWalls", "M_VR1_Wall_Exterior");
                Color exteriorShell = SingleColor(scene, "Stage12_4_Generated/BuildingShell", "M_VR1_Wall_Exterior");

                Assert.That(ColorDistance(interior, reinforced), Is.GreaterThan(0.1f),
                    "Freestanding covers must read as visually distinct from ordinary partition walls.");
                Assert.That(ColorDistance(interior, exteriorOuter), Is.GreaterThan(0.05f),
                    "Perimeter walls must read as visually distinct from interior partition walls (spec §3.3).");
                Assert.That(Brightness(exteriorOuter), Is.LessThan(Brightness(interior)),
                    "Perimeter/outer-shell walls must be darker than interior partition walls (spec §3.3 '外周壁：厚いコンクリート... 内壁より暗い').");
                Assert.That(exteriorShell, Is.EqualTo(exteriorOuter),
                    "OuterWalls and BuildingShell are both the map's outer shell and must share one tone.");
            });
        }

        [Test]
        public void TestE_BombSitesShareOneMarkingMaterialAndAreLabelledNotColorCoded()
        {
            WithScene(scene =>
            {
                Transform siteA = Require(scene, "BombSite_A");
                Transform siteB = Require(scene, "BombSite_B");
                SpriteRenderer rendererA = siteA.GetComponent<SpriteRenderer>();
                SpriteRenderer rendererB = siteB.GetComponent<SpriteRenderer>();

                Assert.That(rendererA.sharedMaterial, Is.Not.Null);
                Assert.That(rendererA.sharedMaterial.name, Is.EqualTo("M_VR1_BombSite_Marking"));
                Assert.That(rendererB.sharedMaterial, Is.SameAs(rendererA.sharedMaterial),
                    "Site A and Site B must share one Material, not two near-identical copies.");
                Assert.That(rendererA.color, Is.EqualTo(rendererB.color),
                    "Spec: 'AとBは文字または形で区別、色だけで区別しない' -- A and B must not differ by color.");
                Assert.That(rendererA.color.r, Is.GreaterThan(0.8f));
                Assert.That(rendererA.color.g, Is.GreaterThan(0.6f));
                Assert.That(rendererA.color.b, Is.LessThan(0.4f),
                    "BombSite markings must stay amber/yellow (spec §2.3 Bomb color family).");
                Assert.That(siteA.GetComponent<Collider2D>(), Is.Null,
                    "BombSite_A must still have no Collider2D (Step 12-7's own invariant).");
                Assert.That(siteB.GetComponent<Collider2D>(), Is.Null);

                Transform environment = Require(scene, EnvironmentRootName);
                Transform labelA = environment.Find("RoomLabels/label_site_a");
                Transform labelB = environment.Find("RoomLabels/label_site_b");
                Assert.That(labelA, Is.Not.Null, "Site A must have its own 'A' label.");
                Assert.That(labelB, Is.Not.Null, "Site B must have its own 'B' label.");
                Assert.That(labelA.GetComponent<TextMesh>().text, Is.EqualTo("A"));
                Assert.That(labelB.GetComponent<TextMesh>().text, Is.EqualTo("B"));
            });
        }

        [Test]
        public void TestF_CorridorLinesAndRoomLabelsExistUnderOneRootWithNoColliderOrRaycastSurface()
        {
            WithScene(scene =>
            {
                Transform environment = Require(scene, EnvironmentRootName);
                Assert.That(scene.GetRootGameObjects().Count(go => go.name == EnvironmentRootName), Is.EqualTo(1));

                Transform lines = RequireChild(environment, "CorridorLines");
                Assert.That(lines.childCount, Is.EqualTo(3), "One centerline decal per corridor region.");
                foreach (Transform line in lines)
                {
                    Assert.That(line.GetComponent<Collider2D>(), Is.Null, line.name + " must have no Collider.");
                    var renderer = line.GetComponent<SpriteRenderer>();
                    Assert.That(renderer, Is.Not.Null);
                    Assert.That(renderer.sortingOrder, Is.LessThan(0),
                        "Corridor lines must render below Actors/HUD (sortingOrder 0 and above).");
                }

                Transform labels = RequireChild(environment, "RoomLabels");
                Assert.That(labels.childCount, Is.EqualTo(6), "N-W/N-E/S-W/S-E rooms plus Site A/B labels.");
                foreach (Transform label in labels)
                {
                    Assert.That(label.GetComponent<Collider2D>(), Is.Null);
                    Assert.That(label.GetComponent<TextMesh>(), Is.Not.Null);
                }
            });
        }

        [Test]
        public void TestG_DecorationPropsHaveNoColliderNoGameplayComponentsAndReuseOnePrefabShape()
        {
            WithScene(scene =>
            {
                Transform environment = Require(scene, EnvironmentRootName);
                Transform props = RequireChild(environment, "Props");
                Assert.That(props.childCount, Is.EqualTo(4));

                foreach (Transform prop in props)
                {
                    Assert.That(prop.GetComponent<Collider2D>(), Is.Null,
                        prop.name + " must have no Collider2D (must not block movement or vision).");
                    Assert.That(prop.GetComponents<Component>().Length, Is.EqualTo(2),
                        prop.name + " must be a plain Transform+SpriteRenderer decoration, no gameplay components.");
                    var renderer = prop.GetComponent<SpriteRenderer>();
                    Assert.That(renderer, Is.Not.Null);
                    Assert.That(renderer.sharedMaterial.name, Is.EqualTo("M_VR1_Prop_Metal").Or.EqualTo("M_VR1_Prop_Wood"));
                }
            });
        }

        [Test]
        public void TestI_BuilderCanRunTwiceWithoutDuplicatingMaterialsOrDecorations()
        {
            Type builderType = RequireEditorType("VisualRefresh1_1EnvironmentBuilder");
            MethodInfo loadOrCreate = builderType.GetMethod(
                "LoadOrCreateMaterials", BindingFlags.Public | BindingFlags.Static);
            MethodInfo applyPrefabDefaults = builderType.GetMethod(
                "ApplyPrefabDefaults", BindingFlags.Public | BindingFlags.Static);
            MethodInfo applyScene = builderType.GetMethod(
                "ApplySceneMaterialsAndDecorations", BindingFlags.Public | BindingFlags.Static);
            Assert.That(loadOrCreate, Is.Not.Null);
            Assert.That(applyPrefabDefaults, Is.Not.Null);
            Assert.That(applyScene, Is.Not.Null);

            object palette = loadOrCreate.Invoke(null, null);
            applyPrefabDefaults.Invoke(null, new[] { palette });

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                applyScene.Invoke(null, new[] { (object)scene, palette });
                applyScene.Invoke(null, new[] { (object)scene, palette });

                Assert.That(scene.GetRootGameObjects().Count(go => go.name == EnvironmentRootName), Is.EqualTo(1));
                Transform environment = Require(scene, EnvironmentRootName);
                Assert.That(RequireChild(environment, "CorridorLines").childCount, Is.EqualTo(3));
                Assert.That(RequireChild(environment, "RoomLabels").childCount, Is.EqualTo(6));
                Assert.That(RequireChild(environment, "Props").childCount, Is.EqualTo(4));

                string[] onDisk = AssetDatabase.FindAssets("t:Material", new[] { MaterialsFolder })
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .ToArray();
                Assert.That(onDisk.Length, Is.EqualTo(ExpectedMaterialNames.Length),
                    "Re-running the builder must not create duplicate Material assets.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static Type RequireEditorType(string typeName)
        {
            Type type = Type.GetType($"AngleZero.EditorTools.{typeName}, Assembly-CSharp-Editor", throwOnError: false);
            Assert.That(type, Is.Not.Null, $"{typeName} is missing.");
            return type;
        }

        private static Color SingleColor(Scene scene, string path, string expectedMaterialName)
        {
            Transform container = FindPath(scene, path);
            SpriteRenderer[] renderers = container.GetComponentsInChildren<SpriteRenderer>(true);
            Assert.That(renderers.Length, Is.GreaterThan(0), path + " has no SpriteRenderer children.");

            foreach (SpriteRenderer renderer in renderers)
            {
                Assert.That(renderer.sharedMaterial, Is.Not.Null, renderer.name + " has no Material assigned.");
                Assert.That(renderer.sharedMaterial.name, Is.EqualTo(expectedMaterialName),
                    renderer.name + " must use " + expectedMaterialName);
            }

            Color first = renderers[0].color;
            foreach (SpriteRenderer renderer in renderers)
                Assert.That(renderer.color, Is.EqualTo(first), path + " renderers must share one uniform tone.");
            return first;
        }

        private static float Brightness(Color color) => color.r + color.g + color.b;

        private static float ColorDistance(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        private static void WithScene(Action<Scene> assertions)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                assertions(scene);
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static Transform FindPath(Scene scene, string path)
        {
            string[] segments = path.Split('/');
            GameObject rootObject = scene.GetRootGameObjects().SingleOrDefault(root => root.name == segments[0]);
            Assert.That(rootObject, Is.Not.Null, $"Scene root '{segments[0]}' not found.");

            Transform current = rootObject.transform;
            for (int i = 1; i < segments.Length; i++)
            {
                current = current.Find(segments[i]);
                Assert.That(current, Is.Not.Null, $"Path '{path}' not found under '{segments[0]}'.");
            }
            return current;
        }

        private static Transform Require(Scene scene, string name)
        {
            Transform result = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .SingleOrDefault(transform => transform.name == name);
            Assert.That(result, Is.Not.Null, $"Scene object {name} is missing.");
            return result;
        }

        private static Transform RequireChild(Transform root, string name)
        {
            Transform child = root.Find(name);
            Assert.That(child, Is.Not.Null, $"{root.name}/{name} is missing.");
            return child;
        }
    }
}
