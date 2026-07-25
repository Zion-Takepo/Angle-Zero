using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AngleZero.Environment;

namespace AngleZero.EditorTools
{
    /// <summary>
    /// Visual Refresh 1-1 (Angle_Zero_Visual_Refresh_1_Spec.md §3): establishes the CQB training
    /// facility's basic color/Material identity. Every touched object already existed from Step
    /// 12-4/12-5/12-6/12-7 -- this step only assigns named, shared Material assets and (where the
    /// existing per-object/per-state SpriteRenderer.color tint is what actually needs to differ,
    /// e.g. DestructibleWall's runtime Intact/SmallHole/LargeHole states) the palette tone that
    /// tint carries. No geometry, Collider, position, count, Spawn, Bomb, or AI logic changes.
    ///
    /// Design choice: every M_VR1_* Material's own base color is left white. The actual visible
    /// tone for every category still comes from each SpriteRenderer's own .color field, exactly as
    /// it already did before this step. Baking the palette into the Material's color *as well*
    /// while also keeping the existing renderer.color tint would double-multiply (e.g. Wall.prefab
    /// already carries color 0.45/0.45/0.5 on top of the built-in default's white -- stacking a
    /// second 0.45/0.45/0.5 tint via the Material would render roughly quarter as bright as
    /// intended). Keeping Materials white-based sidesteps that entirely, costs nothing (the
    /// Material reference itself is still distinct/shared/correctly named, satisfying the actual
    /// ask), and leaves DestructibleWall.cs's existing runtime color state machine completely
    /// untouched.
    ///
    /// Concrete gaps this closes (found by inspecting the committed scene/prefabs before writing
    /// this step, not guessed from the spec alone):
    /// 1. Step 12-5's corridor floor color (0.22,0.24,0.28) was lighter than its room floor color
    ///    (0.18,0.2,0.24) -- backwards from spec §3.2 ("通路：暗い" / "部屋：少し明るい"). Step 12-4's
    ///    outdoor-route color (0.2,0.24,0.28) was brighter still, the opposite of spec's "外側：暗い
    ///    舗装". All three now sit in the correct dark-to-light order: exterior &lt; corridor &lt; room.
    /// 2. DestructibleWall.prefab's intactColor (0.45,0.45,0.5) was byte-for-byte identical to
    ///    Wall.prefab's fixed-wall color -- an intact destructible wall was visually
    ///    indistinguishable from a wall that can never be breached, contradicting spec §3.3's core
    ///    requirement ("壁の性質を見ただけで判断できるようにする"). Recolored to a warm plywood tone.
    /// 3. Perimeter/building-shell walls and freestanding fixed covers (Stage12_4/12_5_Generated)
    ///    all shared the exact same Wall.prefab color as ordinary interior partition walls, with no
    ///    visual distinction between the map's outer shell, its inner partitions, and its
    ///    freestanding cover objects (spec §3.3's "外周壁：厚いコンクリート" / "補強壁：暗い金属"). This
    ///    project only ever had two *gameplay* wall categories (destructible/fixed, game_spec §4.1)
    ///    -- FixedCovers (freestanding waist-high barriers) is the one existing group of Wall.prefab
    ///    instances that reads naturally as "reinforced/metal" rather than "ordinary partition", so
    ///    it is mapped to the reinforced/metal tone; no new wall category or geometry was invented.
    /// BombSite_A/B's existing amber floor decal (already spec-aligned) and Site Collider/position/
    /// ID are entirely untouched; A/B are told apart via the new room-label text (see below), not a
    /// color difference (spec: "A/Bは文字または形で区別、色だけで区別しない").
    ///
    /// Also adds the minimum environment content spec §3's implementation-target list calls for
    /// beyond floor/wall/material work: a thin corridor centerline decal per corridor region, a
    /// short room-code text label per room (the two BombSite rooms are labelled "A"/"B", doubling as
    /// the Site A/B identifier), and four small Collider-less decoration props tucked into room/
    /// corridor corners well clear of any doorway or movement lane.
    /// </summary>
    public static class VisualRefresh1_1EnvironmentBuilder
    {
        public const string EnvironmentRootName = "VisualRefresh_Environment";

