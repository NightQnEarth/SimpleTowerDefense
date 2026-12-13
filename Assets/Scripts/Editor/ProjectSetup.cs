using System.Collections.Generic;
using System.IO;
using SimpleTowerDefense.Core;
using SimpleTowerDefense.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SimpleTowerDefense.EditorTools
{
    public static class ProjectSetup
    {
        const string Leafbug = "Assets/Art/Spire/Spire_EnemyPack_2_Ground/Ground/Spritesheets/Leafbug.png";
        const string Firebug = "Assets/Art/Spire/Spire_EnemyPack_2_Ground/Ground/Spritesheets/Firebug.png";
        const string Scorpion = "Assets/Art/Spire/Spire_EnemyPack_2_Ground/Ground/Spritesheets/Scorpion.png";
        const string Crab = "Assets/Art/Spire/Spire_EnemyPack_2_Ground/Ground/Spritesheets/Magma Crab.png";
        const string Tower1 = "Assets/Art/Spire/Spire_TowerPack_1/Towers bases/PNGs/Tower 01.png";
        const string Tower2 = "Assets/Art/Spire/Spire_TowerPack_1/Towers bases/PNGs/Tower 02.png";
        const string WeaponRoot = "Assets/Art/Spire/Spire_TowerPack_1/Towers Weapons/";
        const string Grass = "Assets/Art/Spire/Spire_Tileset_1/Tileset/PNGs/Grass Tileset.png";
        const string Water = "Assets/Art/Spire/Spire_Tileset_1/Tileset/PNGs/Animated water tiles.png";
        const string CatalogPath = "Assets/Game/GameCatalog.asset";
        const string ScenePath = "Assets/Scenes/Game.unity";

        [MenuItem("Simple Tower Defense/Setup")]
        public static void SetupMenu()
        {
            Setup();
        }

        [InitializeOnLoadMethod]
        static void SetupOnLoad()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;
                if (!IsReady() || FirebugNeedsPairing() || CatalogArtBroken())
                    Setup();
                RepairOpenPresenter();
            };
        }

        static bool FirebugNeedsPairing()
        {
            Sprite sprite = Named(Firebug, "r0_c0");
            return sprite == null || sprite.rect.width < 100f;
        }

        static bool CatalogArtBroken()
        {
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            if (catalog == null)
                return true;
            return EnemyArtBroken(catalog.FindEnemy(Campaign.Leafbug))
                || EnemyArtBroken(catalog.FindEnemy(Campaign.Firebug))
                || EnemyArtBroken(catalog.FindEnemy(Campaign.Scorpion))
                || EnemyArtBroken(catalog.FindEnemy(Campaign.Crab))
                || TowerArtBroken(catalog.FindTower(Campaign.Ballista))
                || TowerArtBroken(catalog.FindTower(Campaign.Portal));
        }

        static bool EnemyArtBroken(EnemyArt art)
        {
            if (art == null)
                return true;
            return FirstSpriteIn(art.down) == null
                || FirstSpriteIn(art.up) == null
                || FirstSpriteIn(art.side) == null
                || FirstSpriteIn(art.death) == null;
        }

        static bool TowerArtBroken(TowerArt art)
        {
            if (art == null || art.bases == null || art.bases.Length == 0 || art.bases[0] == null)
                return true;
            if (art.ranks == null || art.ranks.Length == 0)
                return true;
            for (int i = 0; i < art.ranks.Length; i++)
            {
                RankArt rank = art.ranks[i];
                if (rank == null || FirstSpriteIn(rank.weapon) == null || rank.projectile == null)
                    return true;
            }

            return false;
        }

        static Sprite FirstSpriteIn(Sprite[] sprites)
        {
            if (sprites == null)
                return null;
            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null)
                    return sprites[i];
            }

            return null;
        }

        public static void BatchReslice()
        {
            Setup();
            EditorApplication.Exit(0);
        }

        public static void Setup()
        {
            SliceGrid(Leafbug, 64, 64, 512, 576);
            SlicePairedGrid(Firebug, 64, 64, 1408, 576);
            SliceGrid(Scorpion, 64, 64, 512, 576);
            SliceGrid(Crab, 64, 64, 640, 576);
            SliceGrid(Water, 448, 448, 4480, 448);
            SliceRects(Tower1, new[]
            {
                R(0, 0, 64, 128), R(64, 0, 64, 128), R(128, 0, 64, 128)
            });
            SliceRects(Tower2, new[]
            {
                R(0, 0, 64, 128), R(64, 0, 64, 128), R(128, 0, 64, 128)
            });
            SliceGrid(Weapon(1, 1, "Weapon"), 96, 96, 576, 96);
            SliceGrid(Weapon(1, 2, "Weapon"), 96, 96, 576, 96);
            SliceGrid(Weapon(1, 3, "Weapon"), 96, 96, 576, 96);
            SliceGrid(Weapon(1, 0, "Impact"), 64, 64, 384, 64);
            SliceGrid(Weapon(2, 1, "Weapon"), 48, 48, 768, 96);
            SliceGrid(Weapon(2, 2, "Weapon"), 64, 64, 1088, 128);
            SliceGrid(Weapon(2, 3, "Weapon"), 64, 64, 1280, 128);
            SliceGrid(Weapon(2, 1, "Projectile - Impact"), 64, 64, 320, 64);
            SliceGrid(Weapon(2, 2, "Projectile - Impact"), 64, 64, 384, 64);
            SliceGrid(Weapon(2, 3, "Projectile - Impact"), 64, 64, 448, 64);
            SliceSingle(Weapon(1, 1, "Projectile"));
            SliceSingle(Weapon(1, 2, "Projectile"));
            SliceSingle(Weapon(1, 3, "Projectile"));
            SliceSingle(Weapon(2, 1, "Projectile"));
            SliceSingle(Weapon(2, 2, "Projectile"));
            SliceSingle(Weapon(2, 3, "Projectile"));
            SliceRects(Grass, new[]
            {
                new NamedRect("grass", new Rect(384, 832, 64, 64)),
                new NamedRect("road", new Rect(576, 832, 64, 64)),
                new NamedRect("tree", new Rect(832, 574, 60, 66)),
                new NamedRect("gate", new Rect(448, 64, 192, 99))
            });

            if (!ReadyToFill())
                return;

            EnsureFolder("Assets/Game");
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<GameCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            Fill(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            EnsureScene(catalog);
        }

        static void Fill(GameCatalog catalog)
        {
            catalog.enemies = new[]
            {
                Enemy(Campaign.Leafbug, Leafbug, 6, 7),
                Enemy(Campaign.Firebug, Firebug, 6, 11),
                Enemy(Campaign.Scorpion, Scorpion, 8, 8),
                Enemy(Campaign.Crab, Crab, 8, 10)
            };
            catalog.towers = new[]
            {
                Tower(Campaign.Ballista, "Баллиста", Tower1, 1),
                Tower(Campaign.Portal, "Портал", Tower2, 2)
            };
            catalog.grass = Named(Grass, "grass");
            catalog.road = Named(Grass, "road");
            catalog.tree = Named(Grass, "tree");
            catalog.gate = Named(Grass, "gate");
            catalog.water = Row(Water, 0, 10);
            catalog.ballistaShot = Clip("ballista_shot");
            catalog.ballistaHit = Clip("ballista_hit");
            catalog.portalShot = Clip("portal_shot");
            catalog.portalHit = Clip("portal_hit");
            catalog.enemyDie = Clip("enemy_die");
            catalog.baseHit = Clip("base_hit");
            catalog.place = Clip("place");
            catalog.upgrade = Clip("upgrade");
            catalog.sell = Clip("sell");
            catalog.uiClick = Clip("ui_click");
            catalog.uiDeny = Clip("ui_deny");
            catalog.victory = Clip("victory");
            catalog.defeat = Clip("defeat");
        }

        static EnemyArt Enemy(string id, string path, int walkColumns, int deathColumns)
        {
            return new EnemyArt
            {
                id = id,
                down = Row(path, 0, walkColumns),
                up = Row(path, 1, walkColumns),
                side = Row(path, 2, walkColumns),
                death = Row(path, 8, deathColumns),
                framesPerSecond = 10f
            };
        }

        static TowerArt Tower(string id, string title, string basePath, int pack)
        {
            var ranks = new RankArt[3];
            for (int level = 1; level <= 3; level++)
            {
                string weaponPath = Weapon(pack, level, "Weapon");
                int columns = Columns(pack, level);
                int bottomRow = pack == 1 ? 0 : 1;
                ranks[level - 1] = new RankArt
                {
                    weapon = Row(weaponPath, bottomRow, columns),
                    projectile = FirstSprite(Weapon(pack, level, "Projectile")),
                    impact = pack == 1
                        ? Row(Weapon(1, 0, "Impact"), 0, 5)
                        : Row(Weapon(2, level, "Projectile - Impact"), 0, ImpactColumns(level))
                };
            }

            return new TowerArt
            {
                id = id,
                title = title,
                bases = new[] { Named(basePath, "r0"), Named(basePath, "r1"), Named(basePath, "r2") },
                ranks = ranks
            };
        }

        static int Columns(int pack, int level)
        {
            if (pack == 1)
                return 6;
            if (level == 1)
                return 16;
            if (level == 2)
                return 17;
            return 20;
        }

        static int ImpactColumns(int level)
        {
            if (level == 1)
                return 4;
            if (level == 2)
                return 5;
            return 6;
        }

        static string Weapon(int tower, int level, string kind)
        {
            if (kind == "Impact")
                return WeaponRoot + "Tower 0" + tower + "/Spritesheets/Tower 0" + tower + " - Weapon - Impact.png";
            if (kind == "Projectile - Impact")
                return WeaponRoot + "Tower 0" + tower + "/Spritesheets/Tower 0" + tower + " - Level 0" + level + " - Projectile - Impact.png";
            return WeaponRoot + "Tower 0" + tower + "/Spritesheets/Tower 0" + tower + " - Level 0" + level + " - " + kind + ".png";
        }

        static void SliceGrid(string path, int cellW, int cellH, int width, int height)
        {
            int columns = width / cellW;
            int rows = height / cellH;
            var rects = new List<NamedRect>();
            for (int row = 0; row < rows; row++)
            {
                int unityY = height - (row + 1) * cellH;
                for (int col = 0; col < columns; col++)
                    rects.Add(new NamedRect("r" + row + "_c" + col, new Rect(col * cellW, unityY, cellW, cellH)));
            }

            SliceRects(path, rects.ToArray());
        }

        static void SlicePairedGrid(string path, int cellW, int cellH, int width, int height)
        {
            int columns = width / cellW;
            int rows = height / cellH;
            int pairW = cellW * 2;
            int frames = columns / 2;
            var rects = new List<NamedRect>();
            for (int row = 0; row < rows; row++)
            {
                int unityY = height - (row + 1) * cellH;
                for (int frame = 0; frame < frames; frame++)
                    rects.Add(new NamedRect("r" + row + "_c" + frame, new Rect(frame * pairW, unityY, pairW, cellH)));
            }

            SliceRects(path, rects.ToArray(), true);
        }

        static void SliceRects(string path, NamedRect[] rects)
        {
            SliceRects(path, rects, false);
        }

        static void SliceRects(string path, NamedRect[] rects, bool force)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;
            if (!force
                && importer.spriteImportMode == SpriteImportMode.Multiple
                && importer.spritesheet != null
                && importer.spritesheet.Length == rects.Length
                && importer.spritesheet[0].name == rects[0].Name)
                return;

            var metas = new SpriteMetaData[rects.Length];
            for (int i = 0; i < rects.Length; i++)
            {
                metas[i] = new SpriteMetaData
                {
                    name = rects[i].Name,
                    rect = rects[i].Rect,
                    alignment = (int)SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }

            Prepare(importer);
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritesheet = metas;
            importer.SaveAndReimport();
        }

        static void SliceRects(string path, Rect[] rects)
        {
            var named = new NamedRect[rects.Length];
            for (int i = 0; i < rects.Length; i++)
                named[i] = new NamedRect("r" + i, rects[i]);
            SliceRects(path, named);
        }

        static void SliceSingle(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;
            bool done = importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(importer.spritePixelsPerUnit, 64f)
                && importer.filterMode == FilterMode.Point;
            if (done)
                return;
            Prepare(importer);
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.SaveAndReimport();
        }

        static void Prepare(TextureImporter importer)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spritePixelsPerUnit = 64;
            settings.filterMode = FilterMode.Point;
            importer.SetTextureSettings(settings);
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 64;
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var platform = importer.GetDefaultPlatformTextureSettings();
            platform.maxTextureSize = 8192;
            platform.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(platform);
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 8192;
            android.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(android);
        }

        static bool ReadyToFill()
        {
            return AssetImporter.GetAtPath(Leafbug) != null && AssetImporter.GetAtPath(Grass) != null;
        }

        static bool IsReady()
        {
            if (!File.Exists(CatalogPath) || !File.Exists(ScenePath))
                return false;
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            if (catalog == null || catalog.grass == null)
                return false;
            string scene = File.ReadAllText(ScenePath);
            return scene.Contains("catalog:") && !scene.Contains("catalog: {fileID: 0}");
        }

        static Sprite[] Row(string path, int row, int columns)
        {
            var sprites = new Sprite[columns];
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int col = 0; col < columns; col++)
            {
                string name = "r" + row + "_c" + col;
                for (int i = 0; i < assets.Length; i++)
                {
                    if (assets[i] is Sprite sprite && sprite.name == name)
                    {
                        sprites[col] = sprite;
                        break;
                    }
                }
            }

            return sprites;
        }

        static Sprite Named(string path, string name)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite sprite && sprite.name == name)
                    return sprite;
            }

            return null;
        }

        static Sprite FirstSprite(string path)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Sprite sprite)
                    return sprite;
            }

            return null;
        }

        static AudioClip Clip(string name)
        {
            string[] extensions = { ".wav", ".ogg", ".mp3", ".flac" };
            for (int i = 0; i < extensions.Length; i++)
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + extensions[i]);
                if (clip != null)
                    return clip;
            }

            return null;
        }

        static void EnsureScene(GameCatalog catalog)
        {
            if (catalog == null || catalog.grass == null)
                return;
            if (!File.Exists(ScenePath))
                CreateScene();
            else if (!SceneReferencesCatalog())
                AssignCatalogInScene();
        }

        static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.18f, 0.38f, 0.18f);
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.AddComponent<AudioListener>();

            var game = new GameObject("Game");
            game.AddComponent<GamePresenter>();
            AssignOpenPresenter();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void AssignCatalogInScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!AssignOpenPresenter())
                return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void RepairOpenPresenter()
        {
            if (!AssignOpenPresenter())
                return;
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static bool AssignOpenPresenter()
        {
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            GamePresenter presenter = Object.FindAnyObjectByType<GamePresenter>();
            if (catalog == null || presenter == null)
                return false;

            SerializedObject serialized = new SerializedObject(presenter);
            SerializedProperty property = serialized.FindProperty("catalog");
            if (property == null || property.objectReferenceValue == catalog)
                return false;

            property.objectReferenceValue = catalog;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(presenter);
            return true;
        }

        static bool SceneReferencesCatalog()
        {
            if (!File.Exists(ScenePath))
                return false;
            return !File.ReadAllText(ScenePath).Contains("catalog: {fileID: 0}");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string folder = Path.GetFileName(path);
            AssetDatabase.CreateFolder(parent, folder);
        }

        static Rect R(float x, float y, float width, float height)
        {
            return new Rect(x, y, width, height);
        }

        struct NamedRect
        {
            public readonly string Name;
            public readonly Rect Rect;

            public NamedRect(string name, Rect rect)
            {
                Name = name;
                Rect = rect;
            }
        }
    }
}
