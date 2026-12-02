#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ArcaneTowers.Editor
{
    /// <summary>
    /// Automatically configures imported sprites, generates ScriptableObjects, Prefabs,
    /// and assembles the complete playable SampleScene on first compile (or via menu item).
    /// </summary>
    [InitializeOnLoad]
    public static class ArcaneTowersProjectBuilder
    {
        private const string BuiltMarkerPath = "Assets/ScriptableObjects/.arcane_build_v14.stamp";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SdfFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string CrispSdfMatPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - ArcaneCrisp.mat";
        private const string WorldSdfMatPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - ArcaneWorld.mat";

        private static TMP_FontAsset cachedSdfFont;
        private static Material cachedCrispSdfMat;
        private static Material cachedWorldSdfMat;

        static ArcaneTowersProjectBuilder()
        {
            EditorApplication.delayCall += AutoBuildIfNeeded;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                    EditorApplication.delayCall += AutoBuildIfNeeded;
            };
        }

        private static void AutoBuildIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (!File.Exists(BuiltMarkerPath) || !File.Exists("Assets/Prefabs/Unit_Warrior.prefab"))
            {
                BuildCompleteProject();
            }
        }

        [MenuItem("Arcane Towers/Rebuild Complete Project")]
        public static void BuildCompleteProject()
        {
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
            var urp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>("Assets/Settings/UniversalRP.asset");
            var r2d = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>("Assets/Settings/Renderer2D.asset");
            if (urp != null && r2d != null)
            {
                SerializedObject so = new SerializedObject(urp);
                SerializedProperty list = so.FindProperty("m_RendererDataList");
                if (list != null && list.arraySize > 0)
                    list.GetArrayElementAtIndex(0).objectReferenceValue = r2d;
                SerializedProperty rt = so.FindProperty("m_RendererType");
                if (rt != null) rt.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(urp);
                UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = urp;
                QualitySettings.renderPipeline = urp;
            }

            EnsureFolder("Assets/Prefabs");
            EnsureFolder("Assets/ScriptableObjects");
            AssetDatabase.Refresh();

            EnsureCrispSdfFont();
            ConfigureAllSprites();

            Sprite whiteSprite = LoadSprite("Assets/Art/VFX/UI_WhiteRect.png");
            Sprite glowSprite = LoadSprite("Assets/Art/VFX/VFX_Glow.png");
            Sprite ringSprite = LoadSprite("Assets/Art/VFX/VFX_Ring.png");
            Sprite teamRingSprite = LoadSprite("Assets/Art/VFX/VFX_TeamRing.png");
            Sprite groundShadowSprite = LoadSprite("Assets/Art/VFX/VFX_GroundShadow.png") ?? glowSprite;
            Sprite slashArcSprite = LoadSprite("Assets/Art/VFX/VFX_SlashArc.png");
            Sprite dustPuffSprite = LoadSprite("Assets/Art/VFX/VFX_DustPuff.png");
            Sprite fireballProjSprite = LoadSprite("Assets/Art/VFX/Proj_Fireball.png");
            Sprite arrowProjSprite = LoadSprite("Assets/Art/VFX/Proj_Arrow.png");

            // 1. Projectile prefabs
            GameObject arrowProj = CreateProjectilePrefab("Proj_Arrow", "Assets/Art/VFX/Proj_Arrow.png", 0.68f);
            GameObject boltProj = CreateProjectilePrefab("Proj_ArcaneBolt", "Assets/Art/VFX/Proj_ArcaneBolt.png", 0.58f);
            CreateProjectilePrefab("Proj_Fireball", "Assets/Art/VFX/Proj_Fireball.png", 0.90f);

            // 2. UnitData ScriptableObjects (4-frame Walk + 4-frame Attack cycles for both Blue & Red teams)
            UnitData knightData = CreateOrUpdateUnitData(
                "UnitData_Knight", "Knight", EntityDomain.GroundUnit, TargetMask.AllGround,
                maxHp: 560f, damage: 60f, moveSpeed: 0.95f, attackRange: 0.65f, detectionRange: 3.4f,
                cooldown: 0.95f, radius: 0.34f, isRanged: false, projSpeed: 0f, projPrefab: null,
                spritePrefix: "Warrior", scale: 1.18f);

            UnitData archerData = CreateOrUpdateUnitData(
                "UnitData_Archer", "Archers", EntityDomain.GroundUnit, TargetMask.All,
                maxHp: 145f, damage: 33f, moveSpeed: 1.00f, attackRange: 1.48f, detectionRange: 3.6f,
                cooldown: 1.00f, radius: 0.26f, isRanged: true, projSpeed: 4.8f, projPrefab: arrowProj,
                spritePrefix: "Archer", scale: 1.00f);

            UnitData golemData = CreateOrUpdateUnitData(
                "UnitData_Golem", "Golem", EntityDomain.GroundUnit, TargetMask.Buildings,
                maxHp: 1420f, damage: 110f, moveSpeed: 0.50f, attackRange: 0.78f, detectionRange: 5.5f,
                cooldown: 1.4f, radius: 0.48f, isRanged: false, projSpeed: 0f, projPrefab: null,
                spritePrefix: "Golem", scale: 1.44f);

            UnitData minionData = CreateOrUpdateUnitData(
                "UnitData_Minions", "Minions", EntityDomain.AirUnit, TargetMask.All,
                maxHp: 108f, damage: 30f, moveSpeed: 1.30f, attackRange: 0.78f, detectionRange: 3.4f,
                cooldown: 0.90f, radius: 0.25f, isRanged: true, projSpeed: 5.2f, projPrefab: boltProj,
                spritePrefix: "Minions", scale: 1.00f);

            UnitData musketeerData = CreateOrUpdateUnitData(
                "UnitData_Musketeer", "Musketeer", EntityDomain.GroundUnit, TargetMask.All,
                maxHp: 340f, damage: 74f, moveSpeed: 0.88f, attackRange: 1.72f, detectionRange: 3.8f,
                cooldown: 1.10f, radius: 0.32f, isRanged: true, projSpeed: 6.2f, projPrefab: boltProj,
                spritePrefix: "Musketeer", scale: 1.10f);

            // 3. Unit prefabs
            Sprite unitRingSpr = teamRingSprite != null ? teamRingSprite : glowSprite;
            GameObject knightPrefab = CreateUnitPrefab("Unit_Warrior", knightData, unitRingSpr, groundShadowSprite, whiteSprite);
            GameObject archerPrefab = CreateUnitPrefab("Unit_Archer", archerData, unitRingSpr, groundShadowSprite, whiteSprite);
            GameObject golemPrefab = CreateUnitPrefab("Unit_Golem", golemData, unitRingSpr, groundShadowSprite, whiteSprite);
            GameObject minionPrefab = CreateUnitPrefab("Unit_Minion", minionData, unitRingSpr, groundShadowSprite, whiteSprite);
            GameObject musketeerPrefab = CreateUnitPrefab("Unit_Musketeer", musketeerData, unitRingSpr, groundShadowSprite, whiteSprite);

            // 4. CardData ScriptableObjects (8-card cycling battle deck: 4 in hand + 4 queued)
            CardData musketeerCard = CreateOrUpdateUnitCard("Card_Musketeer", "Musketeer", "RANGED", 4, "Assets/Art/Icons/Card_Musketeer.png",
                new Color(0.58f, 0.40f, 0.88f), musketeerPrefab, musketeerData, spawnCount: 1);
            CardData arrowsCard = CreateOrUpdateSpellCard("Card_Arrows", "Arrows", "SPELL", 3, CardKind.Arrows,
                "Assets/Art/Icons/Card_Arrows.png", new Color(0.35f, 0.68f, 0.95f),
                radius: 1.25f, power: 160f, duration: 0f, buildingMult: 0.35f);

            List<CardData> deck = new List<CardData>
            {
                CreateOrUpdateUnitCard("Card_Knight", "Knight", "GROUND", 3, "Assets/Art/Icons/Card_Knight.png",
                    new Color(0.28f, 0.58f, 0.95f), knightPrefab, knightData, spawnCount: 1),
                CreateOrUpdateUnitCard("Card_Archers", "Archers", "x2 AIR/GND", 3, "Assets/Art/Icons/Card_Archers.png",
                    new Color(0.26f, 0.78f, 0.46f), archerPrefab, archerData, spawnCount: 2),
                CreateOrUpdateUnitCard("Card_Golem", "Golem", "SIEGE", 5, "Assets/Art/Icons/Card_Golem.png",
                    new Color(0.55f, 0.65f, 0.80f), golemPrefab, golemData, spawnCount: 1),
                CreateOrUpdateUnitCard("Card_Minions", "Minions", "x3 FLYING", 3, "Assets/Art/Icons/Card_Minions.png",
                    new Color(0.22f, 0.72f, 0.96f), minionPrefab, minionData, spawnCount: 3),
                CreateOrUpdateSpellCard("Card_Fireball", "Fireball", "SPELL", 4, CardKind.Fireball,
                    "Assets/Art/Icons/Card_Fireball.png", new Color(0.95f, 0.42f, 0.16f),
                    radius: 0.85f, power: 290f, duration: 0f, buildingMult: 0.40f),
                CreateOrUpdateSpellCard("Card_Heal", "Heal", "SPELL", 3, CardKind.Heal,
                    "Assets/Art/Icons/Card_Heal.png", new Color(0.24f, 0.88f, 0.44f),
                    radius: 1.45f, power: 65f, duration: 4.0f, buildingMult: 0f),
                musketeerCard,
                arrowsCard
            };

            // 5. Build complete SampleScene
            BuildScene(deck, arrowProj, boltProj, whiteSprite, glowSprite, ringSprite, fireballProjSprite, arrowProjSprite, slashArcSprite, dustPuffSprite);

            // 6. Configure fullscreen desktop settings for Windows builds
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;

            File.WriteAllText(BuiltMarkerPath, "v14");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArcaneTowers] Complete project built successfully! Press Play to test.");
        }

        private static void ConfigureAllSprites()
        {
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                float targetPpu = GetTargetSpritePpu(path);
                if (!Mathf.Approximately(importer.spritePixelsPerUnit, targetPpu))
                {
                    importer.spritePixelsPerUnit = targetPpu;
                    changed = true;
                }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    changed = true;
                }
                if (!importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = true;
                    changed = true;
                }
                if (!Mathf.Approximately(importer.mipMapBias, -0.6f))
                {
                    importer.mipMapBias = -0.6f;
                    changed = true;
                }
                if (importer.anisoLevel != 4)
                {
                    importer.anisoLevel = 4;
                    changed = true;
                }
                if (importer.maxTextureSize < 4096)
                {
                    importer.maxTextureSize = 4096;
                    changed = true;
                }
                if (importer.filterMode != FilterMode.Trilinear)
                {
                    importer.filterMode = FilterMode.Trilinear;
                    changed = true;
                }

                Vector4 targetBorder = GetUiSliceBorder(path);
                if (importer.spriteBorder != targetBorder)
                {
                    importer.spriteBorder = targetBorder;
                    changed = true;
                }

                if (changed)
                {
                    TextureImporterSettings settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    importer.spriteBorder = targetBorder;
                    importer.SaveAndReimport();
                }
            }
        }

        private static float GetTargetSpritePpu(string path)
        {
            if (path.EndsWith("UI_WhiteRect.png") || path.Contains("/Art/UI/") || path.Contains("Arena_OuterBg") || path.EndsWith("VFX_ZoneFrame.png"))
                return 100f;
            if (path.Contains("/Art/Units/"))
                return 400f; // 512px high-res 3D-rendered unit sprites -> 1.28 world units
            if (path.Contains("/Art/Structures/Fortress_"))
                return 340f; // 640px high-res 3D-rendered fortress sprites -> ~1.88 world units
            if (path.Contains("/Art/Structures/"))
                return 345f; // 512px high-res 3D-rendered tower & ruins sprites -> ~1.48 world units
            return 200f;
        }

        private static Vector4 GetUiSliceBorder(string path)
        {
            if (path.EndsWith("UI_Dock_Frame.png")) return new Vector4(28, 28, 28, 28);
            if (path.EndsWith("UI_Frame_Bevel.png") || path.EndsWith("UI_Card_Glow.png")) return new Vector4(26, 26, 26, 26);
            if (path.EndsWith("UI_Card_Back.png")) return new Vector4(22, 22, 22, 22);
            if (path.EndsWith("UI_Button_Blue.png") || path.EndsWith("UI_Button_Gold.png")) return new Vector4(26, 24, 26, 24);
            if (path.EndsWith("UI_Bar_Housing.png")) return new Vector4(18, 18, 18, 18);
            if (path.EndsWith("UI_Hp_Frame.png")) return new Vector4(14, 12, 14, 12);
            if (path.EndsWith("UI_Banner_Ribbon.png")) return new Vector4(30, 22, 30, 22);
            if (path.EndsWith("VFX_ZoneFrame.png")) return new Vector4(22, 22, 22, 22);
            return Vector4.zero;
        }

        private static GameObject CreateProjectilePrefab(string name, string spritePath, float scale)
        {
            string path = $"Assets/Prefabs/{name}.prefab";
            GameObject root = new GameObject(name);
            SpriteRenderer sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite(spritePath);
            sr.sortingOrder = 1950;
            root.transform.localScale = Vector3.one * scale;
            root.AddComponent<Projectile>();

            TrailRenderer trail = root.AddComponent<TrailRenderer>();
            trail.time = 0.14f;
            trail.startWidth = 0.11f * scale;
            trail.endWidth = 0.01f;
            trail.sortingOrder = 1948;
            Material spriteMat = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");
            if (spriteMat != null)
                trail.sharedMaterial = spriteMat;
            trail.startColor = new Color(1f, 0.96f, 0.78f, 0.55f);
            trail.endColor = new Color(1f, 0.96f, 0.78f, 0f);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateUnitPrefab(
            string name, UnitData data, Sprite ringSprite, Sprite groundShadowSprite, Sprite whiteSprite)
        {
            string path = $"Assets/Prefabs/{name}.prefab";
            GameObject root = new GameObject(name);

            // Grounded soft contact shadow (stays planted on the floor when unit hops, drops in, or flies!)
            GameObject shadow = new GameObject("Shadow");
            shadow.transform.SetParent(root.transform, false);
            shadow.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            float shadowWidth = data.visualScale * (data.domain == EntityDomain.AirUnit ? 0.56f : 0.68f);
            float shadowHeight = data.visualScale * (data.domain == EntityDomain.AirUnit ? 0.44f : 0.54f);
            shadow.transform.localScale = new Vector3(shadowWidth, shadowHeight, 1f);
            SpriteRenderer shadowSr = shadow.AddComponent<SpriteRenderer>();
            shadowSr.sprite = groundShadowSprite;
            shadowSr.color = new Color(1f, 1f, 1f, data.domain == EntityDomain.AirUnit ? 0.62f : 0.80f);
            shadowSr.sortingOrder = 40;

            // Team ring under unit (crisp halo oval grounded on the arena floor)
            GameObject ring = new GameObject("TeamRing");
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.24f, 0f);
            ring.transform.localScale = new Vector3(data.visualScale * 1.06f, data.visualScale * 0.82f, 1f);
            SpriteRenderer ringSr = ring.AddComponent<SpriteRenderer>();
            ringSr.sprite = ringSprite;
            ringSr.sortingOrder = 41;

            // Body sprite (feet mathematically anchored onto the grounded shadow at y = -0.24; animated independently in UnitAnimator)
            bool isAirUnit = data.domain == EntityDomain.AirUnit;
            float bodyBaseY = isAirUnit ? 0.18f : (-0.24f + 0.55f * data.visualScale);
            GameObject body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, bodyBaseY, 0f);
            body.transform.localScale = Vector3.one * data.visualScale;
            SpriteRenderer bodySr = body.AddComponent<SpriteRenderer>();
            bodySr.sprite = data.walkFrame0;
            bodySr.sortingOrder = isAirUnit ? 1380 : 800;

            // World-space HP bar floating cleanly above unit head (with delayed white/gold damage trail!)
            float hpOffsetY = isAirUnit
                ? (bodyBaseY + 0.38f + data.visualScale * 0.60f)
                : (bodyBaseY + data.visualScale * 0.62f);
            (GameObject hpRoot, Transform hpFill, Transform hpTrail) = CreateWorldHpBar(root.transform, whiteSprite,
                offsetY: hpOffsetY, width: 0.74f, height: 0.11f,
                fillColor: new Color(0.28f, 0.92f, 0.38f));

            Health hp = root.AddComponent<Health>();
            hp.BindHpBar(hpRoot, hpFill, null, hpTrail);
            root.AddComponent<UnitMovement>();
            root.AddComponent<UnitCombat>();
            root.AddComponent<UnitAnimator>();
            Unit unit = root.AddComponent<Unit>();

            // Assign private serialized fields via SerializedObject
            SerializedObject soUnit = new SerializedObject(unit);
            soUnit.FindProperty("unitData").objectReferenceValue = data;
            soUnit.FindProperty("bodyRenderer").objectReferenceValue = bodySr;
            soUnit.FindProperty("teamRingRenderer").objectReferenceValue = ringSr;
            soUnit.FindProperty("shadowRenderer").objectReferenceValue = shadowSr;
            soUnit.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject soHp = new SerializedObject(hp);
            soHp.FindProperty("spriteRenderer").objectReferenceValue = bodySr;
            soHp.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static (GameObject root, Transform fill, Transform trail) CreateWorldHpBar(
            Transform parent, Sprite whiteSprite, float offsetY, float width, float height, Color fillColor)
        {
            GameObject barRoot = new GameObject("HpBar");
            barRoot.transform.SetParent(parent, false);
            barRoot.transform.localPosition = new Vector3(0f, offsetY, 0f);
            barRoot.transform.localScale = new Vector3(width, height, 1f);

            GameObject bg = new GameObject("Bg");
            bg.transform.SetParent(barRoot.transform, false);
            bg.transform.localScale = new Vector3(1.08f, 1.35f, 1f);
            SpriteRenderer bgSr = bg.AddComponent<SpriteRenderer>();
            bgSr.sprite = whiteSprite;
            bgSr.color = new Color(0.08f, 0.08f, 0.10f, 0.90f);
            bgSr.sortingOrder = 1720;

            GameObject trail = new GameObject("DamageTrail");
            trail.transform.SetParent(barRoot.transform, false);
            SpriteRenderer trailSr = trail.AddComponent<SpriteRenderer>();
            trailSr.sprite = whiteSprite;
            trailSr.color = new Color(1f, 0.92f, 0.50f, 0.95f);
            trailSr.sortingOrder = 1722;

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(barRoot.transform, false);
            SpriteRenderer fillSr = fill.AddComponent<SpriteRenderer>();
            fillSr.sprite = whiteSprite;
            fillSr.color = fillColor;
            fillSr.sortingOrder = 1725;

            return (barRoot, fill.transform, trail.transform);
        }

        private static UnitData CreateOrUpdateUnitData(
            string assetName, string unitName, EntityDomain domain, TargetMask targets,
            float maxHp, float damage, float moveSpeed, float attackRange, float detectionRange,
            float cooldown, float radius, bool isRanged, float projSpeed, GameObject projPrefab,
            string spritePrefix, float scale)
        {
            string path = $"Assets/ScriptableObjects/{assetName}.asset";
            UnitData data = AssetDatabase.LoadAssetAtPath<UnitData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<UnitData>();
                AssetDatabase.CreateAsset(data, path);
            }

            data.unitName = unitName;
            data.domain = domain;
            data.validTargets = targets;
            data.maxHp = maxHp;
            data.damage = damage;
            data.moveSpeed = moveSpeed;
            data.attackRange = attackRange;
            data.detectionRange = detectionRange;
            data.attackCooldown = cooldown;
            data.collisionRadius = radius;
            data.isRanged = isRanged;
            data.projectileSpeed = projSpeed;
            data.projectilePrefab = projPrefab;

            data.walkFrames = LoadFrameSequence($"Assets/Art/Units/{spritePrefix}_Walk", 4);
            data.attackFrames = LoadFrameSequence($"Assets/Art/Units/{spritePrefix}_Attack", 4);
            data.enemyWalkFrames = LoadFrameSequence($"Assets/Art/Units/{spritePrefix}_Red_Walk", 4);
            data.enemyAttackFrames = LoadFrameSequence($"Assets/Art/Units/{spritePrefix}_Red_Attack", 4);

            data.walkFrame0 = data.walkFrames.Length > 0 ? data.walkFrames[0] : LoadSprite($"Assets/Art/Units/{spritePrefix}_Walk0.png");
            data.walkFrame1 = data.walkFrames.Length > 1 ? data.walkFrames[1] : LoadSprite($"Assets/Art/Units/{spritePrefix}_Walk1.png");
            data.attackFrame = data.attackFrames.Length > 2 ? data.attackFrames[2] : LoadSprite($"Assets/Art/Units/{spritePrefix}_Attack.png");
            data.enemyWalkFrame0 = data.enemyWalkFrames.Length > 0 ? data.enemyWalkFrames[0] : LoadSprite($"Assets/Art/Units/{spritePrefix}_Red_Walk0.png");
            data.enemyWalkFrame1 = data.enemyWalkFrames.Length > 1 ? data.enemyWalkFrames[1] : LoadSprite($"Assets/Art/Units/{spritePrefix}_Red_Walk1.png");
            data.enemyAttackFrame = data.enemyAttackFrames.Length > 2 ? data.enemyAttackFrames[2] : LoadSprite($"Assets/Art/Units/{spritePrefix}_Red_Attack.png");
            data.visualScale = scale;

            EditorUtility.SetDirty(data);
            return data;
        }

        private static Sprite[] LoadFrameSequence(string pathPrefix, int count)
        {
            var list = new List<Sprite>(count);
            for (int i = 0; i < count; i++)
            {
                Sprite s = LoadSprite($"{pathPrefix}{i}.png");
                if (s != null)
                    list.Add(s);
            }
            return list.ToArray();
        }

        private static CardData CreateOrUpdateUnitCard(
            string assetName, string title, string tag, int cost, string iconPath, Color accent,
            GameObject unitPrefab, UnitData unitData, int spawnCount = 1)
        {
            string path = $"Assets/ScriptableObjects/{assetName}.asset";
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (card == null)
            {
                card = ScriptableObject.CreateInstance<CardData>();
                AssetDatabase.CreateAsset(card, path);
            }

            card.cardName = title;
            card.shortTag = tag;
            card.cardKind = CardKind.Unit;
            card.energyCost = cost;
            card.icon = LoadSprite(iconPath);
            card.accentColor = accent;
            card.unitPrefab = unitPrefab;
            card.unitData = unitData;
            card.spawnCount = spawnCount;
            EditorUtility.SetDirty(card);
            return card;
        }

        private static CardData CreateOrUpdateSpellCard(
            string assetName, string title, string tag, int cost, CardKind kind, string iconPath, Color accent,
            float radius, float power, float duration, float buildingMult)
        {
            string path = $"Assets/ScriptableObjects/{assetName}.asset";
            CardData card = AssetDatabase.LoadAssetAtPath<CardData>(path);
            if (card == null)
            {
                card = ScriptableObject.CreateInstance<CardData>();
                AssetDatabase.CreateAsset(card, path);
            }

            card.cardName = title;
            card.shortTag = tag;
            card.cardKind = kind;
            card.energyCost = cost;
            card.icon = LoadSprite(iconPath);
            card.accentColor = accent;
            card.spellRadius = radius;
            card.spellPower = power;
            card.spellDuration = duration;
            card.buildingDamageMultiplier = buildingMult;
            EditorUtility.SetDirty(card);
            return card;
        }

        private static void BuildScene(
            List<CardData> deck, GameObject arrowProj, GameObject boltProj,
            Sprite whiteSprite, Sprite glowSprite, Sprite ringSprite, Sprite fireballProjSprite, Sprite arrowProjSprite,
            Sprite slashArcSprite, Sprite dustPuffSprite)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Camera: classic single-frame Clash Royale framing (Arena + bottom card deck)
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7.8f;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camObj.transform.position = new Vector3(0f, -1.05f, -10f);
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<CameraShake>();
            EnablePostProcessing(camObj);

            // Widescreen outer valley framing backdrop (prevents bare empty margins on 16:9 desktops; swaps with the arena theme)
            Sprite outerBgSprite = LoadSprite("Assets/Art/Arena/Arena_OuterBg.png");
            Sprite frozenOuterSprite = LoadSprite("Assets/Art/Arena/Arena_OuterBg_Frozen.png");
            SpriteRenderer outerBgRenderer = null;
            if (outerBgSprite != null)
            {
                GameObject outerBg = new GameObject("ArenaOuterBackground");
                outerBg.transform.position = new Vector3(0f, -1.05f, 0f);
                outerBg.transform.localScale = new Vector3(1.52f, 1.52f, 1f);
                SpriteRenderer outerSr = outerBg.AddComponent<SpriteRenderer>();
                outerSr.sprite = outerBgSprite;
                outerSr.sortingOrder = -15;
                outerBgRenderer = outerSr;
            }

            // Arena Background (8.8 x 12.4 units) + river shimmer, water foam, 3D braziers, waving 3D banners, stands & live Royal/Frozen switcher
            Sprite royalArenaSprite = LoadSprite("Assets/Art/Arena/Arena_Bg.png");
            Sprite frozenArenaSprite = LoadSprite("Assets/Art/Arena/Arena_Bg_Frozen.png");
            GameObject arenaBg = new GameObject("ArenaBackground");
            SpriteRenderer arenaSr = arenaBg.AddComponent<SpriteRenderer>();
            arenaSr.sprite = royalArenaSprite;
            arenaSr.sortingOrder = -10;
            ArenaAmbient ambient = arenaBg.AddComponent<ArenaAmbient>();
            ambient.Initialize(
                LoadSprite("Assets/Art/VFX/VFX_Shimmer.png"),
                glowSprite,
                LoadSprite("Assets/Art/Arena/Banner_Blue.png"),
                LoadSprite("Assets/Art/Arena/Banner_Red.png"),
                LoadSprite("Assets/Art/Arena/Arena_Stands.png"),
                LoadSprite("Assets/Art/Arena/Arena_Brazier.png"),
                LoadSprite("Assets/Art/VFX/VFX_WaterFoam.png"),
                royalArenaSprite,
                frozenArenaSprite,
                outerBgRenderer,
                outerBgSprite,
                frozenOuterSprite);

            // Player Spawn Zone Overlay (shown when a unit card is selected)
            GameObject spawnOverlay = new GameObject("PlayerSpawnZoneOverlay");
            spawnOverlay.transform.position = new Vector3(0f, -3.2f, 0f);
            spawnOverlay.transform.localScale = new Vector3(8.2f, 5.3f, 1f);
            SpriteRenderer spawnSr = spawnOverlay.AddComponent<SpriteRenderer>();
            spawnSr.sprite = whiteSprite;
            spawnSr.color = new Color(0.22f, 0.85f, 0.45f, 0.14f);
            spawnSr.sortingOrder = 0;

            GameObject boundaryLine = new GameObject("DeployBoundaryLine");
            boundaryLine.transform.SetParent(spawnOverlay.transform, false);
            boundaryLine.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            boundaryLine.transform.localScale = new Vector3(1f, 0.014f, 1f);
            SpriteRenderer bLineSr = boundaryLine.AddComponent<SpriteRenderer>();
            bLineSr.sprite = whiteSprite;
            bLineSr.color = new Color(0.36f, 1f, 0.58f, 0.72f);
            bLineSr.sortingOrder = 1;
            spawnOverlay.SetActive(false);

            // Dynamic Territory Pocket Overlays (tight flank pockets: x in [-4.10,-1.05] / [1.05,4.10], y in ±[0.55,3.05])
            Sprite zoneFrameSprite = LoadSprite("Assets/Art/VFX/VFX_ZoneFrame.png") ?? whiteSprite;
            Vector2 pocketSize = new Vector2(3.05f, 2.50f);
            GameObject pUnlockL = CreateZoneOverlay("PlayerUnlockedLeftAimOverlay", new Vector3(-2.575f, 1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(0.22f, 0.96f, 0.50f, 0.42f), 2);
            GameObject pUnlockR = CreateZoneOverlay("PlayerUnlockedRightAimOverlay", new Vector3(2.575f, 1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(0.22f, 0.96f, 0.50f, 0.42f), 2);
            GameObject eLockL = CreateZoneOverlay("EnemyLockedLeftAimOverlay", new Vector3(-2.575f, 1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(0.95f, 0.24f, 0.24f, 0.22f), 1);
            GameObject eLockR = CreateZoneOverlay("EnemyLockedRightAimOverlay", new Vector3(2.575f, 1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(0.95f, 0.24f, 0.24f, 0.22f), 1);
            GameObject pCapL = CreateZoneOverlay("PlayerCapturedLeftVisual", new Vector3(-2.575f, 1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(0.24f, 0.72f, 1.0f, 0.24f), -2);
            GameObject pCapR = CreateZoneOverlay("PlayerCapturedRightVisual", new Vector3(2.575f, 1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(0.24f, 0.72f, 1.0f, 0.24f), -2);
            GameObject eCapL = CreateZoneOverlay("EnemyCapturedLeftVisual", new Vector3(-2.575f, -1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(1.0f, 0.28f, 0.28f, 0.24f), -2);
            GameObject eCapR = CreateZoneOverlay("EnemyCapturedRightVisual", new Vector3(2.575f, -1.80f, 0f),
                pocketSize, zoneFrameSprite, new Color(1.0f, 0.28f, 0.28f, 0.24f), -2);

            // Cursor Placement Preview Ring
            GameObject cursorRingObj = new GameObject("CursorPreviewRing");
            SpriteRenderer cursorRingSr = cursorRingObj.AddComponent<SpriteRenderer>();
            cursorRingSr.sprite = ringSprite;
            cursorRingSr.sortingOrder = 1960;
            cursorRingObj.SetActive(false);

            // Waypoints
            GameObject wpRoot = new GameObject("Waypoints");
            Transform[] pLeftWps = CreateWaypointChain(wpRoot.transform, "PlayerLeft", new[]
            {
                new Vector3(-2.35f, -0.6f, 0f),
                new Vector3(-2.35f, 0.0f, 0f),
                new Vector3(-2.35f, 3.1f, 0f),
                new Vector3(0.0f, 4.72f, 0f)
            });
            Transform[] pRightWps = CreateWaypointChain(wpRoot.transform, "PlayerRight", new[]
            {
                new Vector3(2.35f, -0.6f, 0f),
                new Vector3(2.35f, 0.0f, 0f),
                new Vector3(2.35f, 3.1f, 0f),
                new Vector3(0.0f, 4.72f, 0f)
            });
            Transform[] eLeftWps = CreateWaypointChain(wpRoot.transform, "EnemyLeft", new[]
            {
                new Vector3(-2.35f, 0.6f, 0f),
                new Vector3(-2.35f, 0.0f, 0f),
                new Vector3(-2.35f, -3.1f, 0f),
                new Vector3(0.0f, -4.72f, 0f)
            });
            Transform[] eRightWps = CreateWaypointChain(wpRoot.transform, "EnemyRight", new[]
            {
                new Vector3(2.35f, 0.6f, 0f),
                new Vector3(2.35f, 0.0f, 0f),
                new Vector3(2.35f, -3.1f, 0f),
                new Vector3(0.0f, -4.72f, 0f)
            });

            // 6 Structures (3 Player, 3 Enemy — Main Fortresses start dormant and deploy siege cannons on activation!)
            Sprite fortBlue = LoadSprite("Assets/Art/Structures/Fortress_Blue.png");
            Sprite fortBlueActive = LoadSprite("Assets/Art/Structures/Fortress_Blue_Active.png");
            Sprite fortRed = LoadSprite("Assets/Art/Structures/Fortress_Red.png");
            Sprite fortRedActive = LoadSprite("Assets/Art/Structures/Fortress_Red_Active.png");
            Sprite towerBlue = LoadSprite("Assets/Art/Structures/Tower_Blue.png");
            Sprite towerRed = LoadSprite("Assets/Art/Structures/Tower_Red.png");
            Sprite ruins = LoadSprite("Assets/Art/Structures/Structure_Ruins.png");

            GameObject structuresRoot = new GameObject("Structures");
            Tower pFort = CreateStructure(structuresRoot.transform, "PlayerFortress", Team.Player, true, Lane.Left,
                new Vector3(0f, -4.72f, 0f), 3000f, 3.55f, 84f, 0.90f, boltProj, fortBlue, ruins, whiteSprite, fortBlueActive);
            Tower pLeft = CreateStructure(structuresRoot.transform, "PlayerLeftTower", Team.Player, false, Lane.Left,
                new Vector3(-2.35f, -3.1f, 0f), 1500f, 3.15f, 66f, 0.90f, arrowProj, towerBlue, ruins, whiteSprite);
            Tower pRight = CreateStructure(structuresRoot.transform, "PlayerRightTower", Team.Player, false, Lane.Right,
                new Vector3(2.35f, -3.1f, 0f), 1500f, 3.15f, 66f, 0.90f, arrowProj, towerBlue, ruins, whiteSprite);

            Tower eFort = CreateStructure(structuresRoot.transform, "EnemyFortress", Team.Enemy, true, Lane.Left,
                new Vector3(0f, 4.72f, 0f), 3000f, 3.55f, 84f, 0.90f, boltProj, fortRed, ruins, whiteSprite, fortRedActive);
            Tower eLeft = CreateStructure(structuresRoot.transform, "EnemyLeftTower", Team.Enemy, false, Lane.Left,
                new Vector3(-2.35f, 3.1f, 0f), 1500f, 3.15f, 66f, 0.90f, arrowProj, towerRed, ruins, whiteSprite);
            Tower eRight = CreateStructure(structuresRoot.transform, "EnemyRightTower", Team.Enemy, false, Lane.Right,
                new Vector3(2.35f, 3.1f, 0f), 1500f, 3.15f, 66f, 0.90f, arrowProj, towerRed, ruins, whiteSprite);

            // Managers
            GameObject gmObj = new GameObject("GameManager");
            GameManager gm = gmObj.AddComponent<GameManager>();
            EnergySystem pEnergy = gmObj.AddComponent<EnergySystem>();
            CardSystem pDeck = gmObj.AddComponent<CardSystem>();
            pDeck.SetStartingDeck(deck);

            GameObject aiObj = new GameObject("AIPlayer");
            EnergySystem eEnergy = aiObj.AddComponent<EnergySystem>();
            CardSystem eDeck = aiObj.AddComponent<CardSystem>();
            eDeck.SetStartingDeck(deck);
            AIController aiCtrl = aiObj.AddComponent<AIController>();

            gm.WireReferences(pEnergy, eEnergy, pDeck, eDeck, aiCtrl,
                pFort, pLeft, pRight, eFort, eLeft, eRight,
                pLeftWps, pRightWps, eLeftWps, eRightWps);

            // AudioManager
            GameObject audioObj = new GameObject("AudioManager");
            AudioSource musicSrc = audioObj.AddComponent<AudioSource>();
            AudioSource sfxSrc = audioObj.AddComponent<AudioSource>();
            musicSrc.playOnAwake = false;
            sfxSrc.playOnAwake = false;
            AudioManager audioMgr = audioObj.AddComponent<AudioManager>();
            audioMgr.ConfigureClips(
                musicSrc, sfxSrc,
                LoadAudio("Assets/Audio/bgm_battle.wav"),
                LoadAudio("Assets/Audio/bgm_intense.wav"),
                LoadAudio("Assets/Audio/sfx_card_play.wav"),
                LoadAudio("Assets/Audio/sfx_melee.wav"),
                LoadAudio("Assets/Audio/sfx_ranged.wav"),
                LoadAudio("Assets/Audio/sfx_fireball.wav"),
                LoadAudio("Assets/Audio/sfx_heal.wav"),
                LoadAudio("Assets/Audio/sfx_tower_destroy.wav"),
                LoadAudio("Assets/Audio/sfx_victory.wav"),
                LoadAudio("Assets/Audio/sfx_defeat.wav"),
                LoadAudio("Assets/Audio/sfx_double_energy.wav"),
                LoadAudio("Assets/Audio/sfx_tick.wav"),
                LoadAudio("Assets/Audio/sfx_golem_smash.wav"),
                LoadAudio("Assets/Audio/sfx_fortress_destroy.wav"),
                LoadAudio("Assets/Audio/sfx_hit_impact.wav"),
                LoadAudio("Assets/Audio/sfx_knight_slash.wav"),
                LoadAudio("Assets/Audio/sfx_archer_bow.wav"),
                LoadAudio("Assets/Audio/sfx_musketeer_shot.wav"),
                LoadAudio("Assets/Audio/sfx_minion_spit.wav"),
                LoadAudio("Assets/Audio/sfx_fortress_cannon.wav"),
                LoadAudio("Assets/Audio/sfx_deploy_knight.wav"),
                LoadAudio("Assets/Audio/sfx_deploy_heavy.wav"),
                LoadAudio("Assets/Audio/sfx_deploy_ranged.wav"),
                LoadAudio("Assets/Audio/sfx_deploy_air.wav"),
                LoadAudio("Assets/Audio/sfx_unit_death.wav"),
                LoadAudio("Assets/Audio/sfx_fireball_launch.wav"),
                LoadAudio("Assets/Audio/sfx_arrows_volley.wav"),
                LoadAudio("Assets/Audio/sfx_ui_click.wav"),
                LoadAudio("Assets/Audio/sfx_card_select.wav"),
                LoadAudio("Assets/Audio/sfx_ui_error.wav"),
                LoadAudio("Assets/Audio/sfx_horn_start.wav"),
                LoadAudio("Assets/Audio/sfx_crown.wav"));

            // VFXManager
            GameObject vfxObj = new GameObject("VFXManager");
            VFXManager vfxMgr = vfxObj.AddComponent<VFXManager>();
            vfxMgr.ConfigureSprites(
                glowSprite, ringSprite, fireballProjSprite, arrowProjSprite,
                slashArcSprite, dustPuffSprite,
                LoadSprite("Assets/Art/VFX/VFX_Rubble.png"),
                LoadSprite("Assets/Art/VFX/UI_Crown_Gold.png"),
                LoadSprite("Assets/Art/VFX/VFX_DeployRing.png"));

            // EventSystem (New Input System!)
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            // Build UI Canvas
            BuildCanvasUI(deck, whiteSprite, spawnOverlay, cursorRingSr,
                pUnlockL, pUnlockR, eLockL, eLockR, pCapL, pCapR, eCapL, eCapR);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }

        private const string VolumeProfilePath = "Assets/Settings/ArcaneVolumeProfile.asset";

        /// <summary>
        /// Turns on URP post-processing on the camera and creates a global Volume with a subtle Bloom (only the brightest
        /// glows bloom), a light Vignette and a touch of contrast/saturation for a richer, less flat picture.
        /// </summary>
        private static void EnablePostProcessing(GameObject camObj)
        {
            var camData = camObj.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (camData == null)
                camData = camObj.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(VolumeProfilePath) != null)
                AssetDatabase.DeleteAsset(VolumeProfilePath);

            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(0.96f);
            bloom.intensity.Override(0.18f);
            bloom.scatter.Override(0.52f);

            var color = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            color.postExposure.Override(0.06f);
            color.saturation.Override(5f);

            for (int i = 0; i < profile.components.Count; i++)
                AssetDatabase.AddObjectToAsset(profile.components[i], profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volObj = new GameObject("PostProcessVolume");
            var vol = volObj.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
        }

        private static Transform[] CreateWaypointChain(Transform parent, string name, Vector3[] points)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            Transform[] arr = new Transform[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                GameObject wp = new GameObject($"WP_{i}");
                wp.transform.SetParent(group.transform, false);
                wp.transform.position = points[i];
                arr[i] = wp.transform;
            }
            return arr;
        }

        private static Tower CreateStructure(
            Transform parent, string name, Team team, bool isFortress, Lane lane, Vector3 pos,
            float maxHp, float range, float dmg, float cooldown, GameObject boltProj,
            Sprite intact, Sprite ruins, Sprite whiteSprite, Sprite activeFortress = null)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            visual.transform.localScale = Vector3.one * (isFortress ? 1.05f : 0.94f);
            SpriteRenderer sr = visual.AddComponent<SpriteRenderer>();
            sr.sprite = intact;
            sr.sortingOrder = 5;

            // Progressive damage stone crack overlay (fades in below 68% and 35% HP)
            Sprite cracksSprite = LoadSprite("Assets/Art/VFX/VFX_Cracks.png");
            SpriteRenderer crackSr = null;
            if (cracksSprite != null)
            {
                GameObject crackObj = new GameObject("CrackOverlay");
                crackObj.transform.SetParent(visual.transform, false);
                crackObj.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                crackObj.transform.localScale = Vector3.one * (isFortress ? 1.15f : 0.92f);
                crackSr = crackObj.AddComponent<SpriteRenderer>();
                crackSr.sprite = cracksSprite;
                crackSr.sortingOrder = 7;
                crackSr.enabled = false;
            }

            Color barColor = team == Team.Player
                ? new Color(0.24f, 0.72f, 1f)
                : new Color(1f, 0.34f, 0.34f);

            float barOffsetY = isFortress ? (team == Team.Enemy ? 0.90f : 1.02f) : 0.84f;
            GameObject hpContainer = new GameObject("HpBarContainer");
            hpContainer.transform.SetParent(go.transform, false);
            hpContainer.transform.localPosition = new Vector3(0f, barOffsetY, 0f);

            (GameObject hpVisualRoot, Transform hpFill, Transform hpTrail) = CreateWorldHpBar(
                hpContainer.transform, whiteSprite,
                offsetY: 0f,
                width: isFortress ? 1.55f : 1.15f,
                height: 0.16f,
                fillColor: barColor);

            Sprite hpFrameSprite = LoadSprite("Assets/Art/UI/UI_Hp_Frame.png");
            GameObject hpTextBg = new GameObject("HpTextBg");
            hpTextBg.transform.SetParent(hpContainer.transform, false);
            hpTextBg.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            SpriteRenderer hpTextBgSr = hpTextBg.AddComponent<SpriteRenderer>();
            float badgeW = isFortress ? 1.44f : 1.34f;
            float badgeH = isFortress ? 0.44f : 0.42f;
            if (hpFrameSprite != null)
            {
                hpTextBgSr.sprite = hpFrameSprite;
                hpTextBgSr.drawMode = SpriteDrawMode.Sliced;
                hpTextBgSr.size = new Vector2(badgeW, badgeH);
                hpTextBg.transform.localScale = Vector3.one;
                hpTextBgSr.color = new Color(0.92f, 0.94f, 1f, 0.97f);
            }
            else
            {
                hpTextBg.transform.localScale = new Vector3(badgeW, badgeH, 1f);
                hpTextBgSr.sprite = whiteSprite;
                hpTextBgSr.color = new Color(0.05f, 0.06f, 0.12f, 0.92f);
            }
            hpTextBgSr.sortingOrder = 1730;

            GameObject hpTextObj = new GameObject("HpValueText");
            hpTextObj.transform.SetParent(hpContainer.transform, false);
            hpTextObj.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            TextMeshPro hpTmp = hpTextObj.AddComponent<TextMeshPro>();
            if (cachedSdfFont != null) hpTmp.font = cachedSdfFont;
            if (cachedWorldSdfMat != null) hpTmp.fontSharedMaterial = cachedWorldSdfMat;
            hpTmp.fontSize = 2.55f;
            hpTmp.fontStyle = FontStyles.Normal;
            hpTmp.characterSpacing = 2.0f;
            hpTmp.extraPadding = true;
            hpTmp.alignment = TextAlignmentOptions.Center;
            hpTmp.textWrappingMode = TextWrappingModes.NoWrap;
            hpTmp.color = new Color(0.98f, 0.99f, 1f, 1f);
            hpTmp.sortingOrder = 1735;
            hpTmp.rectTransform.sizeDelta = new Vector2(badgeW, badgeH);

            Health hp = go.AddComponent<Health>();
            hp.BindHpBar(hpContainer, hpFill, hpTmp, hpTrail);
            SerializedObject soHp = new SerializedObject(hp);
            soHp.FindProperty("spriteRenderer").objectReferenceValue = sr;
            soHp.ApplyModifiedPropertiesWithoutUndo();

            Tower tower = go.AddComponent<Tower>();
            if (crackSr != null)
            {
                SerializedObject soTower = new SerializedObject(tower);
                soTower.FindProperty("crackOverlay").objectReferenceValue = crackSr;
                soTower.ApplyModifiedPropertiesWithoutUndo();
            }
            tower.Configure(team, isFortress, lane, maxHp, range, dmg, cooldown, boltProj, intact, ruins, activeFortress);
            return tower;
        }

        private static GameObject CreateZoneOverlay(
            string name, Vector3 pos, Vector2 size, Sprite frameSprite, Color tint, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.position = pos;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frameSprite;
            sr.color = tint;
            sr.sortingOrder = sortingOrder;
            if (frameSprite != null && frameSprite.border.sqrMagnitude > 0.01f)
            {
                sr.drawMode = SpriteDrawMode.Sliced;
                sr.size = size;
            }
            else
            {
                go.transform.localScale = new Vector3(size.x, size.y, 1f);
            }
            go.SetActive(false);
            return go;
        }

        private static void BuildCanvasUI(
            List<CardData> deck, Sprite whiteSprite, GameObject spawnOverlay, SpriteRenderer cursorRing,
            GameObject pUnlockL, GameObject pUnlockR, GameObject eLockL, GameObject eLockR,
            GameObject pCapL, GameObject pCapR, GameObject eCapL, GameObject eCapR)
        {
            TMP_FontAsset font = cachedSdfFont;

            GameObject canvasObj = new GameObject("Canvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720f, 1280f);
            scaler.matchWidthOrHeight = 1.0f;
            canvasObj.AddComponent<GraphicRaycaster>();

            UIManager ui = canvasObj.AddComponent<UIManager>();

            // Single unified Clash Royale frame matching the 9:16 arena + deck proportions at any screen aspect
            GameObject gameFrame = CreateUIObject("GameFrame", canvasObj.transform);
            RectTransform frameRect = gameFrame.GetComponent<RectTransform>();
            frameRect.anchorMin = Vector2.zero;
            frameRect.anchorMax = Vector2.one;
            frameRect.offsetMin = Vector2.zero;
            frameRect.offsetMax = Vector2.zero;
            AspectRatioFitter fitter = gameFrame.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 9f / 16f;

            Sprite elixirDropSprite = LoadSprite("Assets/Art/VFX/UI_ElixirDrop.png");
            Sprite goldCrownSprite = LoadSprite("Assets/Art/VFX/UI_Crown_Gold.png");
            Sprite darkCrownSprite = LoadSprite("Assets/Art/VFX/UI_Crown_Dark.png");
            Sprite redShieldSprite = LoadSprite("Assets/Art/VFX/UI_Shield_Red.png");
            Sprite pauseIconSprite = LoadSprite("Assets/Art/VFX/UI_PauseIcon.png");
            Sprite audioOnSprite = LoadSprite("Assets/Art/VFX/UI_AudioOn.png");
            Sprite audioOffSprite = LoadSprite("Assets/Art/VFX/UI_AudioOff.png");
            Sprite uiTowerBlueSprite = LoadSprite("Assets/Art/VFX/UI_Tower_Blue.png");
            Sprite uiTowerRedSprite = LoadSprite("Assets/Art/VFX/UI_Tower_Red.png");
            Sprite uiTowerRuinsSprite = LoadSprite("Assets/Art/VFX/UI_Tower_Ruins.png");
            Sprite otVignetteSprite = LoadSprite("Assets/Art/VFX/UI_OvertimeVignette.png");

            Sprite uiFrameBevel = LoadSprite("Assets/Art/UI/UI_Frame_Bevel.png") ?? whiteSprite;
            Sprite uiDockFrame = LoadSprite("Assets/Art/UI/UI_Dock_Frame.png") ?? whiteSprite;
            Sprite uiCardBack = LoadSprite("Assets/Art/UI/UI_Card_Back.png") ?? whiteSprite;
            Sprite uiCardGlow = LoadSprite("Assets/Art/UI/UI_Card_Glow.png") ?? whiteSprite;
            Sprite uiBtnBlue = LoadSprite("Assets/Art/UI/UI_Button_Blue.png") ?? whiteSprite;
            Sprite uiBtnGold = LoadSprite("Assets/Art/UI/UI_Button_Gold.png") ?? whiteSprite;
            Sprite uiBarHousing = LoadSprite("Assets/Art/UI/UI_Bar_Housing.png") ?? whiteSprite;
            Sprite uiElixirFill = LoadSprite("Assets/Art/UI/UI_ElixirFill.png") ?? whiteSprite;
            Sprite uiHpFrame = LoadSprite("Assets/Art/UI/UI_Hp_Frame.png") ?? whiteSprite;
            Sprite uiBannerRibbon = LoadSprite("Assets/Art/UI/UI_Banner_Ribbon.png") ?? whiteSprite;

            // OVERTIME SCREEN VIGNETTE (underneath HUD)
            GameObject otVigObj = CreateUIObject("OvertimeVignette", gameFrame.transform);
            otVigObj.transform.SetAsFirstSibling();
            RectTransform otRt = otVigObj.GetComponent<RectTransform>();
            otRt.anchorMin = Vector2.zero;
            otRt.anchorMax = Vector2.one;
            otRt.offsetMin = Vector2.zero;
            otRt.offsetMax = Vector2.zero;
            Image otVignetteImg = otVigObj.AddComponent<Image>();
            otVignetteImg.sprite = otVignetteSprite ?? whiteSprite;
            otVignetteImg.color = new Color(1f, 0.42f, 0.22f, 0.55f);
            otVignetteImg.raycastTarget = false;
            otVigObj.SetActive(false);

            // TOP-LEFT CORNER (0.014..0.382 — strictly clear of Enemy Fortress badge at 0.40..0.60)
            GameObject oppPill = CreateUIObject("OpponentBadge", gameFrame.transform);
            RectTransform oppRect = oppPill.GetComponent<RectTransform>();
            oppRect.anchorMin = new Vector2(0.014f, 0.930f);
            oppRect.anchorMax = new Vector2(0.382f, 0.988f);
            oppRect.offsetMin = Vector2.zero;
            oppRect.offsetMax = Vector2.zero;
            SetSlicedImage(oppPill.AddComponent<Image>(), uiFrameBevel, Color.white);

            GameObject shieldObj = CreateUIObject("OpponentShield", oppPill.transform);
            RectTransform shRt = shieldObj.GetComponent<RectTransform>();
            shRt.anchorMin = new Vector2(0.04f, 0.14f);
            shRt.anchorMax = new Vector2(0.22f, 0.86f);
            shRt.offsetMin = Vector2.zero;
            shRt.offsetMax = Vector2.zero;
            Image shieldImg = shieldObj.AddComponent<Image>();
            shieldImg.sprite = redShieldSprite;
            shieldImg.preserveAspect = true;
            shieldImg.raycastTarget = false;

            TMP_Text oppNameTmp = CreateUIText("OpponentName", oppPill.transform, font, 22, TextAnchor.MiddleLeft,
                new Color(0.97f, 0.98f, 1f), new Vector2(0.24f, 0.08f), new Vector2(0.95f, 0.92f), Vector2.zero, Vector2.zero);
            oppNameTmp.characterSpacing = 1.6f;
            oppNameTmp.text = "AI OPPONENT";

            // TOP-RIGHT-CENTER (0.625..0.692 — strictly clear of Fortress 0.40..0.60 & Clock 0.700..0.986): Stacked Mute & Pause
            GameObject muteBtnObj = CreateUIObject("MuteButton", gameFrame.transform);
            RectTransform mbRt = muteBtnObj.GetComponent<RectTransform>();
            mbRt.anchorMin = new Vector2(0.625f, 0.940f);
            mbRt.anchorMax = new Vector2(0.692f, 0.988f);
            mbRt.offsetMin = Vector2.zero;
            mbRt.offsetMax = Vector2.zero;
            SetSlicedImage(muteBtnObj.AddComponent<Image>(), uiFrameBevel, Color.white);
            Button muteBtn = muteBtnObj.AddComponent<Button>();

            GameObject muteIconObj = CreateUIObject("MuteIcon", muteBtnObj.transform);
            RectTransform miRt = muteIconObj.GetComponent<RectTransform>();
            miRt.anchorMin = new Vector2(0.20f, 0.20f);
            miRt.anchorMax = new Vector2(0.80f, 0.80f);
            miRt.offsetMin = Vector2.zero;
            miRt.offsetMax = Vector2.zero;
            Image muteIconImg = muteIconObj.AddComponent<Image>();
            muteIconImg.sprite = audioOnSprite;
            muteIconImg.preserveAspect = true;
            muteIconImg.raycastTarget = false;

            GameObject pauseBtnObj = CreateUIObject("PauseButton", gameFrame.transform);
            RectTransform pbRt = pauseBtnObj.GetComponent<RectTransform>();
            pbRt.anchorMin = new Vector2(0.625f, 0.886f);
            pbRt.anchorMax = new Vector2(0.692f, 0.934f);
            pbRt.offsetMin = Vector2.zero;
            pbRt.offsetMax = Vector2.zero;
            SetSlicedImage(pauseBtnObj.AddComponent<Image>(), uiFrameBevel, Color.white);
            Button pauseBtn = pauseBtnObj.AddComponent<Button>();

            GameObject pauseIconObj = CreateUIObject("PauseIcon", pauseBtnObj.transform);
            RectTransform piRt = pauseIconObj.GetComponent<RectTransform>();
            piRt.anchorMin = new Vector2(0.22f, 0.22f);
            piRt.anchorMax = new Vector2(0.78f, 0.78f);
            piRt.offsetMin = Vector2.zero;
            piRt.offsetMax = Vector2.zero;
            Image pauseIconImg = pauseIconObj.AddComponent<Image>();
            pauseIconImg.sprite = pauseIconSprite;
            pauseIconImg.preserveAspect = true;
            pauseIconImg.raycastTarget = false;

            // TOP-RIGHT CORNER: "TIME LEFT" / "OVERTIME" + 03:00 Timer + glossy Elixir 2x badge underneath
            GameObject timerPill = CreateUIObject("TimerPill", gameFrame.transform);
            RectTransform tpRect = timerPill.GetComponent<RectTransform>();
            tpRect.anchorMin = new Vector2(0.700f, 0.916f);
            tpRect.anchorMax = new Vector2(0.986f, 0.988f);
            tpRect.offsetMin = Vector2.zero;
            tpRect.offsetMax = Vector2.zero;
            SetSlicedImage(timerPill.AddComponent<Image>(), uiFrameBevel, Color.white);

            TMP_Text timerModeLabel = CreateUIText("TimeLeftLabel", timerPill.transform, font, 17, TextAnchor.MiddleCenter,
                new Color(1f, 0.88f, 0.36f), new Vector2(0.06f, 0.60f), new Vector2(0.94f, 0.94f), Vector2.zero, Vector2.zero);
            timerModeLabel.characterSpacing = 2.4f;
            timerModeLabel.text = "TIME LEFT";

            TMP_Text timerText = CreateUIText("TimerText", timerPill.transform, font, 36, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0.06f, 0.05f), new Vector2(0.94f, 0.64f), Vector2.zero, Vector2.zero);
            timerText.characterSpacing = 2.0f;
            timerText.text = "03:00";

            GameObject doubleBadge = CreateUIObject("DoubleEnergyBadge", gameFrame.transform);
            RectTransform dbRect = doubleBadge.GetComponent<RectTransform>();
            dbRect.anchorMin = new Vector2(0.830f, 0.848f);
            dbRect.anchorMax = new Vector2(0.984f, 0.912f);
            dbRect.offsetMin = Vector2.zero;
            dbRect.offsetMax = Vector2.zero;
            Image dbBg = doubleBadge.AddComponent<Image>();
            dbBg.sprite = elixirDropSprite;
            dbBg.preserveAspect = true;
            CreateUIText("DoubleText", doubleBadge.transform, font, 22, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 0.06f), new Vector2(1f, 0.74f), Vector2.zero, Vector2.zero).text = "2x";

            // Center-River Heraldic Toast Ribbon ("BATTLE!", "2x ELIXIR!", "3x ELIXIR!") — cleanly over the river, never covers tower HP!
            GameObject toastBanner = CreateUIObject("ToastBanner", gameFrame.transform);
            RectTransform tbRt = toastBanner.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.14f, 0.470f);
            tbRt.anchorMax = new Vector2(0.86f, 0.545f);
            tbRt.offsetMin = Vector2.zero;
            tbRt.offsetMax = Vector2.zero;
            Image tbImg = toastBanner.AddComponent<Image>();
            SetSlicedImage(tbImg, uiBannerRibbon, Color.white);
            tbImg.raycastTarget = false;
            TMP_Text toastText = CreateUIText("ToastText", toastBanner.transform, font, 26, TextAnchor.MiddleCenter,
                new Color(1f, 0.92f, 0.42f), new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f), Vector2.zero, Vector2.zero);

            // BOTTOM DECK DOCK (Royal Blue & Gold Clash-style dock: 0% .. 19.0% height)
            GameObject bottomBar = CreateUIObject("BottomDeckDock", gameFrame.transform);
            RectTransform botRect = bottomBar.GetComponent<RectTransform>();
            botRect.anchorMin = new Vector2(0f, 0f);
            botRect.anchorMax = new Vector2(1f, 0.190f);
            botRect.offsetMin = Vector2.zero;
            botRect.offsetMax = Vector2.zero;
            SetSlicedImage(bottomBar.AddComponent<Image>(), uiDockFrame, Color.white);

            // Bottom-left Next Card Preview (just like Clash Royale!)
            GameObject nextBox = CreateUIObject("NextCardPreview", bottomBar.transform);
            RectTransform nextRect = nextBox.GetComponent<RectTransform>();
            nextRect.anchorMin = new Vector2(0.02f, 0.08f);
            nextRect.anchorMax = new Vector2(0.156f, 0.72f);
            nextRect.offsetMin = Vector2.zero;
            nextRect.offsetMax = Vector2.zero;
            SetSlicedImage(nextBox.AddComponent<Image>(), uiCardBack, Color.white);

            CreateUIText("NextLabel", nextBox.transform, font, 16, TextAnchor.MiddleCenter,
                new Color(1f, 0.90f, 0.44f), new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.96f), Vector2.zero, Vector2.zero).text = "NEXT";

            GameObject nextIconObj = CreateUIObject("NextIcon", nextBox.transform);
            RectTransform niRect = nextIconObj.GetComponent<RectTransform>();
            niRect.anchorMin = new Vector2(0.10f, 0.22f);
            niRect.anchorMax = new Vector2(0.90f, 0.76f);
            niRect.offsetMin = Vector2.zero;
            niRect.offsetMax = Vector2.zero;
            Image nextIconImg = nextIconObj.AddComponent<Image>();
            nextIconImg.preserveAspect = true;

            GameObject nextCostBadge = CreateUIObject("NextCostBadge", nextBox.transform);
            RectTransform ncbRt = nextCostBadge.GetComponent<RectTransform>();
            ncbRt.anchorMin = new Vector2(0.5f, 0.02f);
            ncbRt.anchorMax = new Vector2(0.5f, 0.02f);
            ncbRt.pivot = new Vector2(0.5f, 0f);
            ncbRt.sizeDelta = new Vector2(34f, 34f);
            Image nextCostBg = nextCostBadge.AddComponent<Image>();
            nextCostBg.sprite = elixirDropSprite;
            nextCostBg.preserveAspect = true;
            TMP_Text nextCostText = CreateUIText("NextCost", nextCostBadge.transform, font, 20, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 0.06f), new Vector2(1f, 0.76f), Vector2.zero, Vector2.zero);
            nextCostText.text = "-";

            // 4 Horizontal Card Slots on the right side of bottom dock
            CardSlotUI[] slots = new CardSlotUI[4];
            float startX = 0.172f;
            float slotWidth = 0.190f;
            float gap = 0.013f;
            for (int i = 0; i < 4; i++)
            {
                float minX = startX + i * (slotWidth + gap);
                float maxX = minX + slotWidth;
                slots[i] = CreateCardSlot(bottomBar.transform, i, minX, maxX, 0.245f, 0.94f,
                    whiteSprite, uiCardBack, uiCardGlow, elixirDropSprite, font);
            }

            // Bottom Energy Bar: 10 EQUAL SEGMENTS inside beveled glass housing
            GameObject energyBarBg = CreateUIObject("EnergyBarBg", bottomBar.transform);
            RectTransform ebRect = energyBarBg.GetComponent<RectTransform>();
            ebRect.anchorMin = new Vector2(0.242f, 0.045f);
            ebRect.anchorMax = new Vector2(0.972f, 0.198f);
            ebRect.offsetMin = Vector2.zero;
            ebRect.offsetMax = Vector2.zero;
            SetSlicedImage(energyBarBg.AddComponent<Image>(), uiBarHousing, Color.white);

            HorizontalLayoutGroup hlg = energyBarBg.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(6, 6, 6, 6);
            hlg.spacing = 3f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Image[] segFills = new Image[10];
            for (int seg = 0; seg < 10; seg++)
            {
                GameObject segBg = CreateUIObject($"ElixirSeg_{seg}", energyBarBg.transform);
                Image segBgImg = segBg.AddComponent<Image>();
                segBgImg.sprite = whiteSprite;
                segBgImg.color = new Color(0.11f, 0.12f, 0.20f, 1f);
                segBgImg.raycastTarget = false;

                GameObject segFillObj = CreateUIObject("Fill", segBg.transform);
                RectTransform sfRt = segFillObj.GetComponent<RectTransform>();
                sfRt.anchorMin = Vector2.zero;
                sfRt.anchorMax = Vector2.one;
                sfRt.offsetMin = Vector2.zero;
                sfRt.offsetMax = Vector2.zero;
                Image segFillImg = segFillObj.AddComponent<Image>();
                segFillImg.sprite = uiElixirFill;
                segFillImg.type = Image.Type.Filled;
                segFillImg.fillMethod = Image.FillMethod.Horizontal;
                segFillImg.fillOrigin = 0;
                segFillImg.color = new Color(0.86f, 0.24f, 0.94f, 1f);
                segFillImg.fillAmount = seg < 5 ? 1f : 0f;
                segFillImg.raycastTarget = false;
                segFills[seg] = segFillImg;
            }

            // Energy current number glossy Elixir drop on left of bar
            GameObject dropBadge = CreateUIObject("EnergyDropBadge", bottomBar.transform);
            RectTransform drt = dropBadge.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0.165f, 0.015f);
            drt.anchorMax = new Vector2(0.245f, 0.225f);
            drt.offsetMin = Vector2.zero;
            drt.offsetMax = Vector2.zero;
            Image dropImg = dropBadge.AddComponent<Image>();
            dropImg.sprite = elixirDropSprite;
            dropImg.preserveAspect = true;

            TMP_Text energyValText = CreateUIText("EnergyValueText", dropBadge.transform, font, 30, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 0.06f), new Vector2(1f, 0.76f), Vector2.zero, Vector2.zero);
            energyValText.text = "5";

            GameObject maxPill = CreateUIObject("MaxElixirPill", bottomBar.transform);
            RectTransform mpRt = maxPill.GetComponent<RectTransform>();
            mpRt.anchorMin = new Vector2(0.848f, 0.056f);
            mpRt.anchorMax = new Vector2(0.964f, 0.186f);
            mpRt.offsetMin = Vector2.zero;
            mpRt.offsetMax = Vector2.zero;
            Image mpImg = maxPill.AddComponent<Image>();
            mpImg.sprite = whiteSprite;
            mpImg.color = new Color(0.05f, 0.06f, 0.14f, 0.88f);
            mpImg.raycastTarget = false;

            TMP_Text maxElixirLabel = CreateUIText("MaxElixirLabel", maxPill.transform, font, 17, TextAnchor.MiddleCenter,
                new Color(0.94f, 0.96f, 1f), new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero);
            maxElixirLabel.text = "MAX 10";

            // PAUSE MODAL OVERLAY
            GameObject pausePanel = CreateUIObject("PausePanel", gameFrame.transform);
            RectTransform ppRect = pausePanel.GetComponent<RectTransform>();
            ppRect.anchorMin = Vector2.zero;
            ppRect.anchorMax = Vector2.one;
            ppRect.offsetMin = Vector2.zero;
            ppRect.offsetMax = Vector2.zero;
            Image ppBg = pausePanel.AddComponent<Image>();
            ppBg.sprite = whiteSprite;
            ppBg.color = new Color(0.03f, 0.04f, 0.08f, 0.82f);

            GameObject pauseBox = CreateUIObject("PauseBox", pausePanel.transform);
            RectTransform pbxRt = pauseBox.GetComponent<RectTransform>();
            pbxRt.anchorMin = new Vector2(0.09f, 0.22f);
            pbxRt.anchorMax = new Vector2(0.91f, 0.78f);
            pbxRt.offsetMin = Vector2.zero;
            pbxRt.offsetMax = Vector2.zero;
            SetSlicedImage(pauseBox.AddComponent<Image>(), uiFrameBevel, Color.white);

            GameObject pBan = CreateUIObject("PauseBanner", pauseBox.transform);
            RectTransform pBanRt = pBan.GetComponent<RectTransform>();
            pBanRt.anchorMin = new Vector2(0.10f, 0.79f);
            pBanRt.anchorMax = new Vector2(0.90f, 0.95f);
            pBanRt.offsetMin = Vector2.zero;
            pBanRt.offsetMax = Vector2.zero;
            SetSlicedImage(pBan.AddComponent<Image>(), uiBannerRibbon, Color.white);
            CreateUIText("PauseTitle", pBan.transform, font, 32, TextAnchor.MiddleCenter,
                new Color(1f, 0.92f, 0.44f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).text = "PAUSED";

            CreateUIText("ControlsGuide", pauseBox.transform, font, 17, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.95f, 1f), new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.77f), Vector2.zero, Vector2.zero, allowWrap: true).text =
                "Select Card (1-4 or Click) -> Click Arena\nDrag & Drop on your side or unlocked pockets\nRight-Click or Esc: Cancel / Pause";

            Slider musicSlider = CreateVolumeSlider(pauseBox.transform, "MusicVolume", "Music",
                new Vector2(0.10f, 0.44f), new Vector2(0.90f, 0.54f), whiteSprite, uiBarHousing, goldCrownSprite ?? whiteSprite, font, new Color(0.28f, 0.74f, 1f));
            Slider sfxSlider = CreateVolumeSlider(pauseBox.transform, "SfxVolume", "SFX",
                new Vector2(0.10f, 0.32f), new Vector2(0.90f, 0.42f), whiteSprite, uiBarHousing, goldCrownSprite ?? whiteSprite, font, new Color(0.88f, 0.32f, 0.92f));

            GameObject resumeObj = CreateUIObject("ResumeButton", pauseBox.transform);
            RectTransform rsmRt = resumeObj.GetComponent<RectTransform>();
            rsmRt.anchorMin = new Vector2(0.14f, 0.17f);
            rsmRt.anchorMax = new Vector2(0.86f, 0.29f);
            rsmRt.offsetMin = Vector2.zero;
            rsmRt.offsetMax = Vector2.zero;
            SetSlicedImage(resumeObj.AddComponent<Image>(), uiBtnBlue, Color.white);
            Button resumeBtn = resumeObj.AddComponent<Button>();
            CreateUIText("ResumeLabel", resumeObj.transform, font, 24, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).text = "Resume Battle";

            GameObject pRstObj = CreateUIObject("PauseRestartButton", pauseBox.transform);
            RectTransform prsRt = pRstObj.GetComponent<RectTransform>();
            prsRt.anchorMin = new Vector2(0.14f, 0.04f);
            prsRt.anchorMax = new Vector2(0.86f, 0.15f);
            prsRt.offsetMin = Vector2.zero;
            prsRt.offsetMax = Vector2.zero;
            SetSlicedImage(pRstObj.AddComponent<Image>(), uiBtnGold, Color.white);
            Button pauseRestartBtn = pRstObj.AddComponent<Button>();
            CreateUIText("PauseRestartLabel", pRstObj.transform, font, 23, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).text = "Restart Match";

            // RESULT OVERLAY (Crowns + Victory / Defeat / Draw Banner + Play Again)
            GameObject resPanel = CreateUIObject("ResultPanel", gameFrame.transform);
            RectTransform resRect = resPanel.GetComponent<RectTransform>();
            resRect.anchorMin = Vector2.zero;
            resRect.anchorMax = Vector2.one;
            resRect.offsetMin = Vector2.zero;
            resRect.offsetMax = Vector2.zero;
            Image resBg = resPanel.AddComponent<Image>();
            resBg.sprite = whiteSprite;
            resBg.color = new Color(0.03f, 0.04f, 0.08f, 0.86f);

            GameObject cardBox = CreateUIObject("ResultBox", resPanel.transform);
            RectTransform boxRect = cardBox.GetComponent<RectTransform>();
            boxRect.anchorMin = new Vector2(0.07f, 0.25f);
            boxRect.anchorMax = new Vector2(0.93f, 0.75f);
            boxRect.offsetMin = Vector2.zero;
            boxRect.offsetMax = Vector2.zero;
            SetSlicedImage(cardBox.AddComponent<Image>(), uiFrameBevel, Color.white);

            Image[] resCrowns = new Image[3];
            for (int c = 0; c < 3; c++)
            {
                GameObject cObj = CreateUIObject($"ResultCrown_{c}", cardBox.transform);
                RectTransform crt = cObj.GetComponent<RectTransform>();
                float minX = 0.18f + c * 0.22f;
                float maxY = (c == 1) ? 0.96f : 0.93f;
                float minY = (c == 1) ? 0.76f : 0.74f;
                crt.anchorMin = new Vector2(minX, minY);
                crt.anchorMax = new Vector2(minX + 0.20f, maxY);
                crt.offsetMin = Vector2.zero;
                crt.offsetMax = Vector2.zero;
                Image cImg = cObj.AddComponent<Image>();
                cImg.sprite = darkCrownSprite;
                cImg.preserveAspect = true;
                resCrowns[c] = cImg;
            }

            GameObject resRibbon = CreateUIObject("ResultRibbon", cardBox.transform);
            RectTransform rrRt = resRibbon.GetComponent<RectTransform>();
            rrRt.anchorMin = new Vector2(0.08f, 0.56f);
            rrRt.anchorMax = new Vector2(0.92f, 0.73f);
            rrRt.offsetMin = Vector2.zero;
            rrRt.offsetMax = Vector2.zero;
            SetSlicedImage(resRibbon.AddComponent<Image>(), uiBannerRibbon, Color.white);

            TMP_Text resTitle = CreateUIText("ResultTitle", resRibbon.transform, font, 44, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            TMP_Text resReason = CreateUIText("ResultReason", cardBox.transform, font, 21, TextAnchor.MiddleCenter,
                new Color(0.94f, 0.96f, 1f), new Vector2(0.06f, 0.42f), new Vector2(0.94f, 0.55f), Vector2.zero, Vector2.zero, allowWrap: true);

            // Battle Statistics Summary Strip
            GameObject statsBg = CreateUIObject("ResultStatsBg", cardBox.transform);
            RectTransform sbrt = statsBg.GetComponent<RectTransform>();
            sbrt.anchorMin = new Vector2(0.08f, 0.23f);
            sbrt.anchorMax = new Vector2(0.92f, 0.41f);
            sbrt.offsetMin = Vector2.zero;
            sbrt.offsetMax = Vector2.zero;
            Image sbImg = statsBg.AddComponent<Image>();
            sbImg.sprite = whiteSprite;
            sbImg.color = new Color(0.05f, 0.07f, 0.14f, 0.85f);
            sbImg.raycastTarget = false;

            TMP_Text resStats = CreateUIText("ResultStats", statsBg.transform, font, 18, TextAnchor.MiddleCenter,
                new Color(1f, 0.92f, 0.58f), new Vector2(0.04f, 0.06f), new Vector2(0.96f, 0.94f), Vector2.zero, Vector2.zero, allowWrap: true);
            resStats.text = "Towers: 0 - 0   |   AI: Normal\nUnits: 0   |   Damage: 0   |   Time: 00:00";

            GameObject btnObj = CreateUIObject("RestartButton", cardBox.transform);
            RectTransform btnRect = btnObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.20f, 0.06f);
            btnRect.anchorMax = new Vector2(0.80f, 0.20f);
            btnRect.offsetMin = Vector2.zero;
            btnRect.offsetMax = Vector2.zero;
            SetSlicedImage(btnObj.AddComponent<Image>(), uiBtnGold, Color.white);
            Button restartBtn = btnObj.AddComponent<Button>();
            CreateUIText("RestartLabel", btnObj.transform, font, 28, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).text = "Play Again";

            // START MENU OVERLAY (Sleek translucent Clash-style launcher over the live animated arena!)
            GameObject startPanel = CreateUIObject("StartMenuPanel", gameFrame.transform);
            RectTransform spRt = startPanel.GetComponent<RectTransform>();
            spRt.anchorMin = Vector2.zero;
            spRt.anchorMax = Vector2.one;
            spRt.offsetMin = Vector2.zero;
            spRt.offsetMax = Vector2.zero;
            Image spBg = startPanel.AddComponent<Image>();
            spBg.sprite = whiteSprite;
            spBg.color = new Color(0.02f, 0.04f, 0.09f, 0.36f);

            GameObject startBox = CreateUIObject("StartBox", startPanel.transform);
            RectTransform stxRt = startBox.GetComponent<RectTransform>();
            stxRt.anchorMin = new Vector2(0.08f, 0.24f);
            stxRt.anchorMax = new Vector2(0.92f, 0.76f);
            stxRt.offsetMin = Vector2.zero;
            stxRt.offsetMax = Vector2.zero;
            SetSlicedImage(startBox.AddComponent<Image>(), uiFrameBevel, Color.white);

            GameObject stBanner = CreateUIObject("StartBanner", startBox.transform);
            RectTransform stbRt = stBanner.GetComponent<RectTransform>();
            stbRt.anchorMin = new Vector2(0.06f, 0.79f);
            stbRt.anchorMax = new Vector2(0.94f, 0.95f);
            stbRt.offsetMin = Vector2.zero;
            stbRt.offsetMax = Vector2.zero;
            SetSlicedImage(stBanner.AddComponent<Image>(), uiBannerRibbon, Color.white);
            CreateUIText("StartTitle", stBanner.transform, font, 34, TextAnchor.MiddleCenter,
                new Color(1f, 0.92f, 0.44f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).text = "ARCANE TOWERS";

            CreateUIText("StartArenaLabel", startBox.transform, font, 17, TextAnchor.MiddleCenter,
                new Color(0.88f, 0.94f, 1f), new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.77f), Vector2.zero, Vector2.zero).text =
                "SELECT ARENA";

            Button royalBtn = CreateDifficultyButton(startBox.transform, "ArenaRoyalBtn", "ROYAL ARENA",
                new Vector2(0.06f, 0.55f), new Vector2(0.49f, 0.67f), uiBtnBlue, font);
            Button frozenBtn = CreateDifficultyButton(startBox.transform, "ArenaFrozenBtn", "FROZEN CITADEL",
                new Vector2(0.51f, 0.55f), new Vector2(0.94f, 0.67f), uiBtnBlue, font);

            CreateUIText("StartSubtitle", startBox.transform, font, 17, TextAnchor.MiddleCenter,
                new Color(0.88f, 0.94f, 1f), new Vector2(0.06f, 0.45f), new Vector2(0.94f, 0.54f), Vector2.zero, Vector2.zero).text =
                "AI DIFFICULTY";

            Button easyBtn = CreateDifficultyButton(startBox.transform, "DiffEasyBtn", "EASY",
                new Vector2(0.06f, 0.32f), new Vector2(0.34f, 0.44f), uiBtnBlue, font);
            Button normalBtn = CreateDifficultyButton(startBox.transform, "DiffNormalBtn", "NORMAL",
                new Vector2(0.36f, 0.32f), new Vector2(0.64f, 0.44f), uiBtnBlue, font);
            Button hardBtn = CreateDifficultyButton(startBox.transform, "DiffHardBtn", "HARD",
                new Vector2(0.66f, 0.32f), new Vector2(0.94f, 0.44f), uiBtnBlue, font);

            CreateUIText("StartRulesHint", startBox.transform, font, 15, TextAnchor.MiddleCenter,
                new Color(0.82f, 0.88f, 0.96f), new Vector2(0.06f, 0.22f), new Vector2(0.94f, 0.31f), Vector2.zero, Vector2.zero).text =
                "3:00 Battle (2x Last Min)  +  2:00 Sudden Death (3x)";

            GameObject playBtnObj = CreateUIObject("StartBattleButton", startBox.transform);
            RectTransform pbStartRt = playBtnObj.GetComponent<RectTransform>();
            pbStartRt.anchorMin = new Vector2(0.16f, 0.06f);
            pbStartRt.anchorMax = new Vector2(0.84f, 0.21f);
            pbStartRt.offsetMin = Vector2.zero;
            pbStartRt.offsetMax = Vector2.zero;
            SetSlicedImage(playBtnObj.AddComponent<Image>(), uiBtnGold, Color.white);
            Button startBattleBtn = playBtnObj.AddComponent<Button>();
            CreateUIText("StartBattleLabel", playBtnObj.transform, font, 32, TextAnchor.MiddleCenter,
                Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).text = "BATTLE!";

            // Pre-populate Edit-mode card & next preview so Game/Scene view looks populated before Play
            if (deck != null)
            {
                for (int i = 0; i < 4 && i < deck.Count; i++)
                {
                    if (deck[i] != null)
                        slots[i].UpdateView(deck[i], 5f, false);
                }
                if (deck.Count > 4 && deck[4] != null)
                {
                    nextIconImg.sprite = deck[4].icon;
                    nextCostText.text = deck[4].energyCost.ToString();
                }
            }

            // Hide transient overlays in Edit mode so Scene/Game preview stays crisp (StartMenu shows cleanly in Play!)
            resPanel.SetActive(false);
            pausePanel.SetActive(false);
            startPanel.SetActive(false);
            doubleBadge.SetActive(false);
            toastBanner.SetActive(false);

            ui.WireUI(timerText, doubleBadge, null, null, toastText,
                null, energyValText, slots, nextIconImg, nextCostText,
                resPanel, resTitle, resReason, restartBtn,
                spawnOverlay, cursorRing,
                resCrowns, goldCrownSprite, darkCrownSprite, null, segFills,
                toastBanner, pauseBtn, muteBtn, muteIconImg, audioOnSprite, audioOffSprite,
                pausePanel, resumeBtn, pauseRestartBtn,
                timerModeLabel, otVignetteImg,
                null, null, uiTowerBlueSprite, uiTowerRedSprite, uiTowerRuinsSprite,
                pUnlockL, pUnlockR, eLockL, eLockR, pCapL, pCapR, eCapL, eCapR,
                musicSlider, sfxSlider,
                resStats, startPanel, startBattleBtn, easyBtn, normalBtn, hardBtn, oppNameTmp,
                royalBtn, frozenBtn);
        }

        private static Button CreateDifficultyButton(
            Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax,
            Sprite btnSprite, TMP_FontAsset font)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            SetSlicedImage(go.AddComponent<Image>(), btnSprite, Color.white);
            Button btn = go.AddComponent<Button>();
            CreateUIText("Label", go.transform, font, 20, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero).text = label;
            return btn;
        }

        private static Slider CreateVolumeSlider(
            Transform parent, string name, string labelText, Vector2 anchorMin, Vector2 anchorMax,
            Sprite whiteSprite, Sprite housingSprite, Sprite knobSprite, TMP_FontAsset font, Color fillColor)
        {
            GameObject container = CreateUIObject(name, parent);
            RectTransform crt = container.GetComponent<RectTransform>();
            crt.anchorMin = anchorMin;
            crt.anchorMax = anchorMax;
            crt.offsetMin = Vector2.zero;
            crt.offsetMax = Vector2.zero;

            CreateUIText("Label", container.transform, font, 17, TextAnchor.MiddleLeft,
                new Color(0.95f, 0.94f, 0.82f), new Vector2(0f, 0f), new Vector2(0.32f, 1f), Vector2.zero, Vector2.zero).text = labelText;

            GameObject sliderObj = CreateUIObject("Slider", container.transform);
            RectTransform srt = sliderObj.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.34f, 0.22f);
            srt.anchorMax = new Vector2(0.98f, 0.78f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;
            Slider slider = sliderObj.AddComponent<Slider>();

            GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
            RectTransform bgrt = bgObj.GetComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero;
            bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero;
            bgrt.offsetMax = Vector2.zero;
            SetSlicedImage(bgObj.AddComponent<Image>(), housingSprite, Color.white);

            GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
            RectTransform fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = new Vector2(0.02f, 0.18f);
            fart.anchorMax = new Vector2(0.98f, 0.82f);
            fart.offsetMin = Vector2.zero;
            fart.offsetMax = Vector2.zero;

            GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
            RectTransform flrt = fillObj.GetComponent<RectTransform>();
            flrt.anchorMin = Vector2.zero;
            flrt.anchorMax = Vector2.one;
            flrt.offsetMin = Vector2.zero;
            flrt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.sprite = whiteSprite;
            fillImg.color = fillColor;

            GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
            RectTransform hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = new Vector2(0.03f, 0f);
            hart.anchorMax = new Vector2(0.97f, 1f);
            hart.offsetMin = Vector2.zero;
            hart.offsetMax = Vector2.zero;

            GameObject handleObj = CreateUIObject("Handle", handleArea.transform);
            RectTransform hrt = handleObj.GetComponent<RectTransform>();
            hrt.sizeDelta = new Vector2(24f, 24f);
            Image hImg = handleObj.AddComponent<Image>();
            hImg.sprite = knobSprite;
            hImg.color = Color.white;
            hImg.preserveAspect = true;

            slider.fillRect = flrt;
            slider.handleRect = hrt;
            slider.targetGraphic = hImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.75f;
            return slider;
        }

        private static Image[] CreateTowerStatusRow(Transform parent, string namePrefix, Sprite iconSprite, float minY, float maxY)
        {
            Image[] imgs = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject iconObj = CreateUIObject($"{namePrefix}_{i}", parent);
                RectTransform rt = iconObj.GetComponent<RectTransform>();
                float minX = 0.08f + i * 0.28f;
                float maxX = minX + 0.24f;
                float pad = (i == 1) ? 0f : 0.04f;
                rt.anchorMin = new Vector2(minX, minY + pad);
                rt.anchorMax = new Vector2(maxX, maxY - pad);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                Image img = iconObj.AddComponent<Image>();
                img.sprite = iconSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;
                imgs[i] = img;
            }
            return imgs;
        }

        private static void SetSlicedImage(Image img, Sprite sprite, Color tint)
        {
            img.sprite = sprite;
            img.color = tint;
            if (sprite != null && sprite.border.sqrMagnitude > 0.01f)
                img.type = Image.Type.Sliced;
        }

        private static CardSlotUI CreateCardSlot(
            Transform parent, int index, float minX, float maxX, float minY, float maxY,
            Sprite whiteSprite, Sprite cardBackSprite, Sprite cardGlowSprite, Sprite elixirDropSprite, TMP_FontAsset font)
        {
            GameObject slotObj = CreateUIObject($"CardSlot_{index}", parent);
            RectTransform rt = slotObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = slotObj.AddComponent<Image>();
            SetSlicedImage(bg, cardBackSprite, Color.white);
            Button btn = slotObj.AddComponent<Button>();

            // Golden Selection Halo Frame
            GameObject borderObj = CreateUIObject("SelectionBorder", slotObj.transform);
            RectTransform brt = borderObj.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(-6f, -6f);
            brt.offsetMax = new Vector2(6f, 6f);
            Image borderImg = borderObj.AddComponent<Image>();
            SetSlicedImage(borderImg, cardGlowSprite, Color.white);
            borderImg.raycastTarget = false;
            borderImg.enabled = false;

            // Full-bleed Framed Card Artwork Illustration inside golden bezel (Clash Royale card proportions!)
            GameObject iconObj = CreateUIObject("Icon", slotObj.transform);
            RectTransform irt = iconObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0.08f, 0.28f);
            irt.anchorMax = new Vector2(0.92f, 0.93f);
            irt.offsetMin = Vector2.zero;
            irt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            // High-contrast dark nameplate strip cleanly framed inside lower bezel
            GameObject namePlate = CreateUIObject("NamePlate", slotObj.transform);
            RectTransform npr = namePlate.GetComponent<RectTransform>();
            npr.anchorMin = new Vector2(0.08f, 0.19f);
            npr.anchorMax = new Vector2(0.92f, 0.325f);
            npr.offsetMin = Vector2.zero;
            npr.offsetMax = Vector2.zero;
            Image npImg = namePlate.AddComponent<Image>();
            npImg.sprite = whiteSprite;
            npImg.color = new Color(0.04f, 0.06f, 0.14f, 0.90f);
            npImg.raycastTarget = false;

            // Name (crisp SDF strip right above elixir badge)
            TMP_Text nameText = CreateUIText("Name", namePlate.transform, font, 20, TextAnchor.MiddleCenter,
                new Color(0.98f, 0.99f, 1f), new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.98f), Vector2.zero, Vector2.zero);

            // Locked vertical recharge veil when unaffordable (underneath cost badge so elixir number stays bright)
            GameObject locked = CreateUIObject("LockedOverlay", slotObj.transform);
            RectTransform lrt = locked.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            Image lockedImg = locked.AddComponent<Image>();
            lockedImg.sprite = whiteSprite;
            lockedImg.type = Image.Type.Filled;
            lockedImg.fillMethod = Image.FillMethod.Vertical;
            lockedImg.fillOrigin = 1; // Top down reveal
            lockedImg.color = new Color(0.03f, 0.04f, 0.08f, 0.62f);
            lockedImg.raycastTarget = false;

            // Glossy Purple Elixir Drop Cost Badge cleanly overlapping bottom-center of golden card bezel (Clash Royale style!)
            GameObject costBadge = CreateUIObject("CostBadge", slotObj.transform);
            RectTransform crt = costBadge.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.0f);
            crt.anchorMax = new Vector2(0.5f, 0.0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, -2f);
            crt.sizeDelta = new Vector2(44f, 44f);
            Image costBg = costBadge.AddComponent<Image>();
            costBg.sprite = elixirDropSprite;
            costBg.preserveAspect = true;
            costBg.raycastTarget = false;
            TMP_Text costText = CreateUIText("CostText", costBadge.transform, font, 25, TextAnchor.MiddleCenter,
                Color.white, new Vector2(0f, 0.06f), new Vector2(1f, 0.76f), Vector2.zero, Vector2.zero);

            CardSlotUI slot = slotObj.AddComponent<CardSlotUI>();
            slot.WireUI(btn, bg, iconImg, borderImg, costText, nameText, null, locked);
            return slot;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TMP_Text CreateUIText(
            string name, Transform parent, TMP_FontAsset font, int size, TextAnchor align, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, bool allowWrap = false)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            if (cachedCrispSdfMat != null) t.fontSharedMaterial = cachedCrispSdfMat;
            t.fontSize = size;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = Mathf.Max(12f, size * 0.62f);
            // Avoid double-dilating small UI labels (synthetic Bold + SDF dilate bloats small glyphs)
            t.fontStyle = size >= 26 ? FontStyles.Bold : FontStyles.Normal;
            t.characterSpacing = size >= 26 ? 1.8f : 1.2f;
            t.extraPadding = true;
            t.alignment = align switch
            {
                TextAnchor.MiddleLeft => TextAlignmentOptions.MidlineLeft,
                TextAnchor.MiddleRight => TextAlignmentOptions.MidlineRight,
                TextAnchor.UpperRight => TextAlignmentOptions.TopRight,
                TextAnchor.UpperLeft => TextAlignmentOptions.TopLeft,
                _ => TextAlignmentOptions.Center
            };
            t.color = color;
            t.textWrappingMode = allowWrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private static void EnsureCrispSdfFont()
        {
            cachedSdfFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SdfFontPath);
            if (cachedSdfFont == null)
                cachedSdfFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

            if (cachedSdfFont == null || cachedSdfFont.material == null)
                return;

            Shader fullSdfShader = Shader.Find("TextMeshPro/Distance Field");
            Shader chosenShader = fullSdfShader != null ? fullSdfShader : cachedSdfFont.material.shader;

            cachedCrispSdfMat = CreateOrUpdateSdfMaterial(
                CrispSdfMatPath, chosenShader, cachedSdfFont.material.GetTexture("_MainTex"),
                faceDilate: 0.03f, outlineWidth: 0.10f, outlineSoftness: 0.04f,
                underlayAlpha: 0.72f, underlayOffsetX: 0.25f, underlayOffsetY: -0.45f, underlayDilate: 0.05f, underlaySoftness: 0.18f);

            cachedWorldSdfMat = CreateOrUpdateSdfMaterial(
                WorldSdfMatPath, chosenShader, cachedSdfFont.material.GetTexture("_MainTex"),
                faceDilate: 0.05f, outlineWidth: 0.14f, outlineSoftness: 0.04f,
                underlayAlpha: 0.80f, underlayOffsetX: 0.20f, underlayOffsetY: -0.40f, underlayDilate: 0.07f, underlaySoftness: 0.16f);
        }

        private static Material CreateOrUpdateSdfMaterial(
            string matPath, Shader shader, Texture atlasTex,
            float faceDilate, float outlineWidth, float outlineSoftness,
            float underlayAlpha, float underlayOffsetX, float underlayOffsetY, float underlayDilate, float underlaySoftness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(cachedSdfFont.material);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            if (shader != null)
                mat.shader = shader;
            if (atlasTex != null)
                mat.SetTexture("_MainTex", atlasTex);

            mat.SetColor("_FaceColor", Color.white);
            mat.SetFloat("_FaceDilate", faceDilate);
            mat.EnableKeyword("OUTLINE_ON");
            mat.SetColor("_OutlineColor", new Color(0.02f, 0.03f, 0.07f, 0.98f));
            mat.SetFloat("_OutlineWidth", outlineWidth);
            mat.SetFloat("_OutlineSoftness", outlineSoftness);
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, underlayAlpha));
            mat.SetFloat("_UnderlayOffsetX", underlayOffsetX);
            mat.SetFloat("_UnderlayOffsetY", underlayOffsetY);
            mat.SetFloat("_UnderlayDilate", underlayDilate);
            mat.SetFloat("_UnderlaySoftness", underlaySoftness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite LoadSprite(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static AudioClip LoadAudio(string path)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void EnsureFolder(string folderPath)
        {
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
                string name = Path.GetFileName(folderPath);
                if (!string.IsNullOrEmpty(parent))
                    AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
#endif