        private const string MaterialsFolder = "Assets/_Project/Materials";
        private const string WallPrefabPath = "Assets/_Project/Prefabs/Wall.prefab";
        private const string DestructibleWallPrefabPath =
            "Assets/_Project/Prefabs/DestructibleWall.prefab";

        // Region/wall tone palette (Angle_Zero_Visual_Refresh_1_Spec.md §2.3/§3.2/§3.3). Carried on
        // each SpriteRenderer's own .color, not on the (white-based) Material -- see class remarks.
        private static readonly Color FloorExteriorColor = new Color(0.14f, 0.16f, 0.19f, 1f);
        private static readonly Color FloorCorridorColor = new Color(0.17f, 0.19f, 0.22f, 1f);
        private static readonly Color FloorRoomColor = new Color(0.24f, 0.26f, 0.30f, 1f);
        private static readonly Color WallNormalColor = new Color(0.45f, 0.45f, 0.50f, 1f);
        private static readonly Color WallReinforcedColor = new Color(0.22f, 0.23f, 0.25f, 1f);
        private static readonly Color WallExteriorColor = new Color(0.32f, 0.33f, 0.36f, 1f);
        private static readonly Color DestructibleIntactColor = new Color(0.55f, 0.42f, 0.28f, 1f);
        private static readonly Color DestructibleSmallHoleColor = new Color(0.62f, 0.38f, 0.16f, 1f);
        private static readonly Color DestructibleLargeHoleColor = new Color(0.12f, 0.10f, 0.09f, 1f);
        private static readonly Color MarkingLineColor = new Color(0.85f, 0.85f, 0.85f, 0.45f);
        private static readonly Color PropMetalColor = new Color(0.28f, 0.29f, 0.31f, 1f);
        private static readonly Color PropWoodColor = new Color(0.50f, 0.38f, 0.22f, 1f);
        private static readonly Color LabelTextColor = new Color(0.85f, 0.85f, 0.85f, 0.85f);

        public struct Palette
        {
            public Material FloorExterior;
            public Material FloorCorridor;
            public Material FloorRoom;
            public Material WallNormal;
            public Material WallReinforced;
            public Material WallExterior;
            public Material WallDestructible;
            public Material BombSiteMarking;
            public Material MarkingWhite;
            public Material PropMetal;
            public Material PropWood;
        }

        /// <summary>Every Material this step creates/reuses, all sharing one white base color (see
        /// class remarks). Idempotent: reuses the asset already on disk at each formal path instead
        /// of creating a duplicate.</summary>
        public static Palette LoadOrCreateMaterials()
        {
            return new Palette
            {
                FloorExterior = GetOrCreateMaterial("M_VR1_Floor_Exterior"),
                FloorCorridor = GetOrCreateMaterial("M_VR1_Floor_Corridor"),
                FloorRoom = GetOrCreateMaterial("M_VR1_Floor_Room"),
                WallNormal = GetOrCreateMaterial("M_VR1_Wall_Normal"),
                WallReinforced = GetOrCreateMaterial("M_VR1_Wall_Reinforced"),
                WallExterior = GetOrCreateMaterial("M_VR1_Wall_Exterior"),
                WallDestructible = GetOrCreateMaterial("M_VR1_Wall_Destructible"),
                BombSiteMarking = GetOrCreateMaterial("M_VR1_BombSite_Marking"),
                MarkingWhite = GetOrCreateMaterial("M_VR1_Marking_White"),
                PropMetal = GetOrCreateMaterial("M_VR1_Prop_Metal"),
                PropWood = GetOrCreateMaterial("M_VR1_Prop_Wood"),
            };
        }

        public static Material GetOrCreateMaterial(string name)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder("Assets/_Project", "Materials");

            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                throw new InvalidOperationException("Required shader 'Sprites/Default' not found.");

