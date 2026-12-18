using System;
using System.Collections.Generic;
using Game.Logic;
using UnityEngine;

namespace Game.View
{
    [DisallowMultipleComponent]
    public abstract class BuildingGame : MonoBehaviour
    {
        [SerializeField, Min(1)] private int health = 500;
        [SerializeField, Min(1)] private int size = 3;
        [Tooltip("Радиус взаимодействия от границы здания в метрах.")]
        [SerializeField, Min(0)] private float interactionRadius = 1;
        [SerializeField] private UnitDefinition[] units = Array.Empty<UnitDefinition>();

        protected SimulationGrid Grid { get; private set; }
        public event Action<SimulationUnit> UnitSpawned;

        public IReadOnlyList<UnitDefinition> Units => units;
        public Buildings Entity { get; private set; }
        public bool CanOpen => isActiveAndEnabled && Entity != null && Entity.IsAlive;

        public void Bind(SimulationGrid simulation)
        {
            if (Entity != null || !isActiveAndEnabled)
                return;
            if (units.Length == 0 ||
                Array.Exists(units, u => u == null || !u.prefab || string.IsNullOrWhiteSpace(u.title)))
            {
                Debug.LogError("Зданию нужен список юнитов с именами и префабами.", this);
                enabled = false;
                return;
            }

            Grid = simulation;
            Room room = Grid.Core.Room;
            Cell cell = Grid.ToCell(transform.position);
            if (!room.CanPlaceBuilding(cell, size))
            {
                Debug.LogError("Место здания занято или выходит за границы сетки.", this);
                enabled = false;
                return;
            }

            Entity = CreateBuilding(room, cell, new Stats(health, 0, 0, interactionRadius: interactionRadius), size);
            Entity.Combat.Died += HideBuilding;
            Entity.ExitSide = (BuildingSide)(Mathf.RoundToInt(transform.eulerAngles.y / 90f) % 4);
            if (TryGetComponent(out SimulationUnit view))
                view.Bind(Entity);
        }

        protected abstract Buildings CreateBuilding(Room room, Cell cell, Stats stats, int size);

        private void HideBuilding() => gameObject.SetActive(false);

        protected virtual void OnDestroy()
        {
            if (Entity != null)
                Entity.Combat.Died -= HideBuilding;
        }

        internal virtual GameObject CreateModel(int index, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            return Instantiate(units[index].prefab, position, rotation, parent);
        }

        protected void ShowUnit(MobileEntity entity, int index)
        {
            var instance = CreateModel(index, Grid.ToPoint(entity.Position), transform.rotation);
            if (!instance.TryGetComponent(out SimulationUnit view))
                view = instance.AddComponent<SimulationUnit>();
            view.Source = this;
            view.BindSpawned(entity, Grid);
            view.ModelIndex = index;
            UnitSpawned?.Invoke(view);
        }
    }
}
