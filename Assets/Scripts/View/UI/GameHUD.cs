using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Game.View
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameHUD : MonoBehaviour
    {
        private const float Duration = 1.7f;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private Transform previewAnchor;
        private BuildingMenu menu;
        private Label gold, income, farmHint;
        private long shownGold;
        private int shownIncome;
        private SimulationInput controls;
        private SimulationGrid? grid;
        private SkillPanel skills;

        internal void BindSkills(SimulationGrid simulation, SimulationInput input)
        {
            grid = simulation;
            controls = input;
            if (root == null) return;
            skills?.Dispose();
            skills = new SkillPanel(root, simulation, input, CloseMenu);
        }
        private int hallHealth, hallMaxHealth;
        private bool defeated;
        private Button restart;
        private Game.Logic.Enemy boss;
        private long bossVersion;
        private float bossStart;
        private int shownBossHealth;

        internal void ShowBoss(Game.Logic.Enemy enemy)
        {
            boss = enemy;
            bossVersion = enemy.SpawnVersion;
            bossStart = Time.unscaledTime;
            shownBossHealth = -1;
            if (root != null) RefreshBoss();
        }

        private void RefreshBoss()
        {
            if (boss == null) return;
            var panel = root.Q("boss-hud");
            if (boss.SpawnVersion != bossVersion || !boss.IsAlive || boss.PermanentAlly || defeated)
            {
                panel.style.display = DisplayStyle.None;
                boss = null;
                return;
            }
            panel.style.display = DisplayStyle.Flex;
            var stats = boss.Stats;
            if (stats.Health != shownBossHealth)
            {
                shownBossHealth = stats.Health;
                root.Q<Label>("boss-title").text = $"Boss    {stats.Health} / {stats.MaxHealth}";
                root.Q("boss-fill").style.width = Length.Percent(100f * stats.Health / stats.MaxHealth);
            }
            float t = Time.unscaledTime - bossStart;
            var alert = root.Q("boss-alert");
            alert.style.display = t < 3 ? DisplayStyle.Flex : DisplayStyle.None;
            alert.style.opacity = Mathf.SmoothStep(0, 1, t / .22f) * Mathf.SmoothStep(1, 0, (t - 2.6f) / .4f);
        }

        private WavesGame waves;
        private VisualElement root;
        private Label wave;
        private Label timer;
        private Label stage;
        private VisualElement announcement;
        private float animationTime = Duration;

        public void Bind(WavesGame source)
        {
            Unsubscribe();
            waves = source;
            Subscribe();
        }

        // панель скорости игры есть на любом HUD, даже если в сцене компонент не добавлен
        private void Awake()
        {
            if (!TryGetComponent(out GameSpeed _))
                gameObject.AddComponent<GameSpeed>();
        }

        private void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            shownBossHealth = -1;
            wave = root.Q<Label>("wave");
            timer = root.Q<Label>("timer");
            stage = root.Q<Label>("stage");
            announcement = root.Q("announcement");
            menu = new BuildingMenu(root, previewCamera, previewAnchor, hall => controls?.BeginFarm(hall));
            gold = root.Q<Label>("gold-balance");
            income = root.Q<Label>("farm-income");
            farmHint = root.Q<Label>("farm-hint");
            shownGold = shownIncome = -1;
            if (grid.HasValue) BindSkills(grid.Value, controls);
            restart = root.Q<Button>("restart");
            restart.clicked += Restart;
            SetTownHallHealth(hallHealth, hallMaxHealth);
            if (defeated)
                ShowGameOver();
            Subscribe();
        }

        private void OnDisable()
        {
            if (controls) controls.CancelFarm();
            Unsubscribe();
            if (restart != null)
                restart.clicked -= Restart;
            restart = null;
            skills?.Dispose();
            skills = null;
            menu?.Dispose();
            menu = null;
            root = null;
            wave = timer = stage = null;
            announcement = null;
            animationTime = Duration;
        }

        public bool IsOverMenu(Vector2 cursor) => defeated || (menu != null && menu.Contains(cursor)) ||
            (skills != null && skills.Contains(cursor)) ||
            (TryGetComponent(out GameSpeed speed) && speed.Contains(cursor));

        public void SetTownHallHealth(int current, int maximum)
        {
            hallHealth = current;
            hallMaxHealth = maximum;
            if (root == null || maximum <= 0)
                return;
            root.Q("hall-health").style.display = DisplayStyle.Flex;
            root.Q<Label>("hall-hp").text = $"{current} / {maximum}";
            root.Q("hall-fill").style.width = Length.Percent(100f * current / maximum);
        }

        public void ShowGameOver()
        {
            defeated = true;
            if (root == null)
                return;
            CloseMenu();
            root.Q("skill-layer").style.display = DisplayStyle.None;
            root.Q("game-over").style.display = DisplayStyle.Flex;
            restart.Focus();
        }

        private void Restart()
        {
            if (defeated)
                SceneManager.LoadScene(gameObject.scene.buildIndex);
        }

        private void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                CloseMenu();
        }

        internal void CloseMenu()
        {
            menu?.Close();
            if (controls) controls.CancelFarm();
        }

        internal void FarmHint(string text)
        {
            if (farmHint == null) return;
            farmHint.text = text ?? string.Empty;
            farmHint.style.display = text == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        internal void PickBuilding(Camera camera, Vector2 cursor)
        {
            if (menu == null || !camera.pixelRect.Contains(cursor) || IsOverMenu(cursor))
                return;

            Ray ray = camera.ScreenPointToRay(cursor);
            if (!Physics.Raycast(ray, out RaycastHit hit, camera.farClipPlane)) menu.Close();
            else if (hit.collider.TryGetComponent(out FarmGame farm)) menu.OpenFarm(farm.Entity);
            else menu.Open(hit.collider.GetComponentInParent<BuildingGame>());
        }

        private void Subscribe()
        {
            if (waves == null || root == null)
                return;

            waves.TimerChanged += ShowTimer;
            waves.StageChanged += OnStageChanged;
            if (waves.WaveIndex >= 0)
            {
                ShowTimer();
                ShowStage(animate: false);
            }
        }

        private void Unsubscribe()
        {
            if (waves == null)
                return;

            waves.TimerChanged -= ShowTimer;
            waves.StageChanged -= OnStageChanged;
        }

        private void ShowTimer() => timer.text = waves.TimerText;

        private void OnStageChanged() => ShowStage(animate: true);

        private void ShowStage(bool animate)
        {
            wave.text = waves.WaveText;
            stage.text = waves.StageText;
            bool hasStage = !string.IsNullOrEmpty(stage.text);
            root.EnableInClassList("battle", waves.IsBattle);
            root.EnableInClassList("preparation", hasStage && !waves.IsBattle);
            bool show = animate && hasStage;
            announcement.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            animationTime = show ? 0 : Duration;
            if (show)
                Animate();
        }

        private void LateUpdate()
        {
            if (grid.HasValue)
            {
                var room = grid.Value.Core.Room;
                if (shownGold != room.Gold)
                {
                    shownGold = room.Gold;
                    gold.text = $"{room.Gold} gold";
                }
                int totalIncome = 0;
                foreach (var plot in room.Farms) totalIncome += plot.Yield;
                if (shownIncome != totalIncome)
                {
                    shownIncome = totalIncome;
                    income.style.display = shownIncome > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                    income.text = $"+{shownIncome} / {Game.Logic.Farm.Interval}s";
                }
                menu?.RefreshEconomy();
            }
            RefreshBoss();
            if (!defeated) skills?.Refresh();
            if (animationTime >= Duration)
                return;


            animationTime += Time.deltaTime;
            Animate();
            if (animationTime >= Duration)
                announcement.style.display = DisplayStyle.None;
        }

        private void Animate()
        {
            float enter = Mathf.SmoothStep(0, 1, animationTime / 0.22f);
            float exit = Mathf.SmoothStep(0, 1, (animationTime - Duration + 0.36f) / 0.36f);
            announcement.style.opacity = enter * (1 - exit);
            announcement.style.translate = new Translate(0, 16 * (1 - enter) - 10 * exit);
            announcement.style.scale = new Scale(Vector3.one * (0.82f + 0.18f * enter));
        }
    }
}