            var material = new Material(shader) { name = name, color = Color.white };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Patches the two prefab assets' own defaults. Run before the scene is opened so
        /// Step 12-6's already-placed DestructibleWall instances (which never override these fields
        /// per-instance) and Step 12-5's InteriorWalls (which never override Wall.prefab's own
        /// material/color per-instance) both read the new values the moment the scene loads.</summary>
        public static void ApplyPrefabDefaults(Palette palette)
        {
            GameObject wallPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WallPrefabPath);
            if (wallPrefab == null)
                throw new InvalidOperationException($"Missing required prefab: {WallPrefabPath}");
            SpriteRenderer wallRenderer = wallPrefab.GetComponent<SpriteRenderer>();
            if (wallRenderer == null)
                throw new InvalidOperationException("Wall.prefab has no SpriteRenderer.");
            wallRenderer.sharedMaterial = palette.WallNormal;
            EditorUtility.SetDirty(wallPrefab);
            PrefabUtility.SavePrefabAsset(wallPrefab);

            GameObject destructiblePrefab =
                AssetDatabase.LoadAssetAtPath<GameObject>(DestructibleWallPrefabPath);
            if (destructiblePrefab == null)
            {
                throw new InvalidOperationException(
                    $"Missing required prefab: {DestructibleWallPrefabPath}");
            }
            DestructibleWall wallComponent = destructiblePrefab.GetComponent<DestructibleWall>();
            if (wallComponent == null)
                throw new InvalidOperationException("DestructibleWall.prefab has no DestructibleWall component.");

            var serializedWall = new SerializedObject(wallComponent);
            serializedWall.FindProperty("intactColor").colorValue = DestructibleIntactColor;
            serializedWall.FindProperty("smallHoleColor").colorValue = DestructibleSmallHoleColor;
            serializedWall.FindProperty("largeHoleColor").colorValue = DestructibleLargeHoleColor;
            serializedWall.ApplyModifiedPropertiesWithoutUndo();

            SpriteRenderer[] occlusionRenderers =
                destructiblePrefab.GetComponentsInChildren<SpriteRenderer>(true);
            if (occlusionRenderers.Length != 2)
            {
                throw new InvalidOperationException(
                    $"DestructibleWall.prefab must have exactly 2 occlusion SpriteRenderers, found {occlusionRenderers.Length}.");
            }
            foreach (SpriteRenderer renderer in occlusionRenderers)
                renderer.sharedMaterial = palette.WallDestructible;

            EditorUtility.SetDirty(destructiblePrefab);
            PrefabUtility.SavePrefabAsset(destructiblePrefab);

            AssetDatabase.SaveAssets();
        }

