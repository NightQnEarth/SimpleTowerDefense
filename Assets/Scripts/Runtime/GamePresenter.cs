using System.Collections.Generic;
using SimpleTowerDefense.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SimpleTowerDefense.Game
{
    public sealed class GamePresenter : MonoBehaviour
    {
        const string UnlockedKey = "SimpleTowerDefense.Unlocked";

        [SerializeField] GameCatalog catalog;

        MatchSim _match;
        int _levelIndex;
        bool _playing;
        string _buildId = Campaign.Ballista;
        int _selectedTower = -1;
        string _notice;
        readonly List<SimEvent> _events = new List<SimEvent>();
        readonly Dictionary<int, EnemyView> _enemies = new Dictionary<int, EnemyView>();
        readonly List<TowerView> _towers = new List<TowerView>();
        readonly List<Cell> _path = new List<Cell>();

        Camera _camera;
        Transform _board;
        AudioSource _sfx;
        AudioSource _music;
        Font _font;
        Sprite _pixel;

        Canvas _canvas;
        GameObject _menu;
        GameObject _hud;
        Text _goldText;
        Text _livesText;
        Text _waveText;
        Text _noticeText;
        RectTransform _buildBar;
        GameObject _commandBar;
        Text _commandText;
        GameObject _endPanel;
        Text _endTitle;
        Material _spriteMaterial;

        void Awake()
        {
            _camera = Camera.main;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _pixel = MakePixel();
            _board = new GameObject("Board").transform;
            var listener = _camera != null ? _camera.GetComponent<AudioListener>() : null;
            if (listener == null && _camera != null)
                _camera.gameObject.AddComponent<AudioListener>();
            _sfx = gameObject.AddComponent<AudioSource>();
            _music = gameObject.AddComponent<AudioSource>();
            _spriteMaterial = SpriteMaterial();
            EnsureEventSystem();
            BuildCanvas();
            ShowMenu();
        }

        void Update()
        {
            if (!_playing || _match == null)
                return;

            _events.Clear();
            _match.Tick(Time.deltaTime, _events);
            ApplyEvents();
            SyncActors();
            RefreshHud();
            if (_match.Result == MatchResult.Playing)
                ReadPointer();
            else
                FinishMatch();
        }

        void ShowMenu()
        {
            _playing = false;
            ClearBoard();
            if (_endPanel != null)
                _endPanel.SetActive(false);
            if (_music != null)
                _music.Stop();
            _menu.SetActive(true);
            _hud.SetActive(false);
            RebuildMenu();
        }

        void StartLevel(int index)
        {
            _levelIndex = index;
            _match = new MatchSim(Campaign.GetLevel(index));
            _buildId = Campaign.Ballista;
            _selectedTower = -1;
            _notice = "";
            _playing = true;
            _endPanel.SetActive(false);
            if (_music != null)
                _music.Stop();
            _menu.SetActive(false);
            _hud.SetActive(true);
            BuildBoard();
            FrameCamera();
            RebuildBuildBar();
            RefreshHud();
        }

        void FinishMatch()
        {
            _playing = false;
            bool won = _match.Result == MatchResult.Won;
            if (catalog != null && _music != null)
            {
                _music.loop = false;
                _music.clip = won ? catalog.victory : catalog.defeat;
                if (_music.clip != null)
                    _music.Play();
            }
            if (won)
            {
                int unlocked = Mathf.Max(1, PlayerPrefs.GetInt(UnlockedKey, 1));
                if (_levelIndex + 1 >= unlocked && unlocked < Campaign.LevelCount)
                {
                    PlayerPrefs.SetInt(UnlockedKey, unlocked + 1);
                    PlayerPrefs.Save();
                }
            }

            _notice = won ? "Победа" : "Поражение";
            _commandBar.SetActive(false);
            _endTitle.text = _notice;
            _endPanel.SetActive(true);
            RefreshHud();
        }

        void ReadPointer()
        {
            if (_camera == null || !Pressed(out Vector2 screen) || OverUi())
                return;

            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, 10f));
            var cell = new Cell(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
            int towerIndex = TowerAt(cell);
            if (towerIndex >= 0)
            {
                _selectedTower = towerIndex;
                Click();
                RefreshHud();
                return;
            }

            ActionResult result = _match.TryPlace(_buildId, cell);
            if (result == ActionResult.Ok)
            {
                _selectedTower = _match.Towers.Count - 1;
                if (catalog != null)
                    Play(catalog.place);
                _notice = "";
            }
            else
            {
                if (catalog != null)
                    Play(catalog.uiDeny);
                _notice = Notice(result);
            }

            RefreshHud();
        }

        void ApplyEvents()
        {
            for (int i = 0; i < _events.Count; i++)
            {
                SimEvent ev = _events[i];
                if (ev.Type == SimEventType.Shot)
                {
                    if (catalog != null)
                        Play(ev.TowerStatsId == Campaign.Portal ? catalog.portalShot : catalog.ballistaShot);
                    SpawnShot(ev);
                }
                else if (ev.Type == SimEventType.Killed)
                {
                    if (catalog != null)
                        Play(catalog.enemyDie);
                    SpawnDeath(ev);
                    RemoveEnemy(ev.EnemyId);
                }
                else if (ev.Type == SimEventType.Leaked)
                {
                    if (catalog != null)
                        Play(catalog.baseHit);
                    RemoveEnemy(ev.EnemyId);
                }
            }
        }

        void SyncActors()
        {
            var alive = new HashSet<int>();
            for (int i = 0; i < _match.Enemies.Count; i++)
            {
                SimEnemy enemy = _match.Enemies[i];
                alive.Add(enemy.Id);
                if (!_enemies.TryGetValue(enemy.Id, out EnemyView view))
                {
                    view = CreateEnemy(enemy.StatsId);
                    _enemies.Add(enemy.Id, view);
                }

                Vec2 pos = _match.EnemyPosition(enemy);
                Vec2 dir = _match.EnemyDirection(enemy);
                view.Root.position = new Vector3(pos.X, pos.Y, 0f);
                view.Play(dir);
            }

            var stale = new List<int>();
            foreach (KeyValuePair<int, EnemyView> pair in _enemies)
            {
                if (!alive.Contains(pair.Key))
                    stale.Add(pair.Key);
            }

            for (int i = 0; i < stale.Count; i++)
                RemoveEnemy(stale[i]);

            while (_towers.Count < _match.Towers.Count)
                _towers.Add(CreateTower());
            while (_towers.Count > _match.Towers.Count)
            {
                Destroy(_towers[_towers.Count - 1].Root);
                _towers.RemoveAt(_towers.Count - 1);
            }

            for (int i = 0; i < _towers.Count; i++)
                _towers[i].Sync(_match.Towers[i], catalog, i == _selectedTower);
        }

        void BuildBoard()
        {
            ClearBoard();
            LevelSpec level = _match.Level;
            _path.Clear();
            for (int i = 0; i < level.Path.Length; i++)
                _path.Add(level.Path[i]);

            Sprite grass = catalog != null && catalog.grass != null ? catalog.grass : _pixel;
            Sprite roadSprite = catalog != null ? catalog.road : null;
            Sprite gate = catalog != null ? catalog.gate : null;
            Sprite tree = catalog != null ? catalog.tree : null;
            Sprite[] water = catalog != null ? catalog.water : null;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                    Put(grass, new Vector3(x + 0.5f, y + 0.5f, 0f), 0, 1f);
            }

            for (int i = 0; i < level.Water.Length; i++)
            {
                var view = Put(First(water), Center(level.Water[i]), 2, 1f);
                if (view != null && water != null && water.Length > 1)
                    view.gameObject.AddComponent<FrameLoop>().Play(water, 8f, true);
            }

            for (int i = 0; i < level.Path.Length; i++)
            {
                Vector3 pos = Center(level.Path[i]);
                SpriteRenderer road = Put(roadSprite, pos, 1, 1f);
                if (road != null && i < level.Path.Length - 1)
                {
                    Vector3 next = Center(level.Path[i + 1]);
                    road.transform.up = next - pos;
                }
            }

            if (level.Path.Length > 0)
                Put(gate, Center(level.Path[level.Path.Length - 1]), 4, 1.4f);

            for (int i = 0; i < level.Trees.Length; i++)
                Put(tree, Center(level.Trees[i]), 3, 1.1f);
        }

        void FrameCamera()
        {
            if (_camera == null)
                return;
            LevelSpec level = _match.Level;
            _camera.orthographic = true;
            _camera.transform.position = new Vector3(level.Width * 0.5f, level.Height * 0.5f, -10f);
            float aspect = Mathf.Max(0.5f, _camera.aspect);
            float size = Mathf.Max(level.Height * 0.55f, level.Width * 0.55f / aspect);
            _camera.orthographicSize = size;
            _camera.backgroundColor = new Color(0.18f, 0.38f, 0.18f);
        }

        void RefreshHud()
        {
            if (_match == null)
                return;
            _goldText.text = "Золото " + _match.Gold;
            _livesText.text = "Жизни " + _match.Lives;
            int wave = Mathf.Max(1, _match.CurrentWave);
            _waveText.text = "Волна " + wave + "/" + Mathf.Max(1, _match.WaveCount);
            _noticeText.text = _notice;
            if (!_playing)
                return;
            bool show = _selectedTower >= 0 && _selectedTower < _match.Towers.Count;
            _commandBar.SetActive(show);
            if (!show)
                return;
            SimTower tower = _match.Towers[_selectedTower];
            string title = tower.StatsId == Campaign.Portal ? "Портал" : "Баллиста";
            string next = tower.Rank >= 3 ? "Максимум" : "Улучшить за " + tower.UpgradeCost;
            _commandText.text = title + "  " + tower.Rank + "   " + next + "    Продать за " + (tower.Invested / 2);
        }

        void RebuildMenu()
        {
            for (int i = _menu.transform.childCount - 1; i >= 0; i--)
                Destroy(_menu.transform.GetChild(i).gameObject);

            Label(_menu.transform, "Уровни", 42, new Vector2(0.5f, 0.86f), new Vector2(600f, 70f));
            int unlocked = Mathf.Max(1, PlayerPrefs.GetInt(UnlockedKey, 1));
            for (int i = 0; i < Campaign.LevelCount; i++)
            {
                int index = i;
                bool open = i < unlocked;
                string caption = open ? (i + 1) + ". " + Campaign.GetLevel(i).Name : (i + 1) + ". Закрыто";
                Button button = MakeButton(_menu.transform, caption, open);
                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.72f - i * 0.09f);
                rect.sizeDelta = new Vector2(420f, 64f);
                if (open)
                    button.onClick.AddListener(() => { Click(); StartLevel(index); });
            }
        }

        void RebuildBuildBar()
        {
            for (int i = _buildBar.childCount - 1; i >= 0; i--)
                Destroy(_buildBar.GetChild(i).gameObject);

            string[] ids = _match.Level.AllowedTowers;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                TowerStats stats = _match.Level.Towers[id];
                string title = id == Campaign.Portal ? "Портал " + stats.Cost : "Баллиста " + stats.Cost;
                Button button = MakeButton(_buildBar, title, true);
                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(i * 0.5f, 0f);
                rect.anchorMax = new Vector2(i * 0.5f + 0.5f, 1f);
                rect.offsetMin = new Vector2(8f, 8f);
                rect.offsetMax = new Vector2(-8f, -8f);
                button.onClick.AddListener(() =>
                {
                    _buildId = id;
                    Click();
                });
            }
        }

        void UpgradeSelected()
        {
            ActionResult result = _match.TryUpgrade(_selectedTower);
            if (catalog != null)
                Play(result == ActionResult.Ok ? catalog.upgrade : catalog.uiDeny);
            _notice = result == ActionResult.Ok ? "" : Notice(result);
            RefreshHud();
        }

        void SellSelected()
        {
            ActionResult result = _match.TrySell(_selectedTower);
            if (catalog != null)
                Play(result == ActionResult.Ok ? catalog.sell : catalog.uiDeny);
            _selectedTower = -1;
            _notice = result == ActionResult.Ok ? "" : Notice(result);
            RefreshHud();
        }

        EnemyView CreateEnemy(string id)
        {
            EnemyArt art = catalog != null ? catalog.FindEnemy(id) : null;
            var root = new GameObject(id);
            root.transform.SetParent(_board, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 20;
            UseSprite(renderer);
            renderer.sprite = art != null ? First(art.down) : _pixel;
            if (art == null)
                renderer.color = new Color(0.4f, 0.8f, 0.35f);
            Fit(root.transform, renderer.sprite, 0.85f);
            var view = new EnemyView();
            view.Root = root.transform;
            view.Renderer = renderer;
            view.Art = art;
            view.Loop = root.AddComponent<FrameLoop>();
            return view;
        }

        TowerView CreateTower()
        {
            var root = new GameObject("Tower");
            root.transform.SetParent(_board, false);
            var baseRenderer = root.AddComponent<SpriteRenderer>();
            baseRenderer.sortingOrder = 10;
            UseSprite(baseRenderer);
            var weaponObject = new GameObject("Weapon");
            weaponObject.transform.SetParent(root.transform, false);
            weaponObject.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var weaponRenderer = weaponObject.AddComponent<SpriteRenderer>();
            weaponRenderer.sortingOrder = 11;
            UseSprite(weaponRenderer);
            var loop = weaponObject.AddComponent<FrameLoop>();
            var range = new GameObject("Range").AddComponent<LineRenderer>();
            range.transform.SetParent(root.transform, false);
            range.useWorldSpace = false;
            range.loop = true;
            range.positionCount = 32;
            range.widthMultiplier = 0.04f;
            range.material = LineMaterial();
            range.startColor = range.endColor = new Color(1f, 1f, 1f, 0.35f);
            var view = new TowerView();
            view.Root = root.transform;
            view.Base = baseRenderer;
            view.Weapon = weaponRenderer;
            view.Loop = loop;
            view.Range = range;
            return view;
        }

        void SpawnShot(SimEvent ev)
        {
            TowerArt art = catalog != null ? catalog.FindTower(ev.TowerStatsId) : null;
            int rank = 0;
            if (ev.TowerIndex >= 0 && ev.TowerIndex < _match.Towers.Count)
                rank = _match.Towers[ev.TowerIndex].Rank - 1;
            Sprite projectile = null;
            Sprite[] impact = null;
            if (art != null && art.ranks != null && rank >= 0 && rank < art.ranks.Length && art.ranks[rank] != null)
            {
                projectile = art.ranks[rank].projectile;
                impact = art.ranks[rank].impact;
            }

            var shot = new GameObject("Shot");
            shot.transform.SetParent(_board, false);
            shot.transform.position = new Vector3(ev.From.X, ev.From.Y, 0f);
            var renderer = shot.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 30;
            renderer.sprite = projectile != null ? projectile : _pixel;
            renderer.color = projectile != null ? Color.white : new Color(1f, 0.85f, 0.3f);
            Fit(shot.transform, renderer.sprite, 0.35f);
            AudioClip hit = null;
            if (catalog != null)
                hit = ev.TowerStatsId == Campaign.Portal ? catalog.portalHit : catalog.ballistaHit;
            UseSprite(renderer);
            shot.AddComponent<ShotFlight>().Begin(
                new Vector3(ev.To.X, ev.To.Y, 0f),
                impact,
                hit,
                _sfx);
        }

        void SpawnDeath(SimEvent ev)
        {
            EnemyArt art = catalog != null ? catalog.FindEnemy(ev.EnemyStatsId) : null;
            if (art == null || art.death == null || art.death.Length == 0)
                return;
            var death = new GameObject("Death");
            death.transform.SetParent(_board, false);
            death.transform.position = new Vector3(ev.To.X, ev.To.Y, 0f);
            var renderer = death.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 21;
            UseSprite(renderer);
            renderer.sprite = art.death[0];
            Fit(death.transform, renderer.sprite, 0.85f);
            death.AddComponent<FrameLoop>().Play(art.death, art.framesPerSecond, false);
        }

        void RemoveEnemy(int id)
        {
            if (!_enemies.TryGetValue(id, out EnemyView view))
                return;
            _enemies.Remove(id);
            if (view.Root != null)
                Destroy(view.Root.gameObject);
        }

        int TowerAt(Cell cell)
        {
            for (int i = 0; i < _match.Towers.Count; i++)
            {
                if (_match.Towers[i].Cell.Equals(cell))
                    return i;
            }

            return -1;
        }

        void ClearBoard()
        {
            for (int i = _board.childCount - 1; i >= 0; i--)
                Destroy(_board.GetChild(i).gameObject);
            _enemies.Clear();
            _towers.Clear();
        }

        SpriteRenderer Put(Sprite sprite, Vector3 position, int order, float height)
        {
            if (sprite == null)
                return null;
            var go = new GameObject(sprite.name);
            go.transform.SetParent(_board, false);
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            UseSprite(renderer);
            Fit(go.transform, sprite, height);
            return renderer;
        }

        static void Fit(Transform target, Sprite sprite, float worldHeight)
        {
            if (sprite == null)
                return;
            float height = sprite.rect.height / sprite.pixelsPerUnit;
            float scale = height > 0.01f ? worldHeight / height : 1f;
            target.localScale = new Vector3(scale, scale, 1f);
        }

        static Vector3 Center(Cell cell)
        {
            return new Vector3(cell.X + 0.5f, cell.Y + 0.5f, 0f);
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

        void Play(AudioClip clip)
        {
            if (clip != null && _sfx != null)
                _sfx.PlayOneShot(clip);
        }

        static string Notice(ActionResult result)
        {
            switch (result)
            {
                case ActionResult.NotEnoughGold: return "Не хватает золота";
                case ActionResult.Blocked: return "Сюда нельзя поставить";
                case ActionResult.OutOfBounds: return "Сюда нельзя поставить";
                case ActionResult.Occupied: return "Клетка занята";
                case ActionResult.TowerLocked: return "Башня ещё закрыта";
                case ActionResult.MaxRank: return "Башня уже третьего уровня";
                default: return "";
            }
        }

        void BuildCanvas()
        {
            var canvasObject = new GameObject("Canvas");
            _canvas = canvasObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObject.AddComponent<GraphicRaycaster>();

            _menu = new GameObject("Menu");
            _menu.transform.SetParent(canvasObject.transform, false);
            Stretch(_menu.AddComponent<RectTransform>());

            _hud = new GameObject("Hud");
            _hud.transform.SetParent(canvasObject.transform, false);
            Stretch(_hud.AddComponent<RectTransform>());
            _goldText = Label(_hud.transform, "", 32, new Vector2(0.16f, 0.95f), new Vector2(360f, 50f));
            _livesText = Label(_hud.transform, "", 32, new Vector2(0.4f, 0.95f), new Vector2(280f, 50f));
            _waveText = Label(_hud.transform, "", 32, new Vector2(0.64f, 0.95f), new Vector2(280f, 50f));
            _noticeText = Label(_hud.transform, "", 28, new Vector2(0.5f, 0.88f), new Vector2(700f, 44f));

            var bar = new GameObject("Build");
            bar.transform.SetParent(_hud.transform, false);
            _buildBar = bar.AddComponent<RectTransform>();
            _buildBar.anchorMin = new Vector2(0.05f, 0f);
            _buildBar.anchorMax = new Vector2(0.55f, 0f);
            _buildBar.pivot = new Vector2(0f, 0f);
            _buildBar.sizeDelta = new Vector2(0f, 90f);
            _buildBar.anchoredPosition = new Vector2(0f, 16f);

            _commandBar = new GameObject("Commands");
            _commandBar.transform.SetParent(_hud.transform, false);
            var commandRect = _commandBar.AddComponent<RectTransform>();
            commandRect.anchorMin = new Vector2(0.58f, 0f);
            commandRect.anchorMax = new Vector2(0.98f, 0f);
            commandRect.pivot = new Vector2(1f, 0f);
            commandRect.sizeDelta = new Vector2(0f, 110f);
            commandRect.anchoredPosition = new Vector2(0f, 12f);
            _commandText = Label(_commandBar.transform, "", 24, new Vector2(0.5f, 0.75f), new Vector2(700f, 40f));
            Button upgrade = MakeButton(_commandBar.transform, "Улучшить", true);
            RectTransform upgradeRect = upgrade.GetComponent<RectTransform>();
            upgradeRect.anchorMin = upgradeRect.anchorMax = new Vector2(0.28f, 0.28f);
            upgradeRect.anchoredPosition = Vector2.zero;
            upgrade.onClick.AddListener(UpgradeSelected);
            Button sell = MakeButton(_commandBar.transform, "Продать", true);
            RectTransform sellRect = sell.GetComponent<RectTransform>();
            sellRect.anchorMin = sellRect.anchorMax = new Vector2(0.72f, 0.28f);
            sellRect.anchoredPosition = Vector2.zero;
            sell.onClick.AddListener(SellSelected);
            Button levels = MakeButton(_hud.transform, "Уровни", true);
            RectTransform levelsRect = levels.GetComponent<RectTransform>();
            levelsRect.anchorMin = levelsRect.anchorMax = new Vector2(0.9f, 0.95f);
            levelsRect.sizeDelta = new Vector2(180f, 52f);
            levels.onClick.AddListener(() => { Click(); ShowMenu(); });
            BuildEndPanel();
        }

        void BuildEndPanel()
        {
            _endPanel = new GameObject("End");
            _endPanel.transform.SetParent(_hud.transform, false);
            var rect = _endPanel.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(520f, 240f);
            var image = _endPanel.AddComponent<Image>();
            image.sprite = _pixel;
            image.color = new Color(0.05f, 0.1f, 0.05f, 0.92f);
            _endTitle = Label(_endPanel.transform, "", 40, new Vector2(0.5f, 0.72f), new Vector2(480f, 70f));
            Button again = MakeButton(_endPanel.transform, "Заново", true);
            RectTransform againRect = again.GetComponent<RectTransform>();
            againRect.anchorMin = againRect.anchorMax = new Vector2(0.28f, 0.28f);
            againRect.sizeDelta = new Vector2(200f, 56f);
            again.onClick.AddListener(() => { Click(); StartLevel(_levelIndex); });
            Button back = MakeButton(_endPanel.transform, "К уровням", true);
            RectTransform backRect = back.GetComponent<RectTransform>();
            backRect.anchorMin = backRect.anchorMax = new Vector2(0.72f, 0.28f);
            backRect.sizeDelta = new Vector2(200f, 56f);
            back.onClick.AddListener(() => { Click(); ShowMenu(); });
            _endPanel.SetActive(false);
        }

        void Click()
        {
            if (catalog != null)
                Play(catalog.uiClick);
        }

        Text Label(Transform parent, string text, int size, Vector2 anchor, Vector2 dimensions)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = dimensions;
            var label = go.AddComponent<Text>();
            label.font = _font;
            label.fontSize = size;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
            label.text = text;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            return label;
        }

        Button MakeButton(Transform parent, string caption, bool interactable)
        {
            var go = new GameObject(caption);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(220f, 52f);
            var image = go.AddComponent<Image>();
            image.sprite = _pixel;
            image.color = interactable ? new Color(0.15f, 0.2f, 0.15f, 0.9f) : new Color(0.1f, 0.1f, 0.1f, 0.6f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;
            var text = Label(go.transform, caption, 24, new Vector2(0.5f, 0.5f), new Vector2(210f, 48f));
            text.raycastTarget = false;
            return button;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null)
                return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        Sprite MakePixel()
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, Color.white);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
        }

        void UseSprite(SpriteRenderer renderer)
        {
            if (renderer != null && _spriteMaterial != null)
                renderer.sharedMaterial = _spriteMaterial;
        }

        static Material SpriteMaterial()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");
            return shader != null ? new Material(shader) : null;
        }

        static Material LineMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null)
                shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            return shader != null ? new Material(shader) : null;
        }

        static bool OverUi()
        {
            if (EventSystem.current == null)
                return false;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
                return EventSystem.current.IsPointerOverGameObject(Touchscreen.current.primaryTouch.touchId.ReadValue());
            return EventSystem.current.IsPointerOverGameObject();
        }

        static bool Pressed(out Vector2 screen)
        {
            screen = default;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
            {
                screen = Touchscreen.current.primaryTouch.position.ReadValue();
                return true;
            }

            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                screen = Mouse.current.position.ReadValue();
                return true;
            }

            return false;
        }

        sealed class EnemyView
        {
            public Transform Root;
            public SpriteRenderer Renderer;
            public EnemyArt Art;
            public FrameLoop Loop;

            public void Play(Vec2 direction)
            {
                if (Art == null)
                    return;
                Sprite[] frames = Art.down;
                bool flip = false;
                if (Mathf.Abs(direction.X) > Mathf.Abs(direction.Y))
                {
                    frames = Art.side;
                    flip = direction.X < 0f;
                }
                else if (direction.Y > 0.1f)
                {
                    frames = Art.up;
                }

                Renderer.flipX = flip;
                Loop.Play(frames, Art.framesPerSecond, true);
            }
        }

        sealed class TowerView
        {
            public Transform Root;
            public SpriteRenderer Base;
            public SpriteRenderer Weapon;
            public FrameLoop Loop;
            public LineRenderer Range;

            public void Sync(SimTower tower, GameCatalog catalog, bool selected)
            {
                Root.position = new Vector3(tower.Cell.X + 0.5f, tower.Cell.Y + 0.5f, 0f);
                TowerArt art = catalog != null ? catalog.FindTower(tower.StatsId) : null;
                int rank = Mathf.Clamp(tower.Rank - 1, 0, 2);
                Sprite baseSprite = art != null && art.bases != null && rank < art.bases.Length ? art.bases[rank] : null;
                Base.sprite = baseSprite;
                Base.color = baseSprite != null ? Color.white : new Color(0.75f, 0.75f, 0.8f);
                Fit(Root, baseSprite, 1.15f);
                Sprite[] weapon = null;
                if (art != null && art.ranks != null && rank < art.ranks.Length && art.ranks[rank] != null)
                    weapon = art.ranks[rank].weapon;
                if (weapon != null && weapon.Length > 0)
                {
                    Weapon.gameObject.SetActive(true);
                    Loop.Play(weapon, 12f, true);
                    Vector3 aim = new Vector3(tower.Aim.X, tower.Aim.Y, 0f);
                    Vector3 delta = aim - Root.position;
                    if (delta.sqrMagnitude > 0.001f)
                        Weapon.transform.up = delta;
                }
                else
                {
                    Weapon.gameObject.SetActive(false);
                }

                Range.enabled = selected;
                if (!selected)
                    return;
                float scale = Root.localScale.x < 0.01f ? 1f : Root.localScale.x;
                float radius = tower.Range / scale;
                for (int i = 0; i < 32; i++)
                {
                    float angle = i / 32f * Mathf.PI * 2f;
                    Range.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
                }
            }
        }
    }

    public sealed class FrameLoop : MonoBehaviour
    {
        SpriteRenderer _renderer;
        Sprite[] _frames;
        float _fps = 10f;
        float _time;
        bool _loop = true;
        bool _playing;

        void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        public void Play(Sprite[] frames, float fps, bool loop)
        {
            if (frames == null || frames.Length == 0)
                return;
            if (_playing && _loop == loop && Same(frames))
                return;
            _frames = frames;
            _fps = fps <= 0f ? 10f : fps;
            _loop = loop;
            _time = 0f;
            _playing = true;
            if (_renderer == null)
                _renderer = GetComponent<SpriteRenderer>();
            _renderer.sprite = frames[0];
        }

        void Update()
        {
            if (!_playing || _frames == null || _frames.Length == 0)
                return;
            _time += Time.deltaTime;
            int frame = (int)(_time * _fps);
            if (!_loop && frame >= _frames.Length)
            {
                Destroy(gameObject);
                return;
            }

            _renderer.sprite = _frames[frame % _frames.Length];
        }

        bool Same(Sprite[] frames)
        {
            if (_frames == null || _frames.Length != frames.Length)
                return false;
            return _frames[0] == frames[0];
        }
    }

    public sealed class ShotFlight : MonoBehaviour
    {
        Vector3 _from;
        Vector3 _to;
        float _age;
        Sprite[] _impact;
        AudioClip _hit;
        AudioSource _source;
        bool _done;

        public void Begin(Vector3 to, Sprite[] impact, AudioClip hit, AudioSource source)
        {
            _from = transform.position;
            _to = to;
            _impact = impact;
            _hit = hit;
            _source = source;
        }

        void Update()
        {
            _age += Time.deltaTime;
            float t = Mathf.Clamp01(_age / 0.12f);
            transform.position = Vector3.Lerp(_from, _to, t);
            if (t < 1f || _done)
                return;
            _done = true;
            if (_source != null && _hit != null)
                _source.PlayOneShot(_hit);
            if (_impact != null && _impact.Length > 0)
            {
                GetComponent<SpriteRenderer>().sortingOrder = 31;
                var loop = gameObject.AddComponent<FrameLoop>();
                loop.Play(_impact, 16f, false);
                FitImpact();
                return;
            }

            Destroy(gameObject);
        }

        void FitImpact()
        {
            Sprite sprite = _impact[0];
            float height = sprite.rect.height / sprite.pixelsPerUnit;
            float scale = height > 0.01f ? 0.7f / height : 1f;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
