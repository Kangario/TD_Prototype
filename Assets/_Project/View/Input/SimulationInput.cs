using System.Collections.Generic;
using Game.Logic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Game.View
{
    public sealed class SimulationInput
    {
        private const float DragThreshold = 6f;
        private readonly List<SimulationUnit> selected = new List<SimulationUnit>();
        private Vector2? dragStart;

        public IReadOnlyList<SimulationUnit> Selected => selected;
        public Rect? Area { get; private set; }

        public void Capture(SimulationRunner runner, Camera camera)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                CancelDrag();
                return;
            }

            RemoveInactive();
            Vector2 cursor = mouse.position.ReadValue();
            bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (mouse.leftButton.wasPressedThisFrame && !overUI && camera.pixelRect.Contains(cursor))
                dragStart = cursor;

            if (dragStart.HasValue)
            {
                UpdateSelection(runner.Units, camera, cursor, mouse.leftButton.isPressed);
                return;
            }

            if (overUI || selected.Count == 0 || !camera.pixelRect.Contains(cursor))
                return;

            Ray ray = camera.ScreenPointToRay(cursor);
            if (mouse.rightButton.wasPressedThisFrame)
            {
                SimulationUnit victim = Pick(runner.Units, ray);
                if (victim == null)
                    MoveGroup(runner, ray);
                else
                {
                    foreach (SimulationUnit unit in selected)
                        runner.Core.Input.PushAttack(unit.Entity, victim.Entity);
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            int slot;
            if (keyboard.digit1Key.wasPressedThisFrame) slot = 0;
            else if (keyboard.digit2Key.wasPressedThisFrame) slot = 1;
            else if (keyboard.digit3Key.wasPressedThisFrame) slot = 2;
            else return;

            SimulationUnit target = Pick(runner.Units, ray);
            if (target != null)
            {
                foreach (SimulationUnit unit in selected)
                    runner.Core.Input.PushSkill(unit.Entity, slot, target.Entity);
            }
        }

        private void UpdateSelection(SimulationUnit[] units, Camera camera, Vector2 cursor, bool held)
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
                foreach (SimulationUnit unit in units)
                {
                    if (unit == null || !unit.IsAlive)
                        continue;

                    Vector3 point = camera.WorldToScreenPoint(unit.Bounds.center);
                    if (point.z > 0 && Area.Value.Contains(point) && camera.pixelRect.Contains(point))
                        selected.Add(unit);
                }
            }
            else
            {
                SimulationUnit unit = Pick(units, camera.ScreenPointToRay(start));
                if (unit != null)
                    selected.Add(unit);
            }

            CancelDrag();
        }

        private static SimulationUnit Pick(SimulationUnit[] units, Ray ray)
        {
            SimulationUnit closest = null;
            float distance = float.MaxValue;
            foreach (SimulationUnit unit in units)
            {
                if (unit == null || !unit.IsAlive)
                    continue;

                if (unit.Bounds.IntersectRay(ray, out float hit) && hit < distance)
                {
                    closest = unit;
                    distance = hit;
                }
            }

            return closest;
        }

        private void MoveGroup(SimulationRunner runner, Ray ray)
        {
            var ground = new Plane(Vector3.up, runner.transform.position);
            if (!ground.Raycast(ray, out float distance))
                return;

            Vector3 point = ray.GetPoint(distance);
            World world = runner.Core.Room.World;
            List<Cell> cells = world.FindGroupPositions(runner.ToCell(point), selected.Count);
            int index = 0;
            foreach (SimulationUnit unit in selected)
            {
                if (index == cells.Count)
                    break;

                if (unit.Entity.Stats.MoveSpeed > 0)
                    runner.Core.Input.PushMove(unit.Entity, cells[index++]);
            }

            if (index > 0)
                runner.Selection.ShowDestination(point);
        }

        internal void CancelDrag()
        {
            dragStart = null;
            Area = null;
        }

        internal void RemoveInactive()
        {
            selected.RemoveAll(unit => unit == null || !unit.IsAlive);
        }
    }
}