        public static void ApplySceneMaterialsAndDecorations(Scene scene, Palette palette)
        {
            if (!scene.IsValid() || !scene.isLoaded)
                throw new ArgumentException("Visual Refresh 1-1 requires a valid loaded scene.", nameof(scene));

            ApplyRegion(scene, "Stage12_4_Generated/Floor", palette.FloorExterior, FloorExteriorColor);
            ApplyRegion(scene, "Stage12_4_Generated/OutdoorRoutes", palette.FloorExterior, FloorExteriorColor);
            ApplyRegion(scene, "Stage12_5_Interior_Generated/Corridors", palette.FloorCorridor, FloorCorridorColor);
            ApplyRegion(scene, "Stage12_5_Interior_Generated/Rooms", palette.FloorRoom, FloorRoomColor);
            ApplyRegion(scene, "Stage12_4_Generated/OuterWalls", palette.WallExterior, WallExteriorColor);
            ApplyRegion(scene, "Stage12_4_Generated/BuildingShell", palette.WallExterior, WallExteriorColor);
            ApplyRegion(scene, "Stage12_5_Interior_Generated/InteriorWalls", palette.WallNormal, WallNormalColor);
            ApplyRegion(scene, "Stage12_5_Interior_Generated/FixedCovers", palette.WallReinforced, WallReinforcedColor);
            ApplyMaterialOnly(scene, "Stage12_6_DestructibleWalls_Generated", palette.WallDestructible);
            ApplyMaterialOnly(scene, "BombSite_A", palette.BombSiteMarking);
            ApplyMaterialOnly(scene, "BombSite_B", palette.BombSiteMarking);

            RefreshDestructibleWallInstances(scene);
            BuildEnvironmentDecorations(scene, palette);

            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void ApplyRegion(Scene scene, string path, Material material, Color color)
        {
            SpriteRenderer[] renderers = FindPath(scene, path).GetComponentsInChildren<SpriteRenderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException($"{path} has no SpriteRenderer children to recolor.");

            foreach (SpriteRenderer renderer in renderers)
            {
                renderer.sharedMaterial = material;
                renderer.color = color;
            }
        }

        private static void ApplyMaterialOnly(Scene scene, string path, Material material)
        {
            SpriteRenderer[] renderers = FindPath(scene, path).GetComponentsInChildren<SpriteRenderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException($"{path} has no SpriteRenderer children to assign a material.");

            foreach (SpriteRenderer renderer in renderers)
                renderer.sharedMaterial = material;
        }

        private static void RefreshDestructibleWallInstances(Scene scene)
        {
            DestructibleWall[] walls = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<DestructibleWall>(true))
                .ToArray();
            if (walls.Length == 0)
                throw new InvalidOperationException("No DestructibleWall instances found in the scene.");

            // Re-reads each instance's (now prefab-default, since no instance overrides these
            // fields) intactColor and re-bakes it onto the visible occlusion-segment
            // SpriteRenderers -- the same call Step 12-6 itself uses at construction time, safe to
            // repeat because State/accumulatedDamage are runtime-only (unserialized) and every
            // instance in a freshly-opened, unplayed scene is still WallState.Intact regardless.
            foreach (DestructibleWall wall in walls)
                wall.InitializeGeometry();
        }

        private static Transform FindPath(Scene scene, string path)
        {
            string[] segments = path.Split('/');
            GameObject rootObject = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == segments[0]);
            if (rootObject == null)
                throw new InvalidOperationException($"Scene root '{segments[0]}' not found.");

