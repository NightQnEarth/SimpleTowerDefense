using UnityEngine;

namespace SimpleTowerDefense.Game
{
    [CreateAssetMenu(menuName = "Tower Defense/Catalog")]
    public sealed class GameCatalog : ScriptableObject
    {
        public EnemyArt[] enemies;
        public TowerArt[] towers;
        public Sprite grass;
        public Sprite road;
        public Sprite roadEw;
        public Sprite roadSe;
        public Sprite roadSw;
        public Sprite roadNe;
        public Sprite roadNw;
        public Sprite tree;
        public Sprite gate;
        public Sprite[] water;
        public AudioClip ballistaShot;
        public AudioClip ballistaHit;
        public AudioClip portalShot;
        public AudioClip portalHit;
        public AudioClip enemyDie;
        public AudioClip baseHit;
        public AudioClip place;
        public AudioClip upgrade;
        public AudioClip sell;
        public AudioClip uiClick;
        public AudioClip uiDeny;
        public AudioClip victory;
        public AudioClip defeat;

        public EnemyArt FindEnemy(string id)
        {
            if (enemies == null)
                return null;
            for (int i = 0; i < enemies.Length; i++)
            {
                if (enemies[i] != null && enemies[i].id == id)
                    return enemies[i];
            }

            return null;
        }

        public TowerArt FindTower(string id)
        {
            if (towers == null)
                return null;
            for (int i = 0; i < towers.Length; i++)
            {
                if (towers[i] != null && towers[i].id == id)
                    return towers[i];
            }

            return null;
        }
    }

    [System.Serializable]
    public sealed class EnemyArt
    {
        public string id;
        public Sprite[] down;
        public Sprite[] up;
        public Sprite[] side;
        public Sprite[] death;
        public float framesPerSecond = 10f;
    }

    [System.Serializable]
    public sealed class TowerArt
    {
        public string id;
        public string title;
        public Sprite[] bases;
        public RankArt[] ranks;
    }

    [System.Serializable]
    public sealed class RankArt
    {
        public Sprite[] weapon;
        public Sprite projectile;
        public Sprite[] impact;
    }
}
