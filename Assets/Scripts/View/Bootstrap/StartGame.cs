using Game.Logic;
using UnityEngine;

namespace Game.View
{
    [DisallowMultipleComponent]
    public sealed class StartGame : MonoBehaviour
    {
        [SerializeField] private GameHUD hud;

        [SerializeField] private BuildingGame[] buildings = System.Array.Empty<BuildingGame>();
        [SerializeField, Min(1)] private int cellsPerUnit = 32;
        [SerializeField, Min(0)] private int startingGold = Room.DefaultGold;

        [Header("Волны")]
        [SerializeField, Min(0)] private double startTime = 10;
        [Tooltip("Spawn 2, 4 and 8 goblins before regular wave progression.")]
        [SerializeField] private bool introWaves = true;
        [SerializeField, Min(1)] private int initialEnergy = 38;
        [Tooltip("First budget increase. Each subsequent increase adds one more point.")]
        [SerializeField, Min(0)] private int energyStep = 4;
        [SerializeField, Min(0)] private double preparationTime = 30;
        [SerializeField, Min(1)] private int tickRate = 20;

        private SimulationInput controls;
        private TownHall townHall;
        private SummonViews summons;

        public CoreLogic Core { get; private set; }

        private void Awake()
        {
            var starter = new Starter(startTime, initialEnergy, energyStep, preparationTime, tickRate, startingGold: startingGold, introWaves: introWaves);
            Core = starter.Start(new World(1024, 1024, cellsPerUnit), BindBuildings, CreateWavesGame);
        }

        private void BindBuildings(CoreLogic core)
        {
            var grid = new SimulationGrid(core, Vector3.zero);
            core.Room.GameOver += OnGameOver;
            core.Room.BossSpawned += hud.ShowBoss;
            controls = GetComponent<SimulationInput>();
            if (controls != null)
                controls.Bind(grid, hud);
            summons = new SummonViews(grid, controls);
            SkillVfx.Attach(gameObject, grid, controls, summons);
            hud.BindSkills(grid, controls);

            foreach (BuildingGame building in buildings)
            {
                if (building == null)
                    continue;
                building.Bind(grid);
                building.UnitSpawned += summons.Register;
                if (building.Entity is TownHall hall)
                {
                    townHall = hall;
                    hall.Combat.Damaged += UpdateTownHall;
                    hall.Combat.Healed += UpdateTownHall;
                    hud.SetTownHallHealth(hall.Stats.Health, hall.Stats.MaxHealth);
                }
                if (controls != null)
                    building.UnitSpawned += controls.Register;
            }
        }

        private void UpdateTownHall(BaseEntity source, int amount)
        {
            hud.SetTownHallHealth(townHall.Stats.Health, townHall.Stats.MaxHealth);
        }

        private void OnGameOver()
        {
            if (controls != null)
                controls.enabled = false;
            hud.ShowGameOver();
        }

        private WavesGame CreateWavesGame()
        {
            var waves = new WavesGame();
            hud.Bind(waves);
            return waves;
        }

        private void Update()
        {
            if (controls != null && controls.isActiveAndEnabled)
                controls.Capture();
            Core.Update(Time.deltaTime);
        }

        private void OnDestroy()
        {
            Core?.StopTicking();
            if (Core != null)
            {
                Core.Room.GameOver -= OnGameOver;
                Core.Room.BossSpawned -= hud.ShowBoss;
            }
            if (townHall != null)
            {
                townHall.Combat.Damaged -= UpdateTownHall;
                townHall.Combat.Healed -= UpdateTownHall;
            }
            summons?.Dispose();
            foreach (BuildingGame building in buildings)
                if (building != null)
                {
                    if (summons != null) building.UnitSpawned -= summons.Register;
                    if (controls != null) building.UnitSpawned -= controls.Register;
                }
        }
    }
}