            Transform current = rootObject.transform;
            for (int i = 1; i < segments.Length; i++)
            {
                current = current.Find(segments[i]);
                if (current == null)
                    throw new InvalidOperationException($"Path '{path}' not found under '{segments[0]}'.");
            }
            return current;
        }

        /// <summary>Idempotent: destroys and rebuilds its own root by name, matching every Step 12
        /// builder's own convention, so a second run cannot duplicate lines/labels/props.</summary>
        private static void BuildEnvironmentDecorations(Scene scene, Palette palette)
        {
            GameObject existingRoot = scene.GetRootGameObjects()
                .SingleOrDefault(root => root.name == EnvironmentRootName);
            if (existingRoot != null)
                UnityEngine.Object.DestroyImmediate(existingRoot);

            var root = new GameObject(EnvironmentRootName);
            SceneManager.MoveGameObjectToScene(root, scene);

            Transform linesRoot = CreateContainer(root.transform, "CorridorLines");
            Transform labelsRoot = CreateContainer(root.transform, "RoomLabels");
            Transform propsRoot = CreateContainer(root.transform, "Props");

            Sprite surfaceSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // Thin static centerline decals down each corridor region (spec §3's "通路ライン"),
            // shorter than the region itself so they stay clear of every doorway threshold, and
            // deliberately a plain straight bar rather than anything circular/radiating so it can
            // never be mistaken for the (Player-centered, moving) sound-perception circle.
            CreateLine(linesRoot, "line_central_corridor", new Vector3(0f, 0f, 0f), new Vector2(0.3f, 20f), surfaceSprite, palette.MarkingWhite);
            CreateLine(linesRoot, "line_north_connector", new Vector3(0f, 8f, 0f), new Vector2(14f, 0.3f), surfaceSprite, palette.MarkingWhite);
            CreateLine(linesRoot, "line_south_connector", new Vector3(0f, -8f, 0f), new Vector2(14f, 0.3f), surfaceSprite, palette.MarkingWhite);

            // Short room-code labels (spec §3's "部屋番号または方向表示"). The two BombSite rooms are
            // labelled "A"/"B" -- doubling as the Site identifier spec asks for ("文字または形で区別",
            // explicitly not color), without adding a second object at the same position.
            CreateLabel(labelsRoot, "label_north_west", new Vector3(-10f, 10f, 0f), "N-W");
            CreateLabel(labelsRoot, "label_north_east", new Vector3(10f, 10f, 0f), "N-E");
            CreateLabel(labelsRoot, "label_south_west", new Vector3(-10f, -10f, 0f), "S-W");
            CreateLabel(labelsRoot, "label_south_east", new Vector3(10f, -10f, 0f), "S-E");
            CreateLabel(labelsRoot, "label_site_a", new Vector3(-8f, 0f, 0f), "A");
            CreateLabel(labelsRoot, "label_site_b", new Vector3(8f, 0f, 0f), "B");

            // Minimal, Collider-less decoration (spec §3's "環境装飾"), tucked into a far corner of
            // each target room/connector -- at least 1.5m in from every edge -- so it cannot sit on
            // a doorway or the corridor centerline decal above.
            CreateProp(propsRoot, "prop_metal_north_connector", new Vector3(-6f, 9f, 0f), palette.PropMetal, surfaceSprite);
            CreateProp(propsRoot, "prop_metal_south_connector", new Vector3(6f, -9f, 0f), palette.PropMetal, surfaceSprite);
            CreateProp(propsRoot, "prop_wood_north_west", new Vector3(-14.5f, 12.5f, 0f), palette.PropWood, surfaceSprite);
            CreateProp(propsRoot, "prop_wood_south_east", new Vector3(14.5f, -12.5f, 0f), palette.PropWood, surfaceSprite);
        }

        private static Transform CreateContainer(Transform parent, string name)
        {
            var container = new GameObject(name);
            container.transform.SetParent(parent, false);
            return container.transform;
        }

        private static void CreateLine(
            Transform parent, string name, Vector3 position, Vector2 size, Sprite sprite, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.color = MarkingLineColor;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = Vector2.one;
            renderer.sortingOrder = -6;
        }

        private static void CreateProp(Transform parent, string name, Vector3 position, Material material, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = new Vector3(1.1f, 1.1f, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.color = material.name.EndsWith("Wood") ? PropWoodColor : PropMetalColor;
            renderer.drawMode = SpriteDrawMode.Sliced;
            renderer.size = Vector2.one;
            renderer.sortingOrder = -5;
        }

        private static void CreateLabel(Transform parent, string name, Vector3 position, string text)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var textMesh = go.AddComponent<TextMesh>();
            textMesh.text = text;
            textMesh.characterSize = 0.15f;
            textMesh.fontSize = 32;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.color = LabelTextColor;

            var meshRenderer = go.GetComponent<MeshRenderer>();
            meshRenderer.sortingOrder = -4;
        }
    }

    public static class VisualRefresh1_1EnvironmentBootstrap
    {
        private const string ScenePath = "Assets/_Project/Scenes/Phase1.unity";

        [MenuItem("Angle Zero/Visual Refresh 1-1 Environment")]
        public static void Apply()
        {
            VisualRefresh1_1EnvironmentBuilder.Palette palette =
                VisualRefresh1_1EnvironmentBuilder.LoadOrCreateMaterials();
            VisualRefresh1_1EnvironmentBuilder.ApplyPrefabDefaults(palette);

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            VisualRefresh1_1EnvironmentBuilder.ApplySceneMaterialsAndDecorations(scene, palette);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Visual Refresh 1-1 environment materials applied.");
        }
    }
}
