using System.Collections.Generic;
using Game.Logic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.View
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(StartGame))]
    public sealed class SimulationInput : MonoBehaviour
    {
        private const float DragThreshold = 6f;
        [SerializeField] private Camera view;
        private readonly List<SimulationUnit> units = new();
        private readonly List<SimulationUnit> selected = new List<SimulationUnit>();
        private SimulationGrid grid;
        private GameHUD hud;
        private SelectionUI selection;
        private Vector2? dragStart;
        private FarmPlacement placement;

        internal void BeginFarm(TownHall hall)
        {
            selected.Clear();
            CancelDrag();
            placement ??= new FarmPlacement(grid, hud);
            placement.Begin(hall);
        }

        internal void CancelFarm() => placement?.Cancel();
        private void OnDestroy() => placement?.Dispose();

        public IReadOnlyList<SimulationUnit> Selected => selected;
        public Rect? Area { get; private set; }

        internal void Bind(SimulationGrid simulation, GameHUD gameHUD)
        {
            grid = simulation;
            hud = gameHUD;
            if (view == null)
                view = Camera.main;
            selection = hud.GetComponent<SelectionUI>();
            if (selection != null)
                selection.Bind(this, view);
        }

        internal void Register(SimulationUnit unit) => units.Add(unit);
        internal Camera View => view;

        internal BaseEntity PickSkillTarget(Vector2 cursor)
        {
            if (!view || !view.pixelRect.Contains(cursor)) return null;
            var ray = view.ScreenPointToRay(cursor);
            var unit = Pick<MobileEntity>(ray);
            if (unit) return unit.Entity;
            if (!Physics.Raycast(ray, out var hit, view.farClipPlane)) return null;
            if (hit.collider.TryGetComponent(out FarmGame farm)) return farm.Entity;
            return (BaseEntity)hit.collider.GetComponentInParent<BuildingGame>()?.Entity ??
                hit.collider.GetComponentInParent<SkillItemGame>()?.Entity;
        }

        private void OnDisable()
        {
            CancelFarm();
            selected.Clear();
            CancelDrag();
        }

        internal void Capture()
        {
            RemoveInactive();
            Mouse mouse = Mouse.current;
            if (mouse == null || !grid.Core.IsRunning || view == null || !view.isActiveAndEnabled)
            {
                CancelFarm();
                CancelDrag();
                return;
            }

            Vector2 cursor = mouse.position.ReadValue();
            bool overUI = hud.IsOverMenu(cursor) ||
                (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            if (placement?.Active == true)
            {
                if (mouse.rightButton.wasPressedThisFrame || Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                    CancelFarm();
                else placement.Aim(view.ScreenPointToRay(cursor), overUI || !view.pixelRect.Contains(cursor),
                    mouse.leftButton.wasPressedThisFrame);
                return;
            }
            if (mouse.leftButton.wasPressedThisFrame && !overUI && view.pixelRect.Contains(cursor))
                dragStart = cursor;

            if (dragStart.HasValue)
            {
                if (!mouse.leftButton.isPressed && overUI)
                    CancelDrag();
                else
                    UpdateSelection(cursor, mouse.leftButton.isPressed);
                return;
            }

            if (overUI || selected.Count == 0 || !view.pixelRect.Contains(cursor))
                return;

            Ray ray = view.ScreenPointToRay(cursor);
            if (mouse.rightButton.wasPressedThisFrame)
            {
                SimulationUnit victim = Pick<Enemy>(ray);
                if (victim == null)
                    MoveGroup(ray);
                else
                {
                    foreach (SimulationUnit unit in selected)
                        grid.Core.Input.PushAttack(unit.Entity, victim.Entity);
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            int slot;
            if (keyboard.digit1Key.wasPressedThisFrame) slot = 0;
            else if (keyboard.digit2Key.wasPressedThisFrame) slot = 1;
            else return;

            SimulationUnit target = slot == 1 ? Pick<Characters>(ray) : Pick<Enemy>(ray);
            if (target != null)
            {
                foreach (SimulationUnit unit in selected)
                {
                    if (unit.Entity is Characters character)
                        grid.Core.Input.PushSkill(character, slot, target.Entity);
                }
            }
        }

        private void UpdateSelection(Vector2 cursor, bool held)
        {
            Vector2 start = dragStart.Value;
            if (Area.HasValue || Vector2.Distance(start, cursor) >= DragThreshold)
            {
                Vector2 min = Vector2.Min(start, cursor);
                Vector2 max = Vector2.Max(start, cursor);
                Area = new Rect(min, max - min);
            }

            if (held)
                return;

            selected.Clear();
            if (Area.HasValue)
            {
                hud.CloseMenu();
                foreach (SimulationUnit unit in units)
                {
                    if (!unit.IsAlive || unit.Entity is not Characters)
                        continue;

                    Vector3 point = view.WorldToScreenPoint(unit.Bounds.center);
                    if (point.z > 0 && Area.Value.Contains(point) && view.pixelRect.Contains(point))
                        selected.Add(unit);
                }
            }
            else
            {
                SimulationUnit unit = Pick<Characters>(view.ScreenPointToRay(start));
                if (unit == null)
                    hud.PickBuilding(view, start);
                else
                    hud.CloseMenu();
                if (unit != null)
                    selected.Add(unit);
            }

            CancelDrag();
        }

        private SimulationUnit Pick<T>(Ray ray) where T : MobileEntity
        {
            SimulationUnit closest = null;
            float distance = float.MaxValue;
            foreach (SimulationUnit unit in units)
            {
                if (unit == null || !unit.IsAlive || unit.Entity is not T)
                    continue;
                if (typeof(T) == typeof(Enemy) && !unit.Entity.IsHostile) continue;

                if (unit.Bounds.IntersectRay(ray, out float hit) && hit < distance)
                {
                    closest = unit;
                    distance = hit;
                }
            }

            return closest;
        }

        private void MoveGroup(Ray ray)
        {
            var ground = new Plane(Vector3.up, grid.Origin);
            if (!ground.Raycast(ray, out float distance))
                return;

            Vector3 point = ray.GetPoint(distance);
            World world = grid.Core.Room.World;
            List<Cell> cells = world.FindGroupPositions(grid.ToCell(point), selected.Count);
            int index = 0;
            foreach (SimulationUnit unit in selected)
            {
                if (index == cells.Count)
                    break;

                if (unit.Entity is Characters character && character.Stats.MoveSpeed > 0)
                    grid.Core.Input.PushMove(character, cells[index++]);
            }

            if (index > 0)
                selection?.ShowDestination(point);
        }

        public void CancelDrag()
        {
            dragStart = null;
            Area = null;
        }

        private void RemoveInactive()
        {
            units.RemoveAll(unit => unit == null || unit.Entity == null || !unit.Entity.IsAlive);
            selected.RemoveAll(unit => unit == null || !unit.IsAlive);
        }
    }
}
