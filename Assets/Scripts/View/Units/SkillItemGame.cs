using Game.Logic;
using UnityEngine;

namespace Game.View
{
    // Attach to a stationary map object with a collider to make it a rune target.
    [DisallowMultipleComponent]
    public sealed class SkillItemGame : MonoBehaviour
    {
        [SerializeField] private StartGame game;
        [SerializeField, Min(1)] private int health = 100;
        public Item Entity { get; private set; }

        private void Start()
        {
            if (!game) game = FindAnyObjectByType<StartGame>();
            if (!game) return;
            var grid = new SimulationGrid(game.Core, Vector3.zero);
            var cell = grid.ToCell(transform.position);
            if (game.Core.Room.World.IsWalkable(cell))
                Entity = game.Core.Room.SpawnItem(name, cell, new Stats(health, 0, 0, interactionRadius: 3));
            else Debug.LogWarning("This skill item needs a walkable cell.", this);
        }

        private void OnDestroy() => Entity?.Room.RemoveItem(Entity);
    }
}
