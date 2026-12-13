using NUnit.Framework;
using SimpleTowerDefense.Core;
using SimpleTowerDefense.Game;
using UnityEditor;
using UnityEngine;

namespace SimpleTowerDefense.Tests
{
    public class CatalogArtTests
    {
        const string CatalogPath = "Assets/Game/GameCatalog.asset";

        [Test]
        public void Catalog_HasWalkAndDeathFramesForEveryCampaignEnemy()
        {
            GameCatalog catalog = LoadCatalog();
            string[] ids = { Campaign.Leafbug, Campaign.Firebug, Campaign.Scorpion, Campaign.Crab };
            for (int i = 0; i < ids.Length; i++)
            {
                EnemyArt art = catalog.FindEnemy(ids[i]);
                Assert.IsNotNull(art, "Missing enemy art entry: " + ids[i]);
                AssertRowHasSprites(ids[i] + ".down", art.down);
                AssertRowHasSprites(ids[i] + ".up", art.up);
                AssertRowHasSprites(ids[i] + ".side", art.side);
                AssertRowHasSprites(ids[i] + ".death", art.death);
            }
        }

        [Test]
        public void Catalog_CoversEveryEnemySpawnedInCampaignLevels()
        {
            GameCatalog catalog = LoadCatalog();
            for (int level = 0; level < Campaign.LevelCount; level++)
            {
                LevelSpec spec = Campaign.GetLevel(level);
                for (int w = 0; w < spec.Waves.Length; w++)
                {
                    WaveSpec wave = spec.Waves[w];
                    for (int g = 0; g < wave.Groups.Length; g++)
                    {
                        string id = wave.Groups[g].EnemyId;
                        EnemyArt art = catalog.FindEnemy(id);
                        Assert.IsNotNull(art, "Level " + (level + 1) + " wave " + (w + 1) + " spawns '" + id + "' without catalog art.");
                        Assert.IsNotNull(First(art.down), "Level " + (level + 1) + " enemy '" + id + "' has empty down frames (would render invisible).");
                    }
                }
            }
        }

        [Test]
        public void Catalog_RoadPiecesComeFromTheTileset()
        {
            GameCatalog catalog = LoadCatalog();
            AssertPiece(catalog.road, "road-ns");
            AssertPiece(catalog.roadEw, "road-ew");
            AssertPiece(catalog.roadSe, "road-se");
            AssertPiece(catalog.roadSw, "road-sw");
            AssertPiece(catalog.roadNe, "road-ne");
            AssertPiece(catalog.roadNw, "road-nw");
        }

        [Test]
        public void Catalog_ArtComesFromCraftPixSelection()
        {
            GameCatalog catalog = LoadCatalog();
            Assert.IsTrue(AssetDatabase.GetAssetPath(catalog.grass).Contains("Art/CraftPix/"), "Grass is still the old tileset.");
            string[] ids = { Campaign.Leafbug, Campaign.Firebug, Campaign.Scorpion, Campaign.Crab };
            for (int i = 0; i < ids.Length; i++)
            {
                EnemyArt art = catalog.FindEnemy(ids[i]);
                string path = AssetDatabase.GetAssetPath(First(art.side));
                Assert.IsTrue(path.Contains("Art/CraftPix/enemies/" + ids[i]), ids[i] + " art path: " + path);
            }
        }

        [Test]
        public void Catalog_TowerWeaponsArePresent()
        {
            GameCatalog catalog = LoadCatalog();
            AssertTowerArt(catalog.FindTower(Campaign.Ballista), Campaign.Ballista);
            AssertTowerArt(catalog.FindTower(Campaign.Portal), Campaign.Portal);
        }

        static GameCatalog LoadCatalog()
        {
            GameCatalog catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(CatalogPath);
            Assert.IsNotNull(catalog, "GameCatalog.asset missing at " + CatalogPath);
            return catalog;
        }

        static void AssertRowHasSprites(string label, Sprite[] sprites)
        {
            Assert.IsNotNull(sprites, label + " is null");
            Assert.Greater(sprites.Length, 0, label + " is empty");
            Assert.IsNotNull(First(sprites), label + " first frame is null (invisible unit / broken catalog ref)");
            for (int i = 0; i < sprites.Length; i++)
                Assert.IsNotNull(sprites[i], label + "[" + i + "] is null");
        }

        static void AssertPiece(Sprite sprite, string file)
        {
            Assert.IsNotNull(sprite, file + " is missing from the catalog.");
            string path = AssetDatabase.GetAssetPath(sprite);
            Assert.IsTrue(path.Contains("Art/CraftPix/tiles/" + file), file + " path: " + path);
        }

        static void AssertTowerArt(TowerArt art, string id)
        {
            Assert.IsNotNull(art, "Missing tower art: " + id);
            Assert.IsNotNull(art.bases, id + ".bases");
            Assert.Greater(art.bases.Length, 0, id + ".bases empty");
            Assert.IsNotNull(art.bases[0], id + ".bases[0] null");
            Assert.IsNotNull(art.ranks, id + ".ranks");
            Assert.Greater(art.ranks.Length, 0, id + ".ranks empty");
            for (int i = 0; i < art.ranks.Length; i++)
            {
                RankArt rank = art.ranks[i];
                Assert.IsNotNull(rank, id + ".ranks[" + i + "]");
                Assert.IsTrue(rank.weapon == null || rank.weapon.Length == 0, id + " rank " + (i + 1) + " should stay a static building");
                Assert.IsNotNull(rank.projectile, id + " rank " + (i + 1) + " projectile missing");
            }
        }

        static Sprite First(Sprite[] sprites)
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
    }
}
