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
        bool _paused;
        string _buildId;
        int _selectedTower = -1;
        string _notice;
        readonly List<SimEvent> _events = new List<SimEvent>();
        readonly Dictionary<int, EnemyView> _enemies = new Dictionary<int, EnemyView>();
        readonly List<TowerView> _towers = new List<TowerView>();
        readonly List<Cell> _path = new List<Cell>();
        readonly List<RaycastResult> _uiHits = new List<RaycastResult>();
        SpriteRenderer _ghost;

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
        GameObject _confirmPanel;
        Text _confirmTitle;
        Text _confirmBody;
        System.Action _confirmAction;
        Button _fightButton;
        Button _pauseButton;
        Text _pauseLabel;
        Button _upgradeButton;
        Text _upgradeLabel;
        Text _sellLabel;
        GameObject _noticePlate;
        readonly List<Button> _buildButtons = new List<Button>();
        Material _spriteMaterial;
        readonly Dictionary<string, Material> _roadMaterials = new Dictionary<string, Material>();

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
            UiChrome.Ensure();
            EnsureEventSystem();
            BuildCanvas();
            ShowMenu();
        }

        void Update()
        {
            if (!_playing || _match == null)
            {
                HideGhost();
                return;
            }

            if (!_paused)
            {
                _events.Clear();
                _match.Tick(Time.deltaTime, _events);
                ApplyEvents();
                SyncActors();
            }

            RefreshHud();
            if (_match.Result == MatchResult.Playing)
            {
                ReadPointer();
                SyncGhost();
            }
            else
            {
                HideGhost();
                if (!_paused)
                    FinishMatch();
            }
        }

        void ShowMenu()
        {
            _playing = false;
            _paused = false;
            if (_endPanel != null)
                _endPanel.SetActive(false);
            if (_confirmPanel != null)
                _confirmPanel.SetActive(false);
            if (_music != null)
                _music.Stop();
            _menu.SetActive(true);
            _hud.SetActive(false);
            BuildMenuScene();
            RebuildMenu();
        }

        void StartLevel(int index)
        {
            _levelIndex = index;
            _match = new MatchSim(Campaign.GetLevel(index));
            _buildId = null;
            _selectedTower = -1;
            _notice = "";
            _playing = true;
            _paused = false;
            _endPanel.SetActive(false);
            if (_confirmPanel != null)
                _confirmPanel.SetActive(false);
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
            _paused = false;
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
                int unlocked = CampaignProgress.ClampUnlocked(PlayerPrefs.GetInt(UnlockedKey, 1), Campaign.LevelCount);
                int next = CampaignProgress.AfterWin(unlocked, _levelIndex, Campaign.LevelCount);
                if (next != unlocked)
                {
                    PlayerPrefs.SetInt(UnlockedKey, next);
                    PlayerPrefs.Save();
                }
            }

            _notice = won ? "Победа" : "Поражение";
            _commandBar.SetActive(false);
            _endTitle.text = CampaignProgress.MatchEndTitle(won, _levelIndex, Campaign.LevelCount);
            Ink(_endTitle);
            _endPanel.SetActive(true);
            RefreshHud();
        }

        static string TowerTitle(string id)
        {
            return id == Campaign.Portal ? "Огненная башня" : "Каменная башня";
        }

        void HideGhost()
        {
            if (_ghost != null)
                _ghost.enabled = false;
        }

        void SyncGhost()
        {
            if (string.IsNullOrEmpty(_buildId) || _camera == null || _board == null || !AimPoint(out Vector2 screen) || OverUi(screen))
            {
                HideGhost();
                return;
            }

            if (_ghost == null)
            {
                var ghost = new GameObject("Placement");
                ghost.transform.SetParent(_board, false);
                _ghost = ghost.AddComponent<SpriteRenderer>();
                _ghost.sortingOrder = 12;
                UseSprite(_ghost);
            }

            float depth = Mathf.Abs(_camera.transform.position.z);
            if (depth < 0.01f)
                depth = 10f;
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            var cell = new Cell(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
            _ghost.transform.position = new Vector3(cell.X + 0.5f, cell.Y + 0.5f, 0f);
            TowerArt art = catalog != null ? catalog.FindTower(_buildId) : null;
            Sprite sprite = art != null && art.bases != null && art.bases.Length > 0 ? art.bases[0] : null;
            _ghost.sprite = sprite != null ? sprite : _pixel;
            Fit(_ghost.transform, _ghost.sprite, 1.7f);
            bool legal = _match.CheckPlace(_buildId, cell) == ActionResult.Ok;
            _ghost.color = legal ? new Color(1f, 1f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f, 0.5f);
            _ghost.enabled = true;
        }

        static bool AimPoint(out Vector2 screen)
        {
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                screen = Touchscreen.current.primaryTouch.position.ReadValue();
                return true;
            }

            if (Mouse.current != null)
            {
                screen = Mouse.current.position.ReadValue();
                return true;
            }

            screen = default;
            return false;
        }

        void ReadPointer()
        {
            if (_camera == null || !Pressed(out Vector2 screen) || OverUi(screen))
                return;

            float depth = Mathf.Abs(_camera.transform.position.z);
            if (depth < 0.01f)
                depth = 10f;
            Vector3 world = _camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, depth));
            var cell = new Cell(Mathf.FloorToInt(world.x), Mathf.FloorToInt(world.y));
            int towerIndex = TowerAt(cell);
            if (towerIndex >= 0)
            {
                _selectedTower = towerIndex;
                _buildId = null;
                Click();
                RefreshHud();
                return;
            }

            if (string.IsNullOrEmpty(_buildId))
            {
                _selectedTower = -1;
                return;
            }

            ActionResult result = _match.TryPlace(_buildId, cell);
            if (result == ActionResult.Ok)
            {
                _selectedTower = _match.Towers.Count - 1;
                _buildId = null;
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
            var firing = new HashSet<int>();
            for (int i = 0; i < _events.Count; i++)
            {
                if (_events[i].Type == SimEventType.Shot && _events[i].TowerIndex >= 0)
                    firing.Add(_events[i].TowerIndex);
            }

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

                Vec2 dir = _match.EnemyDirection(enemy);
                view.Root.position = OnRoad(enemy.Distance);
                view.Play(dir);
                view.SetHealth(enemy.Health, enemy.MaxHealth);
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
                Destroy(_towers[_towers.Count - 1].Root.gameObject);
                _towers.RemoveAt(_towers.Count - 1);
            }

            for (int i = 0; i < _towers.Count; i++)
                _towers[i].Sync(_match.Towers[i], catalog, i == _selectedTower, firing.Contains(i));
        }

        const int MenuWidth = 18;
        const int MenuHeight = 10;

        void BuildMenuScene()
        {
            ClearBoard();
            if (_camera == null)
                _camera = Camera.main;
            FrameMenu();

            Sprite grass = catalog != null && catalog.grass != null ? catalog.grass : _pixel;
            Sprite roadEw = catalog != null ? catalog.roadEw : null;
            Sprite gate = catalog != null ? catalog.gate : null;
            Sprite tree = catalog != null ? catalog.tree : null;

            GetCameraWorldBounds(out float minX, out float maxX, out float minY, out float maxY);
            int x0 = Mathf.FloorToInt(minX) - 1;
            int x1 = Mathf.CeilToInt(maxX) + 1;
            int y0 = Mathf.FloorToInt(minY) - 1;
            int y1 = Mathf.CeilToInt(maxY) + 1;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                    Put(grass, new Vector3(x + 0.5f, y + 0.5f, 0f), 0, 1.02f);
            }

            int roadY = 0;
            for (int x = x0; x <= x1; x++)
                LayStrip(roadEw, new Vector3(x + 0.5f, roadY + 0.5f, 0f), true, 0f, 0f);

            if (gate != null)
            {
                Vector3 gatePos = new Vector3(MenuWidth - 0.3f, roadY + 0.5f, 0f);
                SpriteRenderer gateRenderer = Put(gate, gatePos, 4, 1f);
                if (gateRenderer != null)
                {
                    gateRenderer.transform.up = Vector3.right;
                    FitInside(gateRenderer.transform, gate, 1.05f, 0.72f);
                }
            }

            Cell[] trees =
            {
                new Cell(0, 8), new Cell(2, 8), new Cell(3, 6), new Cell(0, 4), new Cell(4, 3),
                new Cell(15, 8), new Cell(17, 7), new Cell(14, 5), new Cell(17, 4), new Cell(13, 3)
            };
            for (int i = 0; i < trees.Length; i++)
                Put(tree, Center(trees[i]), 3, 1.45f);

            PlaceMenuTower(Campaign.Ballista, new Vector3(2.4f, 4.4f, 0f), new Vector3(4.2f, 0.5f, 0f), 2);
            PlaceMenuTower(Campaign.Portal, new Vector3(15.6f, 4.4f, 0f), new Vector3(14.2f, 0.5f, 0f), 2);
            // Four campaign enemies on the road, clear of towers/gate, facing the gate (right).
            PlaceMenuEnemy(Campaign.Leafbug, new Vector3(3.0f, 0.5f, 0f), false);
            PlaceMenuEnemy(Campaign.Firebug, new Vector3(6.4f, 0.5f, 0f), false);
            PlaceMenuEnemy(Campaign.Scorpion, new Vector3(9.8f, 0.5f, 0f), false);
            PlaceMenuEnemy(Campaign.Crab, new Vector3(13.0f, 0.48f, 0f), false);
        }

        void FrameMenu()
        {
            if (_camera == null)
                return;
            _camera.orthographic = true;
            float aspect = Mathf.Max(0.5f, _camera.aspect);
            BoardFraming.Compute(MenuWidth, MenuHeight, aspect, out float size, out float cameraY);
            _camera.transform.position = new Vector3(MenuWidth * 0.5f, cameraY, -10f);
            _camera.orthographicSize = size;
            _camera.backgroundColor = new Color(0.12f, 0.28f, 0.14f);
        }

        void GetCameraWorldBounds(out float minX, out float maxX, out float minY, out float maxY)
        {
            float aspect = Mathf.Max(0.5f, _camera.aspect);
            float halfH = _camera.orthographicSize;
            float halfW = halfH * aspect;
            Vector3 center = _camera.transform.position;
            minX = center.x - halfW;
            maxX = center.x + halfW;
            minY = center.y - halfH;
            maxY = center.y + halfH;
        }

        void PlaceMenuTower(string id, Vector3 position, Vector3 aim, int rankIndex)
        {
            TowerArt art = catalog != null ? catalog.FindTower(id) : null;
            var root = new GameObject(id);
            root.transform.SetParent(_board, false);
            root.transform.position = position;
            var baseRenderer = root.AddComponent<SpriteRenderer>();
            baseRenderer.sortingOrder = 10;
            UseSprite(baseRenderer);
            Sprite baseSprite = null;
            if (art != null && art.bases != null && rankIndex >= 0 && rankIndex < art.bases.Length)
                baseSprite = art.bases[rankIndex];
            baseRenderer.sprite = baseSprite != null ? baseSprite : _pixel;
            if (baseSprite == null)
                baseRenderer.color = id == Campaign.Portal ? new Color(0.55f, 0.35f, 0.85f) : new Color(0.55f, 0.4f, 0.25f);
            Fit(root.transform, baseRenderer.sprite, 2.05f);

            Sprite[] weapon = null;
            if (art != null && art.ranks != null && rankIndex >= 0 && rankIndex < art.ranks.Length && art.ranks[rankIndex] != null)
                weapon = art.ranks[rankIndex].weapon;
            if (weapon == null || weapon.Length == 0)
                return;

            var weaponObject = new GameObject("Weapon");
            weaponObject.transform.SetParent(root.transform, false);
            weaponObject.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            var weaponRenderer = weaponObject.AddComponent<SpriteRenderer>();
            weaponRenderer.sortingOrder = 11;
            UseSprite(weaponRenderer);
            weaponObject.AddComponent<FrameLoop>().Play(weapon, 10f, true);
            Vector3 delta = aim - position;
            if (delta.sqrMagnitude > 0.001f)
                weaponObject.transform.up = delta;
        }

        void PlaceMenuEnemy(string id, Vector3 position, bool faceLeft)
        {
            EnemyArt art = catalog != null ? catalog.FindEnemy(id) : null;
            var root = new GameObject(id);
            root.transform.SetParent(_board, false);
            var renderer = root.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 20;
            UseSprite(renderer);
            Sprite[] frames = art != null && art.side != null && art.side.Length > 0 ? art.side : null;
            renderer.sprite = frames != null ? frames[0] : _pixel;
            bool nativeLeft = Campaign.EnemySideFacesLeft(id);
            renderer.flipX = faceLeft ^ nativeLeft;
            if (frames == null)
                renderer.color = new Color(0.85f, 0.35f, 0.2f);
            float height = id == Campaign.Leafbug ? 0.85f : id == Campaign.Scorpion ? 1.4f : id == Campaign.Crab ? 1.15f : 1.05f;
            position.y += RoadTurns.FootLift(height);
            root.transform.position = position;
            Fit(root.transform, renderer.sprite, height);
            if (frames != null)
                root.AddComponent<FrameLoop>().Play(frames, art.framesPerSecond, true);
        }

        void BuildBoard()
        {
            ClearBoard();
            LevelSpec level = _match.Level;
            _path.Clear();
            for (int i = 0; i < level.Path.Length; i++)
                _path.Add(level.Path[i]);

            Sprite grass = catalog != null && catalog.grass != null ? catalog.grass : _pixel;
            Sprite gate = catalog != null ? catalog.gate : null;
            Sprite tree = catalog != null ? catalog.tree : null;
            for (int y = 0; y < level.Height; y++)
            {
                for (int x = 0; x < level.Width; x++)
                    Put(grass, new Vector3(x + 0.5f, y + 0.5f, 0f), 0, 1.01f);
            }

            Sprite water = catalog != null && catalog.water != null && catalog.water.Length > 0 ? catalog.water[0] : null;
            for (int i = 0; i < level.Water.Length; i++)
            {
                SpriteRenderer pond = Put(water != null ? water : _pixel, Center(level.Water[i]), 2, 1f);
                if (pond != null && water == null)
                    pond.color = new Color(0.23f, 0.36f, 0.24f);
            }

            LayPath(level.Path);

            if (level.Path.Length > 0 && gate != null)
            {
                Cell end = level.Path[level.Path.Length - 1];
                Vector3 exit = Vector3.right;
                if (level.Path.Length > 1)
                {
                    Cell before = level.Path[level.Path.Length - 2];
                    exit = new Vector3(end.X - before.X, end.Y - before.Y, 0f);
                }
                SpriteRenderer gateRenderer = Put(gate, Center(end) + exit * 0.2f, 4, 1f);
                if (gateRenderer != null)
                {
                    gateRenderer.transform.up = exit;
                    FitInside(gateRenderer.transform, gate, 1.05f, 0.72f);
                }
            }

            for (int i = 0; i < level.Trees.Length; i++)
                Put(tree, Center(level.Trees[i]), 3, 1.55f);
        }

        void FrameCamera()
        {
            if (_camera == null || _match == null)
                return;
            LevelSpec level = _match.Level;
            _camera.orthographic = true;
            float aspect = Mathf.Max(0.5f, _camera.aspect);
            BoardFraming.Compute(level.Width, level.Height, aspect, out float size, out float cameraY);
            _camera.transform.position = new Vector3(level.Width * 0.5f, cameraY, -10f);
            _camera.orthographicSize = size;
            _camera.backgroundColor = new Color(0.12f, 0.28f, 0.14f);
        }

        void RefreshHud()
        {
            if (_match == null)
                return;
            _goldText.text = "Золото " + _match.Gold;
            _livesText.text = "Жизни " + _match.Lives;
            bool preparing = _playing && _match.IsPreparing;
            if (_fightButton != null)
                _fightButton.gameObject.SetActive(preparing);
            if (preparing)
                _waveText.text = "Старт через " + Mathf.CeilToInt(_match.PreparationRemaining);
            else
            {
                int wave = Mathf.Max(1, _match.CurrentWave);
                _waveText.text = "Волна " + wave + "/" + Mathf.Max(1, _match.WaveCount);
            }
            _noticeText.text = _notice ?? "";
            if (_noticePlate != null)
                _noticePlate.SetActive(!string.IsNullOrEmpty(_notice));
            if (_buildBar != null)
                _buildBar.gameObject.SetActive(_playing && _match.Result == MatchResult.Playing);
            if (_pauseButton != null)
            {
                _pauseButton.gameObject.SetActive(_playing && _match.Result == MatchResult.Playing);
                if (_pauseLabel != null)
                    _pauseLabel.text = _paused ? ">" : "II";
            }
            RefreshBuildSelection();
            if (!_playing)
                return;
            bool show = _selectedTower >= 0 && _selectedTower < _match.Towers.Count;
            _commandBar.SetActive(show);
            if (!show)
                return;
            SimTower tower = _match.Towers[_selectedTower];
            string title = TowerTitle(tower.StatsId);
            _commandText.text = title + "   ·   уровень " + tower.Rank;
            bool maxed = tower.Rank >= 3;
            _upgradeLabel.text = maxed ? "Максимум" : "Улучшить  " + tower.UpgradeCost;
            _upgradeLabel.color = maxed ? UiChrome.Ink : UiChrome.Cream;
            _upgradeButton.interactable = !maxed;
            Image upgradeImage = _upgradeButton.GetComponent<Image>();
            if (upgradeImage != null)
                upgradeImage.sprite = maxed ? UiChrome.ButtonMuted : UiChrome.Button;
            _sellLabel.text = "Продать  " + (tower.Invested / 2);
        }

        void RebuildMenu()
        {
            for (int i = _menu.transform.childCount - 1; i >= 0; i--)
                Destroy(_menu.transform.GetChild(i).gameObject);

            var card = new GameObject("Card");
            card.transform.SetParent(_menu.transform, false);
            var cardRect = card.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0f);
            cardRect.anchorMax = new Vector2(0.5f, 1f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(560f, -72f);
            var cardImage = card.AddComponent<Image>();
            cardImage.sprite = UiChrome.Panel;
            cardImage.type = Image.Type.Sliced;
            cardImage.raycastTarget = false;
            var layout = card.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 18, 18);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var titleRow = new GameObject("Title");
            titleRow.transform.SetParent(card.transform, false);
            var titleLayout = titleRow.AddComponent<LayoutElement>();
            titleLayout.preferredHeight = 56f;
            titleLayout.minHeight = 44f;
            titleLayout.flexibleHeight = 0f;
            Text title = StretchText(titleRow.transform, 36, new Vector2(10f, 2f));
            title.text = "Оборона ворот";
            Ink(title);

            int unlocked = CampaignProgress.ClampUnlocked(PlayerPrefs.GetInt(UnlockedKey, 1), Campaign.LevelCount);
            for (int i = 0; i < Campaign.LevelCount; i++)
            {
                int index = i;
                bool open = i < unlocked;
                string caption = open ? (i + 1) + ". " + Campaign.GetLevel(i).Name : (i + 1) + ". Закрыто";
                Button button = MakeButton(card.transform, caption, open);
                var element = button.gameObject.AddComponent<LayoutElement>();
                element.preferredHeight = 52f;
                element.minHeight = 40f;
                element.flexibleHeight = 1f;
                if (open)
                    button.onClick.AddListener(() => { Click(); StartLevel(index); });
            }

            Button reset = MakeIconButton(_menu.transform, "*", AskResetCampaign);
            PlaceCorner(reset.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(64f, 64f));
        }

        void RebuildBuildBar()
        {
            for (int i = _buildBar.childCount - 1; i >= 0; i--)
                Destroy(_buildBar.GetChild(i).gameObject);
            _buildButtons.Clear();

            string[] ids = _match.Level.AllowedTowers;
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i];
                TowerStats stats = _match.Level.Towers[id];
                string title = TowerTitle(id) + "  " + stats.Cost;
                Button button = MakeButton(_buildBar, title, true);
                RectTransform rect = button.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
                rect.pivot = new Vector2(0f, 0f);
                rect.anchoredPosition = new Vector2(24f + i * 360f, 22f);
                rect.sizeDelta = new Vector2(348f, 72f);
                _buildButtons.Add(button);
                button.onClick.AddListener(() =>
                {
                    _buildId = id;
                    _selectedTower = -1;
                    Click();
                    RefreshHud();
                });
            }

            RefreshBuildSelection();
        }

        void RefreshBuildSelection()
        {
            if (_match == null)
                return;
            string[] ids = _match.Level.AllowedTowers;
            for (int i = 0; i < _buildButtons.Count; i++)
            {
                Image image = _buildButtons[i].GetComponent<Image>();
                if (image == null)
                    continue;
                bool selected = !string.IsNullOrEmpty(_buildId) && i < ids.Length && ids[i] == _buildId;
                image.sprite = selected ? UiChrome.ButtonActive : UiChrome.Button;
            }
        }

        void TogglePause()
        {
            if (!_playing || _match == null || _match.Result != MatchResult.Playing)
                return;
            Click();
            _paused = !_paused;
            RefreshHud();
        }

        void AskRestartLevel()
        {
            if (!_playing)
                return;
            Click();
            ShowConfirm(
                "Перезапустить уровень",
                "Текущая попытка будет потеряна. Начать уровень заново?",
                () => StartLevel(_levelIndex));
        }

        void AskResetCampaign()
        {
            Click();
            ShowConfirm(
                "Начать кампанию заново",
                "Весь прогресс кампании будет потерян. Продолжить?",
                ResetCampaign);
        }

        void ResetCampaign()
        {
            PlayerPrefs.SetInt(UnlockedKey, CampaignProgress.ResetValue());
            PlayerPrefs.Save();
            RebuildMenu();
        }

        void ShowConfirm(string title, string body, System.Action action)
        {
            if (_confirmPanel == null)
                return;
            _confirmTitle.text = title;
            _confirmBody.text = body;
            Ink(_confirmTitle);
            Ink(_confirmBody);
            _confirmAction = action;
            _confirmPanel.SetActive(true);
        }

        void HideConfirm()
        {
            if (_confirmPanel != null)
                _confirmPanel.SetActive(false);
            _confirmAction = null;
        }

        void AcceptConfirm()
        {
            System.Action action = _confirmAction;
            HideConfirm();
            if (action != null)
                action();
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

        public const float EnemyDrawHeight = 1.05f;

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
            if (renderer.sprite == null)
            {
                renderer.sprite = _pixel;
                renderer.color = new Color(0.85f, 0.35f, 0.25f, 1f);
            }
            Fit(root.transform, renderer.sprite, EnemyDrawHeight);

            var bar = new GameObject("Hp");
            bar.transform.SetParent(root.transform, false);
            bar.transform.localPosition = new Vector3(0f, 0.58f, 0f);
            bar.transform.localScale = Vector3.one;

            var backObject = new GameObject("Back");
            backObject.transform.SetParent(bar.transform, false);
            var back = backObject.AddComponent<SpriteRenderer>();
            back.sprite = _pixel;
            back.color = new Color(0.1f, 0.08f, 0.08f, 0.92f);
            back.sortingOrder = 24;
            UseSprite(back);
            backObject.transform.localScale = new Vector3(0.72f, 0.1f, 1f);

            var fillObject = new GameObject("Fill");
            fillObject.transform.SetParent(bar.transform, false);
            var fill = fillObject.AddComponent<SpriteRenderer>();
            fill.sprite = _pixel;
            fill.color = new Color(0.35f, 0.85f, 0.3f, 1f);
            fill.sortingOrder = 25;
            UseSprite(fill);
            fillObject.transform.localScale = new Vector3(0.68f, 0.07f, 1f);

            var view = new EnemyView();
            view.Root = root.transform;
            view.Renderer = renderer;
            view.Art = art;
            view.Loop = root.AddComponent<FrameLoop>();
            view.HealthRoot = bar.transform;
            view.HealthBack = back;
            view.HealthFill = fill;
            view.HealthWidth = 0.68f;
            view.HealthHeight = 0.07f;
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

        Vector3 OnRoad(float distance)
        {
            Vec2 point = RoadTurns.PlaceWalker(_match.Level.Path, distance, EnemyDrawHeight);
            return new Vector3(point.X, point.Y, 0f);
        }

        Vector3 OnRoad(int enemyId, Vec2 fallback)
        {
            for (int i = 0; i < _match.Enemies.Count; i++)
            {
                SimEnemy enemy = _match.Enemies[i];
                if (enemy.Id == enemyId)
                    return OnRoad(enemy.Distance);
            }

            float distance = RoadTurns.DistanceOf(_match.Level.Path, fallback);
            if (distance < 0f)
                return new Vector3(fallback.X, fallback.Y, 0f);
            return OnRoad(distance);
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
                OnRoad(ev.EnemyId, ev.To),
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
            death.transform.position = OnRoad(ev.EnemyId, ev.To);
            var renderer = death.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 21;
            UseSprite(renderer);
            renderer.sprite = art.death[0];
            Fit(death.transform, renderer.sprite, EnemyDrawHeight);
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
            {
                Transform child = _board.GetChild(i);
                MeshFilter filter = child.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null)
                    Destroy(filter.sharedMesh);
                Destroy(child.gameObject);
            }
            _enemies.Clear();
            _towers.Clear();
            _ghost = null;
        }

        void LayPath(Cell[] path)
        {
            if (path == null)
                return;
            for (int i = 0; i < path.Length; i++)
            {
                RoadPiece piece = RoadTurns.PieceAt(path, i);
                Vector3 pos = Center(path[i]);
                if (RoadTurns.IsStraight(piece))
                {
                    RoadTurns.StraightEnds(path, i, out float low, out float high);
                    LayStrip(RoadSprite(piece), pos, piece == RoadPiece.EastWest, low, high);
                }
                else
                    Put(RoadSprite(piece), pos, 2, 1f);
            }
        }

        Sprite RoadSprite(RoadPiece piece)
        {
            if (catalog == null)
                return null;
            switch (piece)
            {
                case RoadPiece.EastWest: return catalog.roadEw;
                case RoadPiece.SouthEast: return catalog.roadSe;
                case RoadPiece.SouthWest: return catalog.roadSw;
                case RoadPiece.NorthEast: return catalog.roadNe;
                case RoadPiece.NorthWest: return catalog.roadNw;
                default: return catalog.road;
            }
        }

        void LayStrip(Sprite sprite, Vector3 pos, bool horizontal, float low, float high)
        {
            if (sprite == null || sprite.texture == null)
                return;
            float half = RoadTurns.HalfWidth;
            float end = RoadTurns.EndOverlap;
            Vector3 sw;
            Vector3 se;
            Vector3 nw;
            Vector3 ne;
            if (horizontal)
            {
                sw = new Vector3(-end, low - half, 0f);
                se = new Vector3(end, high - half, 0f);
                nw = new Vector3(-end, low + half, 0f);
                ne = new Vector3(end, high + half, 0f);
            }
            else
            {
                sw = new Vector3(low - half, -end, 0f);
                se = new Vector3(low + half, -end, 0f);
                nw = new Vector3(high - half, end, 0f);
                ne = new Vector3(high + half, end, 0f);
            }

            Rect rect = sprite.textureRect;
            float tw = sprite.texture.width;
            float th = sprite.texture.height;
            float u0 = rect.xMin / tw;
            float u1 = rect.xMax / tw;
            float v0 = rect.yMin / th;
            float v1 = rect.yMax / th;
            var mesh = new Mesh { name = sprite.name };
            mesh.vertices = new[] { sw, se, nw, ne };
            mesh.uv = new[]
            {
                new Vector2(u0, v0),
                new Vector2(u1, v0),
                new Vector2(u0, v1),
                new Vector2(u1, v1)
            };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();

            var go = new GameObject(sprite.name);
            go.transform.SetParent(_board, false);
            go.transform.position = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = RoadMaterial(sprite);
            renderer.sortingOrder = 1;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        Material RoadMaterial(Sprite sprite)
        {
            if (_spriteMaterial == null || sprite == null || sprite.texture == null)
                return _spriteMaterial;
            string key = sprite.name;
            if (_roadMaterials.TryGetValue(key, out Material cached) && cached != null)
                return cached;
            var material = new Material(_spriteMaterial);
            material.mainTexture = sprite.texture;
            _roadMaterials[key] = material;
            return material;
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

        static void FitInside(Transform target, Sprite sprite, float maxWidth, float maxHeight)
        {
            if (sprite == null)
                return;
            float width = sprite.rect.width / sprite.pixelsPerUnit;
            float height = sprite.rect.height / sprite.pixelsPerUnit;
            float scaleW = width > 0.01f ? maxWidth / width : 1f;
            float scaleH = height > 0.01f ? maxHeight / height : 1f;
            float scale = Mathf.Min(scaleW, scaleH);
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
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var safe = new GameObject("Safe");
            safe.transform.SetParent(canvasObject.transform, false);
            Stretch(safe.AddComponent<RectTransform>());
            safe.AddComponent<SafeArea>();

            _menu = new GameObject("Menu");
            _menu.transform.SetParent(safe.transform, false);
            Stretch(_menu.AddComponent<RectTransform>());

            _hud = new GameObject("Hud");
            _hud.transform.SetParent(safe.transform, false);
            Stretch(_hud.AddComponent<RectTransform>());

            var top = new GameObject("Top");
            top.transform.SetParent(_hud.transform, false);
            var topRect = top.AddComponent<RectTransform>();
            topRect.anchorMin = new Vector2(0f, 1f);
            topRect.anchorMax = new Vector2(1f, 1f);
            topRect.pivot = new Vector2(0.5f, 1f);
            topRect.anchoredPosition = new Vector2(0f, -12f);
            topRect.sizeDelta = new Vector2(-32f, 68f);
            var topLayout = top.AddComponent<HorizontalLayoutGroup>();
            topLayout.spacing = 12f;
            topLayout.childAlignment = TextAnchor.MiddleCenter;
            topLayout.childControlWidth = true;
            topLayout.childControlHeight = true;
            topLayout.childForceExpandWidth = false;
            topLayout.childForceExpandHeight = true;
            _goldText = MakeStat(top.transform, "Gold");
            _livesText = MakeStat(top.transform, "Lives");
            _waveText = MakeStat(top.transform, "Wave");
            _pauseButton = MakeIconButton(top.transform, "II", TogglePause);
            _pauseLabel = _pauseButton.GetComponentInChildren<Text>();
            var pauseLayout = _pauseButton.gameObject.AddComponent<LayoutElement>();
            pauseLayout.preferredWidth = 72f;
            pauseLayout.minWidth = 64f;
            pauseLayout.flexibleWidth = 0f;
            Button restart = MakeIconButton(top.transform, "R", AskRestartLevel);
            var restartLayout = restart.gameObject.AddComponent<LayoutElement>();
            restartLayout.preferredWidth = 72f;
            restartLayout.minWidth = 64f;
            restartLayout.flexibleWidth = 0f;
            Button levels = MakeButton(top.transform, "Уровни", true);
            var levelsLayout = levels.gameObject.AddComponent<LayoutElement>();
            levelsLayout.preferredWidth = 180f;
            levelsLayout.minWidth = 140f;
            levelsLayout.flexibleWidth = 0f;
            levels.onClick.AddListener(() => { Click(); ShowMenu(); });

            _noticePlate = new GameObject("Notice");
            _noticePlate.transform.SetParent(_hud.transform, false);
            var noticeRect = _noticePlate.AddComponent<RectTransform>();
            noticeRect.anchorMin = noticeRect.anchorMax = new Vector2(0.5f, 1f);
            noticeRect.pivot = new Vector2(0.5f, 1f);
            noticeRect.anchoredPosition = new Vector2(0f, -104f);
            noticeRect.sizeDelta = new Vector2(680f, 64f);
            var noticeImage = _noticePlate.AddComponent<Image>();
            noticeImage.sprite = UiChrome.Panel;
            noticeImage.type = Image.Type.Sliced;
            noticeImage.raycastTarget = false;
            _noticeText = StretchText(_noticePlate.transform, 24, new Vector2(20f, 8f));
            Ink(_noticeText);
            _noticePlate.SetActive(false);

            var bar = new GameObject("Build");
            bar.transform.SetParent(_hud.transform, false);
            _buildBar = bar.AddComponent<RectTransform>();
            _buildBar.anchorMin = new Vector2(0f, 0f);
            _buildBar.anchorMax = new Vector2(0f, 0f);
            _buildBar.pivot = new Vector2(0f, 0f);
            _buildBar.anchoredPosition = Vector2.zero;
            _buildBar.sizeDelta = new Vector2(560f, 110f);

            _commandBar = new GameObject("Commands");
            _commandBar.transform.SetParent(_hud.transform, false);
            var commandRect = _commandBar.AddComponent<RectTransform>();
            commandRect.anchorMin = commandRect.anchorMax = new Vector2(1f, 0f);
            commandRect.pivot = new Vector2(1f, 0f);
            commandRect.anchoredPosition = new Vector2(-24f, 18f);
            commandRect.sizeDelta = new Vector2(520f, 140f);
            var commandImage = _commandBar.AddComponent<Image>();
            commandImage.sprite = UiChrome.Panel;
            commandImage.type = Image.Type.Sliced;
            commandImage.raycastTarget = false;
            _commandText = StretchText(_commandBar.transform, 24, new Vector2(18f, 8f));
            var commandTextRect = _commandText.rectTransform;
            commandTextRect.anchorMin = new Vector2(0f, 1f);
            commandTextRect.anchorMax = new Vector2(1f, 1f);
            commandTextRect.pivot = new Vector2(0.5f, 1f);
            commandTextRect.anchoredPosition = new Vector2(0f, -16f);
            commandTextRect.sizeDelta = new Vector2(-40f, 36f);
            Ink(_commandText);
            _upgradeButton = MakeButton(_commandBar.transform, "Улучшить", true);
            _upgradeLabel = _upgradeButton.GetComponentInChildren<Text>();
            PlaceCorner(_upgradeButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(18f, 16f), new Vector2(230f, 60f));
            _upgradeButton.onClick.AddListener(UpgradeSelected);
            Button sell = MakeButton(_commandBar.transform, "Продать", true);
            _sellLabel = sell.GetComponentInChildren<Text>();
            PlaceCorner(sell.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-18f, 16f), new Vector2(230f, 60f));
            sell.onClick.AddListener(SellSelected);

            _fightButton = MakeButton(_hud.transform, "В бой", true);
            RectTransform fightRect = _fightButton.GetComponent<RectTransform>();
            fightRect.anchorMin = fightRect.anchorMax = new Vector2(0.5f, 0f);
            fightRect.pivot = new Vector2(0.5f, 0.5f);
            fightRect.anchoredPosition = new Vector2(0f, 58f);
            fightRect.sizeDelta = new Vector2(280f, 72f);
            _fightButton.onClick.AddListener(SkipPreparation);
            _fightButton.gameObject.SetActive(false);
            BuildEndPanel();
            BuildConfirmPanel(safe.transform);
        }

        void SkipPreparation()
        {
            if (_match == null)
                return;
            Click();
            _match.SkipPreparation();
            RefreshHud();
        }

        public void DebugStartLevel(int index)
        {
            StartLevel(index);
        }

        public void DebugSkipPreparation()
        {
            if (_match != null)
                _match.SkipPreparation();
        }

        public void DebugReframe()
        {
            if (_camera == null)
                _camera = Camera.main;
            if (_playing && _match != null)
                FrameCamera();
            else if (!_playing)
                BuildMenuScene();
            else
                FrameMenu();
        }

        public void DebugPlaceAndSelect()
        {
            if (_match == null)
                return;
            _buildId = _match.Level.AllowedTowers[0];
            if (!LevelBuild.TryFindOpenCell(_match.Level, out Cell cell))
                return;
            if (_match.TryPlace(_buildId, cell) != ActionResult.Ok)
                return;
            _selectedTower = _match.Towers.Count - 1;
            _buildId = null;
            RefreshHud();
        }

        public void DebugShowResult(bool won)
        {
            _playing = false;
            _endTitle.text = CampaignProgress.MatchEndTitle(won, Campaign.LevelCount - 1, Campaign.LevelCount);
            Ink(_endTitle);
            _endPanel.SetActive(true);
            _fightButton.gameObject.SetActive(false);
            _buildBar.gameObject.SetActive(false);
            _commandBar.SetActive(false);
        }

        void BuildEndPanel()
        {
            _endPanel = new GameObject("End");
            _endPanel.transform.SetParent(_hud.transform, false);
            var rect = _endPanel.AddComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(640f, 280f);
            var image = _endPanel.AddComponent<Image>();
            image.sprite = UiChrome.Panel;
            image.type = Image.Type.Sliced;
            _endTitle = StretchText(_endPanel.transform, 36, new Vector2(24f, 8f));
            var titleRect = _endTitle.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -18f);
            titleRect.sizeDelta = new Vector2(-48f, 110f);
            _endTitle.verticalOverflow = VerticalWrapMode.Overflow;
            _endTitle.resizeTextForBestFit = false;
            _endTitle.fontSize = 34;
            Ink(_endTitle);
            Button again = MakeButton(_endPanel.transform, "Заново", true);
            PlaceCorner(again.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(250f, 64f));
            again.onClick.AddListener(() => { Click(); StartLevel(_levelIndex); });
            Button back = MakeButton(_endPanel.transform, "К уровням", true);
            PlaceCorner(back.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(250f, 64f));
            back.onClick.AddListener(() => { Click(); ShowMenu(); });
            _endPanel.SetActive(false);
        }

        void BuildConfirmPanel(Transform parent)
        {
            _confirmPanel = new GameObject("Confirm");
            _confirmPanel.transform.SetParent(parent, false);
            Stretch(_confirmPanel.AddComponent<RectTransform>());
            var dim = _confirmPanel.AddComponent<Image>();
            dim.sprite = _pixel;
            dim.color = new Color(0f, 0f, 0f, 0.45f);
            dim.raycastTarget = true;

            var box = new GameObject("Box");
            box.transform.SetParent(_confirmPanel.transform, false);
            var boxRect = box.AddComponent<RectTransform>();
            boxRect.anchorMin = boxRect.anchorMax = new Vector2(0.5f, 0.5f);
            boxRect.sizeDelta = new Vector2(640f, 300f);
            var boxImage = box.AddComponent<Image>();
            boxImage.sprite = UiChrome.Panel;
            boxImage.type = Image.Type.Sliced;

            _confirmTitle = StretchText(box.transform, 32, new Vector2(24f, 8f));
            var titleRect = _confirmTitle.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -20f);
            titleRect.sizeDelta = new Vector2(-40f, 56f);

            _confirmBody = StretchText(box.transform, 24, new Vector2(28f, 8f));
            var bodyRect = _confirmBody.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 0.5f);
            bodyRect.anchorMax = new Vector2(1f, 0.5f);
            bodyRect.pivot = new Vector2(0.5f, 0.5f);
            bodyRect.anchoredPosition = new Vector2(0f, 18f);
            bodyRect.sizeDelta = new Vector2(-48f, 100f);

            Button yes = MakeButton(box.transform, "Да", true);
            PlaceCorner(yes.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(28f, 24f), new Vector2(250f, 64f));
            yes.onClick.AddListener(() => { Click(); AcceptConfirm(); });
            Button no = MakeButton(box.transform, "Нет", true);
            PlaceCorner(no.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-28f, 24f), new Vector2(250f, 64f));
            no.onClick.AddListener(() => { Click(); HideConfirm(); });
            _confirmPanel.SetActive(false);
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

        Text MakeStat(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.sprite = UiChrome.Panel;
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            var layout = go.AddComponent<LayoutElement>();
            layout.flexibleWidth = 1f;
            layout.minWidth = 200f;
            layout.preferredWidth = 280f;
            Text text = StretchText(go.transform, 26, new Vector2(18f, 12f));
            Ink(text);
            return text;
        }

        static void PlaceCorner(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        static void Ink(Text text)
        {
            text.color = UiChrome.Ink;
            Outline outline = text.GetComponent<Outline>();
            if (outline != null)
                outline.effectDistance = Vector2.zero;
        }

        Text StretchText(Transform parent, int size, Vector2 padding)
        {
            Text text = Label(parent, "", size, new Vector2(0.5f, 0.5f), new Vector2(100f, 40f));
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = padding;
            rect.offsetMax = new Vector2(-padding.x, -padding.y);
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = size;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        Button MakeIconButton(Transform parent, string glyph, UnityEngine.Events.UnityAction action)
        {
            Button button = MakeButton(parent, glyph, true);
            Text text = button.GetComponentInChildren<Text>();
            if (text != null)
            {
                text.fontSize = 34;
                text.resizeTextMaxSize = 34;
            }
            button.onClick.AddListener(action);
            return button;
        }

        Button MakeButton(Transform parent, string caption, bool interactable)
        {
            var go = new GameObject(caption);
            go.transform.SetParent(parent, false);
            var rect = go.AddComponent<RectTransform>();
            rect.sizeDelta = new Vector2(220f, 64f);
            var image = go.AddComponent<Image>();
            image.sprite = interactable ? UiChrome.Button : UiChrome.ButtonMuted;
            image.type = Image.Type.Sliced;
            image.color = Color.white;
            var button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = interactable;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.96f, 0.86f, 1f);
            colors.pressedColor = new Color(0.78f, 0.66f, 0.48f, 1f);
            colors.disabledColor = Color.white;
            colors.fadeDuration = 0.04f;
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            Text text = StretchText(go.transform, 26, new Vector2(16f, 10f));
            text.text = caption;
            text.color = interactable ? UiChrome.Cream : UiChrome.Ink;
            Outline outline = text.GetComponent<Outline>();
            outline.effectColor = new Color(0.16f, 0.08f, 0.02f, 0.85f);
            outline.effectDistance = interactable ? new Vector2(1f, -1f) : Vector2.zero;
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

        bool OverUi(Vector2 screen)
        {
            if (EventSystem.current == null)
                return false;
            var eventData = new PointerEventData(EventSystem.current);
            eventData.position = screen;
            _uiHits.Clear();
            EventSystem.current.RaycastAll(eventData, _uiHits);
            return _uiHits.Count > 0;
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
            public Transform HealthRoot;
            public SpriteRenderer HealthBack;
            public SpriteRenderer HealthFill;
            public float HealthWidth = 0.68f;
            public float HealthHeight = 0.07f;

            public void Play(Vec2 direction)
            {
                if (Art == null)
                    return;
                Sprite[] frames = Art.down;
                bool flip = false;
                if (Mathf.Abs(direction.X) > Mathf.Abs(direction.Y))
                {
                    frames = Art.side;
                    bool sideFacesLeft = Campaign.EnemySideFacesLeft(Art.id);
                    flip = sideFacesLeft ? direction.X > 0f : direction.X < 0f;
                }
                else if (direction.Y > 0.1f)
                {
                    frames = Art.up;
                }

                if (frames == null || frames.Length == 0 || frames[0] == null)
                    return;
                Renderer.flipX = flip;
                Loop.Play(frames, Art.framesPerSecond, true);
            }

            public void SetHealth(float health, float maxHealth)
            {
                if (HealthFill == null || HealthBack == null || HealthRoot == null)
                    return;
                float max = maxHealth > 0.01f ? maxHealth : 1f;
                float ratio = Mathf.Clamp01(health / max);
                bool show = ratio < 0.999f && ratio > 0f;
                HealthBack.enabled = show;
                HealthFill.enabled = show;
                if (!show)
                    return;

                float sx = Mathf.Abs(Root.localScale.x);
                float sy = Mathf.Abs(Root.localScale.y);
                if (sx < 0.01f)
                    sx = 1f;
                if (sy < 0.01f)
                    sy = 1f;
                HealthRoot.localScale = new Vector3(1f / sx, 1f / sy, 1f);

                HealthFill.transform.localScale = new Vector3(HealthWidth * ratio, HealthHeight, 1f);
                HealthFill.transform.localPosition = new Vector3(-0.5f * HealthWidth * (1f - ratio), 0f, 0f);
                HealthFill.color = new Color(0.35f, 0.85f, 0.3f, 1f);
            }
        }

        sealed class TowerView
        {
            public Transform Root;
            public SpriteRenderer Base;
            public SpriteRenderer Weapon;
            public FrameLoop Loop;
            public LineRenderer Range;

            public void Sync(SimTower tower, GameCatalog catalog, bool selected, bool firing)
            {
                Root.position = new Vector3(tower.Cell.X + 0.5f, tower.Cell.Y + 0.5f, 0f);
                TowerArt art = catalog != null ? catalog.FindTower(tower.StatsId) : null;
                int rank = Mathf.Clamp(tower.Rank - 1, 0, 2);
                Sprite baseSprite = art != null && art.bases != null && rank < art.bases.Length ? art.bases[rank] : null;
                Base.sprite = baseSprite;
                Base.color = baseSprite != null ? Color.white : new Color(0.75f, 0.75f, 0.8f);
                Fit(Root, baseSprite, 1.7f);
                Sprite[] weapon = null;
                if (art != null && art.ranks != null && rank < art.ranks.Length && art.ranks[rank] != null)
                    weapon = art.ranks[rank].weapon;
                if (weapon != null && weapon.Length > 0)
                {
                    Weapon.gameObject.SetActive(true);
                    if (firing)
                        Loop.Play(weapon, 16f, false, false);
                    else
                        Loop.Hold(weapon);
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
        bool _destroyWhenDone = true;

        void Awake()
        {
            _renderer = GetComponent<SpriteRenderer>();
        }

        public void Hold(Sprite[] frames)
        {
            if (frames == null || frames.Length == 0)
                return;
            _frames = frames;
            _playing = false;
            if (_renderer == null)
                _renderer = GetComponent<SpriteRenderer>();
            _renderer.sprite = frames[0];
        }

        public void Play(Sprite[] frames, float fps, bool loop)
        {
            Play(frames, fps, loop, true);
        }

        public void Play(Sprite[] frames, float fps, bool loop, bool destroyWhenDone)
        {
            if (frames == null || frames.Length == 0)
                return;
            if (_playing && _loop == loop && Same(frames) && _destroyWhenDone == destroyWhenDone)
                return;
            _frames = frames;
            _fps = fps <= 0f ? 10f : fps;
            _loop = loop;
            _destroyWhenDone = destroyWhenDone;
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
                _playing = false;
                _renderer.sprite = _frames[_frames.Length - 1];
                if (_destroyWhenDone)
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
