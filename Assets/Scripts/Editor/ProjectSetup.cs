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
        const string CraftRoot = "Assets/Art/CraftPix";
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
                if (!UsesCraftPix() || CatalogArtBroken())
                    Setup();
                RepairOpenPresenter();
            };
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
                if (rank == null || rank.projectile == null)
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
            if (!ReadyToFill())
                return;

            AssetDatabase.Refresh();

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
            ImportCraftPix();
            catalog.enemies = new[]
            {
                PackEnemy(Campaign.Leafbug),
                PackEnemy(Campaign.Firebug),
                PackEnemy(Campaign.Scorpion),
                PackEnemy(Campaign.Crab)
            };
            catalog.towers = new[]
            {
                Building(Campaign.Ballista, "Башня", CraftRoot + "/towers/ballista", CraftRoot + "/shots/ballista.png"),
                Building(Campaign.Portal, "Портал", CraftRoot + "/towers/portal", CraftRoot + "/shots/portal.png")
            };
            catalog.grass = SpriteAt(CraftRoot + "/tiles/grass.png");
            catalog.road = SpriteAt(CraftRoot + "/tiles/road-ns.png");
            catalog.roadEw = SpriteAt(CraftRoot + "/tiles/road-ew.png");
            catalog.roadSe = SpriteAt(CraftRoot + "/tiles/road-se.png");
            catalog.roadSw = SpriteAt(CraftRoot + "/tiles/road-sw.png");
            catalog.roadNe = SpriteAt(CraftRoot + "/tiles/road-ne.png");
            catalog.roadNw = SpriteAt(CraftRoot + "/tiles/road-nw.png");
            catalog.tree = SpriteAt(CraftRoot + "/tiles/tree.png");
            catalog.gate = SpriteAt(CraftRoot + "/tiles/gate.png");
            catalog.water = new[] { SpriteAt(CraftRoot + "/tiles/water.png") };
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

        static bool ReadyToFill()
        {
            return File.Exists(CraftRoot + "/tiles/grass.png");
        }

        static bool UsesCraftPix()
        {
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            if (catalog == null || catalog.grass == null)
                return false;
            string path = AssetDatabase.GetAssetPath(catalog.grass);
            return catalog.road != null
                && catalog.roadEw != null
                && catalog.roadSe != null
                && catalog.roadSw != null
                && catalog.roadNe != null
                && catalog.roadNw != null
                && path != null
                && path.Replace('\\', '/').Contains("Art/CraftPix/");
        }

        static void ImportCraftPix()
        {
            string[] files = Directory.GetFiles(CraftRoot, "*.png", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
                ImportSprite(files[i].Replace('\\', '/'));
        }

        static void ImportSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return;
            if (importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && importer.filterMode == FilterMode.Bilinear
                && !importer.mipmapEnabled
                && Mathf.Approximately(importer.spritePixelsPerUnit, 100f))
                return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.spritePixelsPerUnit = 100f;
            importer.SaveAndReimport();
        }

        static EnemyArt PackEnemy(string id)
        {
            Sprite[] walk = FramesIn(CraftRoot + "/enemies/" + id + "/walk");
            return new EnemyArt
            {
                id = id,
                down = CopySprites(walk),
                up = CopySprites(walk),
                side = CopySprites(walk),
                death = FramesIn(CraftRoot + "/enemies/" + id + "/death"),
                framesPerSecond = 10f
            };
        }

        static TowerArt Building(string id, string title, string folder, string shot)
        {
            Sprite projectile = SpriteAt(shot);
            var bases = new Sprite[3];
            var ranks = new RankArt[3];
            for (int i = 0; i < 3; i++)
            {
                bases[i] = SpriteAt(folder + "/" + (i + 1) + ".png");
                ranks[i] = new RankArt
                {
                    weapon = new Sprite[0],
                    projectile = projectile,
                    impact = new Sprite[0]
                };
            }

            return new TowerArt { id = id, title = title, bases = bases, ranks = ranks };
        }

        static Sprite[] FramesIn(string folder)
        {
            string[] files = Directory.GetFiles(folder, "*.png");
            System.Array.Sort(files, System.StringComparer.Ordinal);
            var sprites = new Sprite[files.Length];
            for (int i = 0; i < files.Length; i++)
                sprites[i] = SpriteAt(files[i].Replace('\\', '/'));
            return sprites;
        }

        static Sprite[] CopySprites(Sprite[] source)
        {
            var copy = new Sprite[source.Length];
            for (int i = 0; i < source.Length; i++)
                copy[i] = source[i];
            return copy;
        }

        static Sprite SpriteAt(string path)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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

    }
}
